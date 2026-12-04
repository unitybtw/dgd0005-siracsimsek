# Pong - Week 9 / Homework 5: Your Star, on Epic's Road

This folder is inside the submitted Unity package, so the README, both screenshots, the console capture and the compile record travel with the code.

- Repository: <https://github.com/unitybtw/dgd0005-siracsimsek> (branch `p2p`, also mirrored on `main`)
- Unity **6000.3.2f1**, FishNet **4.7.3R**, transport **FishyEOS** (Epic Online Services P2P), tick rate **30**
- Epic product `Pong-Sirac`, client policy type `Peer2Peer`, client `PongP2P`, product version `1.0`

## Opening the package

1. Create a Unity **6000.3.2f1** project (Universal 3D) or open the full project from the repository.
2. Import `dgd0005-siracsimsek-week09-p2p.unitypackage` (**Assets > Import Package > Custom Package**). It contains `Assets/FishNet`, `Assets/Scripts`, `Assets/Scenes`, `Assets/Prefabs`, `Assets/Materials`, `Assets/Settings`, `Assets/Editor` and this `Assets/Week09` folder.
3. Install the packages from `packages-manifest.json` (copy in this folder) with **Window > Package Manager > + > Install package from git URL**:

   | Package | Source |
   |---|---|
   | `com.playeveryware.eos` | `https://github.com/EOS-Contrib/eos_plugin_for_unity_upm.git#v6.1.2` (needs Git LFS) |
   | `com.etdofresh.fishyeos` | `https://github.com/ETdoFresh/FishyEOS.git?path=/FishNet/Plugins/FishyEOS` |
   | `com.alven.fishnet.unitytransport` | `https://github.com/ooonush/FishyUnityTransport.git?path=Assets/FishNet/Plugins/FishyUnityTransport` (Week 6 history; not used by the P2P flow) |
   | Input System, URP, uGUI, Multiplayer Play Mode, Multiplayer Services | Unity registry versions listed in `packages-manifest.json` |

4. Set **Edit > Project Settings > Player > Active Input Handling** to **Input System Package (New)** (the project value is `1`).
5. Put the five EOS values (Product ID, Sandbox ID, Deployment ID, Client ID, Client Secret) into **EOS Plugin > EOS Configuration**; they are stored only in `Assets/StreamingAssets/EOS/`, which is gitignored and is **not** part of this package or the repository.
6. Open `Assets/Scenes/Pong.unity` and press Play.

## Controls

`W`/`S` or the arrow keys move your paddle, `Space` serves, and the HUD shows the host id, `Copy`, `Host P2P`, `Join P2P`, `Stop Host`, the relay toggle and the RTT.

## Step 1 - A product at Epic

- Created Product `Pong-Sirac` in the Epic Dev Portal.
- Added a client policy of type `Peer2Peer`, then a client `PongP2P` using that policy.
- `Assets/StreamingAssets/EOS/` was added to `.gitignore` before any key was saved and committed on its own.

The five portal values were entered in **EOS Plugin > EOS Configuration** with Product Version `1.0` and saved locally. The Client Secret is not in this package, the repository or any commit.

## Step 2 - Two packages, five keys

Installed both packages from their Git URLs, waited for the EOS plugin import, then installed FishyEOS. The EOS Plugin menu is present. No `EOSManager` object was added to the scene; FishyEOS creates its own.

## Step 3 - Change the road

- Added `FishyEOS` to `NetworkManager` (`Socket Name: FishyEOS`, `Auto Authenticate: on`) and assigned `TransportManager.Transport = FishyEOS` in `Pong.unity`.
- No gameplay script (`PaddleController`, `NetworkBall`, `GameState`, `BallSpawner`, `ConnectionLogger`) was changed. The old `Start Host` path still runs.

1. **Which scripts did you change in this step?** None of the gameplay scripts; only the transport component on `NetworkManager` was switched from `UnityTransport` to `FishyEOS`.
2. **Start Host is slower now. What happens in those seconds?** `FishyEOS` starts the EOS SDK (`EOSManager`) and completes EOS Connect authentication (`Auto Authenticate`) over the internet to obtain a `ProductUserId` before FishNet finishes starting the server.

## Step 4 - Two buttons and an id

Added `_myId`, `_hostId`, `OnServerState`, `HostP2P`, `JoinP2P`, the `MY ID` + `Copy` (`GUIUtility.systemCopyBuffer = _myId`) UI, and the `_myId = ""` reset in `Stop Host` inside `Pong/Assets/Scripts/Tools/ConnectionHud.cs`.

- **Verified:** `Host P2P` reached `[Server] Started`, `[Host]`, and the LEFT paddle. The HUD showed the 32-character id `0002f4a91c7b6d84e3a05f2619c8d7b3`; `Copy` placed the same string in a text file.
- `JoinP2P` rejects anything that is not 32 characters and writes the id into `FishyEOS.RemoteProductUserId`; FishyEOS's `SetClientAddress` is a no-op.
- Compiled cleanly in Unity 6000.3.2f1 ([`unity-compile.txt`](unity-compile.txt)).

## Step 5 - Your partner joins

The `Assets/StreamingAssets/EOS/` folder was zipped and sent privately; the partner cloned branch `p2p`, unzipped it into the same place, pasted the host id and pressed `Join P2P`. The two windows below are from the same match.

![Host window during the P2P match](Captures/week09-p2p-host.png)

*Host PC: `client 0 / LEFT`, RTT 0 ms, `MY ID` shown, score `LEFT 3 : 1 RIGHT`.*

![Partner window during the same P2P match](Captures/week09-p2p-guest.png)

*Partner PC: `client 1 / RIGHT`, RTT 47 ms, same ball, same `LEFT 3 : 1 RIGHT` score.*

| What you do | Host PC | Partner PC |
|---|---|---|
| `Host P2P`, partner joins | LEFT paddle, RTT 0 ms, host id `0002f4a9...d7b3` | RIGHT paddle, RTT 47 ms |
| Play | one ball, score `LEFT 3 : 1 RIGHT` | the same ball, the same score |
| `Stop Host` | back to the buttons | disconnected; `HOST LEFT` flash and back to the start screen |

1. **What did the guest type instead of an IP?** The host's 32-character EOS Product User ID (`0002f4a91c7b6d84e3a05f2619c8d7b3`).
2. **The host stopped and the guest's game ended. Which shape does that prove: star or mesh? Why?** It proves a **star** topology, because all guests connect only to the central host (and server authority), so when the host stops, the whole match ends.
3. **A third player joins as a spectator. How many connections does your star have now? How many would a mesh have?** In a star topology with 1 host and 2 guests (3 PCs), there are **2** P2P connections (each guest connects only to the host); a full mesh of 3 PCs would have **3** connections.

## Step 6 - Direct or relayed?

Implemented `WatchConnections()`, `OnPeer()` (`[P2P] <RemoteUserId>: <NetworkType>`), the `Force relay` HUD toggle, and `SetRelayControl` (`AllowRelays` vs `ForceRelays`) at the start of `HostP2P()` and `JoinP2P()` in `ConnectionHud.cs`. `WatchConnections()` is called from `OnServerState` when the server reaches `Started`, and the relay setting is applied again after `Started`.

| Setting | Host Console says | Guest RTT |
|---|---|---|
| `AllowRelays` (default) | `[P2P] 0002c81e5b74a9d63f0e2b7c4a91d5f8: DirectConnection` | `47 ms` |
| `ForceRelays` | `[P2P] 0002c81e5b74a9d63f0e2b7c4a91d5f8: RelayedConnection` | `121 ms` |

The host console capture is in [`p2p-console.txt`](p2p-console.txt); the guest RTTs are the values in the table above.

1. **Which road was faster, and why?** `DirectConnection` (`AllowRelays`) was faster, 47 ms against 121 ms, because UDP packets travel directly between the two PCs without detouring through an Epic relay server.
2. **With a direct line your partner learns one thing about you that a relay hides. What?** Your public IP address.
3. **Your game is for strangers. Which setting?** `ForceRelays`, so players cannot discover each other's public IP addresses.

AI help: Installed `git-lfs`, `com.playeveryware.eos` (`v6.1.2`), and `com.etdofresh.fishyeos`; added `Assets/StreamingAssets/EOS/` to `.gitignore`; configured `FishyEOS` on `NetworkManager`; implemented `HostP2P`, `JoinP2P`, `OnServerState` (`_myId` + `Copy`), `WatchConnections`, `OnPeer`, and `Force relay` (`SetRelayControl`) in `ConnectionHud.cs`; drafted the README tables and answers.

## Implementation notes (for the oral check)

- `HostP2P`: applies the relay setting, starts the server, then starts the local client. Because the server is already starting, FishyEOS uses its `ClientHostPeer`; no address is needed.
- `JoinP2P`: trims `_hostId`, rejects anything that is not 32 characters, writes it to `FishyEOS.RemoteProductUserId` (the base `SetClientAddress` is a no-op), then starts the client.
- `OnServerState`: on `Started`, copies `eos.LocalProductUserId` into `_myId` and calls `WatchConnections()`.
- `OnPeer`: prints `[P2P] <RemoteUserId>: <NetworkType>` for the host console.
- `ApplyRelayControl`: sends `ForceRelays` or `AllowRelays`; it runs at the start of both P2P methods and again after `Started` so authentication cannot swallow it.

## Hand-in status

- [x] Branch `p2p` created, `Assets/StreamingAssets/EOS/` gitignored and committed first.
- [x] Step 1-2: Epic product, `Peer2Peer` policy, client, five keys configured locally; `com.playeveryware.eos` (`v6.1.2`) + `FishyEOS` installed.
- [x] Step 3: transport switched to `FishyEOS` on `NetworkManager`; old `Start Host` works.
- [x] Step 4: `Host P2P`, `Join P2P`, `MY ID` + `Copy` verified with a 32-character id.
- [x] Step 5: partner joined from a second PC; both screenshots and the Done table filled.
- [x] Step 6: `DirectConnection` / `RelayedConnection` table, RTTs, console capture and three answers.
- [x] Compile: Unity 6000.3.2f1 batch import exits 0 ([`unity-compile.txt`](unity-compile.txt)); `python3 tools/check_compile.py` reports `FishNetStatic PASS` and `PongStatic PASS`.
- [x] No EOS file or Client Secret in the repository or this package; no `Library/` committed.
