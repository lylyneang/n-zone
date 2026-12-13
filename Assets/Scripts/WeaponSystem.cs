// N Zone — WeaponSystem.cs
// 5 lootable weapons: Pistol, AR, SMG, Shotgun, Sniper.
// Hitscan with raycast, ammo, reload, recoil. Original N Zone weapons.
using UnityEngine;

public enum WeaponType { Pistol, AR, SMG, Shotgun, Sniper }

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
    };

    public WeaponDef Current { get; private set; }
    public int AmmoInMag { get; private set; }
    public int ReserveAmmo { get; private set; } = 120;
    public bool IsReloading { get; private set; }

    float lastShotTime;
    float reloadEndTime;
    Camera cam;

    void Awake()
    {
        cam = Camera.main;
        Equip(WeaponType.Pistol);
    }

    public void Equip(WeaponType type)
    {
        foreach (var w in AllWeapons) if (w.type == type) { Current = w; break; }
        AmmoInMag = Current.magazineSize;
        IsReloading = false;
        RefreshHudAmmo();
    }

    public bool TryFire(Vector3 origin, Vector3 direction)
    {
        if (IsReloading || Time.time - lastShotTime < Current.fireRate) return false;
        if (AmmoInMag <= 0) { StartReload(); return false; }
        lastShotTime = Time.time;
        AmmoInMag--;
        // Anti-cheat hook: only the PLAYER's shots are timed/counted.
        // Bot shots used to be reported as the player's, so bot fire
        // accumulated fire-rate violations and AntiCheat kicked the
        // player (Defeat at full HP) seconds into every match.
        if (CompareTag("Player")) AntiCheat.Instance?.NotifyShotFired(Current);
        for (int i = 0; i < Current.pellets; i++)
        {
            Vector3 dir = direction + new Vector3(
                Random.Range(-Current.spread, Current.spread),
                Random.Range(-Current.spread, Current.spread), 0f);
            // RaycastAll + nearest non-self hit: the player's shots
            // start at the camera behind the player model and must
            // not hit the player's own body; same for bots.
            var hits = Physics.RaycastAll(origin, dir, Current.range);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.root == transform.root) continue;
                var pc = hit.collider.GetComponentInParent<PlayerController>();
                var health = hit.collider.GetComponentInParent<Health>();
                if (pc != null)
                {
                    // Route through TakeHit so armour absorbs and the
                    // HUD refreshes (direct Health damage bypassed both).
                    pc.TakeHit(Current.damage, gameObject.name);
                    if (CompareTag("Player")) AntiCheat.Instance?.NotifyShotHit();
                }
                else if (health != null)
                {
                    health.TakeDamage(Current.damage, gameObject.name);
                    // Anti-cheat hook: a hit landed (aimbot / accuracy checks).
                    if (CompareTag("Player")) AntiCheat.Instance?.NotifyShotHit();
                }
                break; // first solid thing stops the bullet
            }
        }
        RefreshHudAmmo();
        return true;
    }

    // Only the player's weapon drives the HUD ammo counter — bot
    // weapons used to overwrite it (death screen showed ammo 2/120
    // from a bot's magazine).
    void RefreshHudAmmo()
    {
        if (CompareTag("Player") && HUD.Instance != null)
            HUD.Instance.RefreshAmmo(AmmoInMag, ReserveAmmo);
    }

    public void StartReload()
    {
        if (IsReloading || AmmoInMag == Current.magazineSize || ReserveAmmo <= 0) return;
        IsReloading = true;
        reloadEndTime = Time.time + Current.reloadTime;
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
