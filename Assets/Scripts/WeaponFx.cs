// N Zone — WeaponFx.cs
// Pooled, allocation-free shot feedback for the Vivo Y21: a short
// muzzle flash, a bright tracer, and a small impact burst. This is
// the visual pair for gunshot audio/haptics/hit markers (secret-team
// interaction research: never require hearing/feeling to read an
// event). No particle system and no real-time light: a few dozen
// pooled transparent quads/boxes on the dependency-free NZone
// transparent shader, shared materials, zero per-shot allocation.
using System.Collections.Generic;
using UnityEngine;

public class WeaponFx : MonoBehaviour
{
    static WeaponFx instance;

    public static int TracersSpawned { get; private set; }
    public static int MuzzleFlashesSpawned { get; private set; }
    public static int ImpactsSpawned { get; private set; }
    public static int ActiveEffects =>
        instance == null ? 0 : instance.activeCount;

    sealed class FxItem
    {
        public GameObject go;
        public Transform tr;
        public Renderer[] renderers;
        public float age;
        public float life;
        public Vector3 startScale;
        public Vector3 velocity;
        public bool billboard;
        public bool active;
    }

    readonly List<FxItem> tracers = new List<FxItem>();
    readonly List<FxItem> flashes = new List<FxItem>();
    readonly List<FxItem> impacts = new List<FxItem>();
    int tracerCursor, flashCursor, impactCursor;
    int activeCount;

    static Material tracerMat;
    static Material flashMat;
    static Material impactMat;
    static Material hitImpactMat;

    public static void ClearAll()
    {
        if (instance == null) return;
        foreach (var pool in new[] { instance.tracers,
                                     instance.flashes,
                                     instance.impacts })
            foreach (var item in pool)
            {
                item.active = false;
                item.go.SetActive(false);
            }
        instance.activeCount = 0;
    }

    public static void Prewarm()
    {
        Ensure();
    }

    static WeaponFx Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("WeaponFx");
        instance = go.AddComponent<WeaponFx>();
        instance.BuildPool();
        return instance;
    }

    void Awake()
    {
        if (instance == null) instance = this;
    }

    void BuildPool()
    {
        if (tracers.Count > 0) return;
        tracerMat = NZoneMaterials.For("fabric",
            new Color(1.45f, 0.86f, 0.36f, 0.88f),
            Vector2.one, NZMatKind.Transparent);
        flashMat = NZoneMaterials.For("sunGlow",
            new Color(1.40f, 0.76f, 0.30f, 0.82f),
            Vector2.one, NZMatKind.Transparent);
        impactMat = NZoneMaterials.For("sunGlow",
            new Color(1.05f, 0.72f, 0.42f, 0.72f),
            Vector2.one, NZMatKind.Transparent);
        hitImpactMat = NZoneMaterials.For("sunGlow",
            new Color(1.25f, 0.28f, 0.18f, 0.80f),
            Vector2.one, NZMatKind.Transparent);

        for (int i = 0; i < 28; i++)
            tracers.Add(MakeItem("Tracer", MeshGen.Box(1f, 1f, 1f),
                tracerMat, false));
        for (int i = 0; i < 12; i++)
        {
            var item = MakeItem("MuzzleFlash", MeshGen.Quad(1f, 1f),
                flashMat, true);
            // Crossed second quad gives the flash volume from the
            // side without a particle system or a dynamic light.
            var cross = new GameObject("MuzzleFlashCross");
            cross.transform.SetParent(item.tr, false);
            cross.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            cross.AddComponent<MeshFilter>().sharedMesh =
                MeshGen.Quad(1f, 1f);
            var rend = cross.AddComponent<MeshRenderer>();
            if (flashMat != null) rend.sharedMaterial = flashMat;
            rend.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            item.renderers = item.go.GetComponentsInChildren<Renderer>(true);
            flashes.Add(item);
        }
        for (int i = 0; i < 28; i++)
            impacts.Add(MakeItem("Impact", MeshGen.Quad(1f, 1f),
                impactMat, true));
    }

    FxItem MakeItem(string itemName, Mesh mesh, Material mat,
                    bool billboard)
    {
        var go = new GameObject(itemName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        if (mat != null) rend.sharedMaterial = mat;
        rend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        go.SetActive(false);
        return new FxItem
        {
            go = go,
            tr = go.transform,
            renderers = new Renderer[] { rend },
            billboard = billboard,
        };
    }

    static FxItem Next(List<FxItem> pool, ref int cursor)
    {
        if (pool.Count == 0) return null;
        var item = pool[cursor % pool.Count];
        cursor++;
        return item;
    }

    void Activate(FxItem item, float life)
    {
        if (item == null) return;
        if (!item.active) activeCount++;
        item.active = true;
        item.age = 0f;
        item.life = Mathf.Max(0.01f, life);
        item.go.SetActive(true);
    }

    public static void Fire(Vector3 muzzle, Vector3 end,
                            WeaponType type, bool hitPerson,
                            Vector3 impactNormal)
    {
        var fx = Ensure();
        if (fx == null) return;
        Vector3 delta = end - muzzle;
        float dist = delta.magnitude;
        if (dist < 0.25f) return;
        Vector3 dir = delta / dist;

        bool heavy = type == WeaponType.Sniper ||
                     type == WeaponType.DMR ||
                     type == WeaponType.Shotgun ||
                     type == WeaponType.Revolver ||
                     type == WeaponType.LMG;
        float flashScale = heavy ? 0.48f :
            type == WeaponType.Pistol ? 0.27f : 0.36f;
        var flash = Next(fx.flashes, ref fx.flashCursor);
        if (flash != null)
        {
            flash.tr.position = muzzle + dir * 0.10f;
            flash.tr.rotation = Quaternion.LookRotation(dir) *
                Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            flash.startScale = new Vector3(flashScale, flashScale,
                                           flashScale);
            flash.tr.localScale = flash.startScale;
            flash.velocity = dir * 1.4f;
            fx.Activate(flash, heavy ? 0.085f : 0.065f);
            MuzzleFlashesSpawned++;
        }

        int tracerCount = type == WeaponType.Shotgun ? 4 : 1;
        for (int i = 0; i < tracerCount; i++)
        {
            Vector3 jitter = i == 0 ? Vector3.zero :
                new Vector3(Random.Range(-0.35f, 0.35f),
                            Random.Range(-0.22f, 0.22f),
                            Random.Range(-0.35f, 0.35f));
            Vector3 tracerEnd = end + jitter;
            Vector3 tracerDelta = tracerEnd - muzzle;
            float tracerDist = tracerDelta.magnitude;
            var tracer = Next(fx.tracers, ref fx.tracerCursor);
            if (tracer == null) continue;
            tracer.tr.position = muzzle + tracerDelta * 0.5f;
            tracer.tr.rotation =
                Quaternion.LookRotation(tracerDelta.normalized);
            float thickness = heavy ? 0.034f : 0.026f;
            tracer.startScale = new Vector3(thickness, thickness,
                                            tracerDist);
            tracer.tr.localScale = tracer.startScale;
            tracer.velocity = Vector3.zero;
            fx.Activate(tracer, 0.16f);
            TracersSpawned++;
        }

        var impact = Next(fx.impacts, ref fx.impactCursor);
        if (impact != null)
        {
            Vector3 n = impactNormal.sqrMagnitude > 0.01f
                ? impactNormal.normalized : -dir;
            impact.tr.position = end + n * 0.035f;
            impact.tr.rotation = Quaternion.LookRotation(n);
            float s = hitPerson ? 0.34f : heavy ? 0.46f : 0.34f;
            impact.startScale = new Vector3(s, s, s);
            impact.tr.localScale = impact.startScale * 0.45f;
            impact.velocity = n * 0.55f + Vector3.up * 0.35f;
            if (impact.renderers != null && impact.renderers.Length > 0)
                impact.renderers[0].sharedMaterial =
                    hitPerson ? hitImpactMat : impactMat;
            fx.Activate(impact, hitPerson ? 0.24f : 0.30f);
            ImpactsSpawned++;
        }
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        UpdatePool(tracers, dt, true);
        UpdatePool(flashes, dt, false);
        UpdatePool(impacts, dt, false);
    }

    void UpdatePool(List<FxItem> pool, float dt, bool shrinkWidth)
    {
        var cam = Camera.main;
        foreach (var item in pool)
        {
            if (!item.active) continue;
            item.age += dt;
            float t = item.age / item.life;
            if (t >= 1f)
            {
                item.active = false;
                item.go.SetActive(false);
                activeCount = Mathf.Max(0, activeCount - 1);
                continue;
            }
            item.tr.position += item.velocity * dt;
            if (shrinkWidth)
            {
                float width = 1f - t * 0.82f;
                item.tr.localScale = new Vector3(
                    item.startScale.x * width,
                    item.startScale.y * width,
                    item.startScale.z);
            }
            else if (item.billboard)
            {
                // Muzzle/impact cards face the camera while growing
                // then collapsing — readable from every angle.
                if (cam != null)
                    item.tr.rotation = Quaternion.LookRotation(
                        item.tr.position - cam.transform.position);
                float pulse = t < 0.35f
                    ? Mathf.Lerp(0.55f, 1.18f, t / 0.35f)
                    : Mathf.Lerp(1.18f, 0.12f, (t - 0.35f) / 0.65f);
                item.tr.localScale = item.startScale * pulse;
            }
        }
    }
}
