# Week 9 — Your Star, on Epic's Road

Mert Çiçek · DGD0005 Multiplayer Programming · Homework 5 · branch `p2p`

Same star as Week 5 (one host in the middle, every guest talks to the host only). Only the road changes: **FishyEOS** (Epic Online Services). The guest types the host's Product User ID, no IP, no join code.

---

## Step 1 — A product at Epic

`.gitignore` has `Assets/StreamingAssets/EOS/` (the five keys live there, never on GitHub). Epic Developer Portal: product `Pong-MertCicek`, one client policy of type **Peer2Peer**, one client using it.

## Step 2 — Two packages, five keys

- `com.playeveryware.eos` from `https://github.com/EOS-Contrib/eos_plugin_for_unity_upm.git`, pinned to **`#v6.2.0`**: the newest version (6.3.1) removed `LoginCredentialType.Password`, and FishyEOS 0.0.6 does not compile against it.
- `com.etdofresh.fishyeos` from `https://github.com/ETdoFresh/FishyEOS.git?path=/FishNet/Plugins/FishyEOS`.
- EOS Plugin ‣ EOS Configuration: the five values from the portal, Product Version `1.0`. `git status` lists no file under `Assets/StreamingAssets/EOS/`. No `EOSManager` in the scene.

## Step 3 — Change the road

`NetworkManager`: **FishyEOS** added (Socket Name `FishyEOS`, Auto Authenticate on), `TransportManager ‣ Transport` = FishyEOS. Paddle, ball and score scripts untouched.

1. **Which scripts did you change in this step?** None: only the `NetworkManager` object in the scene got a new component and a new Transport reference — the game code never sees the road.
2. **Start Host is slower now. What happens in those seconds?** FishyEOS first logs this PC in to Epic (device id → EOS Connect → a Product User ID) and opens the P2P socket; only after that login does the server reach `Started`.

## Step 4 — Two buttons and an id

`ConnectionHud`: fields `_myId`, `_hostId`; `HostP2P()` starts server + client on FishyEOS; `JoinP2P()` puts the pasted id into `FishyEOS.RemoteProductUserId` and starts the client. `OnServerState` fills `_myId` from `LocalProductUserId` when the server is `Started` (the id exists only after the login). When nothing runs: **Host P2P**, a text field, **Join P2P**. When the server is Started: `MY ID: …` and **Copy** (`GUIUtility.systemCopyBuffer = _myId;`). Stop Host clears `_myId`.

## Step 5 — Your partner joins

Partner clones branch `p2p`, gets `Assets/StreamingAssets/EOS/` as a zip in a private message, I click **Host P2P** and send my id, the partner pastes it and clicks **Join P2P**. When the host stops, the guest's HUD flashes `HOST LEFT`.

**Not done.** I had no partner with a second PC before the deadline, and one PC cannot join itself, so the partner test, the Done table and the two screenshots are missing. What I did test on my PC: **Host P2P** reaches `Started` and the HUD shows `MY ID:` with a 32-character id; **Copy** puts the same id on the clipboard.

1. **What did the guest type instead of an IP?** The host's 32-character EOS Product User ID.
2. **The host stopped and the guest's game ended. Which shape does that prove: star or mesh? Why?** A star: the guest was connected only to the host, so when the middle disappeared the guest had no one left to talk to.
3. **A third player joins as a spectator. How many connections does your star have now? How many would a mesh have?** The star has 2 (each guest to the host); a mesh of 3 players would have 3 (every pair: 3·2/2).

## Step 6 — Direct or relayed?

`ConnectionHud.WatchConnections()` (called in `OnServerState` when the id is filled) subscribes to EOS `AddNotifyPeerConnectionEstablished`; `OnPeer` logs `[P2P] <id>: DirectConnection` or `RelayedConnection`. The **Force relay** toggle calls `SetRelayControl(ForceRelays)` at the start of `HostP2P` and `JoinP2P` (off → `AllowRelays`).

**Table not filled:** it needs a guest on a second PC (see Step 5). The code for it is in and compiles.

1. **Which road was faster, and why?** The direct line, because the packets go straight from PC to PC instead of making a detour through Epic's relay server.
2. **With a direct line your partner learns one thing about you that a relay hides. What?** My public IP address (and with it, roughly where I am).
3. **Your game is for strangers. Which setting?** `ForceRelays`, so no stranger ever learns my IP address.

---

AI help: Claude Code (an AI tool) wrote the `ConnectionHud` P2P code (Host P2P / Join P2P / Copy / Force relay / WatchConnections / HOST LEFT), installed the packages, set up FishyEOS in the scene and drafted these answers. It never saw the Client Secret.
