using FishNet;
using FishNet.Managing;
using UnityEngine;

/// <summary>
/// Applies a fixed quality budget so the game holds a smooth frame rate on a laptop, and
/// optionally logs the frame rate when the player is started with <c>-perf</c>.
/// </summary>
public class SumoPerformance : MonoBehaviour
{
    private bool _perf;
    private float _next;
    private int _frames;

    private void Awake()
    {
        if (Application.isBatchMode)
        {
            enabled = false;
            return;
        }

        // A steady 60 fps instead of an uncapped loop that burns a core for nothing.
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 2;
        QualitySettings.shadowDistance = 28f;
        QualitySettings.shadowCascades = 1;
        QualitySettings.pixelLightCount = 4;
        QualitySettings.softParticles = false;

        _perf = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-perf") >= 0;
        _next = Time.unscaledTime + 2f;
    }

    private void Start()
    {
        // FishNet sets the target frame rate from its own managers (default 500) after Awake,
        // so the cap must also be given to them or it is overwritten.
        NetworkManager manager = InstanceFinder.NetworkManager;
        if (manager == null) return;
        manager.ServerManager.SetFrameRate(60);
        manager.ClientManager.SetFrameRate(60);
        Application.targetFrameRate = 60;
    }

    private void Update()
    {
        if (!_perf) return;
        _frames++;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 2f;
        Debug.Log($"[Perf] {_frames / 2f:0.0} fps over the last 2 s, target {Application.targetFrameRate}, screen {Screen.width}x{Screen.height}");
        _frames = 0;
    }
}
