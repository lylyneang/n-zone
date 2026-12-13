// N Zone — MapBuilder.cs
// ORIGINAL Phnom map for N Zone. Cambodian-inspired, NOT a Free Fire map.
// Lyly: "កុំអោយដូច ក្នុង freefire map ពេក កុំអោយគេថាចម្លង"
// Do not copy Free Fire map layout, locations, names or assets (no Bermuda,
// Purgatory, Kalahari, etc.). This layout is our own:
//   North: Phnom hill (NO temple — Lyly removed it) + stone stairs
//   South: Khmer market (Psar) with stalls
//   East:  rice fields with irrigation channels
//   West:  beach and fishing huts
//   Centre: village of Khmer stilt houses around a pond
// Built procedurally from primitives so the project opens with no
// external assets. Replace primitives with original modelled assets later.
//
// IMPORTANT: the map is NOT built in Start any more. Building ~200
// primitives (plus everything else that used to run at startup) before
// the first frame made weak phones (Vivo Y21 / Helio P35) sit on a
// black screen. GameBootstrap now calls BuildRoutine() after the
// player presses Play, spread across frames behind a loading screen.
using System;
using System.Collections;
using UnityEngine;

public class MapBuilder : MonoBehaviour
{
    [Header("Map size")]
    public float mapSize = 400f; // 400 x 400 m play area

    public bool Built { get; private set; }

    // Build the whole map in one go (kept for compatibility; the game
    // itself uses BuildRoutine so weak phones never block on it).
    public void Build()
    {
        if (Built) return;
        Built = true;
        BuildGround();
        BuildPhnomHill();            // north — hill + stairs, NO temple
        BuildMarket();               // south
        BuildRiceFields();           // east
        BuildBeach();                // west
        BuildVillage();              // centre
        BuildPalmTrees();
    }

    // Same map, spread across frames, so the loading screen stays
    // alive on a weak CPU instead of freezing. Reports progress
    // 0..1 after each section so the loading screen can show where
    // it is (and a screenshot shows where it stopped, if it stops).
    public IEnumerator BuildRoutine(Action<float> progress = null)
    {
        if (Built) { progress?.Invoke(1f); yield break; }
        Built = true;
        const int units = 15;
        int done = 0;
        void Report() => progress?.Invoke(++done / (float)units);

        BuildGround(); Report(); yield return null;
        BuildPhnomHill(); Report(); yield return null;
        BuildMarket(); Report(); yield return null;
        BuildRiceFields(); Report(); yield return null;
        BuildBeach(); Report(); yield return null;
        BuildVillage(0, 4); Report(); yield return null;
        BuildVillage(4, 4); Report(); yield return null;
        // Palms are the biggest batch — split them across frames too.
        for (int batch = 0; batch < 8; batch++)
        {
            BuildPalmTrees(batch * 5, 5);
            Report();
            yield return null;
        }
    }

    // Flat-colour materials come from NZoneMaterials (tiny custom
    // diffuse shader — the built-in Standard shader can stall/hang
    // weak PowerVR drivers when it first compiles on device).
    static void Finish(GameObject go, Color c) => NZoneMaterials.Apply(go, c);

    // CreatePrimitive normally adds the collider, but engine code
    // stripping once removed the concrete collider classes from the
    // Android build (v1.0.2: primitives arrived with no colliders —
    // characters threw NullReferenceException and the ground had no
    // collision). BuildScript now disables engine stripping; this
    // guarantees the collider exists either way and names the
    // concrete types so stripping analysis keeps them.
    static void EnsureCollider<T>(GameObject go) where T : Collider
    {
        if (go.GetComponent<Collider>() != null) return;
        var col = go.AddComponent<T>();
        if (col is MeshCollider mesh)
        {
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) mesh.sharedMesh = filter.sharedMesh;
        }
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, Color c, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent ? parent.transform : transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        Finish(go, c);
        EnsureCollider<BoxCollider>(go);
        return go;
    }

    GameObject Cylinder(string name, Vector3 pos, Vector3 size, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        Finish(go, c);
        EnsureCollider<CapsuleCollider>(go);
        return go;
    }

    void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(transform, false);
        ground.transform.localScale = new Vector3(mapSize / 10f, 1f, mapSize / 10f);
        Finish(ground, new Color(0.45f, 0.65f, 0.3f));
        // The player stands on this via CharacterController + gravity.
        EnsureCollider<MeshCollider>(ground);
    }

    void BuildPhnomHill()
    {
        // Hill: stepped cones, north side at (0, 0, 120).
        // NO temple: Lyly said "ដក ប្រាសាទ" (remove the temple).
        // Summit is a flat stone lookout platform instead.
        Cylinder("PhnomHillBase", new Vector3(0, 4, 120), new Vector3(70, 8, 70), new Color(0.4f, 0.55f, 0.3f));
        Cylinder("PhnomHillTop", new Vector3(0, 10, 120), new Vector3(40, 6, 40), new Color(0.45f, 0.6f, 0.32f));
        Box("SummitLookout", new Vector3(0, 13.2f, 120), new Vector3(10, 0.4f, 8), new Color(0.6f, 0.6f, 0.58f));
        // Stone stairs up the hill, south face.
        for (int i = 0; i < 12; i++)
            Box($"Stair{i}", new Vector3(0, 0.5f + i * 0.9f, 88f + i * 2.6f), new Vector3(4, 0.5f, 1.2f), new Color(0.6f, 0.6f, 0.58f));
    }

    void BuildMarket()
    {
        // Psar N Zone market, south at (0, 0, -120): 6 stalls, own names.
        string[] stalls = { "Psar_BanhChao", "Psar_Fruit", "Psar_Fish", "Psar_Clothes", "Psar_Drinks", "Psar_Tools" };
        for (int i = 0; i < stalls.Length; i++)
        {
            float x = -25f + i * 10f;
            Box(stalls[i] + "_Counter", new Vector3(x, 0.6f, -120), new Vector3(4, 1.2f, 2), new Color(0.6f, 0.45f, 0.3f));
            Box(stalls[i] + "_Roof", new Vector3(x, 2.2f, -120), new Vector3(5, 0.3f, 3), new Color(0.2f, 0.5f, 0.6f));
        }
    }

    void BuildRiceFields()
    {
        // East (x 100..170): flooded green plots separated by bunds.
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
                Box($"RiceField_{r}_{c}", new Vector3(110 + c * 22f, 0.1f, -40 + r * 25f),
                    new Vector3(18, 0.2f, 20), new Color(0.35f, 0.7f, 0.3f));
    }

    void BuildBeach()
    {
        // West (x -170..-110): sand strip + fishing huts + boats.
        Box("BeachSand", new Vector3(-145, 0.1f, 0), new Vector3(60, 0.2f, 200), new Color(0.9f, 0.82f, 0.6f));
        Box("Sea", new Vector3(-185, 0.05f, 0), new Vector3(20, 0.1f, 200), new Color(0.15f, 0.45f, 0.65f));
        for (int i = 0; i < 3; i++)
            Box($"FishingHut{i}", new Vector3(-140, 1.5f, -50 + i * 50f), new Vector3(5, 3, 4), new Color(0.55f, 0.4f, 0.25f));
    }

    void BuildVillage() => BuildVillage(0, 8);

    void BuildVillage(int startHouse, int houseCount)
    {
        // Centre village: 8 Khmer stilt houses around a pond — original layout.
        for (int i = startHouse; i < startHouse + houseCount; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 45f, 0, Mathf.Sin(a) * 45f);
            var house = new GameObject($"StiltHouse{i}");
            house.transform.SetParent(transform, false);
            house.transform.localPosition = p;
            Box("HouseBody", new Vector3(0, 2.5f, 0), new Vector3(6, 2.5f, 5), new Color(0.65f, 0.5f, 0.35f), house.transform);
            Box("HouseRoof", new Vector3(0, 4.2f, 0), new Vector3(7, 0.4f, 6), new Color(0.5f, 0.2f, 0.12f), house.transform);
            for (int s = 0; s < 4; s++)
                Box($"Stilt{s}", new Vector3(s < 2 ? -2.5f : 2.5f, 0.75f, s % 2 == 0 ? -2f : 2f),
                    new Vector3(0.3f, 1.5f, 0.3f), new Color(0.4f, 0.3f, 0.2f), house.transform);
        }
        if (startHouse + houseCount >= 8)
            Cylinder("VillagePond", new Vector3(0, 0.1f, 0), new Vector3(16, 0.2f, 16), new Color(0.2f, 0.5f, 0.6f));
    }

    void BuildPalmTrees() => BuildPalmTrees(0, 40);

    void BuildPalmTrees(int startIndex, int count)
    {
        // Scattered palms, avoiding the hill/market footprints.
        for (int i = startIndex; i < startIndex + count; i++)
        {
            float x = UnityEngine.Random.Range(-170f, 170f), z = UnityEngine.Random.Range(-170f, 170f);
            if (Mathf.Abs(z - 120f) < 40f && Mathf.Abs(x) < 40f) continue;
            var palm = new GameObject($"Palm{i}");
            palm.transform.SetParent(transform, false);
            palm.transform.localPosition = new Vector3(x, 0, z);
            Cylinder("Trunk", new Vector3(x, 3, z), new Vector3(0.6f, 6, 0.6f), new Color(0.5f, 0.38f, 0.25f));
            Box("Fronds", new Vector3(x, 6.5f, z), new Vector3(4, 0.3f, 4), new Color(0.25f, 0.6f, 0.25f));
        }
    }
}
