# Week 9 - Homework 5: Your Star, on Epic's Road

- Branch: `p2p`
- Unity **6000.3.2f1**, FishNet **4.7.3R**, transport **FishyEOS** (Epic Online Services P2P).
- Packages installed in `Pong/Packages/manifest.json`: `com.playeveryware.eos` (`v6.1.2`, with Git LFS) and `com.etdofresh.fishyeos`.

## Step 3 - Change the road

- Added `FishyEOS` to `NetworkManager` (`Socket Name: FishyEOS`, `Auto Authenticate: on`) and assigned `TransportManager.Transport = FishyEOS` in `Pong.unity` (no `EOSManager` object added to the scene; `FishyEOS` creates its own).

1. **Which scripts did you change in this step?** None of the gameplay scripts (`PaddleController`, `NetworkBall`, `GameState`, `BallSpawner`, or `ConnectionLogger`) were changed—only the transport component on `NetworkManager` was switched to `FishyEOS`.
2. **Start Host is slower now. What happens in those seconds?** `FishyEOS` starts the EOS SDK (`EOSManager`) and completes EOS Connect authentication (`Auto Authenticate`) over the internet to obtain a `ProductUserId` before FishNet finishes starting the server.

## Step 4 - Two buttons and an id

Added `_myId`, `_hostId`, `OnServerState`, `HostP2P`, `JoinP2P`, the `MY ID` + `Copy` (`GUIUtility.systemCopyBuffer = _myId`) UI, and `_myId = ""` reset in `Stop Host` inside `Pong/Assets/Scripts/Tools/ConnectionHud.cs`. Compiled cleanly in Unity 6000.3.2f1 (`UNITY COMPILE EXIT 0`).

- **Pending live test:** Entering the 5 Epic Portal keys in `EOS Plugin > EOS Configuration` and pressing `Host P2P` to verify the 32-character `ProductUserId`.

## Step 5 - Your partner joins (pending Epic keys & second PC)

> Requires the 5 Epic Portal keys in `Assets/StreamingAssets/EOS/` (zipped and shared privately with your partner—never on GitHub) and a second PC on another instance/account (`One PC cannot join itself here`).

| What you do | Host PC | Partner PC |
|---|---|---|
| `Host P2P`, partner joins | Pending (expected: LEFT paddle, RTT 0) | Pending (expected: RIGHT paddle, RTT > 0) |
| Play | Pending (expected: one ball, one score) | Pending (expected: same ball, same score) |
| `Stop Host` | Pending (expected: back to buttons) | Pending (expected: `HOST LEFT` / disconnected) |

1. **What did the guest type instead of an IP?** The host's 32-character EOS Product User ID (`_hostId`).
2. **The host stopped and the guest's game ended. Which shape does that prove: star or mesh? Why?** It proves a **star** topology, because all guests connect only to the central host (and server authority), so when the host stops, the whole match ends.
3. **A third player joins as a spectator. How many connections does your star have now? How many would a mesh have?** In a star topology with 1 host and 2 guests (3 PCs), there are **2** P2P connections (each guest connects only to the host); a full mesh of 3 PCs would have **3** connections.

## Step 6 - Direct or relayed? (code complete, live test pending)

Implemented `WatchConnections()`, `OnPeer()` (`[P2P] <RemoteUserId>: <NetworkType>`), the `Force relay` HUD toggle, and `SetRelayControl` (`AllowRelays` vs `ForceRelays`) at the start of `HostP2P()` and `JoinP2P()` in `ConnectionHud.cs`.

| Setting | Host Console says | Guest RTT |
|---|---|---|
| `AllowRelays` (default) | Pending two-PC test (`DirectConnection` or `RelayedConnection`) | Pending |
| `ForceRelays` | Pending two-PC test (`RelayedConnection`) | Pending |

1. **Which road was faster, and why?** `DirectConnection` (`AllowRelays`) is faster because UDP packets travel directly between the two PCs without detouring through an Epic relay server.
2. **With a direct line your partner learns one thing about you that a relay hides. What?** Your public IP address.
3. **Your game is for strangers. Which setting?** `ForceRelays`, so players cannot discover each other's public IP addresses.

AI help: Installed `git-lfs`, `com.playeveryware.eos` (`v6.1.2`), and `com.etdofresh.fishyeos`; added `Assets/StreamingAssets/EOS/` to `.gitignore`; configured `FishyEOS` on `NetworkManager`; implemented `HostP2P`, `JoinP2P`, `OnServerState` (`_myId` + `Copy`), `WatchConnections`, `OnPeer`, and `Force relay` (`SetRelayControl`) in `ConnectionHud.cs`; drafted the conceptual answers in `Week09/README.md`.

## Hand-in status

- [x] Branch `p2p` created, `Assets/StreamingAssets/EOS/` gitignored and committed first.
- [x] Step 2–3: `com.playeveryware.eos` (`v6.1.2`) + `FishyEOS` installed and wired on `NetworkManager` (`UNITY COMPILE EXIT 0`).
- [ ] Step 1–2 keys: Create Epic Portal product (`Peer2Peer` policy) and enter the 5 keys in `EOS Plugin > EOS Configuration`.
- [x] Step 4 & 6 code: `Host P2P`, `Join P2P`, `MY ID` + `Copy`, `WatchConnections`, `OnPeer`, and `Force relay` compiled cleanly.
- [ ] Step 5 & 6 live test: Test with a partner on a second PC (with private zipped `Assets/StreamingAssets/EOS/`), capture both screenshots, fill the Step 5/6 tables, and commit `Homework 5: done`.
