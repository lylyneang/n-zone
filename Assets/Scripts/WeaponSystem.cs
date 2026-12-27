// N Zone — WeaponSystem.cs
// 10 lootable weapons: Pistol, AR, SMG, Shotgun, Sniper, plus
// Ranger Rifle (AK-style), Carbine (M4-style), LMG, DMR, Revolver
// (Lyly: "add 5 more, realistic"). Original designs/names only.
// Hitscan with raycast, ammo, reload, recoil. Original N Zone weapons.
using UnityEngine;

public enum WeaponType { Pistol, AR, SMG, Shotgun, Sniper,
                         Ranger, Carbine, LMG, DMR, Revolver }

[System.Serializable]
public class WeaponDef
{
    public WeaponType type;
    public string displayName;
    public int damage = 20;
    public int magazineSize = 12;
    public float fireRate = 0.25f;      // seconds between shots
    public float range = 100f;
    public float reloadTime = 1.5f;
    public float recoil = 1f;
    public int pellets = 1;             // Shotgun: 8
    public float spread = 0.01f;
}

public class WeaponSystem : MonoBehaviour
{
    // Damage tuned vs 100 HP (v1.5.0 "shoot but they don't die"
    // fix): AR/Ranger 4 body shots, Carbine/LMG/Pistol 5, SMG 6,
    // Revolver/DMR 2, Sniper 1, Shotgun lethal close (7 of 8
    // pellets). Headshots x1.6. No range falloff. Spread is a
    // small shot-local cone (see TryFire), tight enough that a
    // crosshair on the torso hits at typical range; stance/ADS
    // multipliers still apply on top.
    public static readonly WeaponDef[] AllWeapons = new WeaponDef[]
    {
        new WeaponDef { type = WeaponType.Pistol,  displayName = "Pistol",  damage = 24, magazineSize = 12, fireRate = 0.25f, range = 60f,  reloadTime = 1.2f, recoil = 0.6f, spread = 0.006f },
        new WeaponDef { type = WeaponType.AR,      displayName = "AR",      damage = 26, magazineSize = 30, fireRate = 0.12f, range = 120f, reloadTime = 1.8f, recoil = 1.0f, spread = 0.005f },
        new WeaponDef { type = WeaponType.SMG,     displayName = "SMG",     damage = 18, magazineSize = 32, fireRate = 0.08f, range = 70f,  reloadTime = 1.6f, recoil = 0.7f, spread = 0.008f },
        new WeaponDef { type = WeaponType.Shotgun, displayName = "Shotgun", damage = 16, magazineSize = 6,  fireRate = 0.8f,  range = 35f,  reloadTime = 2.2f, recoil = 2.0f, pellets = 8, spread = 0.035f },
        new WeaponDef { type = WeaponType.Sniper,  displayName = "Sniper",  damage = 110, magazineSize = 5,  fireRate = 1.2f,  range = 250f, reloadTime = 2.5f, recoil = 2.5f, spread = 0.001f },
        // Ranger: hard-hitting AK-style rifle, heavy kick, loose spread.
        new WeaponDef { type = WeaponType.Ranger,  displayName = "Ranger Rifle", damage = 28, magazineSize = 30, fireRate = 0.14f, range = 115f, reloadTime = 2.0f, recoil = 1.3f, spread = 0.007f },
        // Carbine: fast, accurate M4-style, quick reload.
        new WeaponDef { type = WeaponType.Carbine, displayName = "Carbine", damage = 23, magazineSize = 30, fireRate = 0.10f, range = 110f, reloadTime = 1.6f, recoil = 0.85f, spread = 0.004f },
        // LMG: 75-round belt box, suppressive fire, slow reload.
        new WeaponDef { type = WeaponType.LMG,     displayName = "LMG",     damage = 22, magazineSize = 75, fireRate = 0.09f, range = 105f, reloadTime = 3.5f, recoil = 1.1f, spread = 0.009f },
        // DMR: semi-auto marksman rifle, big damage, long range.
        new WeaponDef { type = WeaponType.DMR,     displayName = "DMR",     damage = 55, magazineSize = 10, fireRate = 0.45f, range = 200f, reloadTime = 2.2f, recoil = 1.8f, spread = 0.002f },
        // Revolver: 6 heavy rounds, slow but punishing.
        new WeaponDef { type = WeaponType.Revolver, displayName = "Revolver", damage = 52, magazineSize = 6, fireRate = 0.50f, range = 75f, reloadTime = 2.4f, recoil = 1.6f, spread = 0.004f },
    };

    public WeaponDef Current { get; private set; }
    // Held-model class currently shown in the hand (v1.5.0);
    // mirrors HeroAnimatorDriver.CurrentHeldVisualType.
    public HeldVisualType CurrentHeldVisualType =>
        heroAnim != null ? heroAnim.CurrentHeldVisualType
        : Current != null ? HeroAnimatorDriver.HeldClassFor(Current.type)
        : HeldVisualType.Rifle;
    public int AmmoInMag { get; private set; }
    public int ReserveAmmo { get; private set; } = 120;
    public bool IsReloading { get; private set; }
    public float LastShotTime => lastShotTime;
    // Stance/snap accuracy tradeoffs (player sets these; bots 1).
    public float SpreadMultiplier = 1f;
    public float RecoilMultiplier = 1f;
    // Bot-only lethality scale (Lyly 2026-12-14: bots must not
    // kill the player too quickly). Player stays 1 so killing
    // bots stays satisfying; BotAI sets this per shot.
    public float DamageScale = 1f;

    float lastShotTime;
    float reloadEndTime;
    Camera cam;
    CharacterAnimator bodyAnim;   // procedural recoil (lazy: model built later)
    HeroAnimatorDriver heroAnim;  // sculpted-hero recoil + weapon visual

    void Awake()
    {
        cam = Camera.main;
        if (CompareTag("Player")) WeaponFx.Prewarm();
        Equip(WeaponType.Pistol);
    }

    public void Equip(WeaponType type)
    {
        foreach (var w in AllWeapons) if (w.type == type) { Current = w; break; }
        AmmoInMag = Current.magazineSize;
        IsReloading = false;
        lastShotTime = -10f;
        // Held-weapon visual follows the equipped weapon (hero
        // socket model, or procedural fallback gun scaling).
        heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.SetWeapon(Current.type);
        GetComponentInChildren<CutoutCharacter>()?.SetWeapon(Current.type);
        if (bodyAnim == null) bodyAnim = GetComponentInChildren<CharacterAnimator>();
        if (bodyAnim != null) bodyAnim.SetWeapon(Current.type);
        RefreshHudAmmo();
    }

    public bool TryFire(Vector3 origin, Vector3 direction)
    {
        if (IsReloading || Time.time - lastShotTime < Current.fireRate) return false;
        if (AmmoInMag <= 0)
        {
            // Empty-mag feedback: dry click (audio throttles) +
            // auto-reload, so the player hears why nothing fired.
            if (CompareTag("Player")) NZoneAudio.PlayEmptyClick();
            StartReload();
            return false;
        }
        lastShotTime = Time.time;
        AmmoInMag--;
        bool isPlayer = CompareTag("Player");
        // Anti-cheat hook: only the PLAYER's shots are timed/counted.
        // Bot shots used to be reported as the player's, so bot fire
        // accumulated fire-rate violations and AntiCheat kicked the
        // player (Defeat at full HP) seconds into every match.
        if (isPlayer) AntiCheat.Instance?.NotifyShotFired(Current);
        // Sound + haptics: own gun is 2D, bot guns are spatial.
        NZoneAudio.PlayGunshot(Current.type, origin, isPlayer);
        // Visible recoil through the body animator (player + bots).
        if (bodyAnim == null) bodyAnim = GetComponentInChildren<CharacterAnimator>();
        if (bodyAnim != null) bodyAnim.OnFire();
        heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.OnFire(Current.type);
        GetComponentInChildren<CutoutCharacter>()?.OnFire(Current.type);
        if (isPlayer) NZoneHaptics.Shoot(
            Current.type == WeaponType.Sniper ||
            Current.type == WeaponType.DMR ||
            Current.type == WeaponType.Revolver ||
            Current.type == WeaponType.Shotgun);
        // Modest mobile aim assist (player only, centre direction
        // before pellet spread): bend toward a bot the player is
        // already aiming near. Bots' shots are unchanged.
        if (isPlayer)
            direction = ApplyAimAssist(origin, direction, Current.range,
                Current.type == WeaponType.Sniper ||
                Current.type == WeaponType.DMR ? 5f : 9f);
        direction = direction.normalized;
        Vector3 fxEnd = origin + direction *
                        Mathf.Min(Current.range, 95f);
        Vector3 fxNormal = -direction;
        bool fxHitPerson = false;
        bool fxFoundHit = false;
        bool killCounted = false;
        // Shot-local spread axes (camera/aim right+up), not world
        // axes: world-axis spread skewed the cone by facing and
        // could walk shots off a torso at range.
        Vector3 shotRight = Vector3.Cross(Vector3.up, direction);
        if (shotRight.sqrMagnitude < 0.001f) shotRight = transform.right;
        shotRight.Normalize();
        Vector3 shotUp = Vector3.Cross(direction, shotRight);
        for (int i = 0; i < Current.pellets; i++)
        {
            float spread = Current.spread * SpreadMultiplier;
            Vector3 dir = (direction +
                shotRight * Random.Range(-spread, spread) +
                shotUp * Random.Range(-spread, spread)).normalized;
            // RaycastAll + nearest BLOCKING hit. Blocking =
            // solid cover/ground, or a living character's hitbox.
            // Non-character triggers (loot pickups r1.15, death
            // boxes, decorative volumes) and dead characters never
            // block bullets — they used to eat shots silently.
            var hits = Physics.RaycastAll(origin, dir, Current.range);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.root == transform.root) continue;
                var pc = hit.collider.GetComponentInParent<PlayerController>();
                var health = hit.collider.GetComponentInParent<Health>();
                if (hit.collider.isTrigger && health == null) continue;
                if (health != null && health.IsDead) continue;
                if (!fxFoundHit)
                {
                    fxFoundHit = true;
                    fxEnd = hit.point;
                    fxNormal = hit.normal;
                }
                if (health != null) fxHitPerson = true;
                // Headshot bonus on the head hitbox.
                bool headshot = health != null &&
                    hit.collider.gameObject.name.Contains("Head");
                int damage = Mathf.Max(1, Mathf.RoundToInt(
                    Current.damage * DamageScale *
                    (headshot ? 1.6f : 1f)));
                // HP before/after drives hit/kill feedback: spawn
                // protection (no HP change) gives no tick, and the
                // kill confirm fires once on the dead transition
                // even with shotgun pellets.
                int hpBefore = health != null ? health.CurrentHealth : 0;
                if (pc != null)
                {
                    // Route through TakeHit so armour absorbs and the
                    // HUD refreshes (direct Health damage bypassed both).
                    pc.TakeHit(damage, gameObject.name);
                    if (isPlayer) AntiCheat.Instance?.NotifyShotHit();
                }
                else if (health != null)
                {
                    health.TakeDamage(damage, gameObject.name);
                    hit.collider.GetComponentInParent<HeroAnimatorDriver>()
                        ?.OnHit();
                    hit.collider.GetComponentInParent<CutoutCharacter>()
                        ?.OnHit();
                    // Anti-cheat hook: a hit landed (aimbot / accuracy checks).
                    if (isPlayer) AntiCheat.Instance?.NotifyShotHit();
                }
                int dealt = health != null
                    ? hpBefore - health.CurrentHealth : 0;
                // Player-caused bot death: kill credit exactly once
                // (pellet guard + alive->dead transition). Death
                // anim/loot box fire from BotAI's onDeath; alive
                // count is RegisterDeath's job (GameManager).
                if (isPlayer && !killCounted && health != null &&
                    hpBefore > 0 && health.IsDead &&
                    hit.collider.GetComponentInParent<BotAI>() != null)
                {
                    killCounted = true;
                    GameManager.Instance?.RegisterKill("Player");
                }
                if (isPlayer && dealt > 0)
                {
                    GameManager.Instance?.RegisterHit(dealt,
                        headshot && health != null && health.IsDead);
                    HUD.Instance?.ShowDamageNumber(dealt, hit.point,
                                                   health.IsDead);
                    if (HUD.Instance != null)
                        HUD.Instance.ShowHitMarker(health.IsDead);
                    if (health.IsDead) { NZoneAudio.PlayKill(); NZoneHaptics.Kill(); }
                    else { NZoneAudio.PlayHit(); NZoneHaptics.Hit(); }
                }
                break; // first solid thing stops the bullet
            }
        }
        // Muzzle FX origin: the actual held model's muzzle when
        // calibrated (player + bots), else the stance-height
        // fallback. fxEnd is the first real hit point (bot/cover)
        // or the range end, so the tracer visibly flies to the
        // target. isPlayer lets WeaponFx make own tracers/flash
        // unmissable without brightening every bot shot.
        var pcStance = GetComponent<PlayerController>();
        float muzzleY = pcStance != null ? pcStance.MuzzleHeight : 1.42f;
        Vector3 muzzle = transform.position + Vector3.up * muzzleY +
                         transform.forward * 0.78f;
        if (heroAnim == null || !heroAnim.isActiveAndEnabled ||
            !heroAnim.transform.IsChildOf(transform))
            heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null && heroAnim.HeldVisualVisible)
        {
            Vector3 heldMuzzle = heroAnim.HeldMuzzleWorld;
            // Sanity: never emit FX from a stale/far socket.
            if (Vector3.Distance(heldMuzzle, transform.position) < 2.5f)
                muzzle = heldMuzzle;
        }
        var cutout = GetComponentInChildren<CutoutCharacter>();
        if (cutout != null &&
            Vector3.Distance(cutout.MuzzleWorld, transform.position) < 2.5f)
            muzzle = cutout.MuzzleWorld;
        WeaponFx.Fire(muzzle, fxEnd, Current.type, fxHitPerson,
                      fxNormal, isPlayer,
                      isPlayer && heroAnim != null &&
                      heroAnim.heroName == "Kosal");
        RefreshHudAmmo();
        return true;
    }

    // Only the player's weapon drives the HUD ammo counter — bot
    // weapons used to overwrite it (death screen showed ammo 2/120
    // from a bot's magazine).
    void RefreshHudAmmo()
    {
        if (CompareTag("Player") && HUD.Instance != null)
        {
            HUD.Instance.RefreshAmmo(AmmoInMag, ReserveAmmo);
            HUD.Instance.RefreshWeapon(Current.type);
        }
    }

    public void StartReload()
    {
        if (IsReloading || AmmoInMag == Current.magazineSize || ReserveAmmo <= 0) return;
        IsReloading = true;
        reloadEndTime = Time.time + Current.reloadTime;
        heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.OnReload(Current.reloadTime);
        GetComponentInChildren<CutoutCharacter>()?.OnReload(Current.reloadTime);
        if (bodyAnim == null) bodyAnim = GetComponentInChildren<CharacterAnimator>();
        if (bodyAnim != null) bodyAnim.OnReload(Current.reloadTime);
        if (CompareTag("Player")) NZoneAudio.PlayReload();
    }

    // ---- mobile aim assist (player only, called from TryFire) ----
    // Snap assist, not auto-aim: only bends the shot when a living,
    // unprotected bot is already within maxAngleDeg of the aim
    // direction, inside weapon range, with clear line of sight to
    // its chest (cover blocks it — no wall-hack). Because the player
    // must already be aiming within a few degrees, hit accuracy
    // stays human-plausible and anti-cheat accuracy checks are not
    // tripped by assist alone. Returns dir unchanged when no bot
    // qualifies. Public + static so the play test can verify it.
    static BotAI[] cachedBots;
    static float botsCachedAt = -10f;

    public static Vector3 ApplyAimAssist(Vector3 origin, Vector3 dir,
                                         float range, float maxAngleDeg)
    {
        if (dir.sqrMagnitude < 0.0001f) return dir;
        dir = dir.normalized;
        if (cachedBots == null || Time.time - botsCachedAt > 2f)
        {
            cachedBots = FindObjectsOfType<BotAI>();
            botsCachedAt = Time.time;
        }
        Vector3 bestDir = dir;
        float bestAngle = maxAngleDeg;
        foreach (var bot in cachedBots)
        {
            if (bot == null) continue;
            var health = bot.GetComponent<Health>();
            if (health == null || health.IsDead || health.IsProtected) continue;
            Vector3 chest = bot.transform.position + Vector3.up * 1.3f;
            Vector3 toChest = chest - origin;
            float dist = toChest.magnitude;
            if (dist < 0.5f || dist > range) continue;
            float angle = Vector3.Angle(dir, toChest);
            if (angle > bestAngle) continue;
            // Line of sight: the first thing on the way to the chest
            // must be this bot (walls/ground/other cover block it).
            var hits = Physics.RaycastAll(origin, toChest / dist, dist);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            bool clear = true;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.root == bot.transform.root) break;
                // Ignore the shooter's own body (shots start at the
                // camera behind the player model).
                if (hit.collider.GetComponentInParent<PlayerController>() != null)
                    continue;
                // Non-character triggers and dead characters do not
                // block sight either (same rule as bullets).
                var h = hit.collider.GetComponentInParent<Health>();
                if (hit.collider.isTrigger && h == null) continue;
                if (h != null && h.IsDead) continue;
                clear = false;
                break;
            }
            if (!clear) continue;
            bestAngle = angle;
            bestDir = toChest / dist;
        }
        return bestDir;
    }

    void Update()
    {
        if (IsReloading && Time.time >= reloadEndTime)
        {
            int need = Current.magazineSize - AmmoInMag;
            int take = Mathf.Min(need, ReserveAmmo);
            AmmoInMag += take; ReserveAmmo -= take;
            IsReloading = false;
            RefreshHudAmmo();
        }
    }

    public void AddAmmo(int amount)
    {
        ReserveAmmo += amount;
        RefreshHudAmmo(); // HUD used to stay stale after loot
    }
}

// Simple health component shared by player and bots.
public class Health : MonoBehaviour
{
    public int maxHealth = 100;
    public int CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0;
    public System.Action<string> onDeath;
    // Fired after any damage/heal so the HUD can never go stale
    // (v1.0.3 death screen still showed HP 100/100).
    public System.Action onChanged;
    float protectedUntil;
    // Last actual HP loss (healing interruption / combat state).
    public float LastDamageTime { get; private set; } = -1000f;
    public float TimeSinceDamage => Time.time - LastDamageTime;

    void Awake() { CurrentHealth = maxHealth; }

    // Spawn protection: ignore all damage for a few seconds.
    public void ProtectFor(float seconds)
    {
        protectedUntil = Time.time + seconds;
    }

    public bool IsProtected => Time.time < protectedUntil;

    public void TakeDamage(int amount, string attacker)
    {
        if (IsDead || IsProtected || amount <= 0) return;
        // Anti-cheat hook: every damage event is reported (HP-tamper checks).
        AntiCheat.Instance?.RegisterDamage(amount, attacker);
        LastDamageTime = Time.time;
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        onChanged?.Invoke();
        if (CurrentHealth <= 0) onDeath?.Invoke(attacker);
    }

    // Full revive (match restart / playtest): clears death.
    public void Revive()
    {
        CurrentHealth = maxHealth;
        onChanged?.Invoke();
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead) return;
        // Anti-cheat hook: a legal heal, so HP is allowed to rise now.
        AntiCheat.Instance?.RegisterHeal(amount);
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        onChanged?.Invoke();
    }
}
