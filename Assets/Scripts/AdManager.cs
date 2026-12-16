// N Zone — AdManager.cs
// Unity Ads (com.unity.ads 4.17.0): BANNER + REWARDED only.
// No interstitial, ever (Neang's rule: no forced ads).
//
// *** GAME ID NOT SET YET ***
// N Zone has no Unity Cloud project / Game ID yet. When the
// dashboard project exists, paste its Android Game ID into
// GAME_ID_ANDROID below (and create placements named exactly
// "Rewarded_Android" and "Banner_Android" — if the dashboard
// auto-adds a "BP_" prefix, update the two placement constants
// to match). Do NOT reuse the Tien Len Game IDs.
//
// While GAME_ID_ANDROID is empty the SDK is never initialised
// and ShowRewarded returns false, so MenuUI falls back to the
// clearly-labelled simulated test ad and the game works fully.
// Once the ID is filled, real (test-mode) rewarded ads replace
// the simulation for coin/gem rewards and the banner shows at
// the bottom of the lobby (hidden in match / panels).
//
// TestMode is ON: only test ads, no earnings. Set to false
// before publishing for real paid ads.
using System;
using UnityEngine;
#if UNITY_ANDROID || UNITY_IOS
using UnityEngine.Advertisements;
#endif

public class AdManager : MonoBehaviour
#if UNITY_ANDROID || UNITY_IOS
    , IUnityAdsInitializationListener, IUnityAdsLoadListener,
      IUnityAdsShowListener
#endif
{
    public static AdManager Instance { get; private set; }

    // ============================================================
    // TODO (dashboard): paste the N Zone Android Game ID here.
    // Empty = simulated test ads only (current state).
    // ============================================================
    public const string GAME_ID_ANDROID = "800535026";
    public const string GAME_ID_IOS = "";

    // Placement IDs (create these in the dashboard).
    public const string RewardedPlacement = "BP_Rewarded_Android";
    public const string BannerPlacement = "BP_Banner_Android";

    // TODO BEFORE PUBLISHING: set false for real paid ads.
    public const bool TestMode = true;

    public static bool HasGameId =>
        !string.IsNullOrEmpty(
#if UNITY_IOS
            GAME_ID_IOS
#else
            GAME_ID_ANDROID
#endif
        );

    // Diagnostics (screenshot-able state, plain ASCII).
    public string InitState { get; private set; } =
        HasGameId ? "not started" : "no game id (simulated)";
    public string BannerState { get; private set; } = "idle";
    public string LastError { get; private set; } = "";
    public bool RewardedReady => rewardedLoaded;
    public bool BannerAllowed { get; private set; }

    bool initializing;
    bool initialized;
    bool rewardedLoaded;
    bool rewardedLoading;
    bool bannerLoaded;
    bool bannerLoading;
    bool bannerShowing;
    Action<bool> pendingReward;
    float initStartedAt;
    int initAttempts;

    public static AdManager Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("AdManager");
        DontDestroyOnLoad(go);
        return go.AddComponent<AdManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Initialize();
    }

    public void Initialize()
    {
        if (!HasGameId || initialized || initializing) return;
#if UNITY_ANDROID || UNITY_IOS
        initializing = true;
        initAttempts++;
        initStartedAt = Time.realtimeSinceStartup;
        InitState = "initializing (try " + initAttempts + ")";
        try
        {
            Advertisement.Initialize(
#if UNITY_IOS
                GAME_ID_IOS,
#else
                GAME_ID_ANDROID,
#endif
                TestMode, this);
        }
        catch (Exception e)
        {
            initializing = false;
            InitState = "failed";
            LastError = e.Message;
            Debug.LogWarning("[Ads] init exception: " + e.Message);
        }
#else
        InitState = "editor (simulated)";
#endif
    }

    void Update()
    {
        // Init watchdog: if neither callback fires (seen on Tien
        // Len with a missing native library), retry with backoff
        // instead of staying dead for the whole session.
        if (initializing &&
            Time.realtimeSinceStartup - initStartedAt > 15f)
        {
            initializing = false;
            InitState = "failed (timeout)";
            Invoke(nameof(Initialize), initAttempts < 3 ? 5f : 60f);
        }
    }

    // ---- Rewarded -------------------------------------------------
    // Returns true if a real ad will show (reward via callback:
    // true = watched to completion, grant; false = skipped/failed,
    // no grant). Returns false when no Game ID / not ready, so the
    // caller can fall back to the simulated test ad.
    public bool ShowRewarded(Action<bool> onDone)
    {
        if (!HasGameId) return false;
#if UNITY_ANDROID || UNITY_IOS
        if (!initialized)
        {
            Initialize();
            return false;
        }
        if (rewardedLoaded)
        {
            pendingReward = onDone;
            rewardedLoaded = false;
            HideBanner();
            Advertisement.Show(RewardedPlacement, this);
            return true;
        }
        LoadRewarded();
        return false;
#else
        return false;
#endif
    }

    void LoadRewarded()
    {
        if (!initialized || rewardedLoaded || rewardedLoading) return;
#if UNITY_ANDROID || UNITY_IOS
        rewardedLoading = true;
        Advertisement.Load(RewardedPlacement, this);
#endif
    }

    // ---- Banner ---------------------------------------------------
    // MenuUI owns the screen decision: allowed only in the lobby
    // (no panel open), never in a match.
    public void SetBannerAllowed(bool allowed)
    {
        BannerAllowed = allowed;
        if (!HasGameId) return;
        if (allowed) ShowBanner();
        else HideBanner();
    }

    void ShowBanner()
    {
        if (!initialized || bannerShowing) return;
#if UNITY_ANDROID || UNITY_IOS
        if (bannerLoaded)
        {
            Advertisement.Banner.SetPosition(BannerPosition.BOTTOM_CENTER);
            Advertisement.Banner.Show(BannerPlacement);
            bannerShowing = true;
            BannerState = "shown";
        }
        else if (!bannerLoading)
        {
            // Position must be set before Load, otherwise the
            // SDK shows top-left (Neang phone 2026-12-16).
            // Bottom centre, in strip reserved below hero cards.
            Advertisement.Banner.SetPosition(
                BannerPosition.BOTTOM_CENTER);
            bannerLoading = true;
            BannerState = "loading";
            Advertisement.Banner.Load(BannerPlacement,
                new BannerLoadOptions
                {
                    loadCallback = OnBannerLoaded,
                    errorCallback = OnBannerError
                });
        }
#endif
    }

    public void HideBanner()
    {
#if UNITY_ANDROID || UNITY_IOS
        if (bannerShowing || bannerLoaded)
        {
            try { Advertisement.Banner.Hide(); } catch { }
        }
#endif
        bannerShowing = false;
        if (BannerState == "shown") BannerState = "hidden";
    }

#if UNITY_ANDROID || UNITY_IOS
    void OnBannerLoaded()
    {
        bannerLoading = false;
        bannerLoaded = true;
        BannerState = "loaded";
        if (BannerAllowed) ShowBanner();
    }

    void OnBannerError(string message)
    {
        bannerLoading = false;
        bannerLoaded = false;
        bannerShowing = false;
        BannerState = "error";
        LastError = message;
        // Destroy so a later load does not hit "banner already in use".
        try { Advertisement.Banner.Hide(true); } catch { }
        if (BannerAllowed) Invoke(nameof(ShowBanner), 30f);
    }

    // ---- SDK callbacks -------------------------------------------
    public void OnInitializationComplete()
    {
        initializing = false;
        initialized = true;
        InitState = "initialized" + (TestMode ? " (test mode)" : "");
        Debug.Log("[Ads] initialized, SDK " + Advertisement.version);
        LoadRewarded();
        if (BannerAllowed) ShowBanner();
    }

    public void OnInitializationFailed(
        UnityAdsInitializationError error, string message)
    {
        initializing = false;
        InitState = "failed";
        LastError = error + ": " + message;
        Debug.LogWarning("[Ads] init failed: " + LastError);
        Invoke(nameof(Initialize), initAttempts < 3 ? 10f : 60f);
    }

    public void OnUnityAdsAdLoaded(string placementId)
    {
        if (placementId != RewardedPlacement) return;
        rewardedLoading = false;
        rewardedLoaded = true;
    }

    public void OnUnityAdsFailedToLoad(string placementId,
        UnityAdsLoadError error, string message)
    {
        if (placementId != RewardedPlacement) return;
        rewardedLoading = false;
        rewardedLoaded = false;
        LastError = error + ": " + message;
        Debug.LogWarning("[Ads] rewarded load failed: " + LastError);
        Invoke(nameof(LoadRewarded), 30f);
    }

    public void OnUnityAdsShowFailure(string placementId,
        UnityAdsShowError error, string message)
    {
        LastError = error + ": " + message;
        Debug.LogWarning("[Ads] show failed: " + LastError);
        FinishRewarded(false);
    }

    public void OnUnityAdsShowStart(string placementId) { }
    public void OnUnityAdsShowClick(string placementId) { }

    public void OnUnityAdsShowComplete(string placementId,
        UnityAdsShowCompletionState state)
    {
        FinishRewarded(state == UnityAdsShowCompletionState.COMPLETED);
    }

    void FinishRewarded(bool rewarded)
    {
        var cb = pendingReward;
        pendingReward = null;
        LoadRewarded();
        if (BannerAllowed) ShowBanner();
        cb?.Invoke(rewarded);
    }
#endif
}
