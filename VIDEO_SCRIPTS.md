# Video scripts — Sumo Push final project

Three videos are required. Videos A and B are **3–5 minutes** each and must be built from the
recordings of **two different physical computers**, placed side by side. The showcase is
**1 minute**, no technical explanation. Record both screens at 1080p/30 fps if possible and
keep the recording local; only the final video goes online.

## Before recording (both videos)

1. Both computers are on the same Wi-Fi/LAN. Disable VPNs. Allow the game in the firewall
   (UDP 7770) on the first launch.
2. Put the two screens side by side in the editor. Label them **LEFT = BLUE player** and
   **RIGHT = ORANGE player** so the viewer knows which screen is which.
3. Show the HUD at a readable size. The HUD already shows the score, role, RTT and server log.
4. Record the whole session with OBS (or the macOS/Windows recorder). Record the game audio
   only if you are talking; otherwise add text captions in the edit.
5. Do one silent rehearsal of the order below. The order is graded: connect → replication →
   refused cheat → 150 ms latency → weak point.

## Video A — Part A, dedicated server (branch `dedicated`)

**Preparation.** The server program runs on one computer (it can be the same computer as one
of the players, but it is a separate program). Two clients run on two different physical
computers. The referee/reporter can be the person on the server computer.

| Time | Left screen (BLUE) | Right screen (ORANGE) | Say / show |
| --- | --- | --- | --- |
| 0:00–0:25 | Title card: **Sumo Push — Part A: dedicated server**, team names, repository URL. | Same. | "This is the dedicated server version. The server is a separate program; nobody plays on it. Two clients join by IP and port." |
| 0:25–0:55 | Show the server window/log: `[Server] Server ready (30 Hz)`. | — | "The server is running on port 7770 at 192.168.x.y. It owns the match." |
| 0:55–1:20 | Type the server IP, click **Join Server**. Show `You: BLUE` and the server log `client 0 claimed BLUE`. | Type the same IP, click **Join Server**. Show `You: ORANGE` and `client 1 claimed ORANGE`. | "Both players connect to the separate program. The server assigns BLUE and ORANGE." |
| 1:20–2:05 | Push the other body; both screens show the same movement and the same fall. Let BLUE fall once. | Same moment. | "Both screens are the same. The server moves the bodies and decides the fall. ORANGE leads 1–0 on both screens." |
| 2:05–2:35 | — | Start a **third client** on a third window/computer and join as **SPECTATOR**. Show `You: SPECTATOR` and the current score. | "A late joiner is a spectator. It receives the correct score, round and recent events immediately." |
| 2:35–3:10 | Press **1** (add a point), then **2** (long push), then **3** (speed ×10). Show the three red `REJECTED:` messages. | — | "The client tries to cheat. The server refuses all three: it owns the score, the push distance and the speed." |
| 3:10–3:55 | On the server/host press **Simulate 150 ms latency** (or restart with `-latency 150`). Show the RTT on both clients rise to about 150 ms. Move and dash. | Same. Comment on the input lag. | "RTT is on screen. At 150 ms the guest's input and the server's answer are delayed; the guest feels it. Interpolation hides some of it, but the dash feels late." |
| 3:55–4:30 | Stop the server program. Both clients show `SERVER CLOSED`. | Same. | "Weak point: the dedicated server is another program to host and pay for. If it stops, the match stops for everyone. The benefit is that it is neutral and nobody can cheat it." |
| 4:30–4:40 | End card: repository URL, branch `dedicated`. | Same. | "That is the dedicated version." |

## Video B — Part B, listen server (branch `listen`)

**Preparation.** One player is the host on computer 1; the guest is on computer 2. No separate
server program.

| Time | Left screen (host, BLUE) | Right screen (guest, ORANGE) | Say / show |
| --- | --- | --- | --- |
| 0:00–0:25 | Title card: **Sumo Push — Part B: listen server**, team names, repository URL. | Same. | "This is the listen server version. The host is the server and also a player." |
| 0:25–1:00 | Click **Start Host**. Show `Server: ONLINE`, `Client: ONLINE`, `You: BLUE`, and `HOST-ONLY (the guest cannot)`. | Show the address field. | "One click starts the server and joins it as the first player. There is no separate server program." |
| 1:00–1:25 | Read the host IP. | Type the host IP and click **Join Host**. Show `You: ORANGE`. | "The guest joins the host's computer by IP address." |
| 1:25–2:10 | Play; let BLUE fall once. | Same. | "Both screens show the same score. The host's process is the authority, but the guest still sees the replicated result." |
| 2:10–2:40 | Show **Reset Match** and **Kick Guest** buttons. | Show that the guest has no such buttons, only `HOST-ONLY: reset / kick belong to the host`. | "Reset and kick exist only for the host, because the host is also the server." |
| 2:40–3:10 | — | If you have the test build: trigger the hidden guest request (or just explain) and show `HOST-ONLY: reset match` / the server log `HOST-ONLY REFUSED`. | "If the guest sends the request anyway, the host refuses it. Authority is still checked on the server side." |
| 3:10–3:40 | Press **1**, **2**, **3** (or let the guest do it). Show the red refusals. | Same. | "The same cheat test is refused here, because the host runs the server logic." |
| 3:40–4:25 | Press **Simulate 150 ms latency** on the host (or start with `-host -latency 150`). Show the guest's RTT rise to about 150 ms. | Move and dash; describe the delay. | "The guest feels the 150 ms delay; the host does not, because the server is local. That is the host advantage." |
| 4:25–4:55 | Close the host window. | Show `HOST LEFT`. | "Weak point: when the host closes the game, the server disappears. The guest sees HOST LEFT and the match is over. A cheating host also cannot be stopped." |
| 4:55–5:00 | End card: repository URL, branch `listen`. | Same. | "That is the listen version." |

## Video C — showcase (1 minute)

No technical explanation. Use either version. Suggested cut:

- 0:00–0:05 — title: **SUMO PUSH**.
- 0:05–0:15 — wide shot of the arena, both bodies circling.
- 0:15–0:25 — a dash and a push near the edge.
- 0:25–0:35 — the fall, the score changes, the HUD flashes.
- 0:35–0:45 — a second push; slow motion at the contact.
- 0:45–0:55 — winner screen / 5-point score, both players' screens side by side.
- 0:55–1:00 — logo/title and repository URL.

Use in-game captures, not debug text, and no voice-over required. Music is optional; use a
track you have the right to publish.

## Editing checklist

- [ ] Both recordings are from **two different physical computers** (show both keyboards or
      both desktop clocks once, if the grader asks for proof).
- [ ] The two screens are visible at the same time for the whole video.
- [ ] The order is connect → replication → refused cheat → 150 ms latency → weak point.
- [ ] The RTT number is readable on screen during the latency section.
- [ ] The refused cheat message is readable.
- [ ] The repository URL and the branch name appear in the video.
- [ ] The final videos are unlisted/public and open in a private browser window.
