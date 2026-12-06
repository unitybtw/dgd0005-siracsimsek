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

**1. Connect.** In a peer-to-peer version there is no always-on server, so the two players
need a rendezvous point to find each other. A small matchmaking service (or a Steam/Discord
lobby) would let a player create a room and give the other player a room code. The service
returns each player's public IP address and UDP port. Both games then try UDP hole punching:
they send packets to each other at the same time, so their home routers create a mapping. If
both players are behind symmetric NAT, hole punching fails; the same service must then relay
the packets. For Sumo Push the room code is enough, because the game is only one versus one.

**2. Trust.** Without a server, nobody is born with authority. The two common choices are
lockstep (both machines simulate the same inputs and agree on the result) or a host-peer (one
player's machine is the authority and the other trusts it). For Sumo Push I would use
lockstep for movement and falls: both clients exchange inputs, both run the same deterministic
push simulation, and the score is the result of that agreed simulation. A fall is not a
client's claim; it is the outcome both machines calculate.

**3. Cheating.** The cheat that becomes possible is a client editing its own body position or
its own score, because the state is now on the player's machine. With lockstep the other
player notices immediately: their simulation says the body should have fallen, but the cheat's
screen says it did not. A state checksum at the end of each round, or a replay of the last
confirmed inputs, exposes the difference. With a host-peer the host can cheat and the guest
cannot prove it without a recording.

**4. Latency.** In lockstep both players feel at least one network round trip before their
input affects the world, and the player with the worse connection feels more. I would hide it
with a small input buffer (about 100 ms), prediction of my own body, rollback when the remote
input arrives, and interpolation of the other body. The dash and the push would be predicted
locally and corrected if the agreed simulation disagrees.

**5. A player leaves.** A two-player lockstep match cannot continue with one player: the
remaining player has no one to agree with. The session should end and award the win to the
player who stayed, or wait for a reconnect and replay from the last confirmed round. If the
host-peer leaves, the guest loses the authority too, so the match ends.

**6. The weak point.** The weak point is trust plus connectivity: a peer can cheat, a NAT can
block the direct connection, and there is no neutral machine to settle a disagreement. I
accept it for Sumo Push because it is a small friendly 1v1 game with no money or ranking at
stake, and peer-to-peer avoids paying for a server.

**7. My choice.** If I sold Sumo Push, I would use the dedicated server for ranked matches,
because fair scores and equal latency are worth the hosting cost. I would keep the listen
server for private games between friends, and I would use peer-to-peer only as a quick
"play with a friend" mode. Trust is the product in a competitive game, so the dedicated
server wins.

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
- Dedicated: server + BLUE + ORANGE + late SPECTATOR connect; the spectator receives the live
  score and event feed; all three cheat RPCs are refused by the server.
- Listen: host is BLUE, guest is ORANGE; host reset works; a guest's host-only request is
  refused; the host kick disconnects the guest; closing the host shows `HOST LEFT` on the
  guest.
- Falls, score to 5, winner and automatic reset were observed in both architectures.
- The 150 ms latency simulator is built into FishNet (`TransportManager.LatencySimulator`,
  150 ms on the selected side) and the RTT is displayed on the HUD.

Raw excerpts and the exact commands are in [`SumoPush/Docs/VERIFY.md`](SumoPush/Docs/VERIFY.md).
