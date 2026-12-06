# DGD0005 Final Project — Sumo Push

**Team members and student numbers**

- `[Name Surname — student number]`
- `[Name Surname — student number]`

**Repository:** <https://github.com/unitybtw/dgd0005-siracsimsek>

**Versions:** `dedicated` (Part A) and `listen` (Part B), plus `final` (integration and this report).

**Videos**

- Part A, dedicated server (3–5 min): `[link]`
- Part B, listen server (3–5 min): `[link]`
- Showcase trailer (1 min): `[link]`

> Replace the placeholders above before exporting this file to PDF. Check every link in a
> private browser window, because the grader may not be logged in.

## 1. The game

Sumo Push is a two-player sumo game on a round platform. Each player controls a coloured
body, pushes the other body, and scores when the opponent falls off the edge. The first player
to **5 falls** wins. A match is short and every important event (a push, a fall, a point, the
winner) is easy to see on both screens, which makes the network architecture visible.

The same scene, rules and scripts are used in both versions. Only `SumoMode.Dedicated`
changes. The network is FishNet 4.7.3R with the Tugboat UDP transport at 30 Hz on port 7770.

## 2. Who decides what

| Decision | Part A: dedicated | Part B: listen | Part C: peer-to-peer (not built) |
| --- | --- | --- | --- |
| Movement and push force | server | host (server + player) | agreed simulation, or host-peer |
| Fall off the platform | server | host | agreed simulation, or host-peer |
| Score and winner | server | host | agreed simulation, or host-peer |
| Reset and kick | server console/commands | host only | host only, if a host-peer model |
| Late-join state | server snapshot | host snapshot | replay from agreed state |
| Cheat refusal | server rejects RPC | host rejects RPC | other peers detect a desync |

In both built versions the client sends only an input axis and a dash request. The server
simulates the bodies, resolves contact, detects the fall and writes the score. The score is a
server-owned `SyncVar`; a client that sends "add one point" receives a refusal. This is the
authority story shown in the videos.

## 3. Part C — the same game, peer-to-peer (about 400 words)

**1. Connect.** Without a server, the players need a rendezvous point. A small matchmaking
service (or a Steam/Discord lobby) gives one player a room code and returns both public
IP:port pairs. The games then try UDP hole punching by sending packets at the same time. A
symmetric NAT blocks this, so the service must relay the packets. For a 1v1 game, a room code
is enough.

**2. Trust.** Nobody starts with authority. The choices are lockstep (both machines simulate
the same agreed inputs) or host-peer (one player's machine is the authority). For Sumo Push I
would use lockstep: both clients exchange inputs and run the same deterministic push
simulation, so a fall is the result both machines calculate, not a client's claim.

**3. Cheating.** A client can edit its own position or score because the state is now on its
machine. In lockstep the other player notices: their simulation says the body fell, but the
cheat's screen disagrees. A checksum at the end of each round, or a replay of confirmed
inputs, exposes the difference. In host-peer the host can cheat and the guest cannot prove it
without a recording.

**4. Latency.** In lockstep both players wait at least one round trip before their input
affects the world, and the player with the worse connection feels more. I would use a ~100 ms
input buffer, predict my own body, roll back when the remote input arrives, and interpolate
the other body. The dash and push would be predicted locally and corrected if the agreed
simulation differs.

**5. A player leaves.** A two-player lockstep match cannot continue with one player: there is
no one to agree with. The session ends and awards the win to the player who stayed, or waits
for a reconnect and replays from the last confirmed round. If the host-peer leaves, the guest
loses the authority too, so the match also ends.

**6. The weak point.** Trust plus connectivity: a peer can cheat, a NAT can block the direct
connection, and no neutral machine settles a disagreement. I accept this for Sumo Push
because it is a small friendly 1v1 game with no money or ranking at stake, and peer-to-peer
avoids paying for a server.

**7. My choice.** For a commercial Sumo Push I would use a dedicated server for ranked
matches, because fair scores and equal latency are worth the hosting cost. I would keep the
listen server for private games and use peer-to-peer only as a quick "play with a friend"
mode. Trust is the product in a competitive game, so the dedicated server wins.

## 4. What the two videos show

Each video follows the required order: connect, replication (including a late join), a refused
cheat, the 150 ms RTT test, and the weak point. The two player screens are recorded on two
different physical computers and placed side by side. The exact click-by-click script is in
[`VIDEO_SCRIPTS.md`](VIDEO_SCRIPTS.md); the build and run steps are in
[`SumoPush/README.md`](SumoPush/README.md).

## 5. AI tools used

| Tool | What it was used for |
| --- | --- |
| OpenCode with DeepSeek V4.1 Flash Free | Scaffolding the Unity project, writing and refactoring the Sumo Push scripts, looking up FishNet 4.7.3R APIs (`NetworkTransform`, ownership, `ServerRpc`, `LatencySimulator`), generating the editor setup/build helpers, and drafting this documentation. |
| `[add any other tool you used]` | `[what you used it for]` |

All generated code was read, compiled and run by the team. The team can explain every script
in `SumoPush/Assets/Sumo/`; the network decisions and the test results are listed in
`SumoPush/Docs/VERIFY.md`.

## 6. Verification summary

- Unity 6000.3.2f1 imports the project and compiles with no errors.
- Dedicated: the macOS **dedicated-server player** (a separate program) listens on the
  requested port; server + BLUE + ORANGE + late SPECTATOR connect; the spectator receives the
  live score and event feed; all three cheat RPCs are refused by the server.
- A dedicated-build ordering bug was found during verification: the server ignored `-port`
  because FishNet started the headless server before `SumoBootstrap` read the command line.
  The fix is in `SumoBootstrap.cs` and is documented in `SumoPush/Docs/VERIFY.md`.
- Listen: host is BLUE, guest is ORANGE; host reset works; a guest's host-only request is
  refused; the host kick disconnects the guest; closing the host shows `HOST LEFT` on the
  guest.
- Falls, score to 5, winner and automatic reset were observed in both architectures.
- The 150 ms latency simulator is built into FishNet (`TransportManager.LatencySimulator`,
  150 ms on the selected side) and the RTT is displayed on the HUD.

Raw excerpts and the exact commands are in [`SumoPush/Docs/VERIFY.md`](SumoPush/Docs/VERIFY.md).
