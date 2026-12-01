# Week 9 - Homework 5: Your Star, on Epic's Road

- Branch: `p2p`
- Unity **6000.3.2f1**, FishNet **4.7.3R**, transport **FishyEOS** (Epic Online Services P2P).
- Packages installed in `Pong/Packages/manifest.json`: `com.playeveryware.eos` (`v6.1.2`, with Git LFS) and `com.etdofresh.fishyeos`.

## Step 3 - Change the road

- Added `FishyEOS` to `NetworkManager` (`Socket Name: FishyEOS`, `Auto Authenticate: on`) and assigned `TransportManager.Transport = FishyEOS` in `Pong.unity` (no `EOSManager` object added to the scene; `FishyEOS` creates its own).

1. **Which scripts did you change in this step?** None of the gameplay scripts (`PaddleController`, `NetworkBall`, `GameState`, `BallSpawner`, or `ConnectionLogger`) were changed—only the transport component on `NetworkManager` was switched to `FishyEOS`.
2. **Start Host is slower now. What happens in those seconds?** `FishyEOS` starts the EOS SDK (`EOSManager`) and completes EOS Connect authentication (`Auto Authenticate`) over the internet to obtain a `ProductUserId` before FishNet finishes starting the server.
