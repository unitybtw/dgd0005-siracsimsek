using FishNet.Object;
using UnityEngine;

/// <summary>
/// Automated smoke test for the hand-in verification. It only runs when the player is
/// started with -bot, so a normal build is untouched. The blue bot walks off the edge while
/// the orange bot stands still, which produces real server-side falls and score changes.
/// </summary>
public class SumoBot : MonoBehaviour
{
    public static bool Active;

    private float _startedAt = -1f;
    private bool _cheatsSent;
    private float _lastStateLog;
    private bool _hostResetSent;
    private bool _hostKickSent;
    private bool _guestAttempted;
    private bool _hostActions;
    private bool _guestAttempt;

    private void Start()
    {
        foreach (string arg in System.Environment.GetCommandLineArgs())
        {
            if (arg == "-bot")
            {
                Active = true;
                _startedAt = Time.time;
            }
            else if (arg == "-hostactions")
            {
                _hostActions = true;
            }
            else if (arg == "-guestattempt")
            {
                _guestAttempt = true;
            }
        }
        if (!Active) enabled = false;
    }

    private void Update()
    {
        if (Time.time - _startedAt < 3f) return;

        SumoGame game = SumoGame.Instance;
        if (game != null && Time.time - _lastStateLog > 2f)
        {
            _lastStateLog = Time.time;
            var manager = FishNet.InstanceFinder.NetworkManager;
            string rtt = manager != null && manager.IsClientStarted
                ? manager.TimeManager.RoundTripTime + " ms"
                : "server";
            Debug.Log($"[Bot] replicated state: BLUE {game.BlueScore.Value} : {game.OrangeScore.Value} ORANGE, " +
                      $"round {game.Round.Value}, active {game.MatchActive.Value}, RTT {rtt}");
        }

        SumoPlayer player = SumoHud.LocalPlayer;
        if (player == null || game == null) return;

        if (_guestAttempt && !_guestAttempted && Time.time - _startedAt > 6f)
        {
            _guestAttempted = true;
            Debug.Log("[Bot] guest deliberately sends a host-only reset request.");
            player.RequestHostReset();
        }
        if (_hostActions && !_hostResetSent && Time.time - _startedAt > 7f)
        {
            _hostResetSent = true;
            player.RequestHostReset();
        }
        if (_hostActions && !_hostKickSent && Time.time - _startedAt > 11f)
        {
            _hostKickSent = true;
            player.RequestHostKick();
        }

        if (!_cheatsSent && Time.time - _startedAt > 5f)
        {
            _cheatsSent = true;
            player.RequestCheatScore();
            player.RequestCheatPush();
            player.RequestCheatSpeed();
        }

        // Blue walks outward (negative X) and falls; orange holds position.
        player.RequestInput(player.Slot == 0 ? new Vector2(-1f, 0f) : new Vector2(1f, 0f));
    }
}
