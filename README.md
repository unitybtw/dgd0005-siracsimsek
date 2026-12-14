# Echo (Sonar Hunt) — DGD0005 Multiplayer Programming Final Project

**Team Members & Student Numbers:**
- **Can Mutluşahinoğlu** — `2400004837`
- **Ahmed Hakan Şahin** — `2400004772`
- **Siraç Göktuğ Şimşek** — `2500005416`

**Echo (Sonar Hunt)** is an original top-down 3D dark-arena stealth duel built in **Unity 6000.3.2f1** with **FishNet 4.7.3R** (`UnityTransport` + Unity Relay), featuring **Blender-sculpted dual 3D stealth hunter models (`EchoHunter_Cyan` Interceptor & `EchoHunter_Amber` Vanguard Striker), URP HDR Bloom + ACES Filmic Tonemapping, Swiss hydrographic tactical UI (`Chakra Petch` + `JetBrains Mono`) with a live 3D main-menu diorama, snapping aerospace target-lock reticles, acoustic decloak/materialization VFX, fair server-authoritative Stealth AI Bot, and real open-licensed CC0 / CC-BY 3.0 sci-fi audio**.

Two hunters stalk each other in pitch darkness around six brutalist cover pillars. You can always see yourself, while your opponent stays invisible until revealed by a **Sonar Pulse (`Space`)** or their own gunfire. Emit sonar to light up nearby pillars and expose your rival within **`9.0 u`** for **`2.2 s`**—knowing the wave also exposes your own position for **`1.05 s`**—then fire a server-simulated **Pulse Shot (`Left Click` or `F`)** (which briefly exposes you for **`0.80 s`**). **First hunter to 3 hits wins the round** (auto-resets after 3 seconds).

The exact same game, scene, and rules are implemented across two Git branches to compare network architectures:

| Branch | Architecture | Authority | Weak Point Demonstrated |
| :--- | :--- | :--- | :--- |
| **`dedicated`** | **Part A — Dedicated Server** | Separate headless server process (nobody plays on the server); all movement, sonar, bolts, and score are server-authoritative. | Requires running/hosting a separate dedicated server process; if the server stops, all clients lose connection. |
| **`listen`** | **Part B — Listen Server (+ Unity Relay Bonus)** | One player acts as both **Host (Server)** and player (`RTT: 0 MS (HOST)`); remote guests join via LAN IP or **Unity Relay 6-character join code**. | **Host advantage / host-side cheat** (`T`/`G` succeed on Host, refused on Guest) + **Host disconnect failure** (when Host closes, Guests immediately lose the match with `HOST LEFT — CONNECTION LOST`). |

> Previous weekly coursework (`Pong/` and Weeks 3–9) is archived on the **`homeworks`** branch (and **`p2p`** branch). The `main`, `dedicated`, and `listen` branches contain only the **Echo (Sonar Hunt)** Final Project.

---

## Requirements & Versions

- **Unity Editor:** `6000.3.2f1` (exact version in `EchoHunt/ProjectSettings/ProjectVersion.txt`)
- **FishNet:** `4.7.3R` (vendored in `EchoHunt/Assets/FishNet/`)
- **Transport:** `UnityTransport` (`com.alven.fishnet.unitytransport` + `com.unity.services.multiplayer 2.0.0` for Unity Relay)
- **Network Tick Rate:** `30 Hz`
- **Default Port:** `7770` (UDP)

---

## Step-by-Step Setup Guide (Beginner Friendly)

Follow these steps from scratch—no prior familiarity with this course is required.

### 0. Clone and Open the Project
1. Install **Unity Hub** and install **Unity Editor `6000.3.2f1`** (with Windows and/or macOS Standalone Build Support).
2. Clone this repository:
   ```bash
   git clone https://github.com/unitybtw/dgd0005-siracsimsek.git
   cd dgd0005-siracsimsek
   ```
3. Choose the branch you want to test:
   - For **Part A (Dedicated Server):** `git checkout dedicated`
   - For **Part B (Listen Server + Unity Relay):** `git checkout listen`
4. Open **Unity Hub** → **Add** → **Add project from disk** → select the **`EchoHunt`** folder inside the cloned repository.
5. Wait for Unity to import packages and open **`Assets/Echo/Scenes/EchoHunt.unity`**.
6. Build a standalone executable for your OS from the top menu:
   - Click **`EchoHunt → Build Standalone App (Current OS)`** (outputs `EchoHunt/Builds/EchoClient/EchoHunt.exe` on Windows, or `EchoHunt/Builds/EchoClient.app` on macOS — or use **File → Build Profiles → Build**).

---

### Part A — How to Run the Dedicated Server Version (`dedicated` branch)

On the `dedicated` branch (`EchoMode.DedicatedOnly = true`), the Listen Host, Relay, and Solo Bot options are disabled so only a separate server process can host the match.

1. **Start the Dedicated Server** on a separate 3rd computer (or separate headless terminal — nobody plays on the server):
   - **Windows PowerShell / CMD:**
     ```powershell
     .\EchoHunt\Builds\EchoClient\EchoHunt.exe -batchmode -nographics -echoServer -echoPort 7770
     ```
   - **macOS Terminal:**
     ```bash
     ./EchoHunt/Builds/EchoClient.app/Contents/MacOS/EchoHunt -batchmode -nographics -echoServer -echoPort 7770
     ```
   - *(Optional)* If Unity Dedicated Server Build Support is installed, you can also build via **`EchoHunt → Build Dedicated Server (Current OS)`** and run that binary directly (it auto-starts on port `7770`).
   - Find the server machine's LAN IP (`ipconfig` on Windows, `ipconfig getifaddr en0` on macOS).
2. **Start Client 1** (on Player 1's computer):
   - Launch `EchoHunt` (or press **Play** in Unity).
   - Under **`01 DEPLOY`**, enter the server machine's IP in **`SERVER ADDRESS`** (use `127.0.0.1` only when testing locally) and keep **`PORT`** at `7770`.
   - Click **`CONNECT TO SERVER`**. Player 1 spawns on the left as **CYAN** (`DEDICATED (CYAN)`).
3. **Start Client 2** (on Player 2's computer):
   - Launch `EchoHunt`, enter the same **`SERVER ADDRESS`** and **`PORT`** `7770`, and click **`CONNECT TO SERVER`**.
   - Player 2 spawns on the right as **AMBER** (`DEDICATED (AMBER)`).
4. **Late Joiner Test (Client 3):**
   - Score at least 1 hit (`1 : 0`), then connect a 3rd client. They enter as **SPECTATOR** and immediately see the live score, round number, combat feed, and both hunters.

---

### Part B — How to Run the Listen Server Version (`listen` branch)

On the `listen` branch (`EchoMode.DedicatedOnly = false`), there is **no separate server program**. Player 1's app is both the server and a player.

#### Option 1: Bonus (+5) — Unity Relay Join Code (Works Across Any Network / Router)
1. **Player 1 (Host):** Launch `EchoHunt`, stay on **`01 DEPLOY → ONLINE RELAY`**, and click **`HOST ONLINE MATCH`**. After 1–2 seconds a 6-character code appears in the top-left HUD (`RELAY XXXXXX` with a **`COPY`** button), and the HUD reads **`RTT: 0 MS (HOST)`**.
2. **Player 2 (Guest):** On any second computer with internet access, launch `EchoHunt`, type that 6-character code into **`6-CHAR CODE`**, and click **`JOIN`**.

#### Option 2: Direct LAN IP
1. **Player 1 (Host):** Launch `EchoHunt`, open **`01 DEPLOY → LOCAL / LAN`**, and click **`HOST LOCAL LAN MATCH`**. Share your LAN IP (`192.168.x.x`). Your HUD reads **`RTT: 0 MS (HOST)`**.
2. **Player 2 (Guest):** On a second computer on the same network, open **`01 DEPLOY → LOCAL / LAN`**, enter Player 1's IP into **`SERVER ADDRESS`** (`PORT` `7770`), and click **`CONNECT TO SERVER`**.

#### Option 3: Solo Practice vs Stealth AI Bot
- Click **`SOLO VS AI BOT`** (or **`01 DEPLOY → SOLO BOT → DEPLOY VS STEALTH AI`**) to play immediately against a fair server-authoritative Amber bot (`10.5 m` hearing range, no wallhack; auto-despawns if a real Player 2 joins).

---

## Controls & Built-In Demo Tools

| Input / UI Control | Action |
| :--- | :--- |
| **`W A S D` / Arrow Keys** | Move hunter (30 Hz client input RPC → server-authoritative movement, hunter separation & pillar collision) |
| **`Mouse`** | Aim directional plasma rail emitter (with pillar-aware local laser sight) |
| **`Space`** | **Sonar Pulse** — expanding wave lights up pillars and reveals opponents within `9.0 u` for `2.2 s` (`2.0 s` server cooldown; exposes sender for `1.05 s`) |
| **`Left Click` or `F`** | **Pulse Shot** — server-simulated plasma bolt (`0.6 s` server cooldown; exposes shooter for `0.80 s`; hit = `+1` score & victim stealth-respawns on a safe anti-camp flank with a `2.0 s` bolt-deflecting shield; first to `3` wins round) |
| **`ESC` (or top-right `ESC` chip)** | Opens the **Tactical Pause Blade** (`RESUME MATCH`, Relay `COPY`, `01 NETCODE & AUTHORITY LAB`, `02 AUDIO`, `END HOST SESSION` / `DISCONNECT`, `QUIT`) |
| **`C` (or `[C] 12X FIRE SPAM`)** | Sends 12 fire RPCs + sonar in one frame → Server rejects excess (`FIRE RATE REFUSED`) |
| **`X` (or `[X] 50X SPEED HACK`)** | Sends illegal velocity `(50, 0)` → Server clamps to `1.0` (`SPEED HACK CLAMPED`) |
| **`T` (or `[T] TELEPORT CENTER`)** | Directly writes local `transform.position = (0, 0.5, 0)`:<br>• **Dedicated / Listen Guest:** Server snaps position back & logs refusal.<br>• **Listen Host:** Succeeds on **both** screens (proves Host = Server authority risk!). |
| **`G` (or `[G] WRITE SCORE = 9`)** | Directly writes `EchoGameState.Instance.Score0.Value = 9`:<br>• **Dedicated / Listen Guest:** Refused (`SCORE_SYNCVAR REFUSED BY SERVER`).<br>• **Listen Host:** Succeeds (`9 : 0` replicates to all guests!). |
| **`150MS` chip (or `150 MS LATENCY SIM`)** | Toggles FishNet's `TransportManager.LatencySimulator` (`160 ms` packet delay → `~145–175 ms` RTT on screen; `_simulateHost = false` keeps Listen Host at `RTT: 0 MS (HOST)` while delaying Guests). |
| **`SMOOTH` chip (or `LATENCY MITIGATION`)** | Toggles latency mitigation: **`ON`** uses `NetworkTransform` 3-tick interpolation + immediate local predictive sonar cue; **`OFF`** shows raw unsmoothed snapshots (`interpolation = 0`). |

---

## Local Multi-Process Verification & Captured Screenshots

The standalone build was verified locally across automated multi-process runs covering both the `dedicated` (`DedicatedOnly = true`) and `listen` (`DedicatedOnly = false`) branches before recording the team's two-computer submission videos:

| Check | Local Verification Result |
| :--- | :--- |
| **Part A — Dedicated Server + 2 Clients** | Both clients joined headless server (`127.0.0.1:7770`), assigned `DEDICATED (CYAN)` and `DEDICATED (AMBER)`, `0` false cheat flags during normal movement. |
| **Sonar Stealth & Pulse Shot Replication** | Cyan sonar (`9.0 u`) exposed hidden Amber (`2.2 s`) with snapping target-lock reticle; Pulse Shot hit incremented synchronized score to `1 : 0` on both screens and respawned Amber. |
| **Late Joiner State Sync** | 3rd client joining after `1 : 0` immediately received `Score = 1 : 0`, `Round = 1`, `Players = 3`, and Spectator view. |
| **Part A — Anti-Cheat (`C / X / T / G`)** | All 4 cheats refused by dedicated server (`14` rejections counted), score remained `1 : 0`, teleport snapped back to `(-3.0, 0.0)`. |
| **Part A — 150 ms Latency Test** | `150MS` raised displayed RTT to **`140–173 ms`**; toggling `SMOOTH` showed interpolated (`3`-tick) vs raw (`0`-tick) movement. |
| **Part B — Listen Server Host vs Guest** | Guest `G` cheat refused (`Score = 0`); Host `T` & `G` cheats succeeded (`Host` teleported to `(0, 0)` and `Score = 9 : 0` replicated to Guest). |
| **Part B — 150 ms Asymmetric Latency** | Enabling `150MS` on Listen Host kept Host at **`RTT: 0 MS (HOST)`** while Guest RTT rose to **`150–173 ms`**. |
| **Part B — Host Closes Match** | Stopping Host immediately disconnected Guest (`Players = 0`) and displayed **`HOST LEFT — CONNECTION LOST`**. |
| **Part B Bonus (+5) — Live Unity Relay** | Live Unity Relay allocation generated a 6-character join code and connected the second instance directly through Unity Relay (`Players = 2`). |

### Captured Gameplay & UI Screenshots (Standalone Build)

![Main Menu with Live 3D Diorama](EchoHunt/Captures/ui_main_menu.png)
*Swiss hydrographic Main Menu with left command spine (`ONLINE RELAY`, `LOCAL / LAN`, `SOLO BOT`) and live 3D Blender hunter diorama + rotating sonar dial.*

![Tactical ESC Pause Blade](EchoHunt/Captures/ui_esc_pause_menu.png)
*In-game ESC Tactical Pause Blade showing `RTT: 0 MS (HOST)`, Relay code copy, 150 ms latency lab, Stealth AI Bot toggle, audio mixer, and 1-click authority cheat triggers.*

![Dedicated Sonar Pulse Reveal](EchoHunt/Captures/partA_dedicated_sonar.png)
*Part A (`dedicated` branch, `DEDICATED (CYAN)`): Expanding sonar wave lighting up brutalist pillars and locking onto the revealed Amber Vanguard Striker with snapping aerospace brackets.*

![Dedicated Anti-Cheat Refusal](EchoHunt/Captures/partA_dedicated_cheat_refused.png)
*Part A (`dedicated` branch): Dedicated Server refusing client `C / X / T / G` cheats while preserving live score (`1 : 0`) and 3rd late-joining spectator.*

![Dedicated 150 ms RTT Test](EchoHunt/Captures/partA_dedicated_150ms_rtt.png)
*Part A (`dedicated` branch): Simulated 150 ms RTT displayed cleanly in the HUD with stealth active.*

![Listen Server Host Advantage Cheat](EchoHunt/Captures/partB_listen_host_cheat.png)
*Part B (`listen` branch): Guest `G` score cheat is refused, while Listen Host `T` teleport and `G` score rewrite (`9 : 0`) succeed across both screens.*

![Listen Server Host Disconnect](EchoHunt/Captures/partB_listen_host_left.png)
*Part B (`listen` branch) weak point: closing the Host immediately drops the Guest with `HOST LEFT — CONNECTION LOST`.*

![Unity Relay Bonus Connection](EchoHunt/Captures/partB_relay_connected.png)
*Part B Bonus (+5): Listen Host (`RTT: 0 MS (HOST)`) and Guest connected live through Unity Relay with a 6-character join code.*

---

## Submission Videos (Two Separate Computers)

- **Part A — Dedicated Server (`dedicated` branch, 3m 39s):** https://youtu.be/axf1KefpbRU
- **Part B — Listen Server + Unity Relay Bonus (`listen` branch, 3m 55s):** https://youtu.be/zlAR84-lS7M
- **Showcase Trailer (1m 00s, no technical explanation):** https://youtu.be/mPnmla6Q6OQ

---

## Project Documents

- **[REPORT.md](REPORT.md)** — Team members & student IDs, submission links, AI tools disclosure, and the 1-page (~420-word) **Part C: Peer-to-Peer Echo (Sonar Hunt)** architectural design (exported to PDF for CATS submission).
- **[VIDEO_SCRIPTS.md](VIDEO_SCRIPTS.md)** — Exact 5-step side-by-side recording scripts for Part A (3–5 min), Part B (3–5 min), and the 1-minute Showcase Trailer.
- **[EchoHunt/Assets/Echo/Audio/CREDITS.txt](EchoHunt/Assets/Echo/Audio/CREDITS.txt)** — Full CC0 & CC-BY 3.0 OpenGameArt audio source credits.
