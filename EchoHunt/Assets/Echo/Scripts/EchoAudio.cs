using UnityEngine;
using UnityEngine.Rendering;

public class EchoAudio : MonoBehaviour
{
    public static EchoAudio Instance { get; private set; }

    private AudioSource _sfx;
    private AudioSource _ambient;

    private AudioClip _sonarPing;
    private AudioClip _echoLock;
    private AudioClip _pulseFire;
    private AudioClip _wallSpark;
    private AudioClip _hunterTagged;
    private AudioClip _roundWin;
    private AudioClip _cheatRefused;
    private AudioClip _ambientHum;

    private const int SampleRate = 44100;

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
        _sfx.volume = 0.65f;

        _ambient = gameObject.AddComponent<AudioSource>();
        _ambient.playOnAwake = false;
        _ambient.loop = true;
        _ambient.spatialBlend = 0f;
        _ambient.volume = 0.14f;

        SynthesizeAllClips();
        _ambient.clip = _ambientHum;
        _ambient.Play();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void SynthesizeAllClips()
    {
        // 1. Deep resonant sonar pulse + crystalline harmonic tail
        _sonarPing = MakeClip("SonarPing", 1.15f, (t, d) =>
        {
            float env = Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t / 0.012f);
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 52f, t / d) * t) * Mathf.Exp(-t * 5f) * 0.55f;
            float ping = Mathf.Sin(2f * Mathf.PI * 880f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * 440f * t)) * env * 0.42f;
            float shimmer = Mathf.Sin(2f * Mathf.PI * 1760f * t) * Mathf.Exp(-t * 6.5f) * 0.18f;
            return Mathf.Clamp(sub + ping + shimmer, -1f, 1f);
        });

        // 2. Crisp dual-tone target lock confirmation chime
        _echoLock = MakeClip("EchoLock", 0.34f, (t, d) =>
        {
            float f = t < 0.12f ? 1174.66f : 1567.98f;
            float localT = t < 0.12f ? t : (t - 0.12f);
            float env = Mathf.Exp(-localT * 14f) * Mathf.Clamp01(localT / 0.005f);
            return Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.45f;
        });

        // 3. Punchy plasma rail discharge
        _pulseFire = MakeClip("PulseFire", 0.24f, (t, d) =>
        {
            float u = t / d;
            float freq = Mathf.Lerp(1350f, 150f, Mathf.Pow(u, 0.45f));
            float env = Mathf.Exp(-t * 16f) * Mathf.Clamp01(t / 0.004f);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f;
            float snap = (Mathf.PerlinNoise(t * 9000f, 1.3f) * 2f - 1f) * Mathf.Exp(-t * 40f) * 0.45f;
            return Mathf.Clamp((tone + snap) * env, -1f, 1f);
        });

        // 4. Metallic pillar spark impact
        _wallSpark = MakeClip("WallSpark", 0.18f, (t, d) =>
        {
            float env = Mathf.Exp(-t * 24f);
            float ring = Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 3720f * t) * 0.2f;
            float grit = (Mathf.PerlinNoise(t * 12000f, 7.1f) * 2f - 1f) * 0.4f;
            return Mathf.Clamp((ring + grit) * env, -1f, 1f);
        });

        // 5. Dramatic hit elimination bass drop + synth dissolve
        _hunterTagged = MakeClip("HunterTagged", 0.72f, (t, d) =>
        {
            float u = t / d;
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 38f, Mathf.Pow(u, 0.55f)) * t) * Mathf.Exp(-t * 4.5f) * 0.75f;
            float chord = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) + Mathf.Sin(2f * Mathf.PI * 659.25f * t) + Mathf.Sin(2f * Mathf.PI * 783.99f * t))
                          * Mathf.Exp(-t * 6.5f) * 0.22f;
            float crack = (Mathf.PerlinNoise(t * 8000f, 3.7f) * 2f - 1f) * Mathf.Exp(-t * 28f) * 0.5f;
            return Mathf.Clamp(sub + chord + crack, -1f, 1f);
        });

        // 6. Rising triumphant harmonic triad for round win
        _roundWin = MakeClip("RoundWin", 1.1f, (t, d) =>
        {
            float env = Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t / 0.02f);
            float c1 = Mathf.Sin(2f * Mathf.PI * 440f * t);
            float c2 = t > 0.14f ? Mathf.Sin(2f * Mathf.PI * 554.37f * t) : 0f;
            float c3 = t > 0.28f ? Mathf.Sin(2f * Mathf.PI * 659.25f * t) : 0f;
            float c4 = t > 0.42f ? Mathf.Sin(2f * Mathf.PI * 880f * t) : 0f;
            return Mathf.Clamp((c1 + c2 + c3 + c4) * 0.22f * env, -1f, 1f);
        });

        // 7. Anti-cheat terminal rejection buzz
        _cheatRefused = MakeClip("CheatRefused", 0.26f, (t, d) =>
        {
            bool second = t >= 0.13f;
            float lt = second ? (t - 0.13f) : t;
            if (lt > 0.095f) return 0f;
            float f = second ? 165f : 210f;
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f;
            return sq * Mathf.Exp(-lt * 10f);
        });

        // 8. Seamless 4-second dark underwater/sonar chamber ambient drone
        _ambientHum = MakeClip("AmbientHum", 4.0f, (t, d) =>
        {
            float breath = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
            float s1 = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.45f;
            float s2 = Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.25f;
            float s3 = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.12f;
            return (s1 + s2 + s3) * breath * 0.5f;
        });
    }

    private static AudioClip MakeClip(string name, float duration, System.Func<float, float, float> sampleFn)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
            data[i] = sampleFn(i / (float)SampleRate, duration);
        var clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public static void PlaySonarPing() => Play(_ => _._sonarPing, 0.85f, Random.Range(0.96f, 1.05f));
    public static void PlayEchoLock() => Play(_ => _._echoLock, 0.75f, 1.0f);
    public static void PlayPulseFire() => Play(_ => _._pulseFire, 0.68f, Random.Range(0.94f, 1.08f));
    public static void PlayWallSpark() => Play(_ => _._wallSpark, 0.52f, Random.Range(0.9f, 1.15f));
    public static void PlayHunterTagged() => Play(_ => _._hunterTagged, 0.95f, 1.0f);
    public static void PlayRoundWin() => Play(_ => _._roundWin, 0.9f, 1.0f);
    public static void PlayCheatRefused() => Play(_ => _._cheatRefused, 0.65f, 1.0f);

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
        if (Instance._sfx != null) Instance._sfx.volume = 0.70f * gain;
        if (Instance._ambient != null) Instance._ambient.volume = 0.14f * gain;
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
