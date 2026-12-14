// N Zone — MovementShotRunner.cs
// Offline movement-pose photo studio ONLY. Never runs in a
// shipped build: self-adds only when the standalone test player
// is launched with "-movementshots <outdir>" (same pattern as
// BeautyShotRunner). Renders one hero in stand / walk / run /
// crouch / crouch-walk / prone / prone-crawl, side + 3/4 views,
// moving at the real stance speed so gait/crawl cycles read.
using System.Collections;
using System.IO;
using UnityEngine;

public class MovementShotRunner : MonoBehaviour
{
    static string outDir;
    static bool gaitAudit;
    static bool runCycle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-movementshots" ||
                args[i] == "-gaitaudit" ||
                args[i] == "-runcycle")
            {
                outDir = args[i + 1];
                gaitAudit = args[i] == "-gaitaudit";
                runCycle = args[i] == "-runcycle";
                new GameObject("MovementShotRunner")
                    .AddComponent<MovementShotRunner>();
                break;
            }
    }

    static readonly Vector3 Studio = new Vector3(0f, 400f, 0f);
    Camera cam;
    CharacterData data;

    IEnumerator Start()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Directory.CreateDirectory(outDir);
        foreach (var c in FindObjectsOfType<Canvas>()) c.enabled = false;
        foreach (var c in FindObjectsOfType<Camera>()) c.enabled = false;
        var camGO = new GameObject("MovementCamera");
        cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 80f;
        cam.enabled = false;

        // Ground slab so feet/prone contact reads honestly.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position =
            Studio + new Vector3(35f, -0.26f, 0f);
        ground.transform.localScale = new Vector3(140f, 0.5f, 30f);
        var gm = NZoneMaterials.For("grass", Color.white);
        if (gm != null)
            ground.GetComponent<Renderer>().sharedMaterial = gm;

        var roster = FindObjectOfType<CharacterSelect>();
        if (roster == null)
            roster = new GameObject("Roster").AddComponent<CharacterSelect>();
        roster.EnsureInitialized();
        data = roster.characters[1]; // Vannak

        if (gaitAudit || runCycle)
        {
            yield return GaitAudit("walk-clip", 0f, 0f, 2.2f);
            yield return GaitAudit("gameplay-walk", 0f, 0f, 5.0f);
            yield return GaitAudit("bot-run", 0f, 0f, 6.5f);
            yield return GaitAudit("sprint", 0f, 0f, 7.6f);
            yield return GaitAudit("crouch-walk", 1f, 0f, 1.9f);
            yield return GaitAudit("prone-crawl", 0f, 1f, 0.9f);
            if (runCycle) yield return RunCycleShots();
            Debug.Log("GAITAUDIT DONE " + outDir);
            Application.Quit(0);
            yield break;
        }
        // name, crouch, prone, speed m/s, frame centre height
        yield return Pose("stand", 0f, 0f, 0f, 0.92f);
        yield return Pose("walk", 0f, 0f, 2.2f, 0.92f);
        yield return Pose("run", 0f, 0f, 6.5f, 0.92f);
        yield return Pose("crouch", 1f, 0f, 0f, 0.62f);
        yield return Pose("crouch-walk", 1f, 0f, 1.9f, 0.62f);
        yield return Pose("prone", 0f, 1f, 0f, 0.30f);
        yield return Pose("prone-crawl", 0f, 1f, 0.9f, 0.30f);
        // Run-and-shoot + sprint carry (Lyly 2026-12-14): long
        // gun two-hand low-ready, sidearm one-hand, then firing
        // at full sprint (aim pose, recoil) for contrast.
        yield return Pose("sprint-carry", 0f, 0f, 7.6f, 0.92f,
                          WeaponType.AR, false);
        yield return Pose("sprint-carry-pistol", 0f, 0f, 7.6f,
                          0.92f, WeaponType.Pistol, false);
        yield return Pose("run-shoot", 0f, 0f, 7.6f, 0.92f,
                          WeaponType.AR, true);

        Debug.Log("MOVEMENTSHOTS DONE " + outDir);
        Application.Quit(0);
    }

    IEnumerator Pose(string name, float crouch, float prone,
                     float speed, float centreY,
                     WeaponType weapon = WeaponType.AR,
                     bool firing = false)
    {
        var hero = HeroFactory.Build(data, "MoveHero", true);
        var root = new GameObject("MoveRoot");
        hero.transform.SetParent(root.transform, false);
        root.transform.position = Studio;
        var driver = hero.GetComponentInChildren<HeroAnimatorDriver>();
        driver?.SetWeapon(weapon);
        driver?.SetFiringHeld(firing);
        float fireTimer = 0f;
        // Face +X and travel +X (the old -90 yaw faced -X while
        // translating +X: the hero ran backwards in the studio,
        // doubling apparent foot skating in every pose shot).
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        float t = 0f;
        // Settle into stance, then move at stance speed ~1.2 s so
        // gait/crawl phase is mid-cycle at capture.
        while (t < 1.6f)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / 0.9f);
            driver?.SetStance(crouch * k, prone * k);
            if (firing)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f)
                {
                    driver?.OnFire(weapon);
                    fireTimer = 0.12f;
                }
            }
            if (t > 0.4f)
                root.transform.position += Vector3.right * speed * dt;
            yield return null;
        }
        Vector3 centre = root.transform.position +
                         new Vector3(0f, centreY, 0f);
        yield return Shoot(name + "-side", centre,
            new Vector3(0f, 0.12f, -1f), 1.15f);
        yield return Shoot(name + "-threequarter", centre,
            new Vector3(0.75f, 0.30f, -1f), 1.15f);
        Destroy(root);
        yield return null;
    }


    // Measure the real gait: stance-foot world speed (skating),
    // foot forward travel range (stride), knee flexion range and
    // pelvis height range at each gameplay speed/stance.
    IEnumerator GaitAudit(string name, float crouch, float prone,
                          float speed)
    {
        var hero = HeroFactory.Build(data, "GaitHero", true);
        var root = new GameObject("GaitRoot");
        hero.transform.SetParent(root.transform, false);
        root.transform.position = Studio;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var driver = hero.GetComponentInChildren<HeroAnimatorDriver>();
        driver?.SetWeapon(WeaponType.AR);
        float t = 0f;
        Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
        bool havePrev = false;
        double stanceSpeedSum = 0; int stanceSamples = 0;
        float stanceSpeedMax = 0f;
        float minFwdL = 99f, maxFwdL = -99f, minFwdR = 99f, maxFwdR = -99f;
        float maxKnee = 0f, minPelvis = 99f, maxPelvis = -99f;
        float maxFootH = 0f, minFootH = 99f;
        float prevFwdL = 0f, prevFwdR = 0f;
        while (t < 3.2f)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / 0.9f);
            driver?.SetStance(crouch * k, prone * k);
            if (t > 0.4f)
                root.transform.position += Vector3.right * speed * dt;
            yield return null;
            if (t < 1.2f || driver == null ||
                driver.footLBone == null || driver.footRBone == null)
                continue;
            Vector3 fl = driver.footLBone.position;
            Vector3 fr = driver.footRBone.position;
            float fwdL = fl.x - root.transform.position.x;
            float fwdR = fr.x - root.transform.position.x;
            minFwdL = Mathf.Min(minFwdL, fwdL);
            maxFwdL = Mathf.Max(maxFwdL, fwdL);
            minFwdR = Mathf.Min(minFwdR, fwdR);
            maxFwdR = Mathf.Max(maxFwdR, fwdR);
            maxFootH = Mathf.Max(maxFootH,
                Mathf.Max(fl.y, fr.y) - Studio.y);
            minFootH = Mathf.Min(minFootH,
                Mathf.Min(fl.y, fr.y) - Studio.y);
            if (driver.pelvisBone != null)
            {
                float py = driver.pelvisBone.position.y - Studio.y;
                minPelvis = Mathf.Min(minPelvis, py);
                maxPelvis = Mathf.Max(maxPelvis, py);
            }
            maxKnee = Mathf.Max(maxKnee, Mathf.Max(
                KneeFlexion(driver.thighLBone, driver.calfLBone,
                            driver.footLBone),
                KneeFlexion(driver.thighRBone, driver.calfRBone,
                            driver.footRBone)));
            if (havePrev && dt > 0.0001f)
            {
                // Stance = foot low AND moving backward relative
                // to the root; its world horizontal speed should
                // be ~0 (planted), not sliding forward.
                if (fl.y - Studio.y < 0.24f &&
                    (fwdL - prevFwdL) / dt < -0.5f)
                {
                    float v = new Vector2(fl.x - prevL.x,
                                          fl.z - prevL.z).magnitude / dt;
                    stanceSpeedSum += v; stanceSamples++;
                    stanceSpeedMax = Mathf.Max(stanceSpeedMax, v);
                }
                if (fr.y - Studio.y < 0.24f &&
                    (fwdR - prevFwdR) / dt < -0.5f)
                {
                    float v = new Vector2(fr.x - prevR.x,
                                          fr.z - prevR.z).magnitude / dt;
                    stanceSpeedSum += v; stanceSamples++;
                    stanceSpeedMax = Mathf.Max(stanceSpeedMax, v);
                }
            }
            prevL = fl; prevR = fr;
            prevFwdL = fwdL; prevFwdR = fwdR; havePrev = true;
        }
        if (driver != null && driver.animator != null &&
            driver.animator.runtimeAnimatorController != null)
            foreach (var clip in driver.animator
                         .runtimeAnimatorController.animationClips)
                Debug.Log($"GAITCLIP {name} {clip.name} len={clip.length:0.000} " +
                          $"loop={clip.isLooping} speed={driver.animator.speed:0.00}");
        float stanceMean = stanceSamples > 0
            ? (float)(stanceSpeedSum / stanceSamples) : -1f;
        var state = driver != null && driver.animator != null
            ? driver.animator.GetCurrentAnimatorStateInfo(0)
            : default(AnimatorStateInfo);
        Debug.Log($"GAITSTATE {name} normTime={state.normalizedTime:0.00} " +
            $"len={state.length:0.000} speed={state.speed:0.00} " +
            $"footL={(driver != null && driver.footLBone != null ? driver.footLBone.name : "?")} " +
            $"footR={(driver != null && driver.footRBone != null ? driver.footRBone.name : "?")} " +
            $"thighL={(driver != null && driver.thighLBone != null ? driver.thighLBone.name : "?")}");
        if (driver != null)
            Debug.Log($"GAITBONES {name} pelvisY={(driver.pelvisBone != null ? driver.pelvisBone.position.y - Studio.y : -1f):0.00} " +
                $"thighLY={(driver.thighLBone != null ? driver.thighLBone.position.y - Studio.y : -1f):0.00} " +
                $"calfLY={(driver.calfLBone != null ? driver.calfLBone.position.y - Studio.y : -1f):0.00} " +
                $"footLY={(driver.footLBone != null ? driver.footLBone.position.y - Studio.y : -1f):0.00} " +
                $"pelvisParent={(driver.pelvisBone != null && driver.pelvisBone.parent != null ? driver.pelvisBone.parent.name : "?")} " +
                $"thighParent={(driver.thighLBone != null && driver.thighLBone.parent != null ? driver.thighLBone.parent.name : "?")}");
        Debug.Log($"GAITAUDIT {name} speed={speed:0.0} " +
            $"stanceFootMean={stanceMean:0.00} stanceFootMax={stanceSpeedMax:0.00} " +
            $"strideL={maxFwdL - minFwdL:0.00} strideR={maxFwdR - minFwdR:0.00} " +
            $"fwdRangeL=[{minFwdL:0.00},{maxFwdL:0.00}] fwdRangeR=[{minFwdR:0.00},{maxFwdR:0.00}] " +
            $"maxKneeFlex={maxKnee:0} footH=[{minFootH:0.00},{maxFootH:0.00}] " +
            $"pelvisY=[{minPelvis:0.00},{maxPelvis:0.00}] " +
            $"driverSpeed={(driver != null ? driver.CurrentSpeed : -1f):0.00} " +
            $"stepLen={(driver != null ? driver.GaitStepLength : -1f):0.00} " +
            $"cadence={(driver != null ? driver.GaitCadence : -1f):0.00} " +
            $"amp={(driver != null ? driver.GaitAmp : -1f):0.00} " +
            $"stanceFrac={(driver != null ? driver.GaitStanceFrac : -1f):0.00} " +
            $"legLen={(driver != null ? driver.GaitLegLength : -1f):0.00} " +
            $"reach={(driver != null ? driver.GaitReach : -1f):0.00} " +
            $"stanceSpeedMetric={(driver != null ? driver.GaitStanceFootSpeed : -1f):0.00}");
        Destroy(root);
        yield return null;
    }

    static float KneeFlexion(Transform thigh, Transform calf,
                             Transform foot)
    {
        if (thigh == null || calf == null || foot == null) return 0f;
        Vector3 a = thigh.position - calf.position;
        Vector3 b = foot.position - calf.position;
        if (a.sqrMagnitude < 0.0001f || b.sqrMagnitude < 0.0001f)
            return 0f;
        return 180f - Vector3.Angle(a, b);
    }

    // Four side-view phases of one sprint cycle (contact, passing,
    // flight/knee-drive, opposite contact), captured when the
    // distance-based gait phase crosses each quarter.
    IEnumerator RunCycleShots()
    {
        var hero = HeroFactory.Build(data, "CycleHero", true);
        var root = new GameObject("CycleRoot");
        hero.transform.SetParent(root.transform, false);
        root.transform.position = Studio;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var driver = hero.GetComponentInChildren<HeroAnimatorDriver>();
        driver?.SetWeapon(WeaponType.AR);
        string[] names = { "run-cycle-1-contact",
            "run-cycle-2-passing", "run-cycle-3-flight",
            "run-cycle-4-contact" };
        float t = 0f;
        int shot = 0;
        float lastPhase = -1f;
        while (t < 6f && shot < 4)
        {
            float dt = Time.deltaTime;
            t += dt;
            driver?.SetStance(0f, 0f);
            if (t > 0.4f)
                root.transform.position +=
                    Vector3.right * 7.6f * dt;
            yield return null;
            if (t < 1.6f || driver == null) continue;
            if (lastPhase < 0f)
            {
                lastPhase = driver.GaitPhaseNormalized;
                continue;
            }
            float phase = driver.GaitPhaseNormalized;
            // Capture at successive quarter phases starting from
            // wherever the cycle is when settling finishes.
            float target = Mathf.Repeat(
                Mathf.Ceil(lastPhase * 4f) / 4f, 1f);
            bool crossed = phase >= target &&
                           phase - lastPhase < 0.2f &&
                           phase - lastPhase > 0.001f;
            if (target < lastPhase) crossed = phase < lastPhase;
            if (crossed)
            {
                Vector3 centre = root.transform.position +
                                 new Vector3(0f, 0.92f, 0f);
                yield return Shoot(names[shot], centre,
                    new Vector3(0f, 0.10f, -1f), 1.20f);
                shot++;
            }
            lastPhase = phase;
        }
        Debug.Log("RUNCYCLE shots=" + shot);
        Destroy(root);
        yield return null;
    }

    IEnumerator Shoot(string name, Vector3 centre, Vector3 dir,
                      float frameRadius)
    {
        int w = 960, h = 640;
        float dist = frameRadius /
            Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        cam.aspect = (float)w / h;
        cam.transform.position = centre + dir.normalized * dist;
        cam.transform.LookAt(centre);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"),
            tex.EncodeToPNG());
        RenderTexture.active = prev;
        cam.targetTexture = null;
        Destroy(tex);
        Destroy(rt);
        Debug.Log("MOVEMENTSHOTS " + name);
        yield return null;
    }
}
