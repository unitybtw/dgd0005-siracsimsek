# Sumo Push — DGD0005 Final Project

> **This branch is `dedicated` — Part A, the dedicated-server version.** For the listen
> version check out the `listen` branch. The code and steps for both are documented below.

Sumo Push is a two-player, server-authoritative sumo game. Two players stand on a round
platform and push each other off it. The first player to score **5 falls** wins. The game is
the same in both versions; only the network architecture changes.

- **Part A — dedicated server:** a separate server program runs the match. Two clients join it
  by IP address and port. The server decides movement, pushes, falls, the score and the winner.
- **Part B — listen server:** one player presses **Start Host**, so that player's game is both
  the server and a player. A guest joins the host by IP address.

The third architecture (peer-to-peer) is described in
[`REPORT.md`](../REPORT.md); it is not built.

## Versions

| Tool | Version |
| --- | --- |
| Unity Editor | **6000.3.2f1** (Unity 6.3) |
| Render pipeline | Universal RP **17.3.0** |
| Input | Unity Input System **1.20.1** |
| FishNet | **4.7.3R** (the vendored source package reports `4.7.2` in `FISHNET_VERSION` and `package.json`, exactly as in the course project) |
| Transport | FishNet **Tugboat** (UDP) |
| Tick rate | **30 Hz** |
| Default port | **7770** |

FishNet is vendored in `Assets/FishNet/`. No packages are downloaded from a private registry
and no keys or passwords are needed.

## Repository layout and which version you are looking at

The two graded versions are the branches **`dedicated`** and **`listen`**. They contain the
same project and differ by one constant in `Assets/Sumo/Scripts/SumoMode.cs`:

```csharp
// dedicated branch
public const bool Dedicated = true;

// listen branch
public const bool Dedicated = false;
```

`final` is the integration branch and has the same code as `listen` plus the full report and
documentation. If you download a ZIP instead of cloning, use the ZIP of the branch you want.

```
SumoPush/
├── Assets/
│   ├── FishNet/                 vendored FishNet 4.7.3R
│   ├── Settings/                URP assets
│   └── Sumo/
│       ├── Scenes/Sumo.unity    the only scene
│       ├── Materials/           platform, rim
│       ├── Scripts/             gameplay, HUD, bootstrap
│       └── Editor/              scene generator and player builds
├── Packages/manifest.json
└── ProjectSettings/
```

## Open the project

1. Install **Unity Hub** and Unity **6000.3.2f1** with the **Mac or Windows Build Support**
   module for your computer. For a true dedicated-server player on Windows also install
   **Windows Dedicated Server Build Support**; on Linux install **Linux Dedicated Server
   Build Support**.
2. Clone the repository and check out the version you want:

   ```bash
   git clone https://github.com/unitybtw/dgd0005-siracsimsek.git
   cd dgd0005-siracsimsek
   git checkout dedicated     # Part A
   # or
   git checkout listen        # Part B
   ```

3. In Unity Hub choose **Add → Add project from disk** and select the `SumoPush/` folder
   (not the repository root). Open it with 6000.3.2f1 and wait for the first import.
4. Open **`Assets/Sumo/Scenes/Sumo.unity`**.
5. Press **Play** once to confirm the scene loads. The left panel is the control room.

If the scene is ever missing, the menu **Sumo → Rebuild scene** regenerates it from code.
`Library/` is never committed; Unity recreates it on first open.

## Controls

| Input | Action |
| --- | --- |
| `W A S D` or arrow keys | move |
| `Space` | dash (1.2 s cooldown, 0.25 s burst) |
| `1` | cheat attempt: add one point |
| `2` | cheat attempt: long-range push |
| `3` | cheat attempt: 10× speed |
| `Esc` | pause menu (settings, demo buttons, leave) |

On screen the HUD shows the score, the round, the countdown, the RTT in milliseconds and the
dash meter. `Esc` opens the menu, which also holds the settings (master volume, camera shake)
and the demo buttons used in the videos (latency, host-only actions, cheat attempts, server
log).

**Front-end.** The game starts on a title screen: **Play Offline vs Bot**, **Host Match**,
**Join Match**, **Settings**, **Quit**. *Play Offline vs Bot* starts a listen host and lets the
server drive the free body, so one person can play alone. A second human who joins always
takes the body back from the computer. The dedicated version has **Start Server** and **Join
Server** instead.

**Presentation.** The round starts with a 3-2-1-GO countdown, the score and winner are
announced on both screens, the camera shakes on impacts, the bodies lean and squash, and all
sounds and the ambient taiko loop are generated procedurally at runtime (no audio assets).

**How the game decides things.** Clients only send a movement axis and a "dash" request to the
server. The server integrates velocity, resolves body-to-body contact, decides when a player
has left the platform, increments the score, announces the winner, and controls the reset. A
client cannot set its position, its score, or another player's velocity. Scores and the event
feed are `SyncVar`/`SyncList` values written only by the server, so a late joiner receives the
current score and recent log lines immediately.

## Part A — run the dedicated server version (branch `dedicated`)

The server is a **separate program**. Nobody plays on it.

### A1. Build the server and the client

In the Unity menu:

1. **Sumo → Build dedicated server (Windows)** (or macOS/Linux) → `Builds/SumoServer.*`.
2. **Sumo → Build client (Windows)** (or macOS) → `Builds/SumoPush.*`.

The build methods are in `Assets/Sumo/Editor/SumoBuild.cs`. A manual build also works:
**File → Build Profiles**, add `Assets/Sumo/Scenes/Sumo.unity`, set the platform to
**Dedicated Server** for the server build and to your desktop platform for the client build.

On macOS, if the editor says *"Dedicated Server support for MacStandalone is not installed"*,
install the **Mac Dedicated Server Build Support** module in Unity Hub, or use the normal
client build as the server program and start it with `-server` (see A3). That is still a
separate program, and it is how the local validation in `Docs/VERIFY.md` was run.

### A2. Start the server

Run `SumoServer` on the server computer. A `UNITY_SERVER` build starts the server
automatically. If you use a normal player as the server program, start it with:

```bash
./SumoPush -server -port 7770 -batchmode -nographics -logFile server.log
```

The log must contain `[Server] Server ready (30 Hz)`. Find the server computer's LAN IP (for
example `ipconfig` on Windows or `ipconfig getifaddr en0` on macOS). The port is **7770** by
default; `-port 7771` changes it, and the clients must then start with the same `-port 7771`.
The join panel shows the port the client will use.

### A3. Join with two clients

On each player computer start `SumoPush`. In the left panel:

1. Type the server IP in the **Server IP (port 7770)** field.
2. Click **Join Server**.
3. The server assigns one client **BLUE** and the other **ORANGE**; the panel shows which
   colour you are. A third client becomes a **SPECTATOR** and receives the live score and
   event feed.

The quickest local check is to open two client windows on one computer and use
`127.0.0.1`. The graded video must use two different physical computers.

## Part B — run the listen server version (branch `listen`)

There is no separate server program. One player is the host.

1. On the host computer open the project (or a client build from the `listen` branch) and
   press **Play**. Click **Start Host**. The host becomes **BLUE** and the panel says
   `HOST-ONLY (the guest cannot)`.
2. On the guest computer start the game, type the host's LAN IP and port `7770`, and click
   **Join Host**. The guest becomes **ORANGE**.
3. The host can **Reset Match** and **Kick Guest**. The guest does not see these buttons, and
   if the guest sends such a request anyway the server answers
   `HOST-ONLY REFUSED ...` / `HOST ONLY: ...` on the guest screen.
4. Close the host window (or click **Stop Host**). The guest sees **HOST LEFT** and the match
   stops. The host's score authority disappears with the host, which is the weak point of
   this architecture.

## Latency test (150 ms RTT)

The HUD shows the real FishNet `RoundTripTime` in milliseconds. To test at 150 ms:

- Open the menu (`Esc`) on one instance and click **Simulate 150 ms latency**. It adds
  150 ms to that instance's outgoing path, and the HUD then shows roughly 150–200 ms RTT (the
  loopback test adds the 30 Hz tick time on top). Enable it on **one side only**; enabling it
  on both sides doubles the delay.
- Or start an instance with `-latency 150`:

  ```bash
  ./SumoPush -server -port 7770 -latency 150
  ```

  On a listen host use `-host -latency 150`.

What to show and explain in the video: the guest's input now reaches the server roughly
150 ms late (or the server's state reaches the guest 150 ms late, depending on which side
you enabled), and the guest sees a 150 ms RTT on the HUD. The guest feels the delay on every
move and dash; the host has no network delay because the server is local. The game masks part
of it with interpolation in `NetworkTransform` and with server-side velocity smoothing, but
a dash still feels late to the guest. That is the trade-off of a listen server: the host is
faster than the guest.

## Cheat demonstration (Authority, 8 points)

Press `1`, `2`, or `3` on a client, or click the three buttons. The client sends a normal
`ServerRpc`; the server checks the request and refuses it. The event feed and the client
screen show the refusal:

- `1` — `REJECTED: tried to add a point (score is server-authoritative)`
- `2` — `REJECTED: claimed a push from 8.6 m (server allows 1.8 m)` (the distance depends on
  where you stand)
- `3` — `REJECTED: tried 10x speed (server clamps velocity to 6 m/s)`

The server also logs each refusal as `CHEAT REFUSED from client N: ...`, and the
`Cheats refused` counter increases for every client. No client can change the score, because
`BlueScore`/`OrangeScore` are server-written `SyncVar`s and the only score writer is
`SumoGame.ScoreFall`.

## Late join (Replication, 8 points)

Start a match with two clients, let BLUE fall once or twice, then start a third client and
join. It becomes a **SPECTATOR**: it cannot move a body, but it sees the same score, round,
"LIVE" state, and up to six server log lines. `SumoGame.OnClientLoaded` deliberately keeps the
third connection out of the two player slots. This is the same code path in both versions.

## Weak points to say in the videos

- **Dedicated server:** the extra program must be hosted and paid for; if it stops, every
  player stops. The server also has final say, so a bug or a bad rule affects everyone.
- **Listen server:** the host is the server, so the host can pause or close the game for
  everyone, and the host has a latency advantage. A cheating host cannot be stopped by
  anybody. The guest sees **HOST LEFT** when the host closes.

## Automated smoke test (optional, reproducible)

Both builds accept command-line flags. This is how the checks in `Docs/VERIFY.md` were made:

```bash
# dedicated server + two clients + one spectator, all on one machine
./SumoPush -batchmode -nographics -server -port 7770 -quitAfter 30
./SumoPush -batchmode -nographics -client -address 127.0.0.1 -port 7770 -bot -quitAfter 22
./SumoPush -batchmode -nographics -client -address 127.0.0.1 -port 7770 -bot -quitAfter 20
./SumoPush -batchmode -nographics -client -address 127.0.0.1 -port 7770 -bot -quitAfter 15

# listen host + guest, then the host leaves
./SumoPush -batchmode -nographics -host -port 7771 -bot -hostactions -quitAfter 16
./SumoPush -batchmode -nographics -client -address 127.0.0.1 -port 7771 -bot -guestattempt -quitAfter 20

# dedicated server with the computer opponent (practice mode)
./SumoPush -batchmode -nographics -server -port 7770 -ai
```

`-bot` makes a client walk BLUE off the edge and send the three cheat RPCs; `-hostactions`
makes a host reset the match and kick the guest; `-guestattempt` makes a guest try a host-only
action; `-ai` lets the server drive the free body; `-latency 150` turns on the 150 ms latency
simulation; `-quitAfter N` stops the process.
These flags are test-only and do not change normal play.

## Troubleshooting

- **"Connection failed"** — the server is not running, the IP is wrong, the port differs, or
  the firewall blocks UDP 7770. Allow the app on the private network.
- **Both players are the same colour** — you are on an old build. Rebuild both players from
  the same branch; the slot assignment lives in `SumoGame.OnClientLoaded`.
- **No movement** — click the Game view so it has focus; the Input System keyboard is only
  read while the game window is focused.
- **`Library/` is huge** — it is ignored by Git. Never commit it.
- **Package signature warning** — a known Unity 6000.3.2f1 package-signature warning; it is
  not a compile error. The course pinned this editor version.

## Credits and licences

FishNet is by FirstGearGames and keeps its own licence files under `Assets/FishNet/`. The
arena, materials, scripts and scene were written for this project. The Week 9 Pong homework
remains on the `p2p` branch and is documented in `Week09/README.md`.
