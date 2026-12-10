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
        if (HUD.Instance != null) HUD.Instance.RefreshAmmo(AmmoInMag, ReserveAmmo);
    }

    public bool TryFire(Vector3 origin, Vector3 direction)
    {
        if (IsReloading || Time.time - lastShotTime < Current.fireRate) return false;
        if (AmmoInMag <= 0) { StartReload(); return false; }
        lastShotTime = Time.time;
        AmmoInMag--;
        // Anti-cheat hook: every shot is timed and counted (fire-rate check).
        AntiCheat.Instance?.NotifyShotFired(Current);
        for (int i = 0; i < Current.pellets; i++)
        {
            Vector3 dir = direction + new Vector3(
                Random.Range(-Current.spread, Current.spread),
                Random.Range(-Current.spread, Current.spread), 0f);
            if (Physics.Raycast(origin, dir, out RaycastHit hit, Current.range))
            {
                var health = hit.collider.GetComponentInParent<Health>();
                if (health != null)
                {
                    health.TakeDamage(Current.damage, gameObject.name);
                    // Anti-cheat hook: a hit landed (aimbot / accuracy checks).
                    AntiCheat.Instance?.NotifyShotHit();
                }
            }
        }
        if (HUD.Instance != null) HUD.Instance.RefreshAmmo(AmmoInMag, ReserveAmmo);
        return true;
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
            if (HUD.Instance != null) HUD.Instance.RefreshAmmo(AmmoInMag, ReserveAmmo);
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

    void Awake() { CurrentHealth = maxHealth; }

    public void TakeDamage(int amount, string attacker)
    {
        if (IsDead) return;
        // Anti-cheat hook: every damage event is reported (HP-tamper checks).
        AntiCheat.Instance?.RegisterDamage(amount, attacker);
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        if (CurrentHealth <= 0) onDeath?.Invoke(attacker);
    }

    public void Heal(int amount)
    {
        // Anti-cheat hook: a legal heal, so HP is allowed to rise now.
        AntiCheat.Instance?.RegisterHeal(amount);
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
    }
}
