# Final hand-in checklist — Sumo Push

Hand-in: **Tuesday 15 December, 11:00–12:00, room 1B 12-14**. Every team member must be in
the room and every member uploads the team PDF to CATS during the hour.

## Repository (done)

- [x] Final project is not Pong; it is Sumo Push (two players, round platform, first to 5).
- [x] Both versions exist in the repository: branches **`dedicated`** and **`listen`**.
- [x] `final` branch contains the integration code plus the report and documentation.
- [x] README gives Unity **6000.3.2f1** and FishNet **4.7.3R** (source reports 4.7.2) and
      step-by-step start instructions for both versions.
- [x] No `Library/`, no build outputs, no passwords or keys are committed (`.gitignore`).
- [ ] Push `final`, `dedicated` and `listen` to GitHub and confirm the links open in a
      private browser window.
- [ ] Add the team member names/student numbers to `REPORT.md`.
- [ ] Add the three video links to `REPORT.md` and check them in a private window.

## Part A checklist (dedicated)

- [x] Separate server program build method (`Sumo → Build dedicated server …`).
      macOS server build verified; Windows/Linux methods included for the team.
- [x] Two clients join by IP address and port 7770.
- [x] Server owns movement, pushes, falls, score, winner and reset.
- [x] Three cheat RPCs are refused with a visible message and a server log line.
- [x] Late third client becomes a SPECTATOR and receives the live score and feed.
- [x] RTT is on screen, and the FishNet 150 ms simulator is wired to a button and `-latency`.
- [ ] Record the 3–5 minute side-by-side video on **two different physical computers**.
- [ ] Say the weak point: the extra server program must be hosted; if it stops, the match
      stops; the server is neutral, which is the benefit.

## Part B checklist (listen)

- [x] `Start Host` starts server + client; `Join Host` with IP works.
- [x] Host-only **Reset Match** / **Kick Guest**; guest has no buttons and a guest request is
      refused with `HOST-ONLY REFUSED`.
- [x] Closing the host shows **HOST LEFT** on the guest.
- [x] Same game rules/scene as Part A (branches differ by one constant).
- [x] RTT on screen; 150 ms simulator available on the host.
- [ ] Record the 3–5 minute side-by-side video on **two different physical computers**.
- [ ] Say the weak point: the host is the server, so the host can close or cheat; the guest
      feels more latency.

## Part C checklist (written page)

- [x] ~400 words, answers all seven questions, specific to Sumo Push, with reasons.
- [x] Includes connect/NAT, trust, cheating, latency, player leaves, weak point, choice.
- [x] A table in `REPORT.md` also shows who decides each important thing per architecture.
- [ ] Export the report to PDF and keep the page readable (one page if possible).

## Videos

- [ ] Part A video: 3–5 min, two physical computers side by side, order connect →
      replication (with late join) → refused cheat → 150 ms latency → weak point.
- [ ] Part B video: 3–5 min, same order and requirements.
- [ ] Showcase: 1 min, no technical explanation.
- [ ] Each video has the repository URL and branch name; links are unlisted/public and open
      without logging in.
- [ ] Scripts and shot list: [`VIDEO_SCRIPTS.md`](VIDEO_SCRIPTS.md).

## Report PDF

- [ ] First lines: names and school numbers of all team members.
- [ ] Repository link and the three video links.
- [ ] Part C page.
- [ ] AI-tools list and what each tool was used for.
- [ ] Upload to CATS in the room, and bring the project on a laptop or USB stick.

## Before you record

1. Rebuild **both** players from the same branch (the scene IDs must match). Do not run
   **Sumo → Rebuild scene** between the server build and the client build.
2. The players are **Development** builds because FishNet's latency simulator is compiled only
   into development builds. Do not switch them to Release for the latency section.
3. Allow UDP 7770 through the firewall on both computers; disable VPNs.
4. Start the server/host first, then the first client, then the second client, then the
   spectator (for the late-join shot).
5. For the cheat shot, press `1`, `2`, `3` (or click the three buttons) and wait for the red
   `REJECTED` lines before moving on.
6. For the latency shot, click **Simulate 150 ms latency** on **one** side only.
