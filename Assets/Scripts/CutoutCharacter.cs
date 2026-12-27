// N Zone — CutoutCharacter.cs
// Neang order 2026-12-27: "យករូប hero ដាក់ចូល ហ្គេមកំពុងលេង" +
// animation split into parts, confirmed piece by piece: head with
// eyes and hair, torso, arms (upper arm / forearm / hand) plus
// fingers, legs (thigh / shin / foot). "មិនបាច់ដូចមនុស្សពិតទេ
// ប្រហែលបានហើយ" — approximate human is fine.
//
// The hero/bot picture is cut into 23 parts offline
// (Tools/make_cutout_parts.py -> Resources/Cutouts/<name>.png atlas
// + CutoutLayout.cs). Here each part is a quad on a bone hierarchy
// (hips -> torso -> neck/head, shoulder -> elbow -> wrist ->
// hand/fingers/rifle, hip -> knee -> ankle -> foot) and the bones
// are posed procedurally: idle breathing/blink/hair sway/finger
// curl, walk/run gait, aim + recoil, reload, crouch/prone, hit
// flinch, death fall. The puppet billboards around Y so the picture
// always faces the camera (front view, like the lobby hero).
//
// API mirrors the HeroAnimatorDriver subset the game already calls
// (stance/ads/airborne/firing/fire/reload/hit/death/weapon), so
// PlayerController/BotAI/WeaponSystem drive it the same way.
using System.Collections.Generic;
using UnityEngine;

public class CutoutCharacter : MonoBehaviour
{
    public string heroName = "";
    public float CurrentSpeed { get; private set; }
    public float WalkPhase { get; private set; }
    public float AimAmount { get; private set; }
    public float BlinkAmount { get; private set; }
    public float FingerCurl { get; private set; }
    public int PartCount => parts.Count;
    public bool IsDead => dead;
    public WeaponType CurrentWeapon => weapon;
    public bool IsReloadPosing => reloadT > 0f;
    public float PronePoseAmount => proneAmt;
    // Sprint carry: running fast with the rifle down (not aiming).
    public float CarryAmount => dead ? 0f
        : Mathf.Clamp01((speedSmooth - 5.5f) / 2f) * (1f - AimAmount);
    // Front-view gait metrics (observable for the play test).
    public float GaitCadence => gaitRate / Mathf.PI; // steps/sec
    public float GaitStepLength => GaitCadence > 0.1f
        ? speedSmooth / GaitCadence : 0f;
    public float GaitMaxShinBend { get; private set; }
    public float LeftFootForward => Mathf.Sin(phase);
    public float RightFootForward => Mathf.Sin(phase + Mathf.PI);
    // World position of the rifle tip (muzzle FX origin).
    public Vector3 MuzzleWorld => rifleTip != null
        ? rifleTip.position
        : transform.position + Vector3.up * 1.35f;

    static readonly Dictionary<string, Material> matCache =
        new Dictionary<string, Material>();
    static readonly Dictionary<string, string> parentOf =
        new Dictionary<string, string>
    {
        ["hipC"] = null, ["neck"] = "hipC",
        ["shL"] = "neck", ["shR"] = "neck",
        ["elL"] = "shL", ["elR"] = "shR",
        ["wrL"] = "elL", ["wrR"] = "elR",
        ["hipL"] = "hipC", ["hipR"] = "hipC",
        ["kneeL"] = "hipL", ["kneeR"] = "hipR",
        ["ankL"] = "kneeL", ["ankR"] = "kneeR",
    };

    readonly Dictionary<string, Transform> bones =
        new Dictionary<string, Transform>();
    readonly Dictionary<string, Transform> parts =
        new Dictionary<string, Transform>();
    readonly List<Transform> fingerBones = new List<Transform>();
    Transform billboard, body, rifleTip, eyesPart, hairPart, torsoPart;
    Material mat;
    float height = 1.75f;
    Vector3 lastPos;
    bool hasLastPos;
    float speedSmooth, phase, timeAlive;
    float crouchAmt, proneAmt, adsAmt, aimPitch, aimYaw;
    bool airborne, firingHeld, dead;
    float recoil, hitFlinch, deathAmt, reloadT, reloadDur;
    float blinkTimer, blinkPhase;
    float gaitRate;
    WeaponType weapon = WeaponType.AR;

    public bool HasPart(string partName) => parts.ContainsKey(partName);
    public Transform Bone(string joint) =>
        bones.TryGetValue(joint, out var t) ? t : null;

    // Builds the puppet for a hero/bot picture. Returns null when
    // the character has no cutout atlas (caller falls back to the
    // sculpted/procedural model, so a missing picture never breaks
    // the match).
    public static GameObject Build(CharacterData data, string name)
    {
        if (data == null ||
            !CutoutLayout.All.TryGetValue(data.characterName, out var layout))
            return null;
        var tex = Resources.Load<Texture2D>(layout.Atlas);
        if (tex == null) return null;
        var root = new GameObject(name);
        var cc = root.AddComponent<CutoutCharacter>();
        cc.Init(data, layout, tex);
        return root;
    }

    void Init(CharacterData data, CutoutLayout.Char layout, Texture2D tex)
    {
        heroName = data.characterName;
        height = Mathf.Max(1.4f, data.height);
        // Bot pictures are narrower crops than hero pictures; widen
        // a little so bots do not look like stilts next to the hero.
        float widthScale = IsHeroName(heroName) ? 1.24f : 1.38f;
        mat = MaterialFor(heroName, tex);

        billboard = new GameObject("Billboard").transform;
        billboard.SetParent(transform, false);
        body = new GameObject("Body").transform;
        body.SetParent(billboard, false);

        // Bones.
        foreach (var kv in parentOf)
        {
            var bone = new GameObject("Bone_" + kv.Key).transform;
            bones[kv.Key] = bone;
        }
        foreach (var kv in parentOf)
        {
            var bone = bones[kv.Key];
            var joint = layout.Joints[kv.Key];
            if (kv.Value == null)
            {
                bone.SetParent(body, false);
                bone.localPosition = new Vector3(
                    joint.Item1 * height * widthScale,
                    (1f - joint.Item2) * height, 0f);
            }
            else
            {
                bone.SetParent(bones[kv.Value], false);
                var pj = layout.Joints[kv.Value];
                bone.localPosition = new Vector3(
                    (joint.Item1 - pj.Item1) * height * widthScale,
                    (pj.Item2 - joint.Item2) * height, 0f);
            }
        }

        // Parts: one quad each, vertices from the image rect
        // relative to the part pivot, UVs into the atlas.
        foreach (var part in layout.Parts)
        {
            var go = new GameObject("Part_" + part.Name);
            go.transform.SetParent(bones[part.Parent], false);
            var parentJoint = layout.Joints[part.Parent];
            go.transform.localPosition = new Vector3(
                (part.Pu - parentJoint.Item1) * height * widthScale,
                (parentJoint.Item2 - part.Pv) * height, part.Z);
            float x0 = (part.U0 - part.Pu) * height * widthScale;
            float x1 = (part.U1 - part.Pu) * height * widthScale;
            float yTop = (part.Pv - part.V0) * height;
            float yBot = (part.Pv - part.V1) * height;
            var mesh = new Mesh { name = "Cutout_" + part.Name };
            mesh.vertices = new[]
            {
                new Vector3(x0, yBot, 0f), new Vector3(x1, yBot, 0f),
                new Vector3(x1, yTop, 0f), new Vector3(x0, yTop, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(part.Tu0, part.Tv0),
                new Vector2(part.Tu1, part.Tv0),
                new Vector2(part.Tu1, part.Tv1),
                new Vector2(part.Tu0, part.Tv1),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new[]
            {
                Vector3.forward, Vector3.forward,
                Vector3.forward, Vector3.forward,
            };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            parts[part.Name] = go.transform;
            if (part.Name.StartsWith("finger"))
                fingerBones.Add(go.transform);
        }
        eyesPart = parts.TryGetValue("eyes", out var e) ? e : null;
        hairPart = parts.TryGetValue("hair", out var hp) ? hp : null;
        torsoPart = parts.TryGetValue("torso", out var tp) ? tp : null;

        // Rifle tip marker (muzzle) at the far end of the rifle part.
        rifleTip = new GameObject("RifleTip").transform;
        if (parts.TryGetValue("rifle", out var rifle))
        {
            rifleTip.SetParent(rifle, false);
            var rp = FindPart(layout, "rifle");
            // Tip = rect corner farthest below the grip for the
            // vertical rifles; Lyfa's diagonal tip is bottom-right.
            float tipU = heroName == "Lyfa" ? rp.U1 : rp.U0 + 0.03f;
            rifleTip.localPosition = new Vector3(
                (tipU - rp.Pu) * height * widthScale,
                (rp.Pv - rp.V1) * height + 0.03f, 0.02f);
        }

        // Blob shadow (no shadow maps on the Vivo).
        var blob = new GameObject("BlobShadow");
        blob.transform.SetParent(transform, false);
        blob.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        blob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        blob.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad(0.85f, 0.85f);
        var blobRenderer = blob.AddComponent<MeshRenderer>();
        blobRenderer.sharedMaterial = NZoneMaterials.For(
            "blobshadow", new Color(0f, 0f, 0f, 0.42f),
            Vector2.one, NZMatKind.Transparent);
        blobRenderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        blobRenderer.receiveShadows = false;

        // Hitboxes: torso capsule + Head sphere (headshot name
        // contract with WeaponSystem). Triggers, like the sculpted
        // heroes, so movement collision is unchanged.
        var torsoHit = new GameObject("TorsoHit");
        torsoHit.transform.SetParent(transform, false);
        torsoHit.transform.localPosition = new Vector3(0f, height * 0.62f, 0f);
        var capsule = torsoHit.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.radius = 0.30f;
        capsule.height = height * 0.72f;
        capsule.direction = 1;
        var headHit = new GameObject("HeadHit");
        headHit.transform.SetParent(transform, false);
        headHit.transform.localPosition = new Vector3(0f, height * 0.93f, 0f);
        var sphere = headHit.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = 0.17f;

        blinkTimer = Random.Range(1.2f, 3f);
        lastPos = transform.position;
        hasLastPos = true;
    }

    static CutoutLayout.Part FindPart(CutoutLayout.Char layout, string name)
    {
        foreach (var p in layout.Parts)
            if (p.Name == name) return p;
        return default;
    }

    static bool IsHeroName(string n) =>
        n == "Lyfa" || n == "Roby" || n == "Tongfa" || n == "Bot20";

    static Material MaterialFor(string charName, Texture2D tex)
    {
        if (matCache.TryGetValue(charName, out var cached) && cached != null)
            return cached;
        var template = Resources.Load<Material>("NZoneCutout");
        Material m = template != null
            ? new Material(template)
            : new Material(Shader.Find("NZone/Cutout")
                           ?? Shader.Find("Unlit/Transparent Cutout"));
        m.mainTexture = tex;
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        if (m.HasProperty("_Specular")) m.SetFloat("_Specular", 0.05f);
        if (m.HasProperty("_Macro")) m.SetFloat("_Macro", 0f);
        matCache[charName] = m;
        return m;
    }

    // ---- driver API (mirrors HeroAnimatorDriver subset) ----
    public void SetStance(float crouch, float prone)
    {
        crouchAmt = Mathf.Clamp01(crouch);
        proneAmt = Mathf.Clamp01(prone);
    }
    public void SetAds(float ads01) => adsAmt = Mathf.Clamp01(ads01);
    public void SetAimPitch(float pitchDeg) =>
        aimPitch = Mathf.Clamp(pitchDeg, -50f, 50f);
    public void SetAimYaw(float yawDeg) =>
        aimYaw = Mathf.Clamp(yawDeg, -35f, 35f);
    public void SetAirborne(bool isAirborne) => airborne = isAirborne;
    public void SetFiringHeld(bool held) => firingHeld = held;
    public void SetWeapon(WeaponType type) => weapon = type;
    public void OnFire(WeaponType type = WeaponType.AR)
    {
        weapon = type;
        recoil = Mathf.Min(1.6f, recoil + 1f);
    }
    public void OnReload(float duration)
    {
        reloadDur = Mathf.Max(0.1f, duration);
        reloadT = reloadDur;
    }
    public void OnHit() => hitFlinch = 1f;
    public void OnDeath() => dead = true;
    public void OnRevive()
    {
        dead = false;
        deathAmt = 0f;
        hitFlinch = 0f;
    }
    // Test/shot hooks: force a pose amount without gameplay input.
    public void ForceAimForShot(float aim01)
    {
        adsAmt = Mathf.Clamp01(aim01);
        AimAmount = adsAmt;
    }
    public void ForceSpeedForShot(float speed) => speedSmooth = speed;

    // Test/shot hook: pose immediately (screenshot render happens
    // before the next LateUpdate).
    public void PoseNow(float dt = 0.016f) => Pose(dt);

    void LateUpdate() => Pose(Mathf.Clamp(Time.deltaTime, 0f, 0.25f));
    // NOTE: dt must be the REAL frame time. Clamping to 0.05 s made
    // rawSpeed = delta/dt explode at low CI/phone fps (7.6 m/s sprint
    // read as >12 m/s), driveAmt hit 1 and the gait switched off —
    // playtest gait step/cadence read 0 while sprinting.

    void Pose(float dt)
    {
        if (dt <= 0f) return;
        timeAlive += dt;

        // Speed from actual root motion (player controller / bot
        // steering move the parent; the puppet is a child).
        Vector3 pos = transform.position;
        if (hasLastPos)
        {
            Vector3 delta = pos - lastPos;
            delta.y = 0f;
            float rawSpeed = delta.magnitude / dt;
            // Teleports (spawn/respawn) must not spike the gait.
            if (rawSpeed < 30f)
                speedSmooth = Mathf.Lerp(speedSmooth, rawSpeed,
                                         1f - Mathf.Exp(-dt * 8f));
        }
        lastPos = pos;
        hasLastPos = true;
        CurrentSpeed = speedSmooth;

        // Billboard yaw toward the camera (picture always readable).
        var cam = Camera.main;
        if (cam != null && billboard != null)
        {
            Vector3 toCam = cam.transform.position - transform.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.01f)
                billboard.rotation = Quaternion.Euler(0f,
                    Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg, 0f);
        }

        recoil = Mathf.Max(0f, recoil - dt * 7f);
        hitFlinch = Mathf.Max(0f, hitFlinch - dt * 4f);
        if (reloadT > 0f) reloadT -= dt;
        if (dead) deathAmt = Mathf.Min(1f, deathAmt + dt * 2.2f);

        float aimTarget = dead ? 0f
            : Mathf.Max(adsAmt, firingHeld ? 0.9f : 0f);
        AimAmount = Mathf.Lerp(AimAmount, aimTarget,
                               1f - Mathf.Exp(-dt * 10f));
        float aim = AimAmount;
        float reloadAmt = reloadT > 0f
            ? Mathf.Sin(Mathf.Clamp01(1f - reloadT / reloadDur) * Mathf.PI)
            : 0f;

        // Gait. Vehicle speeds (>9.5 m/s) fade the legs out into a
        // seated pose instead of sprinting on the car roof.
        float driveAmt = Mathf.Clamp01((speedSmooth - 9.5f) / 3f);
        float gaitAmt = Mathf.Clamp01(speedSmooth / 2.2f) * (1f - driveAmt)
                        * (1f - proneAmt) * (1f - deathAmt);
        gaitRate = gaitAmt > 0.02f ? 2.6f + speedSmooth * 1.25f : 0f;
        phase += dt * gaitRate;
        WalkPhase = phase;
        float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
        // Front/back-view gait (Neang 2026-12-27: "រូបភាពមនុស្ស
        // មានចលនា មិនត្រូវសោះ"): limbs swing FORWARD/BACK around
        // the X axis (knee lift, foot rises, leg foreshortens) —
        // the old Z-axis swing waved legs sideways like a crab.
        // Only a few degrees of Z sway remain for life.
        float runT = Mathf.Clamp01(speedSmooth / 6f);
        float swing = Mathf.Lerp(24f, 44f, runT) * gaitAmt; // thigh X
        float sway = Mathf.Lerp(2.5f, 4f, runT) * gaitAmt;  // thigh Z
        float idle = 1f - gaitAmt;

        // Blink (eyes part squashes shut briefly).
        blinkTimer -= dt;
        if (blinkTimer <= 0f)
        {
            blinkPhase = 0.16f;
            blinkTimer = Random.Range(2.2f, 4.2f);
        }
        if (blinkPhase > 0f) blinkPhase -= dt;
        BlinkAmount = blinkPhase > 0f
            ? Mathf.Sin(Mathf.Clamp01(blinkPhase / 0.16f) * Mathf.PI) : 0f;
        if (eyesPart != null)
            eyesPart.localScale = new Vector3(1f,
                1f - 0.88f * BlinkAmount, 1f);

        // Finger curl: relaxed wave idle, tight grip when aiming.
        FingerCurl = Mathf.Clamp01(0.35f + 0.25f *
            Mathf.Sin(timeAlive * 1.7f) * idle + 0.55f * aim);
        for (int i = 0; i < fingerBones.Count; i++)
        {
            float side = fingerBones[i].name.Contains("fingerL") ? -1f : 1f;
            float spread = (i % 3 - 1) * 7f * (1f - FingerCurl);
            fingerBones[i].localRotation = Quaternion.Euler(
                -38f * FingerCurl, 0f, side * spread);
            fingerBones[i].localScale = new Vector3(1f,
                1f - 0.30f * FingerCurl, 1f);
        }

        float breathe = Mathf.Sin(timeAlive * 1.9f);
        float crouch = Mathf.Max(crouchAmt, driveAmt * 0.65f);

        // Body: bob, sway, crouch drop, prone/death fall, flinch.
        float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.075f * gaitAmt
                    + breathe * 0.006f * idle;
        body.localPosition = new Vector3(
            s * 0.018f * gaitAmt + breathe * 0.004f * idle,
            bob - crouch * 0.34f - proneAmt * 0.18f
                - deathAmt * 0.05f,
            0f);
        body.localRotation = Quaternion.Euler(
            -gaitAmt * Mathf.Lerp(3f, 8f, runT) // lean into the run
            - proneAmt * 76f - deathAmt * 86f - recoil * 2.5f * aim,
            0f,
            s * 2.2f * gaitAmt + hitFlinch * 7f
                + Mathf.Sin(timeAlive * 0.8f) * 0.8f * idle);
        if (torsoPart != null)
            torsoPart.localScale = new Vector3(
                1f + breathe * 0.008f * idle,
                1f + breathe * 0.012f * idle, 1f);

        // Head (eyes+hair ride on the neck bone; hair lags behind).
        float headTilt = s * 2.5f * gaitAmt
            + Mathf.Sin(timeAlive * 0.63f) * 2.4f * idle
            + aimYaw * 0.25f + reloadAmt * 5f;
        SetBone("neck", headTilt - aimPitch * 0.18f * aim);
        if (hairPart != null)
            hairPart.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Sin(timeAlive * 2.3f - 0.7f) * 2.6f * idle
                - s * 3.5f * gaitAmt);

        // Arms swing forward/back (X) opposite the same-side leg,
        // elbows flexed while running. Z keeps only idle sway and
        // the aim/reload poses below. Rifle arm is image-left.
        float armSwing = Mathf.Lerp(16f, 34f, runT) * gaitAmt;
        float shLX = -s * armSwing;   // left arm vs left leg (s)
        float shRX = s * armSwing;
        float elLX = (14f + 26f * runT) * gaitAmt
                     + 8f * Mathf.Max(0f, -s) * gaitAmt;
        float elRX = (14f + 26f * runT) * gaitAmt
                     + 8f * Mathf.Max(0f, s) * gaitAmt;
        float shL = -s * sway + idle * Mathf.Sin(timeAlive * 1.9f) * 1.6f;
        float shR = s * sway - idle * Mathf.Sin(timeAlive * 1.9f) * 1.6f;
        float elL = -6f;
        float elR = 6f;
        // Aim pose: rifle arm raises out/up, free hand crosses to it.
        shL = Mathf.Lerp(shL, -76f - aimPitch * 0.35f, aim);
        elL = Mathf.Lerp(elL, -26f, aim);
        shR = Mathf.Lerp(shR, -24f, aim);
        elR = Mathf.Lerp(elR, -42f, aim);
        // Reload: free hand works at the rifle, rifle arm dips.
        shL = Mathf.Lerp(shL, -34f, reloadAmt);
        elL = Mathf.Lerp(elL, -14f, reloadAmt);
        shR = Mathf.Lerp(shR, 16f, reloadAmt);
        elR = Mathf.Lerp(elR, -74f, reloadAmt);
        if (airborne && !dead)
        {
            shL = Mathf.Lerp(shL, -34f, 0.7f);
            shR = Mathf.Lerp(shR, 34f, 0.7f);
        }
        if (dead)
        {
            shL = Mathf.Lerp(shL, -52f, deathAmt);
            shR = Mathf.Lerp(shR, 52f, deathAmt);
            elL = Mathf.Lerp(elL, -10f, deathAmt);
            elR = Mathf.Lerp(elR, 10f, deathAmt);
        }
        float armFree = (1f - aim) * (1f - reloadAmt)
                        * (1f - deathAmt);
        SetBoneXZ("shL", shLX * armFree, shL - recoil * 5f * aim);
        SetBoneXZ("shR", shRX * armFree, shR);
        SetBoneXZ("elL", elLX * armFree, elL - recoil * 4f * aim);
        SetBoneXZ("elR", elRX * armFree, elR);
        SetBone("wrL", -recoil * 6f * aim);
        SetBone("wrR", 0f);

        // Legs: thigh lifts forward (X+ = knee up/forward), shin
        // folds back (X- = heel kick), ankle flexes; Z is only a
        // small sway + crouch spread. Crouch/prone/death blend out.
        float thighLX = s * swing;
        float thighRX = -s * swing;
        float shinLX = -Mathf.Max(0f, Mathf.Sin(phase - 0.9f))
                       * Mathf.Lerp(34f, 62f, runT) * gaitAmt;
        float shinRX = -Mathf.Max(0f,
                           Mathf.Sin(phase + Mathf.PI - 0.9f))
                       * Mathf.Lerp(34f, 62f, runT) * gaitAmt;
        float ankLX = c * 16f * gaitAmt - shinLX * 0.35f;
        float ankRX = -c * 16f * gaitAmt - shinRX * 0.35f;
        float thighL = s * sway;
        float thighR = -s * sway;
        float shinL = 0f, shinR = 0f;
        thighL = Mathf.Lerp(thighL, -17f, crouch);
        thighR = Mathf.Lerp(thighR, 17f, crouch);
        shinL = Mathf.Lerp(shinL, 20f, crouch);
        shinR = Mathf.Lerp(shinR, -20f, crouch);
        thighLX = Mathf.Lerp(thighLX, 38f, crouch);
        thighRX = Mathf.Lerp(thighRX, 38f, crouch);
        shinLX = Mathf.Lerp(shinLX, -52f, crouch);
        shinRX = Mathf.Lerp(shinRX, -52f, crouch);
        if (airborne && !dead)
        {
            thighLX = Mathf.Lerp(thighLX, 26f, 0.6f);
            thighRX = Mathf.Lerp(thighRX, -14f, 0.6f);
            shinLX = Mathf.Lerp(shinLX, -40f, 0.6f);
            shinRX = Mathf.Lerp(shinRX, -18f, 0.6f);
        }
        float straighten = Mathf.Max(proneAmt, deathAmt);
        thighL = Mathf.Lerp(thighL, -4f, straighten);
        thighR = Mathf.Lerp(thighR, 4f, straighten);
        shinL = Mathf.Lerp(shinL, 0f, straighten);
        shinR = Mathf.Lerp(shinR, 0f, straighten);
        thighLX = Mathf.Lerp(thighLX, 0f, straighten);
        thighRX = Mathf.Lerp(thighRX, 0f, straighten);
        shinLX = Mathf.Lerp(shinLX, 0f, straighten);
        shinRX = Mathf.Lerp(shinRX, 0f, straighten);
        GaitMaxShinBend = Mathf.Max(
            GaitMaxShinBend * Mathf.Exp(-dt * 0.5f),
            Mathf.Max(Mathf.Abs(shinLX), Mathf.Abs(shinRX)));
        SetBoneXZ("hipL", thighLX, thighL);
        SetBoneXZ("hipR", thighRX, thighR);
        SetBoneXZ("kneeL", shinLX, shinL);
        SetBoneXZ("kneeR", shinRX, shinR);
        SetBoneXZ("ankL", ankLX * (1f - straighten), 0f);
        SetBoneXZ("ankR", ankRX * (1f - straighten), 0f);

        // Hit flash on the shared per-character material.
        if (mat != null && mat.HasProperty("_Color"))
            mat.SetColor("_Color", Color.Lerp(
                new Color(1.22f, 1.22f, 1.22f, 1f),
                new Color(1.6f, 0.45f, 0.4f, 1f), hitFlinch * 0.8f));
    }

    void SetBone(string joint, float zDeg) => SetBoneXZ(joint, 0f, zDeg);

    void SetBoneXZ(string joint, float xDeg, float zDeg)
    {
        if (bones.TryGetValue(joint, out var bone))
            bone.localRotation = Quaternion.Euler(xDeg, 0f, zDeg);
    }
}
