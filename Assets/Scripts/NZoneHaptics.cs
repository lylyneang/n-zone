// N Zone — NZoneHaptics.cs
// Timed vibration patterns for shoot / hit / kill / hurt / zone /
// pickup feedback. Purely cosmetic: never affects gameplay, and
// every path is try/catch-guarded so Editor, Linux headless and
// phones without a vibrator are silent no-ops.
//
// Android: VibrationEffect.createWaveform (API 26+) via
// AndroidJavaObject, falling back to the legacy vibrate(long[], -1)
// and finally Handheld.Vibrate(). Referencing Handheld.Vibrate()
// makes Unity add the VIBRATE permission to the manifest.
// Toggle persists in PlayerPrefs (nz_haptics_enabled, default on).
// CallCount/LastPatternName count API calls (even when disabled or
// throttled) so the play test can verify wiring headlessly.
using UnityEngine;

public static class NZoneHaptics
{
    const string EnabledKey = "nz_haptics_enabled";

    static bool prefsLoaded;
    static bool enabled = true;
    static float lastShootAt = -10f, lastHitAt = -10f, lastHurtAt = -10f;
    static float lastGenericAt = -10f;

    public static bool IsEnabled { get { LoadPrefs(); return enabled; } }
    public static int CallCount { get; private set; }
    public static string LastPatternName { get; private set; } = "";

    static void LoadPrefs()
    {
        if (prefsLoaded) return;
        prefsLoaded = true;
        try { enabled = PlayerPrefs.GetInt(EnabledKey, 1) != 0; }
        catch { enabled = true; }
    }

    public static void SetEnabled(bool value)
    {
        LoadPrefs();
        enabled = value;
        try { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
        catch { /* prefs are best-effort */ }
    }

    // Weak tick for normal guns, throttled so SMG full-auto does not
    // buzz constantly; sniper gets a stronger double thump.
    public static void Shoot(bool sniper)
    {
        if (sniper)
            Fire("shoot_sniper", new long[] { 0, 45, 30, 30 },
                 new int[] { 0, 220, 0, 120 }, ref lastShootAt, 0.09f);
        else
            Fire("shoot", new long[] { 0, 18 },
                 new int[] { 0, 90 }, ref lastShootAt, 0.09f);
    }

    public static void Hit() =>
        Fire("hit", new long[] { 0, 15 }, new int[] { 0, 70 },
             ref lastHitAt, 0.06f);

    public static void Kill() =>
        Fire("kill", new long[] { 0, 25, 40, 35 },
             new int[] { 0, 160, 0, 200 }, ref lastGenericAt, 0.1f);

    public static void Hurt() =>
        Fire("hurt", new long[] { 0, 60 }, new int[] { 0, 200 },
             ref lastHurtAt, 0.25f);

    public static void ZonePulse() =>
        Fire("zone", new long[] { 0, 40, 60, 40 },
             new int[] { 0, 120, 0, 120 }, ref lastGenericAt, 0.3f);

    public static void Pickup() =>
        Fire("pickup", new long[] { 0, 20, 30, 20 },
             new int[] { 0, 100, 0, 140 }, ref lastGenericAt, 0.1f);

    // Slow gentle double pulse, driven by NZoneAudio's low-HP monitor.
    public static void PulseLowHp() =>
        Fire("lowhp", new long[] { 0, 35, 80, 35 },
             new int[] { 0, 90, 0, 70 }, ref lastGenericAt, 0.5f);

    static void Fire(string name, long[] timings, int[] amplitudes,
                     ref float lastAt, float minInterval)
    {
        CallCount++;
        LastPatternName = name;
        LoadPrefs();
        if (!enabled) return;
        float now = Time.unscaledTime;
        if (now - lastAt < minInterval) return;
        lastAt = now;
        Vibrate(timings, amplitudes);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject vibrator;
    static int sdkInt = -1;

    static AndroidJavaObject GetVibrator()
    {
        if (vibrator != null) return vibrator;
        using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
        {
            vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
        }
        if (sdkInt < 0)
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                sdkInt = version.GetStatic<int>("SDK_INT");
        }
        return vibrator;
    }
#endif

    static void Vibrate(long[] timings, int[] amplitudes)
    {
        try
        {
            if (Application.platform != RuntimePlatform.Android) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            var v = GetVibrator();
            if (v == null) { Handheld.Vibrate(); return; }
            if (sdkInt >= 26)
            {
                using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var effect = effectClass.CallStatic<AndroidJavaObject>(
                           "createWaveform", timings, amplitudes, -1))
                {
                    v.Call("vibrate", effect);
                }
            }
            else
            {
                v.Call("vibrate", timings, -1);
            }
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
        catch
        {
            // Pattern path failed: one plain buzz, still guarded.
            try
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                if (Application.platform == RuntimePlatform.Android ||
                    Application.platform == RuntimePlatform.IPhonePlayer)
                    Handheld.Vibrate();
#endif
            }
            catch { /* no vibrator: stay silent */ }
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator = null; // force re-acquire next time
#endif
        }
    }
}
