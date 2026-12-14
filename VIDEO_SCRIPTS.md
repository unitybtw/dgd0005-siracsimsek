# Echo (Sonar Hunt) — Video Recording Scripts

Follow Section 7 of the Final Project brief strictly:
- **Two different computers** are required for Part A and Part B videos (**never** two windows on one PC).
- Each player records their own computer screen (OBS / macOS Screenshot / Xbox Game Bar), then place the **two recordings side-by-side** in one 16:9 video. No webcam required.
- Explain what happens via voiceover or clear on-screen captions.
- Keep **Part A** and **Part B** between **3 and 5 minutes** each, in the **exact 5-step order** below.
- Keep the **Showcase Trailer** at **1 minute** with **zero technical explanation**.

---

## Video 1 — Part A: Dedicated Server (`dedicated` branch, 3–5 min)

**Setup before pressing record:**
- Switch repo to `dedicated` branch (`git checkout dedicated`) and build via **`EchoHunt → Build Standalone App (Current OS)`** on both client PCs.
- Start the headless **Dedicated Server on a separate 3rd computer** (or a separate headless terminal process — **nobody plays on the server!**):
  - **Windows PowerShell / CMD:**
    ```powershell
    .\EchoHunt\Builds\EchoClient\EchoHunt.exe -batchmode -nographics -echoServer -echoPort 7770
    ```
  - **macOS Terminal:**
    ```bash
    ./EchoHunt/Builds/EchoClient.app/Contents/MacOS/EchoHunt -batchmode -nographics -echoServer -echoPort 7770
    ```
- Open `EchoHunt` client on PC 1 (Left half of video) and PC 2 (Right half of video). Notice the footer reads **`ARCH // DEDICATED SERVER · 30 HZ`** and Listen Host / Relay / Solo Bot buttons are disabled.

### Exact 5-Step Recording Order
1. **Connect (~0:00–0:45):**
   - Briefly show the Dedicated Server terminal running (`Listening on port 7770`, separate process, no player on it).
   - On PC 1, enter the server IP in **`SERVER ADDRESS`** (`PORT` `7770`) and click **`CONNECT TO SERVER`** → spawns as **CYAN** (`DEDICATED (CYAN)`).
   - On PC 2, enter the same **`SERVER ADDRESS`** (`PORT` `7770`) and click **`CONNECT TO SERVER`** → spawns as **AMBER** (`DEDICATED (AMBER)`).
2. **Replication & Late Joiner (~0:45–1:45):**
   - Move both hunters with `WASD`. Point out that the opponent stays cloaked in darkness while both screens share identical cover pillars and arena state.
   - Press **`Space`** (Sonar Pulse): show the expanding wave on **both** screens lighting up pillars and revealing the rival within `9.0 u` for `2.2 s` (with snapping target-lock brackets; sender also exposes itself for `1.05 s`).
   - Aim and press **`Left Click` / `F`** (Pulse Shot): hit Amber so score becomes **`1 : 0`** on both screens and Amber respawns with the brief spawn shield.
   - **Late Joiner:** Join with a 3rd client (or close & reopen PC 2's client) and show they immediately see **`1 : 0`** and the live event feed (`SyncVar` + `SyncList` replication).
3. **Authority & Cheat Refused (~1:45–2:45):**
   - Explain: the Dedicated Server owns all movement, pillar collisions, sonar checks, bolt hitboxes, and scores.
   - On PC 1 (or PC 2), press **`C`** (12× fire spam), **`X`** (50× speed hack), **`T`** (client teleport to center), and **`G`** (client `Score0 = 9` write) — or trigger them from **`ESC → 01 NETCODE & AUTHORITY LAB`**.
   - Point to the crimson **`REFUSED: ...`** banner, the **`SERVER REFUSED CHEATS`** counter rising, the position snapping back on `T`, and the score staying **`1 : 0`** on `G`.
4. **150 ms Latency Test & Mitigation (~2:45–3:45):**
   - Point to **`RTT: XX MS`** on both screens.
   - **Important for Part A:** Click the top-right **`150MS`** chip on **BOTH PC 1 and PC 2** (since latency simulator runs per-client on a dedicated server) — wait 2 seconds so **both** HUDs display **`RTT: ~150–175 MS`** symmetrically!
   - Click the top-right **`SMOOTH`** chip to turn Mitigation **`OFF`** and move/pulse to show raw unsmoothed snapshots (`interpolation = 0`).
   - Click **`SMOOTH`** back **`ON`** and explain our mitigation: `NetworkTransform` 3-tick interpolation smooths remote motion while an immediate local predictive sonar ring hides input delay until the authoritative wave arrives.
5. **Weak Point of Dedicated Server (~3:45–4:20):**
   - Explain: someone must host and maintain a separate server machine; close the Dedicated Server terminal (`Ctrl+C`) and show **both** players immediately drop with **`SERVER STOPPED — CONNECTION LOST`**.

---

## Video 2 — Part B: Listen Server + Unity Relay Bonus (`listen` branch, 3–5 min)

**Setup before pressing record:**
- Switch repo to `listen` branch (`git checkout listen`) and build via **`EchoHunt → Build Standalone App (Current OS)`**.
- Notice there is **no separate server program**. PC 1 (Left) will be **Host**; PC 2 (Right) will be **Guest**.

### Exact 5-Step Recording Order
1. **Connect + Unity Relay Bonus (+5) (~0:00–1:00):**
   - Show the **Unity Relay Bonus (+5)** directly (works across any router/network!):
     - On PC 1 (Host), stay on **`01 DEPLOY → ONLINE RELAY`** and click **`HOST ONLINE MATCH`** → show the 6-character **`RELAY XXXXXX`** badge appear on the top-left HUD alongside **`RTT: 0 MS (HOST)`**.
     - On PC 2 (Guest), type the exact 6-character code into **`6-CHAR CODE`** and click **`JOIN`** → Guest connects as **AMBER** without typing any IP address! *(Mention you also support **`LOCAL / LAN → HOST LOCAL LAN MATCH`** + **`CONNECT TO SERVER`** on port `7770`.)*
2. **Replication & Late Joiner (~1:00–1:50):**
   - Move, fire a **Sonar Pulse (`Space`)**, and land a **Pulse Shot (`Left Click` / `F`)** so score reaches **`1 : 0`** identically on both screens.
   - Have a 3rd client (or reconnecting guest) join mid-match to confirm they immediately see **`1 : 0`** and the event feed.
3. **Authority, Guest Cheat Refused & Host Advantage (~1:50–2:55):**
   - **Guest cheats refused:** On PC 2 (Guest), press **`C`**, **`T`**, and **`G`** → show all refused (`REFUSED: ...`, score stays `1 : 0`, Guest snaps back).
   - **One thing the Host can do that the Guest cannot:** On PC 1 (Host), press **`T`** (Host teleports to `(0, 0)` on **both** screens!) and **`G`** (Host rewrites **`9 : 0`** directly on **both** screens!). Explain why: the Host's computer *is* the server (`IsServerInitialized == true`).
4. **150 ms Latency Test & Mitigation (~2:55–3:45):**
   - Click the top-right **`150MS`** chip on Host (or Guest).
   - Point out the **asymmetry**: Host stays at **`RTT: 0 MS (HOST)`** (zero network delay), while Guest jumps to **`RTT: ~150–175 MS`**. Toggle **`SMOOTH`** (`OFF` / `ON`) on Guest to show 3-tick interpolation smoothing + immediate local sonar cue.
5. **Weak Point of Listen Server (~3:45–4:20):**
   - On PC 1 (Host), press **`ESC`** and click **`END HOST SESSION`** (or close the app completely).
   - Immediately focus on PC 2 (Guest): all hunters vanish and the red **`HOST LEFT THE SESSION`** / **`HOST LEFT — CONNECTION LOST`** screen appears. Explain: when the Host leaves, the server dies and every guest is kicked.

---

## Video 3 — Showcase Trailer (1:00 exact, NO technical explanation)

- **Ready-made file:** `delivery/EchoHunt_Showcase_Trailer.mp4` (60.0s, 1920×1080 @ 30fps, zero technical jargon — or record fresh footage with the new Blender models & Swiss HUD!).
- **0:00–0:10:** Title card: **`ECHO // SONAR HUNT`** — *"In total darkness, sound is sight."*
- **0:10–0:25:** Tense stealth movement behind brutalist pillars; Cyan Interceptor emits a Sonar Pulse illuminating cover pillars in seafoam-teal.
- **0:25–0:40:** Amber Vanguard Striker is locked by snapping aerospace brackets, dodges behind cover, and fires back an aerospace-orange plasma spearhead.
- **0:40–0:52:** Fast exchange of sonar waves and pulse shots ending in a **`CYAN WINS ROUND 1!`** banner.
- **0:52–1:00:** End card: **`ECHO // SONAR HUNT`** — *"Ping carefully. They hear you too."*
