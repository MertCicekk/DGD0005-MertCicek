// Pong — the given HUD (Tools/). Put it on an empty "Hud" object. Do not edit.
// Start Server / Start Client buttons, the address field, RTT, tick, client count and bytes per second.
// Your scripts draw through it:
//   ConnectionHud.Panels.Add(() => "text");   a panel that is redrawn every frame (score, feed, ...)
//   ConnectionHud.Flash("LEFT scored!");       a big message for two seconds
using System;
using System.Collections.Generic;
using System.Reflection;
using Epic.OnlineServices.P2P;
using FishNet;
using FishNet.Managing;
using FishNet.Managing.Statistic;
using FishNet.Plugins.FishyEOS.Util;
using FishNet.Transporting;
using FishNet.Transporting.FishyEOSPlugin;
using FishNet.Transporting.Tugboat;
using UnityEngine;

public class ConnectionHud : MonoBehaviour
{
    /// Text panels your scripts add. Each one is called every frame and drawn under the connection box.
    public static readonly List<Func<string>> Panels = new List<Func<string>>();

    private static string _flash;
    private static float _flashUntil;

    /// Shows a big message in the middle of the screen for two seconds, on THIS machine.
    public static void Flash(string message)
    {
        _flash = message;
        _flashUntil = Time.time + 2f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()             // works with "Enter Play Mode Options" too
    {
        Panels.Clear();
        _flash = null;
        _flashUntil = 0f;
    }

    private string _address = "localhost";
    private ushort _port = 7770;                   // Week 5: Start Host connects the client to this port
    private NetworkManager _nm;

    // Homework 3, Step 6: Unity Relay
    private string _joinCode = "";                 // what the guest types
    private string _relayCode = "";                // the host's code, shown big on the HUD
    private bool _relayBusy;                       // a Relay call is running: hide the buttons (no two rooms)

    // Homework 5, Step 4: FishyEOS. The host's address is its Product User ID (32 characters).
    private string _myId = "";                     // this PC's id, shown when the server is Started
    private string _hostId = "";                   // what the guest pastes
    private bool _forceRelay;                      // Step 6: always through Epic's relay
    private ulong _peerNotify;                     // Step 6: the EOS notification handle

    // bytes per second, measured from the StatisticsManager (Step 10)
    private NetworkTrafficStatistics _stats;
    private ulong _serverIn, _serverOut, _clientIn, _clientOut;
    private ulong _serverInPs, _serverOutPs, _clientInPs, _clientOutPs;
    private float _windowStart;
    private static FieldInfo _inField, _outField, _bytesField;

    private GUIStyle _box, _flashStyle, _codeStyle;

    private void Start()
    {
        _nm = InstanceFinder.NetworkManager;
        if (_nm == null) { Debug.LogWarning("[Hud] No NetworkManager in the scene."); return; }

        Tugboat tugboat = _nm.TransportManager.GetTransport<Tugboat>();
        if (tugboat != null) { _address = tugboat.GetClientAddress(); _port = tugboat.GetPort(); }

        StatisticsManager sm = _nm.StatisticsManager;
        if (sm != null && sm.TryGetNetworkTrafficStatistics(out _stats))
            _stats.OnNetworkTraffic += OnTraffic;
        _windowStart = Time.unscaledTime;

        _nm.ServerManager.OnServerConnectionState += OnServerState;   // Homework 5
        _nm.ClientManager.OnClientConnectionState += OnClientState;
    }

    /// Homework 5, Step 5. A guest whose host went away: the star has no middle any more.
    private bool _wasGuest;
    private void OnClientState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started) _wasGuest = !_nm.IsServerStarted;
        if (args.ConnectionState == LocalConnectionState.Stopped && _wasGuest)
        {
            _wasGuest = false;
            Flash("HOST LEFT");
        }
    }

    private void OnDestroy()
    {
        if (_stats != null) _stats.OnNetworkTraffic -= OnTraffic;
        if (_nm != null)
        {
            _nm.ServerManager.OnServerConnectionState -= OnServerState;
            _nm.ClientManager.OnClientConnectionState -= OnClientState;
        }
    }

    // ---------- Homework 5, Steps 4 and 6: FishyEOS ----------
    private FishyEOS Eos => _nm.TransportManager.GetTransport<FishyEOS>();

    private void HostP2P()
    {
        if (Eos == null) { Debug.LogError("[P2P] Transport is not FishyEOS."); return; }
        SetRelay();
        _nm.ServerManager.StartConnection();       // logs in to EOS, then Started
        _nm.ClientManager.StartConnection();       // the host's own client
    }

    private void JoinP2P()
    {
        if (Eos == null) { Debug.LogError("[P2P] Transport is not FishyEOS."); return; }
        string id = _hostId.Trim();
        if (id.Length != 32) { Flash("THE ID HAS 32 CHARACTERS"); return; }
        SetRelay();
        Eos.RemoteProductUserId = id;              // the host's address
        _nm.ClientManager.StartConnection();
    }

    /// Step 6. Must run before the connection starts, on both PCs.
    private void SetRelay()
    {
        var options = new SetRelayControlOptions { RelayControl = _forceRelay ? RelayControl.ForceRelays : RelayControl.AllowRelays };
        EOS.GetCachedP2PInterface()?.SetRelayControl(ref options);
    }

    /// The id exists only after the EOS login, so it is read when the server is Started.
    private void OnServerState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState != LocalConnectionState.Started) return;
        FishyEOS eos = Eos;
        if (eos == null) return;                   // Tugboat or Unity Relay: no id
        _myId = eos.LocalProductUserId;
        Debug.Log($"[P2P] My id: {_myId}");
        WatchConnections();
    }

    /// Step 6. Tells us, for every guest, whether EOS found a direct line or used the relay.
    private void WatchConnections()
    {
        P2PInterface p2p = EOS.GetCachedP2PInterface();
        if (p2p == null) return;
        if (_peerNotify != 0) p2p.RemoveNotifyPeerConnectionEstablished(_peerNotify);
        var options = new AddNotifyPeerConnectionEstablishedOptions { LocalUserId = EOS.LocalProductUserId, SocketId = null };
        _peerNotify = p2p.AddNotifyPeerConnectionEstablished(ref options, null, OnPeer);
    }

    private static void OnPeer(ref OnPeerConnectionEstablishedInfo info)
    {
        Debug.Log($"[P2P] {info.RemoteUserId}: {info.ConnectionType}");
    }

    // ---------- Homework 3, Step 6: Host / Join via Relay ----------
    // async void: a button click cannot wait, so the method runs on and catches its own errors.
    private async void HostViaRelay()
    {
        _relayBusy = true;
        try
        {
            _relayCode = await RelayLink.StartHost(_nm) ?? "";
        }
        catch (Exception e)
        {
            Debug.LogError($"[Relay] Host failed: {e.Message}");
            _relayCode = "";
        }
        finally { _relayBusy = false; }
    }

    private async void JoinViaRelay()
    {
        if (string.IsNullOrWhiteSpace(_joinCode)) { Flash("TYPE A CODE"); return; }
        _relayBusy = true;
        try
        {
            await RelayLink.StartGuest(_nm, _joinCode);
        }
        catch (Exception e)
        {
            Debug.LogError($"[Relay] Join failed: {e.Message}");
        }
        finally { _relayBusy = false; }
    }

    private void OnTraffic(uint tick, object serverTraffic, object clientTraffic)
    {
        _serverIn  += Bytes(serverTraffic, true);
        _serverOut += Bytes(serverTraffic, false);
        _clientIn  += Bytes(clientTraffic, true);
        _clientOut += Bytes(clientTraffic, false);
    }

    // FishNet keeps the byte counters internal; read them once by reflection.
    private static ulong Bytes(object bidirectional, bool inbound)
    {
        if (bidirectional == null) return 0;
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        if (_inField == null)
        {
            Type t = bidirectional.GetType();
            _inField  = t.GetField("InboundTraffic", F);
            _outField = t.GetField("OutboundTraffic", F);
        }
        object traffic = (inbound ? _inField : _outField)?.GetValue(bidirectional);
        if (traffic == null) return 0;
        if (_bytesField == null) _bytesField = traffic.GetType().GetField("Bytes", F);
        return _bytesField != null ? (ulong)_bytesField.GetValue(traffic) : 0;
    }

    private void Update()
    {
        if (Time.unscaledTime - _windowStart < 1f) return;
        _serverInPs = _serverIn; _serverOutPs = _serverOut; _clientInPs = _clientIn; _clientOutPs = _clientOut;
        _serverIn = _serverOut = _clientIn = _clientOut = 0;
        _windowStart = Time.unscaledTime;
    }

    private void OnGUI()
    {
        if (_box == null)
        {
            _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12, richText = true, padding = new RectOffset(6, 6, 4, 4) };
            _flashStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 40, fontStyle = FontStyle.Bold };
            _codeStyle  = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
        }

        GUILayout.BeginArea(new Rect(8, 8, 250, Screen.height - 16));

        if (_nm == null)
        {
            GUILayout.Box("No NetworkManager in the scene.", _box);
            GUILayout.EndArea();
            return;
        }

        bool server = _nm.IsServerStarted;
        bool client = _nm.IsClientStarted;

        // --- buttons ---
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(server ? "Stop Server" : "Start Server", GUILayout.Height(24)))
        {
            if (server) _nm.ServerManager.StopConnection(true);
            else        _nm.ServerManager.StartConnection();
        }
        if (GUILayout.Button(client ? "Stop Client" : "Start Client", GUILayout.Height(24)))
        {
            if (client) _nm.ClientManager.StopConnection();
            else        _nm.ClientManager.StartConnection(_address.Trim());
        }
        GUILayout.EndHorizontal();

        // --- Week 5, Step 2: a host is a server AND a client in one process ---
        if (!server && !client)
        {
            if (GUILayout.Button("Start Host", GUILayout.Height(24)))
            {
                _nm.ServerManager.StartConnection();
                _nm.ClientManager.StartConnection("127.0.0.1", _port);
            }
        }
        else if (server && client)
        {
            if (GUILayout.Button("Stop Host", GUILayout.Height(24)))
            {
                _nm.ClientManager.StopConnection();         // the client first,
                _nm.ServerManager.StopConnection(true);     // then the server
                _relayCode = "";                            // Homework 3: a code dies with its host
                _myId = "";                                 // Homework 5: so does the id
            }
        }

        // --- Homework 5, Step 4: the host's id ---
        if (!server && !client)
        {
            if (GUILayout.Button("Host P2P", GUILayout.Height(24))) HostP2P();
            GUILayout.BeginHorizontal();
            _hostId = GUILayout.TextField(_hostId, 32, GUILayout.Width(150));
            if (GUILayout.Button("Join P2P", GUILayout.Height(24))) JoinP2P();
            GUILayout.EndHorizontal();
            _forceRelay = GUILayout.Toggle(_forceRelay, "Force relay");
        }
        if (server && !string.IsNullOrEmpty(_myId))
        {
            GUILayout.Label($"MY ID: {_myId}");
            if (GUILayout.Button("Copy", GUILayout.Height(24)))
            {
                GUIUtility.systemCopyBuffer = _myId;
                Flash("COPIED");
            }
        }

        // --- Homework 3, Step 6: the join code ---
        if (!server && !client && !_relayBusy)
        {
            if (GUILayout.Button("Host via Relay", GUILayout.Height(24))) HostViaRelay();
            GUILayout.BeginHorizontal();
            _joinCode = GUILayout.TextField(_joinCode, 6, GUILayout.Width(90));
            if (GUILayout.Button("Join via Relay", GUILayout.Height(24))) JoinViaRelay();
            GUILayout.EndHorizontal();
        }
        else if (_relayBusy)
            GUILayout.Box("Relay: connecting…", _box);

        if (!string.IsNullOrEmpty(_relayCode) && server)
            GUILayout.Label($"JOIN CODE: {_relayCode}", _codeStyle);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Address", GUILayout.Width(55));
        GUI.enabled = !client;
        _address = GUILayout.TextField(_address);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        // --- connection box ---
        string role = server && client ? "Server + Client" : server ? "Server" : client ? "Client" : "Offline";
        string text = $"<b>{role}</b>";
        if (server) text += $"\nServer: {_nm.ServerManager.Clients.Count} client(s)";
        if (client) text += $"\nClient: my id = {_nm.ClientManager.Connection.ClientId}";
        if (client) text += $"\nRTT (ping): {_nm.TimeManager.RoundTripTime} ms";
        if (server || client) text += $"\nTick: {_nm.TimeManager.Tick}   Tick rate: {_nm.TimeManager.TickRate}";
        if (_stats == null)
            text += "\n<color=#888>bytes/s: StatisticsManager off</color>";
        else
        {
            if (server) text += $"\nServer in/out B/s: {_serverInPs} / {_serverOutPs}";
            if (client) text += $"\nClient in/out B/s: {_clientInPs} / {_clientOutPs}";
        }
        GUILayout.Box(text, _box);
        GUILayout.EndArea();

        // --- your panels, top right ---
        GUILayout.BeginArea(new Rect(Screen.width - 238, 8, 230, Screen.height - 16));
        for (int i = 0; i < Panels.Count; i++)
        {
            string s;
            try { s = Panels[i]?.Invoke(); }
            catch (Exception) { s = null; }      // a panel whose object is gone
            if (!string.IsNullOrEmpty(s)) GUILayout.Box(s, _box);
        }

        GUILayout.EndArea();

        // --- flash ---
        if (_flash != null && Time.time < _flashUntil)
            GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 80), _flash, _flashStyle);
    }
}
