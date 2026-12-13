// N Zone — NZoneAudio.cs
// Procedural spatial audio. EVERY clip is synthesized in code at
// runtime (AudioClip.Create + generated samples) — no audio files,
// no samples, no third-party sounds. Original to N Zone.
//
// Lifecycle: nothing exists and nothing plays until EnsureStarted()
// is called from MenuUI.PressPlay (the Play tap). Play* calls before
// that are ignored, so the menu is silent and a weak phone (Vivo Y21)
// does no audio work up front. Clips are 22050 Hz mono and short
// (<= 0.75 s); a fixed pool of 16 AudioSources is reused, so firing
// never allocates. Bot gunshots/footsteps are true 3D sources
// (logarithmic rolloff) so direction/distance are audible cues;
// player/UI feedback sounds are 2D. Master volume + mute persist in
// PlayerPrefs and are applied through AudioListener.volume.
//
// Headless safety: with no audio device (Linux play test) clip
// creation and Play() are harmless no-ops; counters still increment
// so tests can verify the wiring. PlayedCount counts accepted Play*
// requests after start (including muted / distance-culled /
// throttled ones, which are intentionally silent).
using System;
using System.Collections.Generic;
using UnityEngine;

public class NZoneAudio : MonoBehaviour
{
    const int SampleRate = 22050;
    const int PoolSize = 16;
    const string VolumeKey = "nz_audio_volume";
    const string MutedKey = "nz_audio_muted";

    static NZoneAudio instance;
    static bool started;
    static bool prefsLoaded;
    static float volume = 1f;
    static bool muted;

    // ---- test / status API ----
    public static bool IsStarted => started;
    public static int ClipCount => instance != null ? instance.clips.Count : 0;
    public static int SourceCount => instance != null ? instance.pool.Count : 0;
    public static int PlayedCount { get; private set; }
    public static string LastPlayedName { get; private set; } = "";
    public static bool IsMuted { get { LoadPrefs(); return muted; } }
    public static float Volume { get { LoadPrefs(); return volume; } }

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly List<AudioSource> pool = new List<AudioSource>();
    readonly float[] sourceStartedAt = new float[PoolSize];

    // Throttle timestamps (unscaled: pause freezes Time.time).
    float lastBotFootstepAt = -10f, lastHitAt = -10f, lastKillAt = -10f;
    float lastHurtAt = -10f, lastZoneAt = -10f, lastPickupAt = -10f;
    float lastStingerAt = -10f, lastHeartbeatAt = -10f;
    float listenerCheckAt;
    MatchState lastState = MatchState.Menu;
    Health playerHealth;
    float playerFindAt;

    static void LoadPrefs()
    {
        if (prefsLoaded) return;
        prefsLoaded = true;
        try
        {
            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
        }
        catch { volume = 1f; muted = false; }
    }

    public static void SetMuted(bool value)
    {
        LoadPrefs();
        muted = value;
        try { PlayerPrefs.SetInt(MutedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        catch { /* prefs are best-effort */ }
        ApplyListenerVolume();
    }

    public static void SetVolume(float value)
    {
        LoadPrefs();
        volume = Mathf.Clamp01(value);
        try { PlayerPrefs.SetFloat(VolumeKey, volume); PlayerPrefs.Save(); }
        catch { /* prefs are best-effort */ }
        ApplyListenerVolume();
    }

    static void ApplyListenerVolume()
    {
        try { AudioListener.volume = muted ? 0f : volume; }
        catch { /* no audio device: stay silent, never throw */ }
    }

    // Called from MenuUI.PressPlay. Idempotent; also re-ensures the
    // AudioListener (scene reloads recreate the camera without one).
    public static void EnsureStarted()
    {
        LoadPrefs();
        if (instance == null)
        {
            try
            {
                var go = new GameObject("NZoneAudio");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<NZoneAudio>();
                instance.BuildClips();
                instance.BuildPool();
            }
            catch { /* audio must never break match start */ }
        }
        started = true;
        if (instance != null) instance.EnsureListener();
        ApplyListenerVolume();
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; started = false; }
    }

    // The hand-written scene camera has no AudioListener. Keep exactly
    // one, on Camera.main when there is one; disable any extras so
    // Unity never warns about multiple listeners.
    void EnsureListener()
    {
        try
        {
            var cam = Camera.main;
            AudioListener keep = null;
            if (cam != null)
            {
                keep = cam.GetComponent<AudioListener>();
                if (keep == null) keep = cam.gameObject.AddComponent<AudioListener>();
            }
            foreach (var l in FindObjectsOfType<AudioListener>())
            {
                if (keep == null) keep = l;
                l.enabled = l == keep;
            }
            if (keep == null)
            {
                keep = gameObject.GetComponent<AudioListener>();
                if (keep == null) keep = gameObject.AddComponent<AudioListener>();
                keep.enabled = true;
            }
        }
        catch { /* headless: no listener needed */ }
    }

    void BuildPool()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var go = new GameObject("AudioSource" + i);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            pool.Add(src);
        }
    }

    // ---- playback core ----

    // Returns true when the request was accepted (audio started).
    // Sounding itself may still be skipped by throttle/culling.
    static bool Accept(string clipName)
    {
        if (!started || instance == null) return false;
        PlayedCount++;
        LastPlayedName = clipName;
        return true;
    }

    AudioSource GrabSource(int priority)
    {
        for (int i = 0; i < pool.Count; i++)
            if (!pool[i].isPlaying) return pool[i];
        // All busy: steal the least important (highest priority
        // number), oldest first. Player feedback uses low numbers,
        // so bot footsteps are stolen long before a hurt/win sound.
        int worst = 0;
        for (int i = 1; i < pool.Count; i++)
        {
            if (pool[i].priority > pool[worst].priority ||
                (pool[i].priority == pool[worst].priority &&
                 sourceStartedAt[i] < sourceStartedAt[worst]))
                worst = i;
        }
        if (pool[worst].priority < priority) return null; // all more important
        return pool[worst];
    }

    void Play(string clipName, Vector3 pos, float vol, float spatialBlend,
              float minDist, float maxDist, int priority, float pitch)
    {
        if (!clips.TryGetValue(clipName, out var clip) || clip == null) return;
        try
        {
            var src = GrabSource(priority);
            if (src == null) return;
            src.Stop();
            src.clip = clip;
            src.volume = vol;
            src.pitch = pitch;
            src.spatialBlend = spatialBlend;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.priority = priority;
            src.transform.position = pos;
            sourceStartedAt[pool.IndexOf(src)] = Time.unscaledTime;
            src.Play();
        }
        catch { /* no audio device: silent no-op */ }
    }

    float ListenerDistance(Vector3 pos)
    {
        var cam = Camera.main;
        return cam != null ? Vector3.Distance(cam.transform.position, pos) : 0f;
    }

    // ---- public Play* API ----

    public static void PlayGunshot(WeaponType type, Vector3 origin, bool isPlayer)
    {
        string name = "gun_" + type.ToString().ToLowerInvariant();
        if (!Accept(name)) return;
        float maxDist = type == WeaponType.Sniper ? 160f
                      : type == WeaponType.DMR ? 150f
                      : type == WeaponType.LMG ? 130f
                      : type == WeaponType.Shotgun ||
                        type == WeaponType.Revolver ? 90f : 120f;
        float pitch = UnityEngine.Random.Range(0.97f, 1.03f);
        if (isPlayer)
        {
            // Own gun: full-volume 2D so it always reads clearly.
            instance.Play(name, origin, 0.9f, 0f, 4f, maxDist, 32, pitch);
        }
        else
        {
            if (instance.ListenerDistance(origin) > maxDist + 20f) return; // inaudible
            instance.Play(name, origin, 1f, 1f, 4f, maxDist, 96, pitch);
        }
    }

    public static void PlayFootstep(Vector3 pos, bool isPlayer)
    {
        if (!Accept("footstep")) return;
        float pitch = UnityEngine.Random.Range(0.92f, 1.08f);
        if (isPlayer)
        {
            instance.Play("footstep", pos, 0.35f, 0.2f, 2f, 28f, 110, pitch);
        }
        else
        {
            // Bots stepping constantly would swamp a weak phone:
            // cap bot footsteps and drop far ones entirely.
            if (Time.unscaledTime - instance.lastBotFootstepAt < 0.07f) return;
            if (instance.ListenerDistance(pos) > 32f) return;
            instance.lastBotFootstepAt = Time.unscaledTime;
            instance.Play("footstep", pos, 0.55f, 1f, 2f, 28f, 160, pitch);
        }
    }

    public static void PlayPickup(Vector3 pos)
    {
        if (!Accept("pickup")) return;
        if (Time.unscaledTime - instance.lastPickupAt < 0.05f) return;
        instance.lastPickupAt = Time.unscaledTime;
        instance.Play("pickup", pos, 0.6f, 0.6f, 3f, 40f, 80, 1f);
    }

    public static void PlayHit()
    {
        if (!Accept("hit")) return;
        if (Time.unscaledTime - instance.lastHitAt < 0.05f) return; // shotgun pellets
        instance.lastHitAt = Time.unscaledTime;
        instance.Play("hit", Vector3.zero, 0.5f, 0f, 2f, 30f, 48, 1f);
    }

    public static void PlayKill()
    {
        if (!Accept("kill")) return;
        if (Time.unscaledTime - instance.lastKillAt < 0.1f) return;
        instance.lastKillAt = Time.unscaledTime;
        instance.Play("kill", Vector3.zero, 0.7f, 0f, 2f, 30f, 40, 1f);
    }

    public static void PlayHurt()
    {
        if (!Accept("hurt")) return;
        if (Time.unscaledTime - instance.lastHurtAt < 0.15f) return;
        instance.lastHurtAt = Time.unscaledTime;
        instance.Play("hurt", Vector3.zero, 0.8f, 0f, 2f, 30f, 24, 1f);
    }

    public static void PlayZoneWarning()
    {
        if (!Accept("zone")) return;
        if (Time.unscaledTime - instance.lastZoneAt < 1.5f) return;
        instance.lastZoneAt = Time.unscaledTime;
        instance.Play("zone", Vector3.zero, 0.7f, 0f, 2f, 30f, 64, 1f);
    }

    public static void PlayWin()
    {
        if (!Accept("win")) return;
        if (Time.unscaledTime - instance.lastStingerAt < 1f) return;
        instance.lastStingerAt = Time.unscaledTime;
        instance.Play("win", Vector3.zero, 0.85f, 0f, 2f, 30f, 16, 1f);
    }

    public static void PlayLose()
    {
        if (!Accept("lose")) return;
        if (Time.unscaledTime - instance.lastStingerAt < 1f) return;
        instance.lastStingerAt = Time.unscaledTime;
        instance.Play("lose", Vector3.zero, 0.85f, 0f, 2f, 30f, 16, 1f);
    }

    public static void PlayReload()
    {
        if (!Accept("reload")) return;
        instance.Play("reload", Vector3.zero, 0.5f, 0f, 2f, 30f, 90, 1f);
    }

    public static void PlayWall()
    {
        if (!Accept("wall")) return;
        instance.Play("wall", Vector3.zero, 0.8f, 0f, 2f, 30f, 70, 1f);
    }

    static void PlayHeartbeat()
    {
        if (!Accept("heartbeat")) return;
        instance.Play("heartbeat", Vector3.zero, 0.8f, 0f, 2f, 30f, 40, 1f);
    }

    // Cheap poll: win/lose stingers on match-state transitions and a
    // low-HP heartbeat (+ gentle haptic pulse) under 30 HP. Runs on
    // unscaled time so it also works while timeScale is 0.
    void Update()
    {
        if (!started) return;
        if (Time.unscaledTime >= listenerCheckAt)
        {
            listenerCheckAt = Time.unscaledTime + 1f;
            EnsureListener();
        }
        var gm = GameManager.Instance;
        if (gm == null) return;
        if (gm.State != lastState)
        {
            if (gm.State == MatchState.Victory) PlayWin();
            else if (gm.State == MatchState.Defeat) PlayLose();
            lastState = gm.State;
        }
        if (gm.State != MatchState.Playing) return;
        if (playerHealth == null && Time.unscaledTime >= playerFindAt)
        {
            playerFindAt = Time.unscaledTime + 1f;
            var p = GameObject.Find("Player");
            playerHealth = p != null ? p.GetComponent<Health>() : null;
        }
        if (playerHealth != null && !playerHealth.IsDead &&
            playerHealth.CurrentHealth < 30 &&
            Time.unscaledTime - lastHeartbeatAt >= 1f)
        {
            lastHeartbeatAt = Time.unscaledTime;
            PlayHeartbeat();
            NZoneHaptics.PulseLowHp();
        }
    }

    // ---- procedural clip synthesis (all original, generated) ----

    // Deterministic noise so synthesis never perturbs gameplay RNG.
    sealed class Noise
    {
        uint s;
        float lp;
        public Noise(uint seed) { s = seed; }
        public float Next(float coeff)
        {
            s = s * 1664525u + 1013904223u;
            float x = ((s >> 9) & 0x7FFFFF) / 4194304f - 1f;
            lp += coeff * (x - lp);
            return lp;
        }
    }

    void AddClip(string name, float duration, Func<float, float> sample, float peak)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        float max = 0f;
        for (int i = 0; i < n; i++)
        {
            data[i] = sample(i / (float)SampleRate);
            max = Mathf.Max(max, Mathf.Abs(data[i]));
        }
        float scale = max > 0.0001f ? peak / max : 0f;
        int fade = Mathf.Min(n, SampleRate / 200); // 5 ms tail, no clicks
        for (int i = 0; i < n; i++)
        {
            float v = data[i] * scale;
            if (i >= n - fade) v *= (n - i) / (float)fade;
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        clips[name] = clip;
    }

    // Sine notes with a soft harmonic; notes = (freq, start, length).
    void AddNotes(string name, float duration, float peak,
                  params (float freq, float start, float len)[] notes)
    {
        AddClip(name, duration, t =>
        {
            float v = 0f;
            foreach (var (freq, start, len) in notes)
            {
                float lt = t - start;
                if (lt < 0f || lt > len) continue;
                float env = Mathf.Min(1f, lt / 0.008f) * Mathf.Exp(-3.5f * lt / len);
                v += env * (Mathf.Sin(2f * Mathf.PI * freq * lt)
                            + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * lt));
            }
            return v;
        }, peak);
    }

    void BuildClips()
    {
        // Gunshots: filtered noise burst (crack + tail) over a
        // pitch-dropping sine thump (body). Per-weapon character.
        GunClip("gun_pistol", 0.30f, 18f, 0.55f, 160f, 60f, 0.8f, 11u);
        GunClip("gun_ar", 0.24f, 22f, 0.50f, 150f, 55f, 0.75f, 22u);
        GunClip("gun_smg", 0.18f, 26f, 0.65f, 170f, 70f, 0.6f, 33u);
        GunClip("gun_shotgun", 0.55f, 10f, 0.30f, 120f, 40f, 1.0f, 44u);
        GunClip("gun_sniper", 0.75f, 7f, 0.38f, 140f, 35f, 1.0f, 55u);
        GunClip("gun_ranger", 0.30f, 16f, 0.42f, 135f, 48f, 0.9f, 66u);
        GunClip("gun_carbine", 0.20f, 25f, 0.60f, 165f, 62f, 0.65f, 77u);
        GunClip("gun_lmg", 0.26f, 14f, 0.40f, 125f, 45f, 0.95f, 88u);
        GunClip("gun_dmr", 0.55f, 9f, 0.36f, 145f, 38f, 1.0f, 99u);
        GunClip("gun_revolver", 0.42f, 12f, 0.45f, 150f, 52f, 0.95f, 111u);

        // Footstep: soft low thud.
        var stepNoise = new Noise(66u);
        AddClip("footstep", 0.13f, t =>
            stepNoise.Next(0.18f) * Mathf.Exp(-25f * t)
            + 0.5f * Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-30f * t), 0.5f);

        AddNotes("pickup", 0.24f, 0.6f, (880f, 0f, 0.10f), (1318f, 0.08f, 0.14f));
        AddNotes("kill", 0.20f, 0.7f, (988f, 0f, 0.08f), (1480f, 0.06f, 0.12f));
        AddNotes("win", 0.95f, 0.85f,
            (523f, 0f, 0.18f), (659f, 0.13f, 0.18f),
            (784f, 0.26f, 0.18f), (1047f, 0.39f, 0.45f));
        AddNotes("lose", 1.05f, 0.85f,
            (392f, 0f, 0.22f), (330f, 0.18f, 0.22f),
            (262f, 0.36f, 0.22f), (196f, 0.54f, 0.45f));

        // Hit tick: short bright click.
        var hitNoise = new Noise(77u);
        AddClip("hit", 0.06f, t =>
            (Mathf.Sin(2f * Mathf.PI * 2100f * t) + 0.6f * hitNoise.Next(0.9f))
            * Mathf.Exp(-60f * t), 0.55f);

        // Hurt: low thump + muffled noise.
        var hurtNoise = new Noise(88u);
        float hurtPhase = 0f;
        AddClip("hurt", 0.22f, t =>
        {
            hurtPhase += 2f * Mathf.PI * Mathf.Lerp(100f, 55f, t / 0.22f) / SampleRate;
            return Mathf.Sin(hurtPhase) * Mathf.Exp(-12f * t)
                   + 0.5f * hurtNoise.Next(0.25f) * Mathf.Exp(-16f * t);
        }, 0.85f);

        // Zone warning: two-tone alarm, soft edges.
        AddClip("zone", 0.56f, t =>
        {
            float freq = (t < 0.18f || t >= 0.36f) ? 660f : 880f;
            float env = Mathf.Min(1f, Mathf.Min(t, 0.56f - t) / 0.03f);
            return env * (Mathf.Sin(2f * Mathf.PI * freq * t)
                          + 0.2f * Mathf.Sin(4f * Mathf.PI * freq * t));
        }, 0.55f);

        // Heartbeat: lub-dub low thumps.
        AddClip("heartbeat", 0.5f, t =>
        {
            float v = 0f;
            foreach (float t0 in new[] { 0f, 0.18f })
            {
                float lt = t - t0;
                if (lt >= 0f)
                    v += (t0 == 0f ? 1f : 0.7f)
                         * Mathf.Sin(2f * Mathf.PI * 58f * lt) * Mathf.Exp(-18f * lt);
            }
            return v;
        }, 0.9f);

        // Reload: two mechanical clicks.
        var reloadNoise = new Noise(99u);
        AddClip("reload", 0.28f, t =>
        {
            float v = 0f;
            foreach (float t0 in new[] { 0f, 0.13f })
            {
                float lt = t - t0;
                if (lt >= 0f)
                    v += (reloadNoise.Next(0.8f)
                          + 0.4f * Mathf.Sin(2f * Mathf.PI * 1800f * lt))
                         * Mathf.Exp(-70f * lt);
            }
            return v;
        }, 0.6f);

        // Cover wall deploy: heavy thump + scrape.
        var wallNoise = new Noise(111u);
        float wallPhase = 0f;
        AddClip("wall", 0.35f, t =>
        {
            wallPhase += 2f * Mathf.PI * Mathf.Lerp(90f, 45f, t / 0.35f) / SampleRate;
            return Mathf.Sin(wallPhase) * Mathf.Exp(-10f * t)
                   + 0.6f * wallNoise.Next(0.2f) * Mathf.Exp(-8f * t);
        }, 0.9f);
    }

    void GunClip(string name, float duration, float noiseDecay, float lpCoeff,
                 float thumpFrom, float thumpTo, float thumpAmp, uint seed)
    {
        var noise = new Noise(seed);
        float phase = 0f;
        AddClip(name, duration, t =>
        {
            float freq = Mathf.Lerp(thumpFrom, thumpTo, Mathf.Min(1f, t / (duration * 0.6f)));
            phase += 2f * Mathf.PI * freq / SampleRate;
            float crack = noise.Next(lpCoeff) * Mathf.Exp(-noiseDecay * t);
            float thump = thumpAmp * Mathf.Sin(phase) * Mathf.Exp(-9f * t);
            return crack + thump;
        }, 0.92f);
    }
}
