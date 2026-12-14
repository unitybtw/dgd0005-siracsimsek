using UnityEngine;
using UnityEngine.Rendering;

public class EchoAudio : MonoBehaviour
{
    public static EchoAudio Instance { get; private set; }

    [Header("OpenGameArt CC0 / CC-BY 3.0 Audio Clips")]
    public AudioClip SonarPing;
    public AudioClip EchoLock;
    public AudioClip PulseFire;
    public AudioClip WallSpark;
    public AudioClip HunterTagged;
    public AudioClip RoundWin;
    public AudioClip CheatRefused;
    public AudioClip AmbientHum;
    public AudioClip UiHover;
    public AudioClip UiClick;

    private AudioSource _sfx;
    private AudioSource _ambient;

    private void Awake()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
        {
            enabled = false;
            return;
        }
        Instance = this;

        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;

        _ambient = gameObject.AddComponent<AudioSource>();
        _ambient.playOnAwake = false;
        _ambient.loop = true;
        _ambient.spatialBlend = 0f;

        ApplyVolumes();

        if (AmbientHum != null)
        {
            _ambient.clip = AmbientHum;
            _ambient.Play();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void PlaySonarPing() => Play(a => a.SonarPing, 0.90f, Random.Range(0.97f, 1.04f));
    public static void PlayEchoLock() => Play(a => a.EchoLock, 0.72f, 1.0f);
    public static void PlayPulseFire() => Play(a => a.PulseFire, 0.68f, Random.Range(0.95f, 1.06f));
    public static void PlayWallSpark() => Play(a => a.WallSpark, 0.56f, Random.Range(0.92f, 1.12f));
    public static void PlayHunterTagged() => Play(a => a.HunterTagged, 0.95f, Random.Range(0.96f, 1.04f));
    public static void PlayRoundWin() => Play(a => a.RoundWin, 0.85f, 1.0f);
    public static void PlayCheatRefused() => Play(a => a.CheatRefused, 0.70f, 1.0f);
    public static void PlayUiHover() => Play(a => a.UiHover, 0.28f, Random.Range(0.98f, 1.04f));
    public static void PlayUiClick() => Play(a => a.UiClick, 0.48f, Random.Range(0.97f, 1.03f));

    public static float MasterVolume { get; private set; } = 0.85f;
    public static bool Muted { get; private set; }

    public static void SetMasterVolume(float vol)
    {
        MasterVolume = Mathf.Clamp01(vol);
        ApplyVolumes();
    }

    public static void SetMuted(bool muted)
    {
        Muted = muted;
        ApplyVolumes();
    }

    private static void ApplyVolumes()
    {
        if (Instance == null) return;
        float gain = Muted ? 0f : MasterVolume;
        if (Instance._sfx != null) Instance._sfx.volume = 0.82f * gain;
        if (Instance._ambient != null) Instance._ambient.volume = 0.22f * gain;
    }

    private static void Play(System.Func<EchoAudio, AudioClip> getter, float vol, float pitch)
    {
        if (Instance == null || Instance._sfx == null || Muted) return;
        AudioClip clip = getter(Instance);
        if (clip == null) return;
        Instance._sfx.pitch = pitch;
        Instance._sfx.PlayOneShot(clip, vol * MasterVolume);
    }
}
