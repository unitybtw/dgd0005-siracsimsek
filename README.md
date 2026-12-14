# Echo (Sonar Hunt) — DGD0005 Multiplayer Programming Final Project

**Team Members & Student Numbers:**
- **Can Mutluşahinoğlu** — `2400004837`
- **Ahmed Hakan Şahin** — `2400004772`
- **Siraç Göktuğ Şimşek** — `2500005416`

**Echo (Sonar Hunt)** is an original top-down 3D dark-arena stealth duel built in **Unity 6000.3.2f1** with **FishNet 4.7.3R** (`UnityTransport` + Unity Relay), featuring **Blender-sculpted dual 3D stealth hunter models (`EchoHunter_Cyan` Interceptor & `EchoHunter_Amber` Vanguard Striker), URP HDR Bloom + ACES Filmic Tonemapping, Swiss hydrographic tactical UI (`Chakra Petch` + `JetBrains Mono`) with a live 3D main-menu diorama, snapping aerospace target-lock reticles, acoustic decloak/materialization VFX, fair server-authoritative Stealth AI Bot, and real open-licensed CC0 / CC-BY 3.0 sci-fi audio**.

Two hunters stalk each other in pitch darkness around six cover pillars. You can always see yourself, while your opponent stays invisible until revealed by a **Sonar Pulse (`Space`)** or their own gunfire. Emit sonar to light up nearby cover and expose your rival for 2.4 seconds—knowing the wave also reveals your own position for 1.1 seconds—then fire a server-simulated **Pulse Shot (`Left Click` or `F`)**. **First hunter to 3 hits wins the round** (auto-resets after 3 seconds).

The exact same game, scene, and rules are implemented across two Git branches to compare network architectures:

| Branch | Architecture | Authority | Weak Point Demonstrated |
| :--- | :--- | :--- | :--- |
| **`dedicated`** | **Part A — Dedicated Server** | Separate headless server process (nobody plays on the server); all movement, sonar, bolts, and score are server-authoritative. | Requires running/hosting a dedicated server machine; if the server stops, all clients lose connection. |
| **`listen`** | **Part B — Listen Server (+ Unity Relay Bonus)** | One player acts as both **Host (Server)** and player (`0 ms` RTT); remote guests join by IP or **Unity Relay 6-character join code**. | **Host advantage / host-side cheat** (`T`/`G` succeed on Host, refused on Guest) + **Host migration failure** (when Host closes, Guests immediately lose the match with `HOST LEFT — CONNECTION LOST`). |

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
1. Install **Unity Hub** and install **Unity Editor `6000.3.2f1`** (with Mac/Windows Standalone Build Support).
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
6. Build a standalone executable from the top menu:
   - Click **`EchoHunt → Build Standalone App (Dev)`** (or **File → Build Profiles → Build**).

---

### Part A — How to Run the Dedicated Server Version (`dedicated` branch)

On the `dedicated` branch (`EchoMode.DedicatedOnly = true`), the `Start Host` and Relay buttons are disabled so only a separate server process can host the match.

1. **Start the Dedicated Server** on one computer (headless — no player controls it):
   - **macOS Terminal:**
     ```bash
     /path/to/EchoClient.app/Contents/MacOS/EchoHunt -batchmode -nographics -echoServer -echoPort 7770
     ```
   - **Windows PowerShell / CMD:**
     ```powershell
     .\EchoHunt.exe -batchmode -nographics -echoServer -echoPort 7770
     ```
   - *(Optional)* If you have Unity Dedicated Server Build Support installed, you can also build via **`EchoHunt → Build Dedicated Server`** and run the resulting server binary directly (it auto-starts on port `7770`).
   - Find the server computer's LAN IP address (`ipconfig` on Windows, `ipconfig getifaddr en0` on macOS).
2. **Start Client 1** (on Player 1's computer):
   - Open the built `EchoHunt` app (or press **Play** in Unity).
   - Type the server computer's IP address into **IP** (use `127.0.0.1` only if testing on the same machine) and keep **Port** at `7770`.
   - Click **Join IP**. Player 1 spawns on the left as **CYAN**.
3. **Start Client 2** (on Player 2's computer):
   - Open the built `EchoHunt` app, enter the same server IP and port `7770`, and click **Join IP**.
   - Player 2 spawns on the right as **AMBER**.
4. **Late Joiner Test (Client 3):**
   - Score at least 1 hit (`1 : 0`), then join with a 3rd client. They enter as **SPECTATOR** and immediately see the live score, round number, event feed, and both hunters.

---

### Part B — How to Run the Listen Server Version (`listen` branch)

On the `listen` branch (`EchoMode.DedicatedOnly = false`), there is **no separate server program**. Player 1 is both the server and a player.

#### Option 1: Direct LAN IP
1. **Player 1 (Host):** Open `EchoHunt` and click **`Start Host`**. Note your LAN IP address (`192.168.x.x`). Notice your HUD reads **`RTT: 0 ms (Host)`**.
2. **Player 2 (Guest):** On a second computer on the same network, open `EchoHunt`, type Player 1's LAN IP into **IP** (Port `7770`), and click **`Join IP`**.

#### Option 2: Bonus (+5) — Unity Relay Join Code (Works Across Different Networks / Routers)
1. **Player 1 (Host):** Open `EchoHunt` and click **`Host via Unity Relay`**. Wait 1–2 seconds; a 6-character code appears in bright cyan on the HUD (e.g. **`RELAY JOIN CODE: KNTKC9`**).
2. **Player 2 (Guest):** On any computer with internet access, open `EchoHunt`, type that 6-character code into the Relay box, and click **`Join Relay Code`**.

---

## Controls & Built-In Demo Tools

| Input / Button | Action |
| :--- | :--- |
| **`W A S D` / Arrow Keys** | Move hunter (30 Hz client input RPC → server-authoritative movement & pillar collision) |
| **`Mouse`** | Aim directional pulse emitter |
| **`Space`** | **Sonar Pulse** — expanding wave lights up pillars and reveals opponents within `12.5 u` for `2.4 s` (2.0 s server cooldown; briefly exposes sender for `1.1 s`) |
| **`Left Click` or `F`** | **Pulse Shot** — server-simulated energy bolt (0.6 s server cooldown; hit = `+1` score & victim respawn; first to `3` wins round) |
| **`ESC` (or `[ESC] MENU`)** | Opens the **Tactical Pause Menu** (Relay code copy, 150 ms simulator, Mitigation toggle, master audio volume/mute, 1-click cheat triggers, disconnect/quit) |
| **`C` (Cheat Demo)** | **Fire & Sonar Spam Cheat** — sends 12 fire RPCs + sonar in one frame → Server rejects excess (`FIRE RATE REFUSED`) |
| **`X` (Cheat Demo)** | **50× Speed Hack** — sends illegal velocity `(50, 0)` → Server clamps to `1.0` (`SPEED HACK CLAMPED`) |
| **`T` (Cheat Demo)** | **Teleport Cheat** — directly sets local `transform.position = (0, 0.5, 0)`:<br>• **Dedicated / Listen Guest:** Server snaps position back & logs refusal.<br>• **Listen Host:** Succeeds on **both** screens (proves Host = Server authority risk!). |
| **`G` (Cheat Demo)** | **Score Hack** — directly writes `EchoGameState.Instance.Score0.Value = 9`:<br>• **Dedicated / Listen Guest:** Refused (`SCORE_SYNCVAR REFUSED BY SERVER`).<br>• **Listen Host:** Succeeds (`CYAN 9 : 0 AMBER` replicates to all guests!). |
| **`150ms Sim: OFF/ON`** | Toggles FishNet's `TransportManager.LatencySimulator` (`160 ms` packet delay → `~150–170 ms` RTT on screen; `_simulateHost = false` keeps Listen Host at `0 ms` while delaying Guests). |
| **`Mitigation: ON/OFF`** | Toggles latency mitigation: **`ON`** uses `NetworkTransform` interpolation buffer (`3 ticks`) + instant local predictive sonar cue; **`OFF`** shows raw unsmoothed snapshots (`interpolation = 0`). |

---

## Local Multi-Process Verification & Captured Screenshots

The standalone macOS build was verified locally across multi-process automated runs covering Dedicated Server, Listen Server, and live Unity Relay before recording the team's two-computer submission videos:

| Check | Local Verification Result |
| :--- | :--- |
| **Part A — Dedicated Server + 2 Clients** | Both clients joined headless server (`127.0.0.1:7770`), assigned `CYAN` (0) and `AMBER` (1), `0` false cheat flags during normal movement. |
| **Sonar Stealth & Pulse Shot Replication** | Cyan sonar exposed hidden Amber (`revealed = true`); Pulse Shot hit incremented synchronized score to `1 : 0` on both screens and respawned Amber. |
| **Late Joiner State Sync** | 3rd client joining after `1 : 0` immediately received `Score = 1 : 0`, `Round = 1`, `Players = 3`, and Spectator view. |
| **Part A — Anti-Cheat (`C / X / T / G`)** | All 4 cheats refused by dedicated server (`14` rejections counted), score remained `1 : 0`, teleport snapped back to `(-3.0, 0.0)`. |
| **Part A — 150 ms Latency Test** | `150ms Sim: ON` raised displayed RTT to **`140–173 ms`**; toggling `Mitigation` showed smoothed (`3`-tick interpolation) vs raw (`0`-tick) movement. |
| **Part B — Listen Server Host vs Guest** | Guest `G` cheat refused (`Score = 0`); Host `T` & `G` cheats succeeded (`Host` teleported to `(0, 0)` and `Score = 9 : 0` replicated to Guest). |
| **Part B — 150 ms Asymmetric Latency** | Enabling `150ms Sim` on Listen Host kept Host at `0 ms (Host)` while Guest RTT rose to **`140–167 ms`**. |
| **Part B — Host Closes Match** | Stopping Host immediately disconnected Guest (`Players = 0`) and displayed the red **`HOST LEFT — CONNECTION LOST`** banner. |
| **Part B Bonus (+5) — Live Unity Relay** | Live Unity Relay allocation generated code **`JRKW6R`** (also verified `6JDMPM` & `GQJH9R`); second instance joined via Relay join code (`Players = 2`). |

### Captured Gameplay & UI Screenshots (Standalone Build)

![Cinematic Main Menu](EchoHunt/Captures/ui_main_menu.png)
*Main Menu floating over the live drifting 3D sonar arena with Direct LAN/IP, Unity Relay (+5 Bonus), and How to Play mission briefing.*

![Tactical ESC Pause Menu](EchoHunt/Captures/ui_esc_pause_menu.png)
*In-game ESC Tactical Pause Menu featuring Relay join-code copy, 150 ms latency lab controls, audio volume mixer, and 1-click authority cheat triggers.*

![Dedicated Sonar Pulse Reveal](EchoHunt/Captures/partA_dedicated_sonar.png)
*Part A (`dedicated`): Full-screen centered 3D arena with HDR Bloom sonar wave lighting up cover pillars and locking onto the hidden Amber hunter.*

![Dedicated Anti-Cheat Refusal](EchoHunt/Captures/partA_dedicated_cheat_refused.png)
*Dedicated Server refusing client `C / X / T / G` cheats while maintaining live score (`1 : 0`) and 3rd late-joining spectator.*

![Dedicated 150 ms RTT Test](EchoHunt/Captures/partA_dedicated_150ms_rtt.png)
*150 ms simulated RTT (`167 ms` displayed) with stealth active (Amber hidden in darkness until pinged).*

![Listen Server Host Advantage Cheat](EchoHunt/Captures/partB_listen_host_cheat.png)
*Listen Server Part B: Guest `G` score cheat is refused (`#1`), while Host `T` teleport and `G` score rewrite (`9 : 0`) succeed on both screens.*

![Listen Server Host Disconnect](EchoHunt/Captures/partB_listen_host_left.png)
*Listen Server weak point: closing the Host immediately drops the Guest with `HOST LEFT — CONNECTION LOST`.*

![Unity Relay Bonus Connection](EchoHunt/Captures/partB_relay_connected.png)
*Bonus (+5): Listen Host and Guest connected live through Unity Relay using join code `JRKW6R`.*

---

## Project Documents

- **[REPORT.md](REPORT.md)** & **[delivery/EchoHunt_Final_Report.pdf](delivery/EchoHunt_Final_Report.pdf)** — Team header, links, AI tools disclosure, and the 1-page (~420-word) **Part C: Peer-to-Peer Echo (Sonar Hunt)** architectural design.
- **[VIDEO_SCRIPTS.md](VIDEO_SCRIPTS.md)** — Exact 5-step side-by-side recording scripts for Part A (3–5 min), Part B (3–5 min), and the 1-minute Showcase Trailer.
