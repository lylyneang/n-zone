// N Zone — NZoneAudio.cs
// Procedural spatial audio. EVERY clip is synthesized in code at
// runtime (AudioClip.Create + generated samples) — no audio files,
// no samples, no third-party sounds. Original to N Zone.
//
// v1.5.0 priority fix (Lyly, Vivo Y21: "when shooting I don't hear
// my own gun sound"): the old own-gunshot was already 2D, but the
// clips were peak-normalized with most energy in a 150->55 Hz sine
// thump a phone speaker barely reproduces, and the crack was
// low-passed noise with a fast decay — so perceived loudness was
// very low. Fixes: (1) gun clips re-synthesized around a broadband
// mid/high crack + transient + mechanical snap (the frequencies a
// phone speaker actually plays), body thump retained but no longer
// dominating the peak; (2) RMS/loudness-aware normalization with
// soft (tanh) compression instead of peak-only normalization;
// (3) own gunshots play on DEDICATED non-spatial sources at volume
// 1.0 / priority 0 that the shared pool can never steal;
// (4) sound defaults ON and a persisted near-zero volume (there is
// no volume slider in the UI, so it can only be stale/corrupt) is
// migrated back to full unless the player explicitly muted;
// (5) gun/reload/empty-click/hit/kill auto-start audio if the menu
// path somehow missed EnsureStarted, so a shot is never silent
// just because of start timing. Bot gunshots stay true 3D sources
// (logarithmic rolloff) so direction/distance are audible cues.
//
// Lifecycle: clips/pool build on EnsureStarted() from
// MenuUI.PressPlay (the Play tap); other Play* calls before that
// are ignored so the menu is silent. Clips are 22050 Hz mono and
// short (<= 0.75 s); fixed pools are reused, firing never
// allocates. Master volume + mute persist in PlayerPrefs and are
// applied through AudioListener.volume (re-applied every second
// alongside the listener check).
//
// Headless safety: with no audio device (Linux play test) clip
// creation and Play() are harmless no-ops; counters still increment
// so tests can verify the wiring. PlayedCount counts accepted Play*
// requests after start (including muted / distance-culled /
// throttled ones, which are intentionally silent). The gunshot
// diagnostics below count only shots actually routed to a source.
using System;
using System.Collections.Generic;
using UnityEngine;

public class NZoneAudio : MonoBehaviour
{
    const int SampleRate = 22050;
    const int PoolSize = 16;
    const int OwnGunSources = 4;      // dedicated, never pool-stolen
    const int FeedbackSources = 2;    // hit/kill/reload/empty-click
    const string VolumeKey = "nz_audio_volume";
    const string MutedKey = "nz_audio_muted";
    const string MusicVolumeKey = "nz_music_volume";
    // Below this, a persisted volume is treated as stale/corrupt
    // ONLY if the player never set it via the Settings slider
    // (v1.9.0 added a real slider; explicit choices are honoured).
    const float SuspiciousVolume = 0.25f;
    // Runtime floor so the game can never be near-silent unless the
    // player explicitly muted or set a low slider value.
    const float MinAudibleVolume = 0.35f;

    static NZoneAudio instance;
    static bool started;
    static bool prefsLoaded;
    static float volume = 1f;
    static float musicVolume = 0.6f;
    static bool volumeExplicit;
    static bool muted;

    // ---- test / status API ----
    public static bool IsStarted => started;
    public static int ClipCount => instance != null ? instance.clips.Count : 0;
    public static int SourceCount => instance != null
        ? instance.pool.Count + instance.ownGunPool.Count
          + instance.feedbackPool.Count : 0;
    public static int PlayedCount { get; private set; }
    public static string LastPlayedName { get; private set; } = "";
    public static bool IsMuted { get { LoadPrefs(); return muted; } }
    public static float Volume { get { LoadPrefs(); return volume; } }
    public static float MusicVolume
    {
        get { LoadPrefs(); return musicVolume; }
    }
    public static bool MusicPlaying =>
        instance != null && instance.musicSource != null &&
        instance.musicSource.isPlaying;

    // ---- v1.5.0 gunshot diagnostics (routed shots only) ----
    public static int OwnGunshotsPlayed { get; private set; }
    public static string LastOwnGunshotName { get; private set; } = "";
    public static float LastOwnGunshotVolume { get; private set; }
    public static float LastOwnGunshotSpatialBlend { get; private set; }
    public static int BotGunshotsPlayed { get; private set; }
    public static string LastBotGunshotName { get; private set; } = "";

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly List<AudioSource> pool = new List<AudioSource>();
    readonly List<AudioSource> ownGunPool = new List<AudioSource>();
    readonly List<AudioSource> feedbackPool = new List<AudioSource>();
    readonly float[] sourceStartedAt = new float[PoolSize];
    int ownGunCursor;
    int feedbackCursor;

    // Throttle timestamps (unscaled: pause freezes Time.time).
    float lastBotFootstepAt = -10f, lastHitAt = -10f, lastKillAt = -10f;
    float lastHurtAt = -10f, lastZoneAt = -10f, lastPickupAt = -10f;
    float lastStingerAt = -10f, lastHeartbeatAt = -10f;
    float lastEmptyClickAt = -10f;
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
            musicVolume = Mathf.Clamp01(
                PlayerPrefs.GetFloat(MusicVolumeKey, 0.6f));
            volumeExplicit =
                PlayerPrefs.GetInt("nz_audio_volume_set", 0) == 1;
            muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
            // Sound defaults ON: a near-zero stored volume with no
            // explicit mute and no slider choice would silently
            // mute the whole game (the reported bug's worst case).
            // Migrate it to full.
            if (!muted && !volumeExplicit && volume < SuspiciousVolume)
            {
                volume = 1f;
                try
                {
                    PlayerPrefs.SetFloat(VolumeKey, volume);
                    PlayerPrefs.Save();
                }
                catch { /* prefs are best-effort */ }
            }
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
        volumeExplicit = true;
        try
        {
            PlayerPrefs.SetFloat(VolumeKey, volume);
            PlayerPrefs.SetInt("nz_audio_volume_set", 1);
            PlayerPrefs.Save();
        }
        catch { /* prefs are best-effort */ }
        ApplyListenerVolume();
    }

    // v1.9.0: background music volume (Settings slider). The loop
    // itself is a gentle procedural pentatonic pluck pattern —
    // original, no licensed music — started with the audio system
    // and kept under the SFX so gunshots stay clear.
    public static void SetMusicVolume(float value)
    {
        LoadPrefs();
        musicVolume = Mathf.Clamp01(value);
        try
        {
            PlayerPrefs.SetFloat(MusicVolumeKey, musicVolume);
            PlayerPrefs.Save();
        }
        catch { /* prefs are best-effort */ }
        if (instance != null) instance.ApplyMusicVolume();
    }

    AudioSource musicSource;
    void ApplyMusicVolume()
    {
        if (musicSource != null)
            musicSource.volume = musicVolume * 0.5f;
    }

    void EnsureMusic()
    {
        try
        {
            if (musicSource == null)
            {
                musicSource = MakeSource("MusicSource", 200, 0f);
                musicSource.loop = true;
                musicSource.clip = BuildMusicLoop();
            }
            ApplyMusicVolume();
            if (!musicSource.isPlaying) musicSource.Play();
        }
        catch { /* music must never break the game */ }
    }

    // 16 s seamless loop: soft plucked pentatonic melody over a
    // warm pad, synthesised sample by sample (no audio assets).
    AudioClip BuildMusicLoop()
    {
        const float dur = 16f;
        int n = (int)(SampleRate * dur);
        var data = new float[n];
        // A minor pentatonic-ish original phrase (Hz), one note
        // per second with a gentle decay; pad = A2 + E3 sines.
        float[] notes = { 440f, 523.25f, 659.25f, 587.33f,
                          523.25f, 440f, 392f, 440f,
                          440f, 523.25f, 783.99f, 659.25f,
                          587.33f, 523.25f, 440f, 329.63f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            int step = Mathf.Min(notes.Length - 1, (int)t);
            float lt = t - step;
            float env = Mathf.Exp(-lt * 2.2f);
            float f = notes[step];
            float pluck = Mathf.Sin(2f * Mathf.PI * f * lt) * env +
                          0.4f * Mathf.Sin(4f * Mathf.PI * f * lt) *
                              Mathf.Exp(-lt * 4f);
            float pad = 0.35f * Mathf.Sin(2f * Mathf.PI * 110f * t) +
                        0.22f * Mathf.Sin(2f * Mathf.PI * 164.81f * t);
            // Crossfade the loop seam.
            float seam = Mathf.Min(1f, Mathf.Min(t, dur - t) / 0.25f);
            data[i] = (pluck * 0.30f + pad * 0.16f) * seam;
        }
        var clip = AudioClip.Create("nzone_music", n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static void ApplyListenerVolume()
    {
        try
        {
            AudioListener.volume = muted
                ? 0f
                : volumeExplicit ? volume
                : Mathf.Max(volume, MinAudibleVolume);
        }
        catch { /* no audio device: stay silent, never throw */ }
    }

    // Called from MenuUI.PressPlay. Idempotent; also re-ensures the
    // AudioListener (scene reloads recreate the camera without one)
    // and rebuilds clips/pool if an earlier attempt half-failed.
    public static void EnsureStarted()
    {
        LoadPrefs();
        try
        {
            if (instance == null)
            {
                var go = new GameObject("NZoneAudio");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<NZoneAudio>();
            }
            if (instance.clips.Count == 0) instance.BuildClips();
            if (instance.pool.Count == 0) instance.BuildPool();
        }
        catch { /* audio must never break match start */ }
        started = instance != null;
        if (instance != null)
        {
            instance.EnsureListener();
            instance.EnsureMusic();
        }
        ApplyListenerVolume();
    }

    // A shot must never be silent because EnsureStarted timing was
    // missed: gun/feedback sounds start audio on demand. Building
    // ~21 short clips is a few ms, and this only runs if the menu
    // path did not already start audio.
    static void EnsureForGun()
    {
        if (!started || instance == null) EnsureStarted();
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

    AudioSource MakeSource(string sourceName, int priority,
                           float spatialBlend)
    {
        var go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        src.dopplerLevel = 0f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.priority = priority;
        src.spatialBlend = spatialBlend;
        src.panStereo = 0f;
        src.bypassEffects = true;
        src.bypassListenerEffects = true;
        src.bypassReverbZones = true;
        return src;
    }

    void BuildPool()
    {
        if (pool.Count > 0) return;
        for (int i = 0; i < PoolSize; i++)
            pool.Add(MakeSource("AudioSource" + i, 128, 1f));
        // Dedicated own-gun sources: 2D, priority 0 (highest), not
        // in the shared pool, so bot fire/footsteps can never steal
        // the player's own shot. Four so rapid AR/SMG shots overlap
        // instead of cutting each other off.
        for (int i = 0; i < OwnGunSources; i++)
            ownGunPool.Add(MakeSource("OwnGunSource" + i, 0, 0f));
        // Dedicated feedback sources for hit/kill/reload/empty-click
        // so hit feedback is never throttled/stolen away in a fight.
        for (int i = 0; i < FeedbackSources; i++)
            feedbackPool.Add(MakeSource("FeedbackSource" + i, 8, 0f));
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
        // Own-gun/feedback sources are not in this pool at all.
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

    // Shared-pool playback. Returns true when actually routed to a
    // source (headless Play() is a no-op but still counts as routed).
    bool Play(string clipName, Vector3 pos, float vol, float spatialBlend,
              float minDist, float maxDist, int priority, float pitch)
    {
        if (!clips.TryGetValue(clipName, out var clip) || clip == null) return false;
        try
        {
            var src = GrabSource(priority);
            if (src == null) return false;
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
            return true;
        }
        catch { return false; /* no audio device: silent no-op */ }
    }

    // Dedicated-source playback (own gun / feedback): non-spatial,
    // guaranteed routing — idle source preferred, otherwise the
    // oldest of its own small set is reused, never a pool source.
    bool PlayDedicated(List<AudioSource> sources, ref int cursor,
                       string clipName, float vol, float pitch)
    {
        if (sources.Count == 0) return false;
        if (!clips.TryGetValue(clipName, out var clip) || clip == null) return false;
        try
        {
            AudioSource src = null;
            for (int i = 0; i < sources.Count; i++)
            {
                var candidate = sources[(cursor + i) % sources.Count];
                if (!candidate.isPlaying) { src = candidate; break; }
            }
            if (src == null) src = sources[cursor % sources.Count];
            cursor++;
            src.Stop();
            src.clip = clip;
            src.volume = vol;
            src.pitch = pitch;
            src.spatialBlend = 0f;
            src.panStereo = 0f;
            src.Play();
            return true;
        }
        catch { return false; /* no audio device: silent no-op */ }
    }

    float ListenerDistance(Vector3 pos)
    {
        var cam = Camera.main;
        return cam != null ? Vector3.Distance(cam.transform.position, pos) : 0f;
    }

    // ---- public Play* API ----

    public static void PlayGunshot(WeaponType type, Vector3 origin, bool isPlayer)
    {
        EnsureForGun();
        string name = "gun_" + type.ToString().ToLowerInvariant();
        if (!Accept(name)) return;
        float maxDist = type == WeaponType.Sniper ? 160f
                      : type == WeaponType.DMR ? 150f
                      : type == WeaponType.LMG ? 130f
                      : type == WeaponType.Shotgun ||
                        type == WeaponType.Revolver ? 90f : 120f;
        float pitch = UnityEngine.Random.Range(0.985f, 1.015f);
        if (isPlayer)
        {
            // Own gun: dedicated 2D source, volume 1.0, priority 0.
            // Always full and clear on the phone speaker, whatever
            // the bots/footsteps are doing to the shared pool.
            if (instance.PlayDedicated(instance.ownGunPool,
                    ref instance.ownGunCursor, name, 1f, pitch))
            {
                OwnGunshotsPlayed++;
                LastOwnGunshotName = name;
                LastOwnGunshotVolume = 1f;
                LastOwnGunshotSpatialBlend = 0f;
            }
        }
        else
        {
            if (instance.ListenerDistance(origin) > maxDist + 20f) return; // inaudible
            // Bot gun: spatial/directional with distance rolloff.
            // minDistance 6 (was 4) so bot fire reads clearly
            // before rolloff, priority 64 so it beats footsteps.
            if (instance.Play(name, origin, 1f, 1f, 6f, maxDist, 64, pitch))
            {
                BotGunshotsPlayed++;
                LastBotGunshotName = name;
            }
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

    // Hit confirm: bright tick/thock, near-full 2D volume on a
    // dedicated source, throttle only 40 ms so AR/SMG hits are
    // never throttled away (fire intervals are longer than that).
    public static void PlayHit()
    {
        EnsureForGun();
        if (!Accept("hit")) return;
        if (Time.unscaledTime - instance.lastHitAt < 0.04f) return; // shotgun pellets
        instance.lastHitAt = Time.unscaledTime;
        float pitch = UnityEngine.Random.Range(0.98f, 1.04f);
        instance.PlayDedicated(instance.feedbackPool,
            ref instance.feedbackCursor, "hit", 0.95f, pitch);
    }

    // Kill confirm: strong two-note chime + thock, full volume.
    public static void PlayKill()
    {
        EnsureForGun();
        if (!Accept("kill")) return;
        if (Time.unscaledTime - instance.lastKillAt < 0.1f) return;
        instance.lastKillAt = Time.unscaledTime;
        instance.PlayDedicated(instance.feedbackPool,
            ref instance.feedbackCursor, "kill", 1f, 1f);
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

    // Reload: louder/clearer mechanical clicks, dedicated source.
    public static void PlayReload()
    {
        EnsureForGun();
        if (!Accept("reload")) return;
        instance.PlayDedicated(instance.feedbackPool,
            ref instance.feedbackCursor, "reload", 0.95f, 1f);
    }

    // Empty-mag dry click (weapon integration calls this when the
    // player tries to fire with 0 ammo). Throttled so holding the
    // fire button does not machine-gun the click.
    public static void PlayEmptyClick()
    {
        EnsureForGun();
        if (!Accept("empty_click")) return;
        if (Time.unscaledTime - instance.lastEmptyClickAt < 0.18f) return;
        instance.lastEmptyClickAt = Time.unscaledTime;
        instance.PlayDedicated(instance.feedbackPool,
            ref instance.feedbackCursor, "empty_click", 0.9f, 1f);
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
    // unscaled time so it also works while timeScale is 0. The 1 s
    // listener check also re-applies listener volume, so a scene
    // reload or another system touching AudioListener.volume can
    // never leave the game silent.
    void Update()
    {
        if (!started) return;
        if (Time.unscaledTime >= listenerCheckAt)
        {
            listenerCheckAt = Time.unscaledTime + 1f;
            EnsureListener();
            ApplyListenerVolume();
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
        public float NextRaw()
        {
            s = s * 1664525u + 1013904223u;
            return ((s >> 9) & 0x7FFFFF) / 4194304f - 1f;
        }
        public float Next(float coeff)
        {
            float x = NextRaw();
            lp += coeff * (x - lp);
            return lp;
        }
    }

    // peak: final peak ceiling. targetRms > 0 switches from
    // peak-only normalization (quiet on a phone: one transient
    // sets the level, everything else sits far below) to
    // loudness-aware normalization: scale so the RMS of the first
    // 160 ms hits targetRms, soft-compress with tanh (smooth, no
    // harsh clipping), then peak-normalize to the ceiling.
    void AddClip(string name, float duration, Func<float, float> sample,
                 float peak, float targetRms = 0f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        for (int i = 0; i < n; i++)
            data[i] = sample(i / (float)SampleRate);

        if (targetRms > 0f)
        {
            int active = Mathf.Min(n, Mathf.RoundToInt(0.16f * SampleRate));
            double sumSq = 0.0;
            for (int i = 0; i < active; i++)
                sumSq += (double)data[i] * data[i];
            float rms = Mathf.Sqrt((float)(sumSq / Mathf.Max(1, active)));
            float scale = targetRms / Mathf.Max(rms, 0.0001f);
            for (int i = 0; i < n; i++)
                data[i] = (float)Math.Tanh(1.35f * scale * data[i]);
        }

        float max = 0f;
        for (int i = 0; i < n; i++)
            max = Mathf.Max(max, Mathf.Abs(data[i]));
        float peakScale = max > 0.0001f ? peak / max : 0f;
        int fade = Mathf.Min(n, SampleRate / 200); // 5 ms tail, no clicks
        for (int i = 0; i < n; i++)
        {
            float v = data[i] * peakScale;
            if (i < 12) v *= i / 12f; // 0.5 ms attack ramp, no pop
            if (i >= n - fade) v *= (n - i) / (float)fade;
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        clips[name] = clip;
    }

    // Sine notes with a soft harmonic; notes = (freq, start, length).
    void AddNotes(string name, float duration, float peak, float targetRms,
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
        }, peak, targetRms);
    }

    void BuildClips()
    {
        // Gunshots: broadband crack (band-passed + high-passed
        // noise, where a phone speaker is loud) + first-3ms
        // transient + mechanical snap ping + pitch-dropping body
        // thump with an audible harmonic. Per-weapon character via
        // decay / brightness / body / snap / tail / echo.
        //        name            dur   decay bright bodyFrom bodyTo bodyAmp snap  snapAmp tail echo seed
        GunClip("gun_pistol",   0.30f, 20f, 0.55f, 175f, 72f, 0.38f, 2400f, 0.22f, 0.35f, 0f,    11u);
        GunClip("gun_ar",       0.24f, 18f, 0.50f, 165f, 66f, 0.40f, 2100f, 0.20f, 0.35f, 0f,    22u);
        GunClip("gun_smg",      0.18f, 25f, 0.75f, 190f, 82f, 0.30f, 2850f, 0.26f, 0.25f, 0f,    33u);
        GunClip("gun_shotgun",  0.55f, 11f, 0.35f, 132f, 50f, 0.55f, 1500f, 0.18f, 0.70f, 0.18f, 44u);
        GunClip("gun_sniper",   0.75f, 8f,  0.45f, 152f, 44f, 0.55f, 1800f, 0.20f, 0.80f, 0.32f, 55u);
        GunClip("gun_ranger",   0.32f, 15f, 0.42f, 148f, 56f, 0.48f, 1950f, 0.20f, 0.50f, 0.10f, 66u);
        GunClip("gun_carbine",  0.21f, 22f, 0.62f, 178f, 74f, 0.34f, 2550f, 0.24f, 0.30f, 0f,    77u);
        GunClip("gun_lmg",      0.28f, 14f, 0.40f, 140f, 54f, 0.50f, 1750f, 0.18f, 0.55f, 0.08f, 88u);
        GunClip("gun_dmr",      0.55f, 10f, 0.48f, 156f, 46f, 0.52f, 2050f, 0.20f, 0.70f, 0.24f, 99u);
        GunClip("gun_revolver", 0.44f, 13f, 0.52f, 160f, 58f, 0.50f, 2250f, 0.24f, 0.55f, 0.12f, 111u);

        // Footstep: soft low thud.
        var stepNoise = new Noise(66u);
        AddClip("footstep", 0.13f, t =>
            stepNoise.Next(0.18f) * Mathf.Exp(-25f * t)
            + 0.5f * Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-30f * t), 0.5f);

        AddNotes("pickup", 0.24f, 0.6f, 0f, (880f, 0f, 0.10f), (1318f, 0.08f, 0.14f));
        // Kill: strong confirm — rising notes over a low thock,
        // loudness-normalized so it cuts through gunfire.
        AddNotes("kill", 0.30f, 0.97f, 0.34f,
            (988f, 0f, 0.10f), (1480f, 0.07f, 0.14f), (1976f, 0.14f, 0.16f));
        AddNotes("win", 0.95f, 0.85f, 0f,
            (523f, 0f, 0.18f), (659f, 0.13f, 0.18f),
            (784f, 0.26f, 0.18f), (1047f, 0.39f, 0.45f));
        AddNotes("lose", 1.05f, 0.85f, 0f,
            (392f, 0f, 0.22f), (330f, 0.18f, 0.22f),
            (262f, 0.36f, 0.22f), (196f, 0.54f, 0.45f));

        // Hit tick: bright crackle + 2.4 kHz ping + 320 Hz thock —
        // unmistakable over own gunfire on a phone speaker.
        var hitNoise = new Noise(77u);
        float hitLp = 0f, hitPhase = 0f;
        AddClip("hit", 0.10f, t =>
        {
            float white = hitNoise.NextRaw();
            hitLp += 0.45f * (white - hitLp);
            hitPhase += 2f * Mathf.PI
                * Mathf.Lerp(340f, 190f, t / 0.10f) / SampleRate;
            return (white - hitLp) * 0.9f * Mathf.Exp(-55f * t)
                   + 0.55f * Mathf.Sin(2f * Mathf.PI * 2400f * t)
                     * Mathf.Exp(-70f * t)
                   + 0.55f * Mathf.Sin(hitPhase) * Mathf.Exp(-45f * t);
        }, 0.97f, 0.34f);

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

        // Reload: three mechanical clicks (mag out / mag in /
        // charge), bright and loudness-normalized.
        var reloadNoise = new Noise(99u);
        float reloadLp = 0f;
        AddClip("reload", 0.44f, t =>
        {
            float white = reloadNoise.NextRaw();
            reloadLp += 0.40f * (white - reloadLp);
            float hp = white - reloadLp;
            float v = 0f;
            foreach (var (t0, ping, amp) in new[]
                     { (0f, 1500f, 0.8f), (0.16f, 1900f, 1f), (0.32f, 2300f, 0.9f) })
            {
                float lt = t - t0;
                if (lt >= 0f)
                    v += amp * (hp * 0.9f
                         + 0.45f * Mathf.Sin(2f * Mathf.PI * ping * lt)
                         + 0.35f * Mathf.Sin(2f * Mathf.PI * 420f * lt))
                         * Mathf.Exp(-60f * lt);
            }
            return v;
        }, 0.95f, 0.30f);

        // Empty-mag dry click: single bright mechanical click.
        var emptyNoise = new Noise(121u);
        float emptyLp = 0f;
        AddClip("empty_click", 0.10f, t =>
        {
            float white = emptyNoise.NextRaw();
            emptyLp += 0.40f * (white - emptyLp);
            return (white - emptyLp) * 1.0f * Mathf.Exp(-80f * t)
                   + 0.5f * Mathf.Sin(2f * Mathf.PI * 2600f * t)
                     * Mathf.Exp(-90f * t)
                   + 0.4f * Mathf.Sin(2f * Mathf.PI * 430f * t)
                     * Mathf.Exp(-70f * t);
        }, 0.92f, 0.28f);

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

    // One gunshot clip. The crack is band-passed noise
    // (lpFast - lpSlow, roughly 350 Hz-2 kHz) plus high-passed
    // noise above ~2 kHz, scaled by brightness — the band a Vivo
    // Y21 speaker reproduces — instead of the old low-passed
    // rumble. Body thump keeps weight (with a 2x harmonic so some
    // of it is audible on the phone) but at reduced amplitude so
    // it no longer eats the peak. Loudness normalization in
    // AddClip (targetRms 0.40, tanh soft compression, peak 0.98)
    // makes every weapon read at full, clear volume.
    void GunClip(string name, float duration, float crackDecay,
                 float brightness, float bodyFrom, float bodyTo,
                 float bodyAmp, float snapFreq, float snapAmp,
                 float tailAmp, float echoAmp, uint seed)
    {
        var noise = new Noise(seed);
        float lpFast = 0f, lpSlow = 0f, phase = 0f;
        const float echoDelay = 0.09f;
        AddClip(name, duration, t =>
        {
            float white = noise.NextRaw();
            lpFast += 0.55f * (white - lpFast);
            lpSlow += 0.10f * (white - lpSlow);
            float band = (lpFast - lpSlow) * 2.2f;
            float high = (white - lpFast) * 1.1f;
            float crack = band * (1f - brightness * 0.4f)
                          + high * (0.55f + brightness);
            float attack = Mathf.Min(1f, t / 0.0007f);
            float v = crack * Mathf.Exp(-crackDecay * t) * attack
                      // first-3ms transient: the "bang" edge
                      + white * 0.9f * Mathf.Exp(-700f * t) * attack
                      // low tail rumble (shotgun/sniper body)
                      + lpSlow * 2.0f * tailAmp
                        * Mathf.Exp(-crackDecay * 0.35f * t);
            // distant echo crack for heavy weapons
            if (echoAmp > 0f && t > echoDelay)
                v += crack * 0.6f * echoAmp
                     * Mathf.Exp(-crackDecay * 0.8f * (t - echoDelay));
            float freq = Mathf.Lerp(bodyFrom, bodyTo,
                Mathf.Min(1f, t / (duration * 0.6f)));
            phase += 2f * Mathf.PI * freq / SampleRate;
            v += bodyAmp * Mathf.Sin(phase) * Mathf.Exp(-10f * t)
                 + 0.45f * bodyAmp * Mathf.Sin(2f * phase)
                   * Mathf.Exp(-16f * t)
                 + snapAmp * Mathf.Sin(2f * Mathf.PI * snapFreq * t)
                   * Mathf.Exp(-140f * t);
            return v;
        }, 0.98f, 0.40f);
    }
}
