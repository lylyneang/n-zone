// N Zone — AntiCheat.cs
// Hacker protection system / ប្រព័ន្ធការពារ hacker សម្រាប់ N Zone.
// Original code for N Zone only.
//
// WHAT THIS DOES (v1 — solo vs bots, no server yet):
// Client-side checks that watch the local player for impossible behaviour:
//   - Speed hack / teleport (movement faster than any legit speed)
//   - Aimbot-style snap aiming (inhuman instant turns followed by a hit)
//   - Impossible accuracy over many shots
//   - Fire-rate and ammo tampering (shooting faster than the weapon allows,
//     negative or over-full magazines)
//   - HP tampering (health rising without a heal, health above maximum)
//   - Time-scale tampering (game speed changed to move/shoot faster)
//   - App integrity (tampered APK check + rooted-device warning only)
// Suspicion is scored, not decided by one event: warn -> kick from the
// match -> temporary local ban. Players can also be reported with
// ReportPlayer() (see below).
//
// SERVER-AUTHORITATIVE DESIGN — READ THIS BEFORE MULTIPLAYER:
// These checks run on the player's own device, so a skilled hacker CAN
// bypass or disable them. They are a tripwire, not a wall. Real protection
// needs a server: when real multiplayer is added, the server must be the
// ONLY authority — it must validate every shot (position, aim, fire rate,
// ammo, damage), every movement step (speed, teleport), every HP change
// and every loot pickup, and never trust values sent by the client.
// This script is written so the same rules can move server-side later:
// ValidateMovement / ValidateShot / ValidateDamage / ValidateHeal take the
// same inputs a server would check. See README.md "Anti-cheat" section.
using System.Collections.Generic;
using UnityEngine;

public enum CheatType
{
    None,
    SpeedHack,          // moving faster than the fastest legit speed
    Teleport,           // impossible jump in position in one frame
    AimbotSnap,         // inhuman instant turn followed immediately by a hit
    ImpossibleAccuracy, // hit rate no human can sustain over many shots
    FireRate,           // shots faster than the weapon's fire rate allows
    AmmoTamper,         // negative ammo or more ammo than the magazine holds
    HealthTamper,       // HP above max, or HP rising with no heal event
    TimeScale,          // Time.timeScale changed during play
    Integrity           // tampered install (Application.genuine == false)
}

public enum AntiCheatAction { None, Warn, Kick, TempBan }

public class AntiCheat : MonoBehaviour
{
    public static AntiCheat Instance { get; private set; }

    // Fired when a cheat is confirmed (HUD / GameManager can subscribe).
    // Khmer/English message is supplied by the caller via Localization.
    public System.Action<CheatType, AntiCheatAction, string> onCheatDetected;

    [Header("Tuning — legit limits, with tolerance for lag / frame spikes")]
    public float maxLegitSpeed = 12f;      // sprint is 9 m/s; 12 leaves margin
    public float teleportDistance = 50f;   // metres in a single frame = impossible
    public float snapAngleDegrees = 100f;  // turn in one frame no human makes
    public float snapHitWindow = 0.15f;    // hit landing just after a snap
    public int snapHitsToFlag = 3;         // snap-hits in 30 s before flagging
    public int accuracyMinShots = 30;      // need this many shots before judging
    public float impossibleHitRate = 0.95f;// 95%+ hits over 30+ shots = not human
    public int warnScore = 10;
    public int kickScore = 25;
    public int tempBanScore = 50;
    public int tempBanHours = 24;

    [Header("Points added per confirmed violation")]
    public int speedHackPoints = 10;
    public int teleportPoints = 15;
    public int aimbotPoints = 8;
    public int accuracyPoints = 15;
    public int fireRatePoints = 10;
    public int ammoPoints = 10;
    public int healthPoints = 15;
    public int timeScalePoints = 10;
    public int integrityPoints = 20;

    // Score per cheat type, and total suspicion score for the local player.
    public int TotalScore { get; private set; }
    public IReadOnlyDictionary<CheatType, int> Scores => scores;
    readonly Dictionary<CheatType, int> scores = new Dictionary<CheatType, int>();

    // Local report / ban lists (v1: on this device only. Multiplayer: the
    // server must own these lists — a client-side list cannot ban anyone else).
    public List<string> ReportedPlayers { get; private set; } = new List<string>();
    public List<string> FlaggedPlayers { get; private set; } = new List<string>();

    // ---- Movement tracking ----
    Transform player;
    PlayerController playerController;
    WeaponSystem playerWeapon;
    Health playerHealth;
    Vector3 lastPosition;
    float lastYaw;
    bool haveLastPosition;
    int fastFrames;
    float lastSnapTime = -100f;
    int snapHitsInWindow;
    float snapWindowStart;

    // ---- Shot tracking ----
    int shotsFired;
    int shotsHit;
    float lastShotTime = -100f;
    float lastHitShotTime = -100f;
    WeaponType lastShotWeapon;
    readonly List<float> recentShotTimes = new List<float>();

    // ---- Health tracking ----
    int lastKnownHealth = -1;
    bool healRegistered;
    float lastHealthPoll;

    bool integrityChecked;
    bool kickIssued;
    bool banIssued;

    void Awake()
    {
        // Singleton: GameManager also adds this component if the scene lacks
        // it, so a duplicate must destroy itself instead of double-scoring.
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
            playerWeapon = playerObj.GetComponentInChildren<WeaponSystem>();
            playerHealth = playerObj.GetComponent<Health>();
            if (playerHealth != null) lastKnownHealth = playerHealth.CurrentHealth;
            lastPosition = player.position;
            lastYaw = player.eulerAngles.y;
            haveLastPosition = true;
        }
        CheckIntegrity();
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing)
            return;
        if (player == null) return;

        CheckTimeScale();
        CheckMovement();
        CheckAim();
        CheckAmmo();
        CheckHealth();
    }

    // ================= Movement: speed hack + teleport =================
    // Server version of this rule: the server replays the client's claimed
    // positions and rejects any step faster than maxLegitSpeed.
    public bool ValidateMovement(Vector3 from, Vector3 to, float deltaTime)
    {
        if (deltaTime <= 0f) return true;
        float distance = Vector3.Distance(
            new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));
        if (distance > teleportDistance) return false; // one-frame teleport
        return distance / deltaTime <= maxLegitSpeed;
    }

    void CheckMovement()
    {
        if (!haveLastPosition) { lastPosition = player.position; haveLastPosition = true; return; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 delta = player.position - lastPosition;
        float flatDistance = new Vector2(delta.x, delta.z).magnitude;
        lastPosition = player.position;

        // Teleport: an impossible jump in a single frame.
        if (flatDistance > teleportDistance)
        {
            AddViolation(CheatType.Teleport, teleportPoints,
                "Impossible position jump (" + flatDistance.ToString("0") + " m in one frame).");
            return;
        }

        // Speed hack: sustained movement above the fastest legit speed.
        // One fast frame can be a physics push or a frame spike, so only
        // flag after several consecutive fast frames.
        float speed = flatDistance / dt;
        float cap = playerController != null &&
            playerController.DrivingVehicle != null
            ? 30f : maxLegitSpeed; // bike max 23, car 18
        if (speed > cap)
        {
            if (++fastFrames >= 10)
            {
                fastFrames = 0;
                AddViolation(CheatType.SpeedHack, speedHackPoints,
                    "Movement speed " + speed.ToString("0.0") + " m/s exceeds the " +
                    maxLegitSpeed.ToString("0") + " m/s limit.");
            }
        }
        else fastFrames = 0;
    }

    // ================= Aim: snap-aim + impossible accuracy =================
    void CheckAim()
    {
        float yaw = player.eulerAngles.y;
        float turn = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
        lastYaw = yaw;
        // A snap is an inhuman instant turn. It only counts as aimbot evidence
        // if a hit lands almost immediately afterwards (see NotifyShotHit).
        if (turn > snapAngleDegrees) lastSnapTime = Time.time;
    }

    public void NotifyShotHit()
    {
        // Shotgun pellets report one hit each for a single shot;
        // count the shot once or accuracy exceeds 100% and a
        // legit shotgun player is flagged (QA sweep 2026-12-14).
        if (Mathf.Abs(lastShotTime - lastHitShotTime) < 0.0001f)
            return;
        lastHitShotTime = lastShotTime;
        shotsHit++;
        if (Time.time - lastSnapTime <= snapHitWindow)
        {
            if (snapWindowStart == 0f || Time.time - snapWindowStart > 30f)
            {
                snapWindowStart = Time.time;
                snapHitsInWindow = 0;
            }
            if (++snapHitsInWindow >= snapHitsToFlag)
            {
                snapHitsInWindow = 0;
                AddViolation(CheatType.AimbotSnap, aimbotPoints,
                    snapHitsToFlag + " snap-turn hits in 30 seconds.");
            }
        }
        CheckAccuracy();
    }

    void CheckAccuracy()
    {
        if (shotsFired < accuracyMinShots) return;
        float hitRate = (float)shotsHit / shotsFired;
        if (hitRate >= impossibleHitRate)
        {
            // Reset the counters so one flag does not re-fire every shot.
            shotsFired = 0; shotsHit = 0;
            AddViolation(CheatType.ImpossibleAccuracy, accuracyPoints,
                "Hit rate " + (hitRate * 100f).ToString("0") + "% over " +
                accuracyMinShots + "+ shots.");
        }
    }

    // ================= Fire rate + ammo =================
    // Server version: the server timestamps every shot and rejects any shot
    // arriving sooner than the weapon's fireRate after the previous one.
    public bool ValidateShot(float weaponFireRate)
    {
        float now = Time.time;
        if (now - lastShotTime < weaponFireRate * 0.8f) return false;
        lastShotTime = now;
        return true;
    }

    // Diagnostic/test hook: clear accumulated suspicion (the play
    // test fires every weapon back-to-back, which is not cheating).
    public void ResetViolations()
    {
        TotalScore = 0;
        scores.Clear();
        kickIssued = false;
        banIssued = false;
        recentShotTimes.Clear();
        shotsFired = 0;
        shotsHit = 0;
        fastFrames = 0;
        snapHitsInWindow = 0;
        lastSnapTime = -100f;
        lastShotTime = -100f;
        lastHitShotTime = -100f;
        healRegistered = false;
        if (player != null)
        {
            lastPosition = player.position;
            lastYaw = player.eulerAngles.y;
            haveLastPosition = true;
        }
        if (playerHealth != null)
            lastKnownHealth = playerHealth.CurrentHealth;
    }

    public void NotifyShotFired(WeaponDef weapon)
    {
        shotsFired++;
        float now = Time.time;
        lastShotTime = now;
        // Weapon switch resets the interval clock: firing a
        // sniper then a looted pistol quickly is legit, not a
        // fire-rate hack (QA sweep 2026-12-14).
        if (weapon != null && weapon.type != lastShotWeapon)
        {
            lastShotWeapon = weapon.type;
            recentShotTimes.Clear();
        }
        recentShotTimes.Add(now);
        recentShotTimes.RemoveAll(t => now - t > 1f);
        float minInterval = weapon != null ? weapon.fireRate * 0.8f : 0.05f;
        if (recentShotTimes.Count >= 2 &&
            recentShotTimes[recentShotTimes.Count - 1] -
            recentShotTimes[recentShotTimes.Count - 2] < minInterval)
        {
            AddViolation(CheatType.FireRate, fireRatePoints,
                "Shots fired faster than the weapon allows.");
        }
        // Firing faster than physically possible in one second.
        if (weapon != null && recentShotTimes.Count > Mathf.CeilToInt(1f / weapon.fireRate) + 2)
            AddViolation(CheatType.FireRate, fireRatePoints,
                "Too many shots in one second for this weapon.");
    }

    void CheckAmmo()
    {
        if (playerWeapon == null) return;
        int mag = playerWeapon.AmmoInMag;
        int magSize = playerWeapon.Current != null ? playerWeapon.Current.magazineSize : 0;
        if (mag < 0 || (magSize > 0 && mag > magSize))
            AddViolation(CheatType.AmmoTamper, ammoPoints,
                "Ammo " + mag + " is outside the legal 0-" + magSize + " range.");
    }

    // ================= Health tampering =================
    // Server version: the server owns HP. Clients only send "I was hit by X";
    // the server applies damage and tells the client its new HP.
    public void RegisterHeal(int amount)
    {
        healRegistered = true; // a legal heal happened — HP may rise now
    }

    public void RegisterDamage(int amount, string attacker)
    {
        // Hook for server-side logging later. Kept so Health.TakeDamage has
        // one place that reports every damage event to the anti-cheat system.
    }

    void CheckHealth()
    {
        if (playerHealth == null) return;
        if (Time.time - lastHealthPoll < 0.25f) return;
        lastHealthPoll = Time.time;

        int hp = playerHealth.CurrentHealth;
        if (hp > playerHealth.maxHealth)
        {
            AddViolation(CheatType.HealthTamper, healthPoints,
                "Health " + hp + " is above the maximum " + playerHealth.maxHealth + ".");
        }
        else if (lastKnownHealth >= 0 && hp > lastKnownHealth && !healRegistered)
        {
            // HP went up with no heal item, no zone effect, no ability.
            AddViolation(CheatType.HealthTamper, healthPoints,
                "Health rose from " + lastKnownHealth + " to " + hp + " with no heal.");
        }
        lastKnownHealth = hp;
        healRegistered = false;
    }

    // ================= Time scale + integrity =================
    void CheckTimeScale()
    {
        // Speed hacks often work by raising Time.timeScale. Legit play never
        // changes it (pause uses GameManager state, not timeScale, except the
        // 1.0 reset in StartMatch).
        if (Mathf.Abs(Time.timeScale - 1f) > 0.001f)
            AddViolation(CheatType.TimeScale, timeScalePoints,
                "Game speed changed to " + Time.timeScale.ToString("0.00") + "x.");
    }

    void CheckIntegrity()
    {
        if (integrityChecked) return;
        integrityChecked = true;

        // Tampered / re-signed APK: Unity reports the install as not genuine.
        // (In the Editor this is always true; the check only matters on device.)
        if (Application.genuineCheckAvailable && !Application.genuine)
        {
            AddViolation(CheatType.Integrity, integrityPoints,
                "App failed the genuine-install check (tampered APK?).");
        }

        // Rooted / jailbroken device: WARNING ONLY, never an auto-ban.
        // Many honest players use rooted phones; root alone is not cheating.
        if (IsRootedDevice())
            Debug.LogWarning("[AntiCheat] Rooted/jailbroken device detected. " +
                "Monitoring only — root alone is not treated as cheating.");
    }

    bool IsRootedDevice()
    {
        if (Application.platform != RuntimePlatform.Android &&
            Application.platform != RuntimePlatform.IPhonePlayer) return false;
        // Common superuser binaries. Cheap heuristic, easy to hide — hence
        // warning only, never a ban on its own.
        string[] suPaths =
        {
            "/system/bin/su", "/system/xbin/su", "/sbin/su",
            "/system/app/Superuser.apk", "/data/local/su"
        };
        foreach (string path in suPaths)
            if (System.IO.File.Exists(path)) return true;
        return false;
    }

    // ================= Reporting, scoring, actions =================
    // Report a suspicious player (in v1 this flags the local record; in
    // multiplayer the report must be sent to the server with match id,
    // replay data and timestamps — never decided on the reporter's device).
    public void ReportPlayer(string playerName, CheatType reason)
    {
        if (string.IsNullOrEmpty(playerName)) return;
        if (!ReportedPlayers.Contains(playerName)) ReportedPlayers.Add(playerName);
        if (!FlaggedPlayers.Contains(playerName)) FlaggedPlayers.Add(playerName);
        Debug.LogWarning("[AntiCheat] Player reported: " + playerName + " (" + reason + ")");
        // TODO (multiplayer): send this report to the server for review.
    }

    public bool IsTempBanned(string playerId)
    {
        if (string.IsNullOrEmpty(playerId)) return false;
        string key = BanKey(playerId);
        if (!PlayerPrefs.HasKey(key)) return false;
        long bannedUntil = long.Parse(PlayerPrefs.GetString(key, "0"));
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (now >= bannedUntil) { PlayerPrefs.DeleteKey(key); return false; }
        return true;
    }

    public void TempBan(string playerId, int hours)
    {
        if (string.IsNullOrEmpty(playerId)) return;
        long until = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + hours * 3600L;
        PlayerPrefs.SetString(BanKey(playerId), until.ToString());
        PlayerPrefs.Save();
    }

    string BanKey(string playerId)
    {
        // Never store a raw device id. A short hash is enough for a local list.
        int hash = playerId.GetHashCode();
        return "nzone_ban_" + (hash < 0 ? -hash : hash).ToString();
    }

    void AddViolation(CheatType type, int points, string detail)
    {
        if (type == CheatType.None || points <= 0) return;
        if (!scores.ContainsKey(type)) scores[type] = 0;
        scores[type] += points;
        TotalScore += points;
        Debug.LogWarning("[AntiCheat] " + type + " (+" + points + ", total " +
            TotalScore + "): " + detail);

        AntiCheatAction action = AntiCheatAction.None;
        if (TotalScore >= tempBanScore) action = AntiCheatAction.TempBan;
        else if (TotalScore >= kickScore) action = AntiCheatAction.Kick;
        else if (TotalScore >= warnScore) action = AntiCheatAction.Warn;

        if (action != AntiCheatAction.None)
            onCheatDetected?.Invoke(type, action, detail);
        ApplyAction(action, type);
    }

    void ApplyAction(AntiCheatAction action, CheatType type)
    {
        switch (action)
        {
            case AntiCheatAction.Warn:
                // Warning only: show it in the HUD/log. No punishment yet —
                // one bad reading must never end a match.
                Debug.LogWarning("[AntiCheat] Warning issued for " + type +
                    ". Continued violations will kick you from the match.");
                break;
            case AntiCheatAction.Kick:
                if (kickIssued) break;
                kickIssued = true;
                Debug.LogWarning("[AntiCheat] Kicking player from the match: " + type);
                // In v1 there is no server to kick from, so the match ends.
                // Multiplayer: the server disconnects the player instead.
                GameManager.Instance?.EndMatch(false);
                break;
            case AntiCheatAction.TempBan:
                if (banIssued) break;
                banIssued = true;
                string localId = SystemInfo.deviceUniqueIdentifier;
                TempBan(localId, tempBanHours);
                Debug.LogWarning("[AntiCheat] Temporary ban (" + tempBanHours +
                    "h) applied on this device for " + type);
                GameManager.Instance?.EndMatch(false);
                break;
        }
    }
}
