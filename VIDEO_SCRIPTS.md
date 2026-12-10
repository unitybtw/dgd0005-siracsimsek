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
- Switch repo to `dedicated` branch (`git checkout dedicated`) and build `EchoHunt`.
- Start the headless Dedicated Server on PC 1 (or a 3rd laptop) via Terminal:
  ```bash
  ./EchoHunt -batchmode -nographics -echoServer -echoPort 7770
  ```
- Open `EchoHunt` client on PC 1 (Left half of video) and PC 2 (Right half of video). Notice `Start Host` and Relay buttons are hidden (`Mode: PART A — DEDICATED SERVER`).

### Exact 5-Step Recording Order
1. **Connect (~0:00–0:45):**
   - Briefly show the Dedicated Server terminal running (`Listening on port 7770`, no player on the server).
   - On PC 1, enter the server IP + port `7770` and click **`Join IP`** → spawns as **CYAN**.
   - On PC 2, enter the same server IP + port `7770` and click **`Join IP`** → spawns as **AMBER**.
2. **Replication & Late Joiner (~0:45–1:45):**
   - Move both hunters with `WASD`. Point out that the opponent fades into darkness (stealth) while both screens show identical cover pillars and positions.
   - Press **`Space`** (Sonar Pulse): show the neon ring expanding on **both** screens, lighting up pillars and revealing the rival for 2.4 s.
   - Aim and press **`Left Click` / `F`** (Pulse Shot): hit Amber so score becomes **`CYAN 1 : 0 AMBER`** on both screens and Amber respawns.
   - **Late Joiner:** Join with a 3rd client (or close & reopen PC 2's client) and show they immediately see **`CYAN 1 : 0 AMBER`** and the live event feed (SyncVar + SyncList replication).
3. **Authority & Cheat Refused (~1:45–2:45):**
   - Explain: the Dedicated Server owns all movement, pillar collisions, sonar checks, bolt hitboxes, and scores.
   - On PC 1 (or PC 2), press **`C`** (12× fire spam), **`X`** (50× speed hack), **`T`** (client teleport to center), and **`G`** (client `Score0 = 9` write).
   - Point to the gold **`REFUSED: ...`** banner, the **`Server Refused Cheats`** counter rising, the position snapping back on `T`, and the score remaining **`1 : 0`** on `G`.
4. **150 ms Latency Test & Mitigation (~2:45–3:45):**
   - Point to **`RTT: X ms`** on both screens (both clients feel delay symmetrically because both talk to a separate server).
   - Click **`150ms Sim: ON`** — wait 2 seconds so the HUD displays **`RTT: ~155–170 ms`**.
   - Click **`Mitigation: OFF`** and move/pulse to show raw unsmoothed snapshots (`interpolation = 0`).
   - Click **`Mitigation: ON`** and explain our mitigation: `NetworkTransform` 3-tick interpolation smooths remote motion while an immediate local predictive sonar ring hides input delay until the authoritative wave arrives.
5. **Weak Point of Dedicated Server (~3:45–4:20):**
   - Explain: someone must host and pay for/maintain a separate server program; if the Dedicated Server process closes (`Ctrl+C` in terminal), **both** players immediately drop with **`DEDICATED SERVER STOPPED — CONNECTION LOST`**.

---

## Video 2 — Part B: Listen Server + Unity Relay Bonus (`listen` branch, 3–5 min)

**Setup before pressing record:**
- Switch repo to `listen` branch (`git checkout listen`) and build `EchoHunt`.
- Notice there is **no separate server program**. PC 1 (Left) will be **Host**; PC 2 (Right) will be **Guest**.

### Exact 5-Step Recording Order
1. **Connect + Unity Relay Bonus (+5) (~0:00–1:00):**
   - Show Direct LAN briefly OR go straight into the **Unity Relay Bonus (+5)** so you earn the bonus points cleanly:
     - On PC 1 (Host), click **`Host via Unity Relay`** → show the 6-character **`RELAY JOIN CODE: XXXXXX`** appear on screen (and `RTT: 0 ms (Host)`).
     - On PC 2 (Guest), type the exact 6-character code and click **`Join Relay Code`** → Guest connects as **AMBER** without typing any IP address! *(Mention you also support `Start Host` + LAN IP `7770` right above it.)*
2. **Replication & Late Joiner (~1:00–1:50):**
   - Move, fire a **Sonar Pulse (`Space`)**, and land a **Pulse Shot (`F`)** so score reaches **`1 : 0`** identically on both screens.
   - Have a 3rd client (or reconnecting guest) join mid-match to confirm they immediately see **`1 : 0`** and the event feed.
3. **Authority, Guest Cheat Refused & Host Advantage (~1:50–2:55):**
   - **Guest cheats refused:** On PC 2 (Guest), press **`C`**, **`T`**, and **`G`** → show all refused (`REFUSED: ...`, score stays `1 : 0`, Guest snaps back).
   - **One thing the Host can do that the Guest cannot:** On PC 1 (Host), press **`T`** (Host teleports to `(0, 0)` on **both** screens!) and **`G`** (Host rewrites **`CYAN 9 : 0 AMBER`** directly on **both** screens!). Explain why: the Host's computer *is* the server (`IsServerInitialized == true`).
4. **150 ms Latency Test & Mitigation (~2:55–3:45):**
   - Click **`150ms Sim: ON`** on Host (or Guest).
   - Point out the **asymmetry**: Host stays at **`RTT: 0 ms (Host)`** (zero network delay), while Guest jumps to **`RTT: ~155–170 ms`**. Toggle **`Mitigation: OFF / ON`** on Guest to show interpolation smoothing + local sonar cue.
5. **Weak Point of Listen Server (~3:45–4:20):**
   - On PC 1 (Host), click **`Stop Host (Disconnects Guests)`** or close the app completely.
   - Immediately focus on PC 2 (Guest): all players vanish (`Players: 0`) and the big red **`HOST LEFT — CONNECTION LOST`** banner fills the screen. Explain: when the Host leaves, the entire server dies and every guest is kicked.

---

## Video 3 — Showcase Trailer (1:00 exact, NO technical explanation)

- **Style:** Fast-paced dark-neon stealth game trailer (add subtle royalty-free synth/ambient audio if desired; **zero** mention of FishNet, RPCs, RTT, or architectures).
- **0:00–0:10:** Title card: **`ECHO // SONAR HUNT`** — *"In the dark, sound is sight."*
- **0:10–0:25:** Tense stealth movement behind pillars; Cyan fires a Sonar Pulse illuminating cover pillars in glowing cyan.
- **0:25–0:40:** Amber is pinged briefly, dodges behind cover, fires back a neon amber Pulse Shot.
- **0:40–0:52:** Fast exchange of sonar waves and pulse bolts ending in a **`CYAN WINS ROUND 1!`** banner.
- **0:52–1:00:** End card: **`ECHO // SONAR HUNT`** — *"Ping carefully. They hear you too."*
