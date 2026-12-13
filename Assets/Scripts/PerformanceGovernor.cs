using UnityEngine;

// N Zone v1.2.0 — adaptive performance governor (secret research: dynamic resolution).
//
// Purpose: keep the match playable on weak phones (target device class:
// Vivo Y21 / Helio P35 / PowerVR GE8320 / 4 GB) by stepping the render
// resolution down when frame rate is sustained-low, and back up when there
// is clear headroom. Fragment shading is the bottleneck on that GPU class,
// so render scale is the cheapest large win available without touching
// gameplay, assets, or draw calls.
//
// Behaviour contract:
//   * Self-creates after scene load; no scene or GameBootstrap wiring needed.
//   * Only adapts while GameManager.State == MatchState.Playing.
//   * 5 s warm-up grace after match start (loading / first-render shader
//     compile hitches must not trigger a downscale).
//   * Render-scale steps: 1.00 -> 0.90 -> 0.82 -> 0.75, never below 0.75,
//     one step at a time, >= 4 s cooldown between changes.
//   * Down: desired scale (see EvaluateScaleForFps) below current sustained
//     (2 s if fps < 42, 1.5 s if fps < 25, otherwise 4 s).
//   * Up: fps > 57 sustained 6 s. The gap between the down and up
//     thresholds is the hysteresis that prevents oscillation.
//   * Native resolution is restored in Menu / Victory / Defeat (and when
//     disabled), so menus and end screens always render at full res.
//     Paused keeps the current scale so resuming does not hitch.
//   * Resolution changes are applied ONLY on Android/iOS device builds.
//     In the Editor and Standalone test player this component is inert
//     (CurrentRenderScale stays 1.0), so screenshots and the play test are
//     unaffected. EvaluateForTest is a pure function and works everywhere.
//   * UI safety: MenuUI/HUD canvases use CanvasScaler.ScaleWithScreenSize,
//     so a resolution change rescales UI proportionally instead of
//     shrinking/growing it. Aspect ratio is preserved exactly (both axes
//     use the same factor), so no letterboxing or stretching occurs.
//   * No per-frame allocations; logs only on an actual scale change.
public class PerformanceGovernor : MonoBehaviour
{
    public static PerformanceGovernor Instance { get; private set; }

    // Steps from full resolution down to the floor. Index 0 = native.
    private static readonly float[] ScaleSteps = { 1.00f, 0.90f, 0.82f, 0.75f };

    private const float WarmUpSeconds = 5f;        // grace after match start
    private const float CooldownSeconds = 4f;      // min gap between changes
    private const float DownSustainSeconds = 4f;   // fps 42..55 wanting lower
    private const float DownFastSustainSeconds = 2f;   // fps < 42
    private const float DownPanicSustainSeconds = 1.5f; // fps < 25
    private const float UpSustainSeconds = 6f;     // fps > 57 wanting higher
    private const float UpFpsThreshold = 57f;
    private const int MinWidth = 640;              // dimension guards (landscape)
    private const int MinHeight = 360;

    private bool _enabled = true;
    private int _scaleIndex;                       // 0 = native resolution
    private int _nativeWidth;
    private int _nativeHeight;
    private float _emaFrameSeconds;                // 0 = no sample yet
    private float _matchStartTime = -1f;           // unscaled time Playing began
    private float _lastChangeTime = -100f;
    private float _downTimer;
    private float _upTimer;
    private MatchState _prevState = MatchState.Menu;
    private bool _hasPrevState;

    // Original quality values, captured once so nudges are fully reversible.
    private AnisotropicFiltering _origAniso;
    private float _origLodBias;
    private int _origParticleRaycastBudget;
    private bool _qualityCaptured;

    /// <summary>Current render scale: 1.0 = native, floor 0.75.</summary>
    public float CurrentRenderScale => ScaleSteps[_scaleIndex];

    /// <summary>Smoothed fps (EMA of unscaled frame time); 0 before sampling.</summary>
    public float CurrentFps => _emaFrameSeconds > 0f ? 1f / _emaFrameSeconds : 0f;

    /// <summary>Master switch set via SetEnabled. Default true.</summary>
    public bool IsAdaptationEnabled => _enabled;

    /// <summary>
    /// True only where resolution changes are actually applied
    /// (Android/iOS device builds). False in Editor/Standalone, where the
    /// governor deliberately does nothing so tests/screenshots are stable.
    /// </summary>
    public static bool IsPlatformSupported
    {
        get
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PerformanceGovernor");
        go.AddComponent<PerformanceGovernor>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Scene reload (Play Again) must never produce a second governor.
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        CaptureNativeResolution();
        CaptureQuality();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---- Pure scale mapping (test API) ------------------------------------
    // Documented thresholds, exact:
    //   fps >= 55        -> 1.00
    //   48 <= fps < 55   -> 0.90
    //   40 <= fps < 48   -> 0.82
    //   fps < 40         -> 0.75   (includes 0 / negative / NaN input)
    public static float EvaluateScaleForFps(float fps)
    {
        if (fps >= 55f) return 1.00f;
        if (fps >= 48f) return 0.90f;
        if (fps >= 40f) return 0.82f;
        return 0.75f;
    }

    /// <summary>
    /// Pure, deterministic target scale for a given fps. No state is read or
    /// changed, so PlayTest can assert e.g. EvaluateForTest(60) == 1.0 and
    /// EvaluateForTest(30) == 0.75 on any platform.
    /// </summary>
    public float EvaluateForTest(float fps) => EvaluateScaleForFps(fps);

    /// <summary>Enable/disable adaptation. Disabling restores native res.</summary>
    public void SetEnabled(bool value)
    {
        if (_enabled == value) return;
        _enabled = value;
        _downTimer = 0f;
        _upTimer = 0f;
        if (!_enabled)
        {
            ApplyScaleIndex(0);
        }
        else if (_hasPrevState && _prevState == MatchState.Playing)
        {
            // Re-enabled mid-match: take a fresh warm-up before adapting.
            _matchStartTime = Time.unscaledTime;
            _emaFrameSeconds = 0f;
        }
    }

    /// <summary>Back to native scale, enabled, timers/samples cleared.</summary>
    public void ResetForTest()
    {
        _enabled = true;
        _emaFrameSeconds = 0f;
        _downTimer = 0f;
        _upTimer = 0f;
        _matchStartTime = -1f;
        _lastChangeTime = -100f;
        ApplyScaleIndex(0);
    }

    // ---- Adaptation loop ---------------------------------------------------
    private void Update()
    {
        if (!IsPlatformSupported) return; // inert in Editor/Standalone tests

        GameManager gm = GameManager.Instance;
        MatchState state = gm != null ? gm.State : MatchState.Menu;

        if (!_hasPrevState || state != _prevState)
        {
            OnStateChanged(state);
            _prevState = state;
            _hasPrevState = true;
        }

        if (!_enabled || state != MatchState.Playing) return;

        float now = Time.unscaledTime;
        if (_matchStartTime < 0f) _matchStartTime = now;

        // Sample unscaled frame time (immune to timeScale / pause tricks).
        // Clamp so a single huge hitch cannot poison the EMA.
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.25f);
        if (now - _matchStartTime < WarmUpSeconds)
        {
            // Warm-up: discard samples entirely so loading/shader-compile
            // hitches never count toward a downscale.
            _emaFrameSeconds = 0f;
            _downTimer = 0f;
            _upTimer = 0f;
            return;
        }
        if (_emaFrameSeconds <= 0f)
        {
            _emaFrameSeconds = dt;
        }
        else
        {
            // Time-constant ~0.75 s EMA: responsive, but one bad frame
            // cannot move it much.
            float alpha = dt / (dt + 0.75f);
            _emaFrameSeconds += (dt - _emaFrameSeconds) * alpha;
        }

        if (now - _lastChangeTime < CooldownSeconds)
        {
            _downTimer = 0f;
            _upTimer = 0f;
            return;
        }

        float fps = CurrentFps;
        float desired = EvaluateScaleForFps(fps);
        float current = CurrentRenderScale;

        if (desired < current - 0.001f && _scaleIndex < ScaleSteps.Length - 1)
        {
            _upTimer = 0f;
            _downTimer += dt;
            float needed = fps < 25f ? DownPanicSustainSeconds
                         : fps < 42f ? DownFastSustainSeconds
                         : DownSustainSeconds;
            if (_downTimer >= needed)
            {
                _downTimer = 0f;
                ApplyScaleIndex(_scaleIndex + 1); // one step only
            }
        }
        else if (fps > UpFpsThreshold && desired > current + 0.001f && _scaleIndex > 0)
        {
            _downTimer = 0f;
            _upTimer += dt;
            if (_upTimer >= UpSustainSeconds)
            {
                _upTimer = 0f;
                ApplyScaleIndex(_scaleIndex - 1); // one step only
            }
        }
        else
        {
            _downTimer = 0f;
            _upTimer = 0f;
        }
    }

    private void OnStateChanged(MatchState state)
    {
        _downTimer = 0f;
        _upTimer = 0f;
        switch (state)
        {
            case MatchState.Playing:
                // Fresh match (or resume from pause keeps the original
                // start if we never left Playing->Paused->Playing quickly;
                // simplest safe choice: restart warm-up only when coming
                // from a non-pause state, handled by _matchStartTime reset
                // in Menu/end states below).
                if (_matchStartTime < 0f)
                {
                    _matchStartTime = Time.unscaledTime;
                    _emaFrameSeconds = 0f;
                }
                break;
            case MatchState.Paused:
                // Keep current scale; no restore, no adaptation.
                break;
            default: // Menu, Victory, Defeat
                _matchStartTime = -1f;
                _emaFrameSeconds = 0f;
                // If the display somehow reports a larger native size now
                // (orientation settled after launch), adopt it while we are
                // at full scale so the next match scales from true native.
                if (_scaleIndex == 0) CaptureNativeResolution(onlyIfLarger: true);
                ApplyScaleIndex(0); // menus/end screens at native res
                break;
        }
    }

    // ---- Applying scale + reversible quality nudges ------------------------
    private void ApplyScaleIndex(int index)
    {
        index = Mathf.Clamp(index, 0, ScaleSteps.Length - 1);
        if (index == _scaleIndex && _hasPrevState) return;
        _scaleIndex = index;
        _lastChangeTime = Time.unscaledTime;

        if (!IsPlatformSupported) return; // logical state only in tests

        float scale = ScaleSteps[_scaleIndex];
        int w = Mathf.RoundToInt(_nativeWidth * scale);
        int h = Mathf.RoundToInt(_nativeHeight * scale);
        // Minimum-dimension guard, preserving aspect: if either axis would
        // fall below the floor, grow both by the same factor.
        if (w < MinWidth || h < MinHeight)
        {
            float grow = Mathf.Max((float)MinWidth / Mathf.Max(1, w),
                                   (float)MinHeight / Mathf.Max(1, h));
            w = Mathf.RoundToInt(w * grow);
            h = Mathf.RoundToInt(h * grow);
        }
        w = Mathf.Max(2, w & ~1); // even dimensions (GPU-friendly)
        h = Mathf.Max(2, h & ~1);

        if (Screen.width != w || Screen.height != h)
        {
            Screen.SetResolution(w, h, true);
        }
        ApplyQualityNudges(scale);
        Debug.Log("[PerformanceGovernor] render scale " + scale.ToString("0.00")
                  + " -> " + w + "x" + h + " (native " + _nativeWidth + "x"
                  + _nativeHeight + ", fps " + CurrentFps.ToString("0") + ")");
    }

    // Cheap, reversible nudges inside the existing Very Low profile.
    // Never enables shadows or AA. Restores originals at full scale.
    private void ApplyQualityNudges(float scale)
    {
        if (!_qualityCaptured) return;
        if (scale <= 0.82f)
        {
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.lodBias = Mathf.Min(_origLodBias, 0.7f);
            QualitySettings.particleRaycastBudget = Mathf.Min(_origParticleRaycastBudget, 64);
        }
        else if (scale < 1.0f)
        {
            QualitySettings.anisotropicFiltering = _origAniso;
            QualitySettings.lodBias = Mathf.Min(_origLodBias, 0.85f);
            QualitySettings.particleRaycastBudget = _origParticleRaycastBudget;
        }
        else
        {
            QualitySettings.anisotropicFiltering = _origAniso;
            QualitySettings.lodBias = _origLodBias;
            QualitySettings.particleRaycastBudget = _origParticleRaycastBudget;
        }
    }

    private void CaptureNativeResolution(bool onlyIfLarger = false)
    {
        int w = Screen.width;
        int h = Screen.height;
        if (w <= 0 || h <= 0)
        {
            Resolution r = Screen.currentResolution;
            w = r.width;
            h = r.height;
        }
        if (w <= 0 || h <= 0) return;
        // N Zone is landscape-only; if we captured before orientation
        // settled, normalise so width is the long axis.
        if (h > w) { int t = w; w = h; h = t; }
        if (onlyIfLarger && (long)w * h <= (long)_nativeWidth * _nativeHeight) return;
        _nativeWidth = w;
        _nativeHeight = h;
    }

    private void CaptureQuality()
    {
        _origAniso = QualitySettings.anisotropicFiltering;
        _origLodBias = QualitySettings.lodBias;
        _origParticleRaycastBudget = QualitySettings.particleRaycastBudget;
        _qualityCaptured = true;
    }
}
