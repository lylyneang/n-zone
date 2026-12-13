// N Zone — LootItem.cs
// Loot pickups scattered on the Phnom map: weapons, ammo, medkits,
// armour. Spawned per-match by SeededVariation (seeded positions and
// tiers); each item is a small readable 3D prop with a tier-coloured
// ground ring, gently bobbing/rotating so it catches the eye.
// Player-only trigger pickup; bots never consume loot.
using UnityEngine;

public enum LootKind { Weapon, Ammo, Medkit, Armour }

public class LootItem : MonoBehaviour
{
    public LootKind kind = LootKind.Ammo;
    public WeaponType weaponType = WeaponType.AR;
    public int amount = 30;
    public int tier; // 0 common, 1 uncommon, 2 rare, 3 epic

    Transform visual;
    float baseY;
    float phase;
    bool claimed;

    // Tier accent colours: grey / green / blue / purple-gold.
    public static Color TierColour(int tier)
    {
        switch (Mathf.Clamp(tier, 0, 3))
        {
            case 1: return new Color(0.30f, 0.80f, 0.35f);
            case 2: return new Color(0.25f, 0.55f, 1.00f);
            case 3: return new Color(0.75f, 0.35f, 0.95f);
            default: return new Color(0.62f, 0.64f, 0.66f);
        }
    }

    public void Configure(LootKind kind, WeaponType weapon, int amount, int tier)
    {
        this.kind = kind;
        weaponType = weapon;
        this.amount = amount;
        this.tier = Mathf.Clamp(tier, 0, 3);
        baseY = transform.position.y;
        // Deterministic phase from position: neighbours don't bob in
        // sync, and no global RNG is disturbed.
        phase = Mathf.Abs(transform.position.x * 1.7f
                        + transform.position.z * 2.3f) % (Mathf.PI * 2f);
        BuildVisual();
        EnsureTrigger();
    }

    void EnsureTrigger()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null) sphere = gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = 1.15f;
        sphere.center = Vector3.zero;
    }

    void BuildVisual()
    {
        // Rebuild cleanly if Configure is ever called twice.
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in transform) old.Add(child.gameObject);
        foreach (var go in old) DestroyImmediate(go);
        visual = new GameObject("LootVisual").transform;
        visual.SetParent(transform, false);
        Color accent = TierColour(tier);

        // Tier ring on the ground under the item.
        Part("TierRing", MeshGen.Torus(0.52f, 0.045f),
            new Vector3(0f, -0.42f, 0f), Quaternion.identity, accent);

        switch (kind)
        {
            case LootKind.Weapon: BuildWeapon(accent); break;
            case LootKind.Ammo: BuildAmmo(accent); break;
            case LootKind.Medkit: BuildMedkit(accent); break;
            case LootKind.Armour: BuildArmour(accent); break;
        }
    }

    void BuildWeapon(Color accent)
    {
        // Readable rifle silhouette: receiver, barrel, magazine, stock.
        bool longGun = weaponType == WeaponType.Sniper || weaponType == WeaponType.AR;
        float len = weaponType == WeaponType.Pistol ? 0.42f
                  : weaponType == WeaponType.Sniper ? 1.25f
                  : longGun ? 1.0f : 0.8f;
        var dark = new Color(0.16f, 0.17f, 0.19f);
        Part("Receiver", MeshGen.Box(0.09f, 0.14f, len * 0.55f),
            Vector3.zero, Quaternion.identity, dark);
        Part("Barrel", MeshGen.TaperedCyl(0.025f, 0.02f, len * 0.5f, 8),
            new Vector3(0f, 0.03f, len * 0.5f),
            Quaternion.Euler(90f, 0f, 0f), dark);
        Part("Magazine", MeshGen.Box(0.07f, 0.26f, 0.11f),
            new Vector3(0f, -0.16f, len * 0.08f),
            Quaternion.Euler(12f, 0f, 0f), accent);
        if (weaponType != WeaponType.Pistol)
            Part("Stock", MeshGen.Box(0.08f, 0.16f, len * 0.3f),
                new Vector3(0f, -0.03f, -len * 0.4f),
                Quaternion.Euler(-8f, 0f, 0f), new Color(0.35f, 0.24f, 0.16f));
        if (weaponType == WeaponType.Sniper)
            Part("Scope", MeshGen.TaperedCyl(0.045f, 0.045f, 0.24f, 8),
                new Vector3(0f, 0.13f, 0.02f),
                Quaternion.Euler(90f, 0f, 0f), accent);
    }

    void BuildAmmo(Color accent)
    {
        Part("AmmoBox", MeshGen.Box(0.52f, 0.30f, 0.36f),
            Vector3.zero, Quaternion.identity, new Color(0.30f, 0.38f, 0.22f));
        Part("AmmoLid", MeshGen.Box(0.56f, 0.08f, 0.40f),
            new Vector3(0f, 0.18f, 0f), Quaternion.identity, accent);
        // Brass cartridge tips peeking over the lid edge.
        Part("Cartridges", MeshGen.Box(0.40f, 0.10f, 0.08f),
            new Vector3(0f, 0.24f, 0.10f), Quaternion.identity,
            new Color(0.85f, 0.65f, 0.25f));
    }

    void BuildMedkit(Color accent)
    {
        Part("MedkitBox", MeshGen.SoftBox(0.55f, 0.38f, 0.42f),
            Vector3.zero, Quaternion.identity, new Color(0.94f, 0.94f, 0.92f));
        var red = new Color(0.85f, 0.16f, 0.14f);
        Part("CrossV", MeshGen.Box(0.13f, 0.05f, 0.38f),
            new Vector3(0f, 0.20f, 0f), Quaternion.identity, red);
        Part("CrossH", MeshGen.Box(0.38f, 0.05f, 0.13f),
            new Vector3(0f, 0.20f, 0f), Quaternion.identity, red);
        Part("MedkitStrap", MeshGen.Box(0.58f, 0.10f, 0.44f),
            new Vector3(0f, -0.12f, 0f), Quaternion.identity, accent);
    }

    void BuildArmour(Color accent)
    {
        // Vest: chest plate + back plate joined by shoulder straps.
        Part("ChestPlate", MeshGen.SoftBox(0.52f, 0.62f, 0.16f),
            new Vector3(0f, 0f, 0.14f), Quaternion.identity,
            new Color(0.24f, 0.28f, 0.34f));
        Part("BackPlate", MeshGen.SoftBox(0.52f, 0.62f, 0.16f),
            new Vector3(0f, 0f, -0.14f), Quaternion.identity,
            new Color(0.20f, 0.23f, 0.29f));
        Part("VestStripe", MeshGen.Box(0.54f, 0.12f, 0.18f),
            new Vector3(0f, 0.10f, 0.14f), Quaternion.identity, accent);
        Part("ShoulderStrap", MeshGen.Box(0.44f, 0.08f, 0.36f),
            new Vector3(0f, 0.34f, 0f), Quaternion.identity, accent);
    }

    GameObject Part(string name, Mesh mesh, Vector3 pos,
        Quaternion rot, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(visual, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, color);
        return go;
    }

    void Update()
    {
        if (visual == null) return;
        // Cheap idle motion (~48 items): slow spin + gentle bob.
        float t = Time.time * 1.6f + phase;
        visual.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
        var p = transform.position;
        p.y = baseY + Mathf.Sin(t) * 0.07f;
        transform.position = p;
    }

    void OnTriggerEnter(Collider other)
    {
        if (claimed || !other.CompareTag("Player")) return;
        var player = other.GetComponent<PlayerController>();
        var weapon = other.GetComponent<WeaponSystem>();
        if (player == null) return;
        claimed = true;
        switch (kind)
        {
            case LootKind.Weapon:
                weapon?.Equip(weaponType);
                weapon?.AddAmmo(amount);
                break;
            case LootKind.Ammo: weapon?.AddAmmo(amount); break;
            case LootKind.Medkit:
                other.GetComponent<Health>()?.Heal(amount);
                break;
            case LootKind.Armour: player.AddArmour(amount); break;
        }
        NZoneAudio.PlayPickup(transform.position);
        NZoneHaptics.Pickup();
        Destroy(gameObject);
    }
}
