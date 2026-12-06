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

## Step 6 — Direct or relayed?
