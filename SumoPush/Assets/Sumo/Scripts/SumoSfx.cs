using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Tiny procedural sound bank. Every clip is generated at runtime, so the project needs no
/// audio assets. A dedicated server (batch mode) stays silent. The 16 second music loop is
/// synthesized on a worker thread and handed to an AudioClip on the main thread, so scene
/// load does not stall.
/// </summary>
public class SumoSfx : MonoBehaviour
{
    public static SumoSfx Instance;

    private AudioSource _source;
    private AudioSource _musicSource;
    private AudioClip _dash, _hit, _fall, _score, _win, _beep, _go, _music;
    private Task<float[]> _musicTask;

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

        _musicSource = gameObject.AddComponent<AudioSource>();
        _musicSource.loop = true;
        _musicSource.volume = 0.35f;
        _musicSource.playOnAwake = false;
        _musicSource.spatialBlend = 0f;
        _musicTask = Task.Run(() => MakeMusicData());
    }

    private void Update()
    {
        if (_musicTask == null || !_musicTask.IsCompleted) return;
        if (_musicTask.IsFaulted)
        {
            Debug.LogError("[Sumo] Music generation failed: " + _musicTask.Exception);
            _musicTask = null;
            return;
        }

        float[] data = _musicTask.Result;
        _musicTask = null;
        _music = AudioClip.Create("music", data.Length, 1, 44100, false);
        _music.SetData(data, 0);
        _musicSource.clip = _music;
        _musicSource.Play();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        // AudioClip.Create makes native objects; free them with the behaviour.
        if (Application.isPlaying)
        {
            foreach (AudioClip clip in new[] { _dash, _hit, _fall, _score, _win, _beep, _go, _music })
                if (clip != null) Destroy(clip);
        }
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

    /// <summary>A seamless 16 second ambient taiko loop, generated from drums, bass and a
    /// pentatonic pluck. Runs on a worker thread, so it only uses managed math.</summary>
    private static float[] MakeMusicData()
    {
        const int rate = 44100;
        const float seconds = 16f;
        const float beat = seconds / 24f;
        int count = Mathf.RoundToInt(seconds * rate);
        float[] data = new float[count];
        int[] scale = { 0, 3, 5, 7, 10 };
        int[] tune = { 0, 2, 4, 3, 2, 4, 5, 0 };

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float sample = 0f;

            sample += Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.05f
                      * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 8f));
            sample += Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.025f;

            int noteIndex = Mathf.FloorToInt(t / (beat * 3f)) % tune.Length;
            float noteAge = t % (beat * 3f);
            if (noteAge < 1.2f)
            {
                int degree = tune[noteIndex];
                int semitones = degree < scale.Length ? scale[degree] : 12 + scale[degree - scale.Length];
                float hz = 220f * Mathf.Pow(2f, semitones / 12f);
                sample += Mathf.Sin(2f * Mathf.PI * hz * noteAge) * Mathf.Exp(-noteAge * 4f) * 0.08f;
            }

            float beatAge = t % beat;
            if ((int)(t / beat) % 2 == 0)
            {
                sample += Mathf.Sin(2f * Mathf.PI * 55f * beatAge) * Mathf.Exp(-beatAge * 8f) * 0.12f;
                float noise = Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f) * 2f - 1f;
                sample += noise * Mathf.Exp(-beatAge * 18f) * 0.05f;
            }

            data[i] = sample;
        }

        float peak = 0f;
        foreach (float value in data) peak = Mathf.Max(peak, Mathf.Abs(value));
        if (peak > 0.0001f)
            for (int i = 0; i < count; i++) data[i] = data[i] / peak * 0.8f;

        return data;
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
