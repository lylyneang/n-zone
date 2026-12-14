// N Zone — WeaponFx.cs
// Pooled, allocation-free shot feedback for the Vivo Y21: a clear
// muzzle flash, a VISIBLE TRAVELLING bullet (bright glow head +
// thick elongated trail), and an impact burst on arrival. This is
// the visual pair for gunshot audio/haptics/hit markers (secret-team
// interaction research: never require hearing/feeling to read an
// event). No particle system and no real-time light: pooled
// transparent boxes/quads on the dependency-free NZone transparent
// shader, shared materials, zero per-shot allocation.
//
// v1.5.0 priority fix (Lyly: "I don't see bullets fly to the bot"):
// the old tracer was a thin (0.026-0.034 m) STATIC full-length box
// shown for 0.16 s. From the third-person behind-player camera it
// is strongly foreshortened along the view axis, so nothing visibly
// travelled. Now each shot spawns a projectile that visibly flies
// muzzle -> end: a camera-facing glow head (the bright dot the eye
// tracks even when looking straight down the shot line) plus a
// 0.06-0.10 m thick trail behind it, at an exaggerated readable
// speed (~70-110 m/s, travel clamped to ~0.18-0.50 s). The impact
// burst (red/orange and large on a person) fires when the bullet
// ARRIVES, not at the trigger pull. Player bullets are warm
// yellow-white; bot bullets are orange-red so incoming fire reads
// differently. Shotgun pellets each get their own projectile.
// Works the same hip-fire and snap/ADS: it is pure world-space FX.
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

    // ---- v1.5.0 diagnostics ----
    // Player/Bot counts are per projectile (a shotgun blast adds
    // one per pellet), matching TracersSpawned.
    public static int PlayerTracersSpawned { get; private set; }
    public static int BotTracersSpawned { get; private set; }
    // Currently travelling/visible tracers, counted live from the
    // pool so screenshots/tests always see the true value.
    public static int ActiveTracers
    {
        get
        {
            if (instance == null) return 0;
            int count = 0;
            foreach (var item in instance.tracers)
                if (item.active) count++;
            return count;
        }
    }
    public static Vector3 LastTracerStart { get; private set; }
    public static Vector3 LastTracerEnd { get; private set; }
    public static bool LastTracerWasPlayer { get; private set; }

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

        // Travelling-bullet state (tracer pool only).
        public Transform trailTr;
        public Transform headTr;
        public Vector3 from;
        public Vector3 to;
        public float dist;
        public float thickness;
        public float trailLength;
        public float headScale;
        public bool spawnImpact;
        public bool hitPerson;
        public bool heavy;
        public Vector3 impactNormal;
    }

    readonly List<FxItem> tracers = new List<FxItem>();
    readonly List<FxItem> flashes = new List<FxItem>();
    readonly List<FxItem> impacts = new List<FxItem>();
    int tracerCursor, flashCursor, impactCursor;
    int activeCount;

    static Material playerTrailMat;
    static Material botTrailMat;
    static Material playerHeadMat;
    static Material botHeadMat;
    static Material flashMat;
    static Material neonTrailMat;
    static Material neonHeadMat;
    static Material neonFlashMat;
    public static bool LastTracerWasNeon { get; private set; }
    static Material impactMat;
    static Material hitImpactMat;

    public static void ClearAll()
    {
        if (instance == null) return;
        ClearPool(instance.tracers);
        ClearPool(instance.flashes);
        ClearPool(instance.impacts);
        instance.activeCount = 0;
    }

    static void ClearPool(List<FxItem> pool)
    {
        foreach (var item in pool)
        {
            item.active = false;
            item.spawnImpact = false;
            item.go.SetActive(false);
        }
    }

    public static void Prewarm()
    {
        Ensure();
    }

    static WeaponFx Ensure()
    {
        if (instance != null)
        {
            instance.BuildPool();
            return instance;
        }
        var go = new GameObject("WeaponFx");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WeaponFx>();
        instance.BuildPool();
        return instance;
    }

    void Awake()
    {
        if (instance == null) instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void BuildPool()
    {
        if (tracers.Count > 0) return;
        // Bright warm yellow-white for the player's bullets,
        // orange-red for bots'. Colours > 1 so they pop against
        // sky/ground on a dim phone screen; alpha near-opaque so
        // the bullet never washes out.
        playerTrailMat = NZoneMaterials.For("fabric",
            new Color(1.65f, 1.30f, 0.55f, 0.95f),
            Vector2.one, NZMatKind.Transparent);
        botTrailMat = NZoneMaterials.For("fabric",
            new Color(1.65f, 0.55f, 0.20f, 0.95f),
            Vector2.one, NZMatKind.Transparent);
        playerHeadMat = NZoneMaterials.For("sunGlow",
            new Color(1.80f, 1.55f, 0.90f, 0.98f),
            Vector2.one, NZMatKind.Transparent);
        botHeadMat = NZoneMaterials.For("sunGlow",
            new Color(1.80f, 0.70f, 0.30f, 0.98f),
            Vector2.one, NZMatKind.Transparent);
        neonTrailMat = NZoneMaterials.For("fabric",
            new Color(0.05f, 1.55f, 1.85f, 0.96f),
            Vector2.one, NZMatKind.Transparent);
        neonHeadMat = NZoneMaterials.For("sunGlow",
            new Color(0.35f, 1.75f, 2.0f, 0.98f),
            Vector2.one, NZMatKind.Transparent);
        neonFlashMat = NZoneMaterials.For("sunGlow",
            new Color(0.25f, 1.45f, 1.80f, 0.92f),
            Vector2.one, NZMatKind.Transparent);
        flashMat = NZoneMaterials.For("sunGlow",
            new Color(1.55f, 0.95f, 0.38f, 0.90f),
            Vector2.one, NZMatKind.Transparent);
        impactMat = NZoneMaterials.For("sunGlow",
            new Color(1.30f, 0.88f, 0.50f, 0.88f),
            Vector2.one, NZMatKind.Transparent);
        // Person hit: unmistakable red/orange burst.
        hitImpactMat = NZoneMaterials.For("sunGlow",
            new Color(1.70f, 0.32f, 0.14f, 0.95f),
            Vector2.one, NZMatKind.Transparent);

        for (int i = 0; i < 32; i++)
            tracers.Add(MakeTracer());
        for (int i = 0; i < 12; i++)
            flashes.Add(MakeCrossedQuad("MuzzleFlash", flashMat));
        for (int i = 0; i < 24; i++)
            impacts.Add(MakeCrossedQuad("Impact", impactMat));
    }

    // One pooled bullet: root at the bullet head, oriented along
    // travel. Child 0 = thick trail box extending backwards,
    // child 1 = camera-facing glow head quad. Two renderers per
    // bullet, shared materials/meshes, no per-shot allocation.
    FxItem MakeTracer()
    {
        var go = new GameObject("Tracer");
        go.transform.SetParent(transform, false);

        var trail = new GameObject("Trail");
        trail.transform.SetParent(go.transform, false);
        trail.AddComponent<MeshFilter>().sharedMesh = MeshGen.Box(1f, 1f, 1f);
        var trailRend = trail.AddComponent<MeshRenderer>();
        if (playerTrailMat != null) trailRend.sharedMaterial = playerTrailMat;
        trailRend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        trailRend.receiveShadows = false;

        var head = new GameObject("Head");
        head.transform.SetParent(go.transform, false);
        head.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad(1f, 1f);
        var headRend = head.AddComponent<MeshRenderer>();
        if (playerHeadMat != null) headRend.sharedMaterial = playerHeadMat;
        headRend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        headRend.receiveShadows = false;

        go.SetActive(false);
        return new FxItem
        {
            go = go,
            tr = go.transform,
            trailTr = trail.transform,
            headTr = head.transform,
            renderers = new Renderer[] { trailRend, headRend },
        };
    }

    // Billboard card with a crossed second quad, giving muzzle
    // flashes and impact bursts volume from every angle without a
    // particle system or a dynamic light.
    FxItem MakeCrossedQuad(string itemName, Material mat)
    {
        var go = new GameObject(itemName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad(1f, 1f);
        var rend = go.AddComponent<MeshRenderer>();
        if (mat != null) rend.sharedMaterial = mat;
        rend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        var cross = new GameObject(itemName + "Cross");
        cross.transform.SetParent(go.transform, false);
        cross.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        cross.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad(1f, 1f);
        var crossRend = cross.AddComponent<MeshRenderer>();
        if (mat != null) crossRend.sharedMaterial = mat;
        crossRend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        crossRend.receiveShadows = false;

        go.SetActive(false);
        return new FxItem
        {
            go = go,
            tr = go.transform,
            renderers = new Renderer[] { rend, crossRend },
            billboard = true,
        };
    }

    // Prefer an idle pooled item; only steal (oldest, round-robin)
    // when every item is active.
    static FxItem Next(List<FxItem> pool, ref int cursor)
    {
        if (pool.Count == 0) return null;
        for (int i = 0; i < pool.Count; i++)
        {
            var item = pool[(cursor + i) % pool.Count];
            if (!item.active)
            {
                cursor += i + 1;
                return item;
            }
        }
        var stolen = pool[cursor % pool.Count];
        cursor++;
        return stolen;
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

    void Deactivate(FxItem item)
    {
        if (!item.active) return;
        item.active = false;
        item.spawnImpact = false;
        item.go.SetActive(false);
        activeCount = Mathf.Max(0, activeCount - 1);
    }

    // Exaggerated readable bullet speed per weapon (m/s). Real
    // bullets are invisible; these let the eye follow the shot.
    static float BulletSpeed(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sniper:
            case WeaponType.DMR: return 110f;
            case WeaponType.AR:
            case WeaponType.Ranger:
            case WeaponType.Carbine:
            case WeaponType.LMG: return 95f;
            case WeaponType.Revolver: return 85f;
            case WeaponType.Shotgun: return 75f;
            default: return 80f; // Pistol, SMG
        }
    }

    // isPlayer defaults false so existing call sites compile; the
    // weapon system passes true for the player's own shots (warm
    // yellow-white bullet + PlayerTracersSpawned diagnostics).
    public static void Fire(Vector3 muzzle, Vector3 end,
                            WeaponType type, bool hitPerson,
                            Vector3 impactNormal, bool isPlayer = false,
                            bool neonFx = false)
    {
        var fx = Ensure();
        if (fx == null) return;
        Vector3 delta = end - muzzle;
        float dist = delta.magnitude;
        if (dist < 0.1f) return;
        Vector3 dir = delta / dist;

        bool heavy = type == WeaponType.Sniper ||
                     type == WeaponType.DMR ||
                     type == WeaponType.Shotgun ||
                     type == WeaponType.Revolver ||
                     type == WeaponType.LMG;

        // Muzzle flash: immediate and large/clear, bigger for the
        // player's own gun so the shot origin reads instantly.
        float flashScale = heavy ? 0.78f :
            type == WeaponType.Pistol ? 0.44f : 0.60f;
        if (isPlayer) flashScale *= 1.15f;
        var flash = Next(fx.flashes, ref fx.flashCursor);
        if (flash != null)
        {
            flash.tr.position = muzzle + dir * 0.18f;
            flash.tr.rotation = Quaternion.LookRotation(dir) *
                Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            flash.startScale = new Vector3(flashScale, flashScale,
                                           flashScale);
            flash.tr.localScale = flash.startScale;
            flash.velocity = dir * 1.4f;
            if (flash.renderers != null)
                foreach (var r in flash.renderers)
                    r.sharedMaterial = neonFx ? neonFlashMat : flashMat;
            fx.Activate(flash, heavy ? 0.11f : 0.09f);
            MuzzleFlashesSpawned++;
        }

        LastTracerStart = muzzle;
        LastTracerEnd = end;
        LastTracerWasPlayer = isPlayer;
        LastTracerWasNeon = neonFx;

        // Travelling bullet(s). Shotgun: one visible projectile
        // per pellet group, jittered like the real spread; only
        // the centre pellet carries the impact burst.
        int pelletCount = type == WeaponType.Shotgun ? 6 : 1;
        float baseSpeed = BulletSpeed(type);
        for (int i = 0; i < pelletCount; i++)
        {
            Vector3 jitter = i == 0 ? Vector3.zero :
                new Vector3(Random.Range(-0.45f, 0.45f),
                            Random.Range(-0.30f, 0.30f),
                            Random.Range(-0.45f, 0.45f));
            Vector3 pelletEnd = end + jitter;
            Vector3 pelletDelta = pelletEnd - muzzle;
            float pelletDist = pelletDelta.magnitude;
            if (pelletDist < 0.1f) continue;

            var tracer = Next(fx.tracers, ref fx.tracerCursor);
            if (tracer == null) continue;
            // Stealing a bullet mid-flight: deliver its pending
            // impact now so hit feedback is never lost.
            if (tracer.active && tracer.spawnImpact)
                fx.SpawnImpact(tracer.to, tracer.impactNormal,
                               tracer.hitPerson, tracer.heavy);

            float speed = baseSpeed * Random.Range(0.92f, 1.08f);
            float travel = Mathf.Clamp(pelletDist / speed, 0.18f, 0.50f);

            tracer.from = muzzle;
            tracer.to = pelletEnd;
            tracer.dist = pelletDist;
            tracer.heavy = heavy;
            tracer.hitPerson = hitPerson;
            tracer.impactNormal = impactNormal;
            tracer.spawnImpact = i == 0;
            tracer.thickness = type == WeaponType.Shotgun ? 0.065f
                : heavy ? (isPlayer ? 0.10f : 0.09f)
                : (isPlayer ? 0.085f : 0.075f);
            tracer.trailLength = Mathf.Clamp(
                pelletDist * (heavy ? 0.35f : 0.28f), 1.2f,
                heavy ? 7f : 4.5f);
            // Glow head grows a little with shot distance so a far
            // bullet is still a visible travelling dot.
            float head = (heavy ? 0.38f : 0.30f)
                * (isPlayer ? 1.1f : 1f)
                * Mathf.Clamp(pelletDist / 25f, 1f, 1.8f);
            tracer.headScale = Mathf.Min(head, 0.60f);

            tracer.tr.position = muzzle;
            tracer.tr.rotation =
                Quaternion.LookRotation(pelletDelta.normalized);
            tracer.tr.localScale = Vector3.one;
            tracer.velocity = Vector3.zero;
            if (tracer.renderers != null && tracer.renderers.Length >= 2)
            {
                tracer.renderers[0].sharedMaterial = neonFx
                    ? neonTrailMat
                    : isPlayer ? playerTrailMat : botTrailMat;
                tracer.renderers[1].sharedMaterial = neonFx
                    ? neonHeadMat
                    : isPlayer ? playerHeadMat : botHeadMat;
            }
            tracer.age = 0f;
            fx.PlaceTracer(tracer, 0f);
            fx.Activate(tracer, travel);
            TracersSpawned++;
            if (isPlayer) PlayerTracersSpawned++;
            else BotTracersSpawned++;
        }
    }

    // Position a bullet at fraction t of its flight and size its
    // trail/head. Trail is clamped so it never extends behind the
    // muzzle at the start of the flight.
    void PlaceTracer(FxItem item, float t)
    {
        // Mild ease: slightly slower departure so the eye catches
        // the bullet leaving, full speed into the target.
        float p = Mathf.Lerp(t, t * t * (3f - 2f * t), 0.35f);
        item.tr.position = Vector3.Lerp(item.from, item.to, p);

        float travelled = item.dist * p;
        float trail = Mathf.Min(item.trailLength, travelled + 0.15f);
        if (item.trailTr != null)
        {
            item.trailTr.localPosition = new Vector3(0f, 0f, -trail * 0.5f);
            item.trailTr.localScale = new Vector3(
                item.thickness, item.thickness, trail);
        }
        if (item.headTr != null)
        {
            // Gentle pulse so the head draws the eye in flight.
            float pulse = 1f + 0.12f * Mathf.Sin(item.age * 55f);
            float s = item.headScale * pulse;
            item.headTr.localPosition = Vector3.zero;
            item.headTr.localScale = new Vector3(s, s, s);
            var cam = Camera.main;
            if (cam != null)
                item.headTr.rotation = Quaternion.LookRotation(
                    item.tr.position - cam.transform.position);
        }
    }

    // Impact burst on bullet arrival: large red/orange burst on a
    // person, warm dust/spark burst on scenery.
    void SpawnImpact(Vector3 pos, Vector3 impactNormal,
                     bool hitPerson, bool heavy)
    {
        var impact = Next(impacts, ref impactCursor);
        if (impact == null) return;
        Vector3 n = impactNormal.sqrMagnitude > 0.01f
            ? impactNormal.normalized : Vector3.up;
        impact.tr.position = pos + n * 0.05f;
        impact.tr.rotation = Quaternion.LookRotation(n);
        float s = hitPerson ? 0.90f : heavy ? 0.95f : 0.72f;
        impact.startScale = new Vector3(s, s, s);
        impact.tr.localScale = impact.startScale * 0.45f;
        impact.velocity = n * 0.55f + Vector3.up * 0.35f;
        if (impact.renderers != null)
            foreach (var rend in impact.renderers)
                rend.sharedMaterial =
                    hitPerson ? hitImpactMat : impactMat;
        Activate(impact, hitPerson ? 0.38f : 0.34f);
        ImpactsSpawned++;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        UpdateTracers(dt);
        UpdateCards(flashes, dt);
        UpdateCards(impacts, dt);
    }

    void UpdateTracers(float dt)
    {
        foreach (var item in tracers)
        {
            if (!item.active) continue;
            item.age += dt;
            float t = item.age / item.life;
            if (t >= 1f)
            {
                // Arrived: impact burst now, bullet gone.
                bool doImpact = item.spawnImpact;
                Vector3 pos = item.to;
                Vector3 n = item.impactNormal;
                bool person = item.hitPerson;
                bool heavy = item.heavy;
                Deactivate(item);
                if (doImpact) SpawnImpact(pos, n, person, heavy);
                continue;
            }
            PlaceTracer(item, t);
        }
    }

    void UpdateCards(List<FxItem> pool, float dt)
    {
        var cam = Camera.main;
        foreach (var item in pool)
        {
            if (!item.active) continue;
            item.age += dt;
            float t = item.age / item.life;
            if (t >= 1f)
            {
                Deactivate(item);
                continue;
            }
            item.tr.position += item.velocity * dt;
            if (item.billboard)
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
