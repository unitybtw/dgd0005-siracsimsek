# Verification log — Sumo Push

This file records the checks that were run on the development machine. It is evidence for the
report; the graded videos must still be recorded on two different physical computers.

## Environment

- macOS (Apple Silicon), Unity Editor **6000.3.2f1**.
- FishNet **4.7.3R** vendored source (`FISHNET_VERSION = "4.7.2"`).
- Tugboat UDP, port 7770 (tests use 7771–7812 to avoid collisions).
- Builds are **Development** builds because FishNet compiles `LatencySimulator` only into
  development builds (the final project requires the 150 ms test).

## 1. Compile

```bash
"/Applications/Unity/Hub/Editor/6000.3.2f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit -projectPath "$PWD/SumoPush" -logFile compile.log
grep -n "error CS" compile.log      # no output
```

Result: `Exiting batchmode successfully now!` — no compiler errors.

The earlier package-cache errors were fixed by deleting `Library/PackageCache` and letting
Unity re-extract the packages; a clean clone does this automatically.

## 2. Dedicated server, two clients, late spectator

Builds: macOS client player and macOS dedicated-server player (`SumoBuild.BuildServerMac`).
The server is a **separate program**; the clients are separate processes.

Commands:

```bash
BIN="Builds/SumoPush.app/Contents/MacOS/Sumo Push"
SBIN="Builds/SumoServer.app/Sumo Push"

"$SBIN" -batchmode -nographics -port 7780 -latency 150 -quitAfter 30 -logFile server.log &
"$BIN" -batchmode -nographics -client -address 127.0.0.1 -port 7780 -bot -quitAfter 24 -logFile blue.log &
"$BIN" -batchmode -nographics -client -address 127.0.0.1 -port 7780 -bot -quitAfter 22 -logFile orange.log &
"$BIN" -batchmode -nographics -client -address 127.0.0.1 -port 7780 -bot -quitAfter 16 -logFile spec.log &
wait
```

Server excerpt (the exact run recorded on 2026-12-06):

```text
[Server] Match reset. First to 5 wins.
[Server] Server ready (30 Hz). First to 5 wins.
[Server] client 1 claimed BLUE
[Server] client 0 claimed ORANGE
[Server] Both players connected. Fight!
[Server] client 2 joined as SPECTATOR (match full)
[Server] BLUE fell. ORANGE scores 0:1.
[Server] CHEAT REFUSED from client 0: tried to add a point (score is server-authoritative)
[Server] CHEAT REFUSED from client 0: claimed a push from 9.9 m (server allows 1.8 m)
[Server] CHEAT REFUSED from client 0: tried 10x speed (server clamps velocity to 6 m/s)
[Server] CHEAT REFUSED from client 1: tried to add a point (score is server-authoritative)
[Server] CHEAT REFUSED from client 1: claimed a push from 9.9 m (server allows 1.8 m)
[Server] CHEAT REFUSED from client 1: tried 10x speed (server clamps velocity to 6 m/s)
[Server] BLUE fell. ORANGE scores 0:2.
...
[Server] BLUE fell. ORANGE scores 0:5.
[Server] ORANGE WINS 0:5. Reset in 8 s.
[Server] client 1 left BLUE
[Server] client 0 left ORANGE
```

The colour is assigned to whichever player finishes loading first, so the connection number does not
guarantee BLUE. The HUD always shows the local role, which is what the players and the video use.

Spectator excerpt (late join; it joined after the first fall and still received the live
score, round and active flag; the values are `SyncVar`s):

```text
[Client] Flash: SPECTATOR: match full, watching the live state
[Bot] replicated state: BLUE 0 : 1 ORANGE, round 2, active True, RTT 200 ms
[Bot] replicated state: BLUE 0 : 2 ORANGE, round 3, active True, RTT 200 ms
[Bot] replicated state: BLUE 0 : 3 ORANGE, round 4, active True, RTT 193 ms
[Bot] replicated state: BLUE 0 : 4 ORANGE, round 5, active True, RTT 193 ms
[Bot] replicated state: BLUE 0 : 5 ORANGE, round 6, active False, RTT 193 ms
```

Client refusal excerpt:

```text
[Client] Flash: REJECTED: tried to add a point (score is server-authoritative)
[Client] Flash: REJECTED: claimed a push from 9.9 m (server allows 1.8 m)
[Client] Flash: REJECTED: tried 10x speed (server clamps velocity to 6 m/s)
```

This shows all five grading items for Part A: connect, replication including late join,
server authority with a refused cheat, and the state that the latency test uses. The weak
point is architectural (the separate server program), explained in the video.

### Dedicated-server port bug found and fixed

The first dedicated-server build ignored `-port`. FishNet's `NetworkManager.Start()` called
`ServerManager.StartForHeadless()` before `SumoBootstrap` applied the command line, so the
server listened on the scene default **7770** while the clients connected to the requested
port. `lsof -nP -iUDP:7781` showed the process on 7770, and every client ended with
`Local client disconnect reason: ConnectionFailed`.

The fix is in `Assets/Sumo/Scripts/SumoBootstrap.cs`: it now has `[DefaultExecutionOrder(100)]`,
sets the Tugboat port and disables `StartOnHeadless` in `Awake()` (after the NetworkManager's
managers exist), and starts the server explicitly on the next frame. Re-running the test above
shows the listening socket on the requested port and all clients connecting. This is a real
example of testing the dedicated build, not just the client player started with `-server`.

## 3. Listen server, host + guest, host-only and host-left

Commands:

```bash
"$BIN" -batchmode -nographics -host -port 7771 -bot -hostactions -quitAfter 16 -logFile host.log &
"$BIN" -batchmode -nographics -client -address 127.0.0.1 -port 7771 -bot -guestattempt -quitAfter 20 -logFile guest.log &
wait
```

Host/server excerpt:

```text
[Server] client 0 claimed BLUE
[Server] client 1 claimed ORANGE
[Server] BLUE fell. ORANGE scores 0:1.
[Server] Match reset. First to 5 wins.
[Server] HOST-ONLY REFUSED from client 1: reset match
[Server] Host kicked ORANGE (client 1).
```

Guest excerpt:

```text
[Bot] guest deliberately sends a host-only reset request.
[Client] Flash: REJECTED: claimed a push from 9.5 m (server allows 1.8 m)
[Client] Flash: HOST LEFT
```

This shows: host is a player (BLUE) and the guest is ORANGE, the host reset is accepted, a
guest reset is refused, the host can kick the guest, and closing the host produces
**HOST LEFT** on the guest. The first test of this path exposed a real bug — the host claimed
both bodies because FishNet delivered the loaded-scenes callback twice for the host. The fix
is `OwnsAny(connection)` in `SumoGame.OnClientLoaded`; after the fix the host is BLUE and the
guest is ORANGE, as shown above.

## 4. 150 ms latency

```bash
"$BIN" -batchmode -nographics -server -port 7776 -latency 150 -quitAfter 16 -logFile s.log &
"$BIN" -batchmode -nographics -client -address 127.0.0.1 -port 7776 -bot -quitAfter 10 -logFile c.log &
wait
```

```text
[Sumo] Latency simulation ON: 150 ms added on this side (enable it on one side only).
[Bot] replicated state: BLUE 0 : 0 ORANGE, round 1, active False, RTT 200 ms
[Bot] replicated state: BLUE 0 : 0 ORANGE, round 1, active False, RTT 193 ms
```

The HUD reads FishNet's real `TimeManager.RoundTripTime`. With 150 ms simulated on one side
the loopback test reports about 150–200 ms; on a real LAN the base RTT is lower. The video
should enable the simulator on **one side only** and show the RTT number.

## 5. Final scene: 3D models, menu, round flow and computer opponent

After the presentation pass, the scene was rebuilt with the Blender-made wrestler, torii and
lantern models, the front-end menu, the countdown round flow and the computer opponent, and
both players were rebuilt from it. All earlier checks were repeated on this final scene:

```text
# dedicated server + two clients + late spectator (port 7810, 150 ms latency, 55 s)
[Server] client 0 claimed BLUE
[Server] client 1 claimed ORANGE
[Server] client 2 joined as SPECTATOR (match full)
[Server] BLUE fell. ORANGE scores 0:1.
[Server] CHEAT REFUSED from client 0: tried to add a point (score is server-authoritative)
[Server] CHEAT REFUSED from client 0: claimed a push from 10.4 m (server allows 1.8 m)
[Server] CHEAT REFUSED from client 0: tried 10x speed (server clamps velocity to 6 m/s)
[Server] BLUE fell. ORANGE scores 0:5.
[Server] ORANGE WINS 0:5. Reset in 8 s.
[Server] Match reset. First to 5 wins.
```

The late spectator received the live 0:5 score on join (`BLUE 0 : 5 ORANGE, round 6`) and the
next match (`0:1`, round 2), with RTT 167–180 ms while the server simulated 150 ms.

```text
# listen host + guest (port 7811): cheats refused, host-only refused, kick
[Server] HOST-ONLY REFUSED from client 1: reset match
[Server] Host kicked ORANGE (client 1).
[Server] client 1 left ORANGE
```

The guest was kicked (`Local client disconnect reason: RemoteConnectionClose`) and the
client flashed `SERVER CLOSED` (the dedicated build's label; the listen build says
`HOST LEFT`).

```text
# practice mode, host with -ai (port 7812, 40 s)
[Server] Computer opponent ON.
[Server] BLUE fell. ORANGE scores 0:1.
...
[Server] ORANGE WINS 0:5. Reset in 8 s.
[Server] Match reset. First to 5 wins.
```

The computer opponent fills the free slot on the server, so one person can play alone. A real
guest who connects always takes the body back from the computer, and the AI is only enabled
by the `-ai` argument or the host's menu button.

The models are generated by `tools/blender/make_sumo_assets.py` with headless Blender and
exported to `Assets/Sumo/Models/` (wrestler 2,720 tris, torii 736, lantern 348). The scene
builder scales them, strips their colliders and tints the wrestler material per team.

## 6. What is not covered by this log

- Two physical computers and the side-by-side video recordings. The commands above prove the
  network logic, but the assignment requires two different computers for the video.
- A human playing with the keyboard. The automated `-bot` path sends the same `ServerRpc`
  input as the keyboard; the keyboard path is in `SumoPlayer.OnTick`.
- A real home-router/NAT test. The lab test uses loopback.
- The Part C peer-to-peer page is a written report only; it is not built.
