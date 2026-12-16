// N Zone — SeededVariation.cs
// Secret-research tech: seeded per-match variation of the Phnom map.
// Every match gets a seed; the seed deterministically decides loot
// placement/tiers, bot spawn points, the zone centre offset and the
// airdrop location/time, so no two matches play the same — while the
// same seed always reproduces the exact same match (replays, tests,
// fair rematches).
//
// Determinism rules:
//   - System.Random(seed) only. UnityEngine.Random is NEVER touched,
//     so MapBuilder's scatter is not disturbed.
//   - GeneratePlan(seed) is pure: same seed -> identical plan.
// Fairness guardrails (see GeneratePlan):
//   - Every POI area gets at least one weapon; hot centre (village /
//     market) rolls higher tiers, the safe spawn edge rolls low.
//   - Bot spawns are >= 65 m from the player spawn (-80,-60) and
//     spread across distinct areas of the map.
//   - Zone centre stays within 55 m of the map centre; the airdrop
//     lands within 90 m of centre, never in the pond/sea/hill.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

public static class SeededVariation
{
    public class LootSpawn
    {
        public Vector3 Position;
        public LootKind Kind;
        public WeaponType Weapon;
        public int Amount;
        public int Tier;      // 0 common, 1 uncommon, 2 rare, 3 epic
        public string Poi;
    }

    public class Plan
    {
        public int Seed;
        public List<LootSpawn> Loot = new List<LootSpawn>();
        public List<Vector3> BotSpawns = new List<Vector3>();
        public Vector3 ZoneCentre;
        public Vector3 AirdropPosition;
        public float AirdropTimeSeconds;
    }

    public static int CurrentSeed { get; private set; }
    public static Plan CurrentPlan { get; private set; }

    static int? forcedSeed;

    // Forces the seed of the next BeginMatch (tests / rematch). The
    // forced seed is consumed by that BeginMatch.
    public static void SetSeedForTest(int seed) { forcedSeed = seed; }
    public static void ClearSeedForTest() { forcedSeed = null; }

    // Starts a match's variation: picks a seed (forced test seed, an
    // explicit seed, or a fresh time/GUID seed) and stores the plan.
    public static Plan BeginMatch(int? seed = null)
    {
        int chosen;
        if (seed.HasValue) chosen = seed.Value;
        else if (forcedSeed.HasValue) { chosen = forcedSeed.Value; forcedSeed = null; }
        else chosen = Guid.NewGuid().GetHashCode()
                      ^ (int)(DateTime.UtcNow.Ticks & 0x7fffffff);
        if (chosen == 0) chosen = 1234567; // CurrentSeed 0 means "none"
        CurrentSeed = chosen;
        CurrentPlan = GeneratePlan(chosen);
        Debug.Log($"[Seed] match seed {chosen}: {CurrentPlan.Loot.Count} loot, " +
                  $"zone centre {CurrentPlan.ZoneCentre}, airdrop " +
                  $"{CurrentPlan.AirdropPosition} at {CurrentPlan.AirdropTimeSeconds:0}s");
        return CurrentPlan;
    }

    // ---- POI table -------------------------------------------------
    // Hotness 0 (safe edge) .. 2 (hot centre) drives tier/weapon rolls.
    struct Poi
    {
        public string Name;
        public Vector2 Centre;
        public float MinR, MaxR;   // ring the loot is jittered inside
        public int MinCount, MaxCount;
        public int Hotness;
    }

    static readonly Poi[] Pois =
    {
        // Village ring around the pond (pond r=11, houses at r=46):
        // loot stays on the open plaza ring between them.
        new Poi { Name = "Village", Centre = new Vector2(0, 0),
                  MinR = 15f, MaxR = 34f, MinCount = 10, MaxCount = 12, Hotness = 2 },
        // Market stalls line z=-120, x=-27.5..27.5; loot ringed
        // around them (stall row itself is rejected in IsClear).
        new Poi { Name = "Market", Centre = new Vector2(0, -120),
                  MinR = 7f, MaxR = 30f, MinCount = 8, MaxCount = 10, Hotness = 2 },
        // Hill base radius is 38; loot rings the foot of the hill.
        new Poi { Name = "Hill", Centre = new Vector2(0, 120),
                  MinR = 41f, MaxR = 54f, MinCount = 5, MaxCount = 7, Hotness = 1 },
        new Poi { Name = "Rice", Centre = new Vector2(135, 0),
                  MinR = 6f, MaxR = 34f, MinCount = 6, MaxCount = 8, Hotness = 1 },
        new Poi { Name = "Beach", Centre = new Vector2(-142, 0),
                  MinR = 6f, MaxR = 30f, MinCount = 5, MaxCount = 7, Hotness = 1 },
        // Safe edge near the player spawn: low tiers only, and never
        // closer than 10 m (no free weapon at the spawn point).
        new Poi { Name = "Spawn", Centre = new Vector2(-80, -60),
                  MinR = 10f, MaxR = 26f, MinCount = 4, MaxCount = 6, Hotness = 0 },
    };

    static readonly Vector2 PlayerSpawn = new Vector2(-80f, -60f);

    // Bot spawn areas: one bot per shuffled area, so the 5 bots are
    // always spread over the whole map. Every area is >65 m from the
    // player spawn even at its closest jitter point (checked again
    // per-point in GeneratePlan).
    struct SpawnArea { public Vector2 Centre; public float MinR, MaxR; }
    static readonly SpawnArea[] BotAreas =
    {
        new SpawnArea { Centre = new Vector2(0, 0),      MinR = 18f, MaxR = 32f }, // village
        new SpawnArea { Centre = new Vector2(0, -120),   MinR = 10f, MaxR = 26f }, // market
        new SpawnArea { Centre = new Vector2(0, 120),    MinR = 43f, MaxR = 56f }, // hill foot
        new SpawnArea { Centre = new Vector2(135, 0),    MinR = 8f,  MaxR = 30f }, // rice
        new SpawnArea { Centre = new Vector2(-142, 25),  MinR = 8f,  MaxR = 24f }, // beach N
        new SpawnArea { Centre = new Vector2(120, -115), MinR = 6f,  MaxR = 28f }, // SE fields
        new SpawnArea { Centre = new Vector2(120, 110),  MinR = 6f,  MaxR = 28f }, // NE
        new SpawnArea { Centre = new Vector2(-120, 110), MinR = 6f,  MaxR = 28f }, // NW
        new SpawnArea { Centre = new Vector2(65, -65),   MinR = 6f,  MaxR = 24f }, // centre SE
        new SpawnArea { Centre = new Vector2(65, 65),    MinR = 6f,  MaxR = 24f }, // centre NE
        new SpawnArea { Centre = new Vector2(-15, -160), MinR = 6f,  MaxR = 24f }, // south edge
        new SpawnArea { Centre = new Vector2(-60, 70),   MinR = 6f,  MaxR = 24f }, // centre NW
        new SpawnArea { Centre = new Vector2(160, -60),  MinR = 6f,  MaxR = 20f }, // far east
    };

    public static Plan GeneratePlan(int seed)
    {
        var rng = new System.Random(seed);
        var plan = new Plan { Seed = seed };

        // ---- Loot: 38..50 items total across the six POIs. ----
        foreach (var poi in Pois)
        {
            int count = rng.Next(poi.MinCount, poi.MaxCount + 1);
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = SampleClear(rng, poi.Centre, poi.MinR, poi.MaxR, plan.Loot);
                // First item in every POI is a guaranteed weapon.
                var spawn = i == 0
                    ? RollWeapon(rng, poi)
                    : RollLoot(rng, poi);
                spawn.Position = new Vector3(pos.x, 0.55f, pos.y);
                spawn.Poi = poi.Name;
                plan.Loot.Add(spawn);
            }
        }

        // ---- Bot spawns: shuffled distinct areas, fair distances. ----
        var areas = new List<SpawnArea>(BotAreas);
        for (int i = areas.Count - 1; i > 0; i--) // Fisher-Yates, seeded
        {
            int j = rng.Next(i + 1);
            var tmp = areas[i]; areas[i] = areas[j]; areas[j] = tmp;
        }
        for (int i = 0; i < 10 && i < areas.Count; i++) // 10 bots
        {
            Vector2 pos = Vector2.zero;
            bool ok = false;
            for (int attempt = 0; attempt < 40 && !ok; attempt++)
            {
                pos = RingPoint(rng, areas[i].Centre, areas[i].MinR, areas[i].MaxR);
                ok = IsClear(pos)
                     && Vector2.Distance(pos, PlayerSpawn) >= 65f
                     && MinBotSeparation(plan.BotSpawns, pos) >= 16f;
            }
            if (!ok)
            {
                // Deterministic fallback: area centre pushed out to a
                // fair distance from the player spawn if needed.
                pos = areas[i].Centre;
                Vector2 away = pos - PlayerSpawn;
                if (away.magnitude < 70f)
                    pos = PlayerSpawn + (away.sqrMagnitude > 0.01f
                        ? away.normalized : Vector2.right) * 75f;
                pos.x = Mathf.Clamp(pos.x, -172f, 172f);
                pos.y = Mathf.Clamp(pos.y, -172f, 172f);
            }
            plan.BotSpawns.Add(new Vector3(pos.x, 0f, pos.y));
        }

        // ---- Zone centre: offset up to 55 m, final zone stays fair. ----
        Vector2 zone = DiscPoint(rng, Vector2.zero, 55f);
        plan.ZoneCentre = new Vector3(zone.x, 0f, zone.y);

        // ---- Airdrop: 25..90 m from centre, on clear ground. ----
        Vector2 drop = new Vector2(30f, -30f);
        for (int attempt = 0; attempt < 60; attempt++)
        {
            Vector2 candidate = RingPoint(rng, Vector2.zero, 25f, 90f);
            if (IsClear(candidate)) { drop = candidate; break; }
        }
        plan.AirdropPosition = new Vector3(drop.x, 0f, drop.y);
        plan.AirdropTimeSeconds = 75f + (float)rng.NextDouble() * 45f; // 75..120 s

        return plan;
    }

    // Stable textual fingerprint of a plan (invariant culture, fixed
    // precision) so tests can prove same-seed equality.
    public static string PlanSignature(Plan plan)
    {
        if (plan == null) return "null";
        var sb = new StringBuilder();
        sb.Append("seed=").Append(plan.Seed);
        foreach (var loot in plan.Loot)
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "|L{0},{1},{2:0.00},{3:0.00},{4},{5},{6}",
                loot.Poi, loot.Kind, loot.Position.x, loot.Position.z,
                loot.Weapon, loot.Amount, loot.Tier);
        foreach (var bot in plan.BotSpawns)
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "|B{0:0.00},{1:0.00}", bot.x, bot.z);
        sb.AppendFormat(CultureInfo.InvariantCulture,
            "|Z{0:0.00},{1:0.00}|A{2:0.00},{3:0.00},{4:0.0}",
            plan.ZoneCentre.x, plan.ZoneCentre.z,
            plan.AirdropPosition.x, plan.AirdropPosition.z,
            plan.AirdropTimeSeconds);
        // FNV-1a hash of the full text: short, stable, seed-sensitive.
        uint hash = 2166136261u;
        string text = sb.ToString();
        foreach (char c in text) { hash ^= c; hash *= 16777619u; }
        return hash.ToString("x8", CultureInfo.InvariantCulture) + ":" + text;
    }

    // ---- rolls ------------------------------------------------------

    static LootSpawn RollLoot(System.Random rng, Poi poi)
    {
        double roll = rng.NextDouble();
        // Hot areas: more armour/medkits worth fighting over.
        double weaponCut = 0.30, ammoCut = 0.58;
        double medkitCut = poi.Hotness >= 2 ? 0.80 : 0.78;
        if (roll < weaponCut) return RollWeapon(rng, poi);
        if (roll < ammoCut)
            return new LootSpawn
            {
                Kind = LootKind.Ammo, Weapon = WeaponType.AR,
                Amount = 20 + rng.Next(0, 5) * 10, // 20..60
                Tier = RollTier(rng, poi.Hotness),
            };
        if (roll < medkitCut)
            return new LootSpawn
            {
                Kind = LootKind.Medkit, Weapon = WeaponType.AR,
                Amount = poi.Hotness >= 2 ? 50 : 30,
                Tier = RollTier(rng, poi.Hotness),
            };
        return new LootSpawn
        {
            Kind = LootKind.Armour, Weapon = WeaponType.AR,
            Amount = poi.Hotness >= 2 ? 50 : 30,
            Tier = RollTier(rng, poi.Hotness),
        };
    }

    static LootSpawn RollWeapon(System.Random rng, Poi poi)
    {
        WeaponType weapon;
        int tier;
        double roll = rng.NextDouble();
        if (poi.Hotness >= 2)
        {
            // Hot centre: rifles/SMGs, snipers worth the risk.
            weapon = roll < 0.20 ? WeaponType.AR
                   : roll < 0.34 ? WeaponType.Ranger
                   : roll < 0.46 ? WeaponType.Carbine
                   : roll < 0.58 ? WeaponType.SMG
                   : roll < 0.70 ? WeaponType.Shotgun
                   : roll < 0.79 ? WeaponType.LMG
                   : roll < 0.88 ? WeaponType.DMR
                   : roll < 0.96 ? WeaponType.Sniper
                   : WeaponType.Revolver;
            tier = weapon == WeaponType.Sniper ||
                   weapon == WeaponType.DMR ||
                   weapon == WeaponType.LMG ? 3 : (roll < 0.5 ? 2 : 3);
        }
        else if (poi.Hotness == 1)
        {
            weapon = roll < 0.18 ? WeaponType.AR
                   : roll < 0.30 ? WeaponType.Ranger
                   : roll < 0.42 ? WeaponType.Carbine
                   : roll < 0.56 ? WeaponType.SMG
                   : roll < 0.70 ? WeaponType.Shotgun
                   : roll < 0.78 ? WeaponType.LMG
                   : roll < 0.86 ? WeaponType.DMR
                   : roll < 0.92 ? WeaponType.Sniper
                   : roll < 0.97 ? WeaponType.Revolver
                   : WeaponType.Pistol;
            tier = weapon == WeaponType.Sniper ||
                   weapon == WeaponType.DMR ? 2 : (roll < 0.5 ? 1 : 2);
        }
        else
        {
            // Safe edge: basic guns only, nothing match-deciding.
            weapon = roll < 0.45 ? WeaponType.Pistol
                   : roll < 0.62 ? WeaponType.Revolver
                   : roll < 0.82 ? WeaponType.Shotgun
                   : roll < 0.94 ? WeaponType.SMG
                   : WeaponType.Carbine;
            tier = roll < 0.6 ? 0 : 1;
        }
        return new LootSpawn
        {
            Kind = LootKind.Weapon, Weapon = weapon,
            Amount = 30, Tier = tier,
        };
    }

    static int RollTier(System.Random rng, int hotness)
    {
        double roll = rng.NextDouble();
        if (hotness >= 2) return roll < 0.25 ? 1 : roll < 0.70 ? 2 : 3;
        if (hotness == 1) return roll < 0.45 ? 0 : roll < 0.85 ? 1 : 2;
        return roll < 0.70 ? 0 : 1;
    }

    // ---- placement helpers -------------------------------------------

    static Vector2 RingPoint(System.Random rng, Vector2 centre, float minR, float maxR)
    {
        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
        // sqrt keeps density even across the ring's area.
        float t = (float)rng.NextDouble();
        float r = Mathf.Sqrt(Mathf.Lerp(minR * minR, maxR * maxR, t));
        return centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
    }

    static Vector2 DiscPoint(System.Random rng, Vector2 centre, float maxR) =>
        RingPoint(rng, centre, 0f, maxR);

    static Vector2 SampleClear(System.Random rng, Vector2 centre,
        float minR, float maxR, List<LootSpawn> placed)
    {
        Vector2 best = centre + Vector2.right * minR;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Vector2 pos = RingPoint(rng, centre, minR, maxR);
            if (!IsClear(pos)) continue;
            best = pos;
            bool separated = true;
            foreach (var other in placed)
            {
                float dx = other.Position.x - pos.x;
                float dz = other.Position.z - pos.y;
                if (dx * dx + dz * dz < 6.25f) { separated = false; break; } // 2.5 m
            }
            if (separated) return pos;
        }
        return best; // clear of geometry even if a little close to loot
    }

    static float MinBotSeparation(List<Vector3> spawns, Vector2 pos)
    {
        float min = float.MaxValue;
        foreach (var s in spawns)
            min = Mathf.Min(min, Vector2.Distance(pos, new Vector2(s.x, s.z)));
        return min;
    }

    // Ground that loot/bots/airdrop may occupy: inside the map, out of
    // the pond, houses, market stalls, beach huts, hill slope, rice
    // irrigation channels and the sea.
    static bool IsClear(Vector2 p)
    {
        if (Mathf.Abs(p.x) > 172f || Mathf.Abs(p.y) > 172f) return false;
        if (p.magnitude < 14f) return false;                       // pond
        if (Vector2.Distance(p, new Vector2(0f, 120f)) < 40f) return false; // hill
        if (Mathf.Abs(p.y + 120f) < 4.5f && Mathf.Abs(p.x) < 34f) return false; // stalls
        for (int i = 0; i < 8; i++)                                // village houses
        {
            float a = i * Mathf.PI * 2f / 8f + 0.39f;
            var house = new Vector2(Mathf.Cos(a) * 46f, Mathf.Sin(a) * 46f);
            if (Vector2.Distance(p, house) < 8.5f) return false;
        }
        for (int i = 0; i < 3; i++)                                // beach huts
            if (Vector2.Distance(p, new Vector2(-138f, -55f + i * 55f)) < 7.5f)
                return false;
        if (p.x > 100f && p.x < 170f && Mathf.Abs(p.y) < 58f)      // rice channels
            if (Mathf.Abs(p.x - 112f) < 3.5f || Mathf.Abs(p.x - 135f) < 3.5f)
                return false;
        if (Vector2.Distance(p, PlayerSpawn) < 9f) return false;   // no spawn loot
        return true;
    }

    // ---- world spawning (called by GameBootstrap after the map) -----

    static GameObject lootRoot;
    static GameObject airdropObject;

    // (Re)spawns all planned loot under one root. Any previous seeded
    // loot/airdrop is destroyed first, so a retry after a loading
    // error never duplicates items.
    public static GameObject SpawnLoot(Plan plan)
    {
        ClearSpawned();
        lootRoot = new GameObject("SeededLootRoot");
        if (plan == null) return lootRoot;
        foreach (var spawn in plan.Loot)
        {
            var go = new GameObject($"Loot_{spawn.Poi}_{spawn.Kind}");
            go.transform.SetParent(lootRoot.transform, false);
            go.transform.position = spawn.Position;
            var item = go.AddComponent<LootItem>();
            item.Configure(spawn.Kind, spawn.Weapon, spawn.Amount, spawn.Tier);
        }
        Debug.Log($"[Seed] spawned {plan.Loot.Count} loot items");
        return lootRoot;
    }

    public static GameObject SpawnAirdrop(Plan plan)
    {
        if (airdropObject != null) UnityEngine.Object.DestroyImmediate(airdropObject);
        airdropObject = new GameObject("SeededAirdrop");
        if (plan == null) return airdropObject;
        airdropObject.transform.position = plan.AirdropPosition;
        var crate = airdropObject.AddComponent<AirdropCrate>();
        crate.Configure(plan);
        return airdropObject;
    }

    public static void ClearSpawned()
    {
        // DestroyImmediate (not deferred Destroy) so a same-frame
        // retry can never leave two roots for tests to double-count.
        if (lootRoot != null) UnityEngine.Object.DestroyImmediate(lootRoot);
        if (airdropObject != null) UnityEngine.Object.DestroyImmediate(airdropObject);
        lootRoot = null;
        airdropObject = null;
        // Sweep orphans from an earlier session of this component.
        foreach (var name in new[] { "SeededLootRoot", "SeededAirdrop" })
        {
            var orphan = GameObject.Find(name);
            if (orphan != null) UnityEngine.Object.DestroyImmediate(orphan);
        }
    }
}

// The airdrop: a red smoke column marks the spot from match start; at
// the planned time a crate under a parachute descends from 70 m over
// ~12 s, lands, and becomes a high-tier pickup (rifle/sniper + armour
// + ammo). Trigger-only colliders throughout — it never blocks anyone.
public class AirdropCrate : MonoBehaviour
{
    const float DropHeight = 70f;
    const float FallSeconds = 12f;

    float dropTime = 90f;
    WeaponType weapon = WeaponType.AR;
    float elapsed;
    int stage; // 0 waiting, 1 falling, 2 landed, 3 claimed
    Transform crate;
    GameObject canopy;
    GameObject smoke;
    BoxCollider trigger;

    public void Configure(SeededVariation.Plan plan)
    {
        dropTime = plan.AirdropTimeSeconds;
        // Deterministic from the seed: half the matches drop a sniper.
        weapon = (plan.Seed & 1) == 0 ? WeaponType.Sniper : WeaponType.AR;
        BuildVisuals();
    }

    void BuildVisuals()
    {
        // Smoke/flare column: thin transparent red cylinder shown
        // only shortly before the drop, so it reads as a flare cue
        // rather than a permanent beam across the map.
        smoke = Part("AirdropSmoke", MeshGen.TaperedCyl(0.7f, 1.5f, 34f, 12),
            new Vector3(0f, 17f, 0f), Quaternion.identity,
            new Color(0.9f, 0.22f, 0.14f, 0.16f), NZMatKind.Transparent);
        smoke.transform.SetParent(transform, false);
        smoke.SetActive(false);

        crate = new GameObject("AirdropCrateBody").transform;
        crate.SetParent(transform, false);
        crate.localPosition = new Vector3(0f, DropHeight, 0f);
        var box = Part("Crate", MeshGen.Box(1.5f, 1.1f, 1.5f), Vector3.zero,
            Quaternion.identity, new Color(0.32f, 0.42f, 0.28f), NZMatKind.Diffuse);
        box.transform.SetParent(crate, false);
        var lid = Part("CrateLid", MeshGen.Box(1.6f, 0.18f, 1.6f),
            new Vector3(0f, 0.62f, 0f), Quaternion.identity,
            new Color(0.85f, 0.25f, 0.18f), NZMatKind.Diffuse);
        lid.transform.SetParent(crate, false);
        var stripe = Part("CrateStripe", MeshGen.Box(1.54f, 0.22f, 1.54f),
            new Vector3(0f, -0.1f, 0f), Quaternion.identity,
            new Color(0.95f, 0.75f, 0.20f), NZMatKind.Diffuse);
        stripe.transform.SetParent(crate, false);

        // Parachute canopy: flattened cone above the crate.
        canopy = Part("Parachute", MeshGen.Cone(2.6f, 1.1f, 16),
            new Vector3(0f, 2.4f, 0f), Quaternion.identity,
            new Color(0.88f, 0.30f, 0.22f), NZMatKind.Diffuse);
        canopy.transform.SetParent(crate, false);

        // Pickup trigger sits on the root (so OnTriggerEnter reaches
        // this component) at the landing spot, disabled until landed.
        trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.9f, 0f);
        trigger.size = new Vector3(2.6f, 2.2f, 2.6f);
        trigger.enabled = false;

        crate.gameObject.SetActive(false); // appears at drop time
    }

    static GameObject Part(string name, Mesh mesh, Vector3 pos,
        Quaternion rot, Color color, NZMatKind kind)
    {
        var go = new GameObject(name);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, null, color, Vector2.one, kind);
        return go;
    }

    void Update()
    {
        if (stage >= 3) return;
        // The clock only runs during play (not menu/pause/loading).
        if (GameManager.Instance != null &&
            GameManager.Instance.State != MatchState.Playing) return;
        elapsed += Time.deltaTime;
        if (smoke != null && stage <= 2)
            smoke.SetActive(elapsed >= dropTime - 8f);

        if (stage == 0 && elapsed >= dropTime)
        {
            stage = 1;
            crate.gameObject.SetActive(true);
            NZoneAudio.PlayZoneWarning();
            Debug.Log($"[Seed] airdrop falling at {transform.position}");
        }
        if (stage == 1)
        {
            float t = Mathf.Clamp01((elapsed - dropTime) / FallSeconds);
            // Ease-out descent with a gentle sway, like a real canopy.
            float y = Mathf.Lerp(DropHeight, 0.6f, 1f - (1f - t) * (1f - t));
            float sway = Mathf.Sin(elapsed * 1.4f) * 1.2f * (1f - t);
            crate.localPosition = new Vector3(sway, y, sway * 0.6f);
            crate.localRotation = Quaternion.Euler(
                Mathf.Sin(elapsed * 1.1f) * 4f * (1f - t), elapsed * 6f, 0f);
            if (t >= 1f)
            {
                stage = 2;
                crate.localPosition = new Vector3(0f, 0.6f, 0f);
                crate.localRotation = Quaternion.identity;
                if (canopy != null) canopy.SetActive(false);
                trigger.enabled = true;
                NZoneHaptics.ZonePulse();
                Debug.Log("[Seed] airdrop landed");
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (stage != 2 || !other.CompareTag("Player")) return;
        var player = other.GetComponent<PlayerController>();
        if (player == null) return;
        var weaponSystem = other.GetComponent<WeaponSystem>();
        weaponSystem?.Equip(weapon);
        weaponSystem?.AddAmmo(90);
        player.AddArmour(50);
        NZoneAudio.PlayPickup(transform.position);
        NZoneHaptics.Pickup();
        stage = 3;
        Destroy(gameObject);
    }
}
