using UnityEngine;

/// <summary>
/// Tiny procedural sound bank. Every clip is generated at runtime, so the project needs no
/// audio assets. A dedicated server (batch mode) stays silent.
/// </summary>
public class SumoSfx : MonoBehaviour
{
    public static SumoSfx Instance;

    private AudioSource _source;
    private AudioClip _dash, _hit, _fall, _score, _win, _beep, _go;

    private void Awake()
    {
        Instance = this;
        if (Application.isBatchMode)
        {
            enabled = false;
            return;
        }

        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;

        _dash = Sweep("dash", 0.16f, 1400f, 350f, 0.22f, noise: true);
        _hit = Sweep("hit", 0.18f, 160f, 50f, 0.55f);
        _fall = Sweep("fall", 0.55f, 520f, 70f, 0.35f);
        _score = Notes("score", new[] { 523f, 784f }, 0.12f, 0.30f);
        _win = Notes("win", new[] { 523f, 659f, 784f, 1046f }, 0.14f, 0.32f);
        _beep = Sweep("beep", 0.09f, 660f, 660f, 0.22f);
        _go = Sweep("go", 0.22f, 990f, 990f, 0.28f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void Dash() { if (Instance != null) Play(Instance._dash, 0.5f); }
    public static void Hit(float strength) { if (Instance != null) Play(Instance._hit, Mathf.Clamp(strength, 0.2f, 1f)); }
    public static void Fall() { if (Instance != null) Play(Instance._fall, 0.7f); }
    public static void Score() { if (Instance != null) Play(Instance._score, 0.7f); }
    public static void Win() { if (Instance != null) Play(Instance._win, 0.8f); }
    public static void Beep() { if (Instance != null) Play(Instance._beep, 0.6f); }
    public static void Go() { if (Instance != null) Play(Instance._go, 0.7f); }

    private static void Play(AudioClip clip, float volume)
    {
        if (Instance == null || !Instance.enabled) return;
        if (Instance._source == null || clip == null) return;
        Instance._source.PlayOneShot(clip, volume);
    }

    private static AudioClip Sweep(string name, float seconds, float fromHz, float toHz, float volume, bool noise = false)
    {
        const int rate = 44100;
        int count = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
        float[] data = new float[count];
        float phase = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float hz = Mathf.Lerp(fromHz, toHz, t);
            phase += hz * Mathf.PI * 2f / rate;
            float wave = noise ? Mathf.PerlinNoise(i * 0.07f, 0.3f) * 2f - 1f : Mathf.Sin(phase);
            float envelope = Mathf.Min(1f, t * 40f) * Mathf.Pow(1f - t, 2f);
            data[i] = wave * envelope * volume;
        }
        AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip Notes(string name, float[] notes, float noteSeconds, float volume)
    {
        const int rate = 44100;
        int per = Mathf.Max(1, Mathf.RoundToInt(noteSeconds * rate));
        float[] data = new float[per * notes.Length];
        for (int n = 0; n < notes.Length; n++)
        {
            float phase = 0f;
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)per;
                phase += notes[n] * Mathf.PI * 2f / rate;
                float envelope = Mathf.Min(1f, t * 20f) * Mathf.Pow(1f - t, 1.5f);
                data[n * per + i] = Mathf.Sin(phase) * envelope * volume;
            }
        }
        AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
