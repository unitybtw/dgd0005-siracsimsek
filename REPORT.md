# DGD0005 Multiplayer Programming — Final Project Report

**Team Members & Student Numbers:**
1. Can Mutluşahinoğlu — `2400004837`
2. Ahmed Hakan Şahin — `2400004772`
3. Siraç Göktuğ Şimşek — `2500005416`

**Course:** DGD0005 Multiplayer Programming · Instructor: Şeyma Nur Tahmaz Işık  
**Game Title:** Echo (Sonar Hunt)  
**Engine & Networking:** Unity `6000.3.2f1` · FishNet `4.7.3R` (`UnityTransport` + Unity Relay)

---

## Submission Links

- **GitHub Repository (`dedicated` & `listen` branches):** https://github.com/unitybtw/dgd0005-siracsimsek
- **Video 1 — Part A (Dedicated Server, 3–5 min, 2 PCs side-by-side):** `[PASTE_PUBLIC_PART_A_VIDEO_LINK]`
- **Video 2 — Part B (Listen Server + Unity Relay Bonus, 3–5 min, 2 PCs side-by-side):** `[PASTE_PUBLIC_PART_B_VIDEO_LINK]`
- **Video 3 — Showcase Trailer (1 min, no technical explanation):** `[PASTE_PUBLIC_SHOWCASE_TRAILER_LINK]`

*(Before uploading to CATS, verify all three video links open in an incognito/logged-out browser window.)*

---

## Architecture Comparison Summary (Same Game: Echo — Sonar Hunt)

| Property | Part A: Dedicated Server (`dedicated`) | Part B: Listen Server (`listen`) | Part C: Peer-to-Peer (Design Only) |
| :--- | :--- | :--- | :--- |
| **Authority** | Separate headless server decides movement, sonar range, bolt hits, and score. | Host's computer is both server and Player 1 (`CYAN`). | Deterministic simulation on every peer; no central authority. |
| **Latency (150 ms test)** | Both `CYAN` and `AMBER` feel symmetric RTT (~150–175 ms). | Asymmetric: Host stays at `RTT: 0 MS (HOST)`; Guest feels ~150–175 ms. | Both peers feel symmetric peer-to-peer RTT (~150 ms). |
| **Cheating** | All client cheats (`C`/`X`/`T`/`G`) refused; stealth state stays server-side. | Guest cheats refused, but **Host can teleport (`T`) and rewrite score (`G`)**. | **Stealth map-hack** is possible via RAM read; state edits cause hash desync. |
| **Disconnect Weak Point** | Dedicated server crash drops all players; requires hosting a server. | **Host closing the game immediately kills the match** (`HOST LEFT`). | 1v1 duel ends on leave; multi-player matches survive without a single host. |

---

## Part C: Echo (Sonar Hunt) in Peer-to-Peer (~415 words)

1. **Connect:** In peer-to-peer *Echo (Sonar Hunt)*, Cyan and Amber first discover each other through a lightweight signaling lobby (such as Unity Lobby) using a room code to exchange IP and port endpoints. Because home routers and NAT firewalls drop unsolicited inbound UDP packets, both peers run STUN discovery and simultaneous UDP hole punching so each router whitelists the other's address; if a strict symmetric NAT blocks punching, traffic falls back through a TURN/Relay server.

2. **Trust:** With no server present, both computers run the exact same deterministic 30 Hz *Echo* simulation. Rather than sending coordinates or hit claims, each peer transmits only tick-stamped inputs (`WASD` vector, aim direction, `Space` sonar, `F` pulse shot). Both machines independently step movement, pillar collisions, the `9.0 u` sonar check, bolt hitboxes, and the first-to-3 score, guaranteeing identical outcomes from identical inputs.

3. **Cheating:** Peer-to-peer exposes a fatal **stealth map-hack (wallhack)** that a dedicated server prevents. To simulate sonar detection and bolt hits deterministically, Amber's computer must continuously receive Cyan's real inputs and hold Cyan's true position in local RAM—even while Cyan is cloaked in darkness. A cheater can read local memory to render Cyan permanently without pulsing sonar, and peers cannot detect a passive read-only cheat. Active tampering (teleporting or forging `Score0 = 9`) is caught via periodic state-hash checksums each second; diverging hashes flag a desync and abort the match.

4. **Latency:** Unlike Listen Server (where the host sits at `0 ms`), **both** Cyan and Amber feel the 150 ms peer-to-peer RTT symmetrically. To hide delay without freezing gameplay like pure lockstep, we pair **2 ticks (~66 ms) of input delay with rollback netcode**: each peer applies local movement and predictive sonar cues immediately, extrapolates the rival's last velocity during packet flight, and rolls back and re-simulates frames if a late sonar ping or bolt shot alters the timeline.

5. **A player leaves:** In our 1v1 *Echo* duel, if either Cyan or Amber disconnects, the match ends immediately with a disconnect/forfeit because no rival remains. In a 3+ player free-for-all variant, surviving peers simply drop the disconnected peer from the input table and continue playing—no single host crash kills the room.

6. **The weak point:** Peer-to-peer's primary weak point for *Echo* is **loss of hidden-information secrecy** (RAM map-hacks break stealth), alongside peer IP exposure and O(N²) bandwidth scaling. We would accept this only for casual private duels with trusted friends where zero hosting cost and symmetric ping outweigh anti-cheat security.

7. **Your choice:** Commercially, we would ship **Part A (Dedicated Server)**. *Echo*'s core suspense depends on keeping enemy positions hidden until a sonar wave strikes within `9.0 u`; only an authoritative dedicated server can withhold unrevealed enemy state from client memory, prevent host score/teleport cheats, and keep latency fair for both hunters.

---

## AI Tools Disclosure

Per Section 7 of the Final Project instructions, we transparently list the AI tools used during development:

| AI Tool | How It Was Used |
| :--- | :--- |
| **Google Antigravity (Gemini) + Blender MCP** | Helped brainstorm the original *Echo (Sonar Hunt)* stealth/sonar concept; generated initial C# scripts (`EchoArena`, `EchoPlayer`, `EchoBolt`, `EchoGameState`, `EchoHud`, `EchoRelayLink`, `EchoVfx`, `EchoSetup`); sculpted custom 3D hunter/bolt FBX models via Blender MCP; built automated multi-process QA verification scripts; drafted `README.md`, `VIDEO_SCRIPTS.md`, and this report structure. All in-game SFX/ambient clips are real open-licensed recordings from OpenGameArt (`CC0` / `CC-BY 3.0`, credited in `EchoHunt/Assets/Echo/Audio/CREDITS.txt`). |

All team members reviewed the FishNet `NetworkObject` / `NetworkBehaviour` / `SyncVar` / `ServerRpc` / `ObserversRpc` / `TargetRpc` / `UnityTransport` / `LatencySimulator` code and can explain every part of the architecture during the in-room hand-in.
