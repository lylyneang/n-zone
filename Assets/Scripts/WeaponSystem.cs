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
    public static readonly WeaponDef[] AllWeapons = new WeaponDef[]
    {
        new WeaponDef { type = WeaponType.Pistol,  displayName = "Pistol",  damage = 18, magazineSize = 12, fireRate = 0.25f, range = 60f,  reloadTime = 1.2f, recoil = 0.6f },
        new WeaponDef { type = WeaponType.AR,      displayName = "AR",      damage = 22, magazineSize = 30, fireRate = 0.12f, range = 120f, reloadTime = 1.8f, recoil = 1.0f },
        new WeaponDef { type = WeaponType.SMG,     displayName = "SMG",     damage = 14, magazineSize = 32, fireRate = 0.08f, range = 70f,  reloadTime = 1.6f, recoil = 0.7f },
        new WeaponDef { type = WeaponType.Shotgun, displayName = "Shotgun", damage = 12, magazineSize = 6,  fireRate = 0.8f,  range = 35f,  reloadTime = 2.2f, recoil = 2.0f, pellets = 8, spread = 0.05f },
        new WeaponDef { type = WeaponType.Sniper,  displayName = "Sniper",  damage = 90, magazineSize = 5,  fireRate = 1.2f,  range = 250f, reloadTime = 2.5f, recoil = 2.5f },
        // Ranger: hard-hitting AK-style rifle, heavy kick, loose spread.
        new WeaponDef { type = WeaponType.Ranger,  displayName = "Ranger Rifle", damage = 26, magazineSize = 30, fireRate = 0.14f, range = 115f, reloadTime = 2.0f, recoil = 1.3f, spread = 0.016f },
        // Carbine: fast, accurate M4-style, quick reload.
        new WeaponDef { type = WeaponType.Carbine, displayName = "Carbine", damage = 20, magazineSize = 30, fireRate = 0.10f, range = 110f, reloadTime = 1.6f, recoil = 0.85f, spread = 0.008f },
        // LMG: 75-round belt box, suppressive fire, slow reload.
        new WeaponDef { type = WeaponType.LMG,     displayName = "LMG",     damage = 18, magazineSize = 75, fireRate = 0.09f, range = 105f, reloadTime = 3.5f, recoil = 1.1f, spread = 0.020f },
        // DMR: semi-auto marksman rifle, big damage, long range.
        new WeaponDef { type = WeaponType.DMR,     displayName = "DMR",     damage = 48, magazineSize = 10, fireRate = 0.45f, range = 200f, reloadTime = 2.2f, recoil = 1.8f, spread = 0.004f },
        // Revolver: 6 heavy rounds, slow but punishing.
        new WeaponDef { type = WeaponType.Revolver, displayName = "Revolver", damage = 42, magazineSize = 6, fireRate = 0.50f, range = 75f, reloadTime = 2.4f, recoil = 1.6f, spread = 0.006f },
    };

    public WeaponDef Current { get; private set; }
    public int AmmoInMag { get; private set; }
    public int ReserveAmmo { get; private set; } = 120;
    public bool IsReloading { get; private set; }
    public float LastShotTime => lastShotTime;
    // Stance/snap accuracy tradeoffs (player sets these; bots 1).
    public float SpreadMultiplier = 1f;
    public float RecoilMultiplier = 1f;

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
        // Hand-parented rifle visual follows the equipped weapon.
        if (heroAnim == null) heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.SetWeapon(Current.type);
        RefreshHudAmmo();
    }

    public bool TryFire(Vector3 origin, Vector3 direction)
    {
        if (IsReloading || Time.time - lastShotTime < Current.fireRate) return false;
        if (AmmoInMag <= 0) { StartReload(); return false; }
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
        if (heroAnim == null) heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.OnFire(Current.type);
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
                Current.type == WeaponType.DMR ? 4f : 7f);
        Vector3 fxEnd = origin + direction.normalized *
                        Mathf.Min(Current.range, 95f);
        Vector3 fxNormal = -direction.normalized;
        bool fxHitPerson = false;
        bool fxFoundHit = false;
        for (int i = 0; i < Current.pellets; i++)
        {
            float spread = Current.spread * SpreadMultiplier;
            Vector3 dir = direction + new Vector3(
                Random.Range(-spread, spread),
                Random.Range(-spread, spread), 0f);
            // RaycastAll + nearest non-self hit: the player's shots
            // start at the camera behind the player model and must
            // not hit the player's own body; same for bots.
            var hits = Physics.RaycastAll(origin, dir, Current.range);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.root == transform.root) continue;
                if (!fxFoundHit)
                {
                    fxFoundHit = true;
                    fxEnd = hit.point;
                    fxNormal = hit.normal;
                }
                var pc = hit.collider.GetComponentInParent<PlayerController>();
                var health = hit.collider.GetComponentInParent<Health>();
                if (health != null) fxHitPerson = true;
                // HP before/after drives hit/kill feedback: spawn
                // protection (no HP change) gives no tick, and the
                // kill confirm fires once on the dead transition
                // even with shotgun pellets (audio/haptics throttle
                // the repeated hit ticks).
                int hpBefore = health != null ? health.CurrentHealth : 0;
                if (pc != null)
                {
                    // Route through TakeHit so armour absorbs and the
                    // HUD refreshes (direct Health damage bypassed both).
                    pc.TakeHit(Current.damage, gameObject.name);
                    if (isPlayer) AntiCheat.Instance?.NotifyShotHit();
                }
                else if (health != null)
                {
                    health.TakeDamage(Current.damage, gameObject.name);
                    hit.collider.GetComponentInParent<HeroAnimatorDriver>()
                        ?.OnHit();
                    // Anti-cheat hook: a hit landed (aimbot / accuracy checks).
                    if (isPlayer) AntiCheat.Instance?.NotifyShotHit();
                }
                if (isPlayer && health != null && health.CurrentHealth < hpBefore)
                {
                    if (HUD.Instance != null)
                        HUD.Instance.ShowHitMarker(health.IsDead);
                    if (health.IsDead) { NZoneAudio.PlayKill(); NZoneHaptics.Kill(); }
                    else { NZoneAudio.PlayHit(); NZoneHaptics.Hit(); }
                }
                break; // first solid thing stops the bullet
            }
        }
        var pcStance = GetComponent<PlayerController>();
        float muzzleY = pcStance != null ? pcStance.MuzzleHeight : 1.42f;
        Vector3 muzzle = transform.position + Vector3.up * muzzleY +
                         transform.forward * 0.78f;
        WeaponFx.Fire(muzzle, fxEnd, Current.type, fxHitPerson,
                      fxNormal);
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
        if (heroAnim == null) heroAnim = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroAnim != null) heroAnim.OnReload(Current.reloadTime);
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

    public void AddAmmo(int amount) { ReserveAmmo += amount; }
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

    void Awake() { CurrentHealth = maxHealth; }

    // Spawn protection: ignore all damage for a few seconds.
    public void ProtectFor(float seconds)
    {
        protectedUntil = Time.time + seconds;
    }

    public bool IsProtected => Time.time < protectedUntil;

    public void TakeDamage(int amount, string attacker)
    {
        if (IsDead || IsProtected) return;
        // Anti-cheat hook: every damage event is reported (HP-tamper checks).
        AntiCheat.Instance?.RegisterDamage(amount, attacker);
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        onChanged?.Invoke();
        if (CurrentHealth <= 0) onDeath?.Invoke(attacker);
    }

    public void Heal(int amount)
    {
        // Anti-cheat hook: a legal heal, so HP is allowed to rise now.
        AntiCheat.Instance?.RegisterHeal(amount);
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        onChanged?.Invoke();
    }
}
