// N Zone — HeroFactory.cs
// Builds a character model for player/bots/preview, preferring the
// Blender-sculpted hero FBX and falling back safely:
//
//   1. Resources/Heroes/<asset>.fbx   (the real sculpted hero)
//   2. Resources/Heroes/Sokha.fbx     (placeholder, tinted per hero
//                                      + scaled to the hero's height)
//   3. CharacterBuilder procedural    (if no FBX at all / any error)
//
// So the game can never break because a hero asset is missing, and
// swapping in the six final heroes is a file drop (see
// HERO_INTEGRATION.md). Sculpted heroes get: Generic-rig Animator
// with the shared HeroAnimator blend-tree controller overridden with
// the hero's own Walk/Run/AimIdle clips, materials remapped onto the
// dependency-free NZone/Diffuse shader (vertex-colour AO, cannot
// render black), a hand-bone-parented rifle for weapon switching
// (the mesh's merged rifle submesh is hidden — no double rifle),
// LODGroup (LOD0/1/2 when the FBX provides them, single LOD
// otherwise), blob shadow, and trigger hit colliders.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class HeroFactory
{
    const string PlaceholderAsset = "Sokha";
    const float PlaceholderHeight = 1.68f; // Sokha authored height

    static readonly Dictionary<string, GameObject> prefabCache =
        new Dictionary<string, GameObject>();
    static readonly Dictionary<string, RuntimeAnimatorController>
        controllerCache = new Dictionary<string, RuntimeAnimatorController>();
    static readonly Dictionary<string, Texture2D> textureCache =
        new Dictionary<string, Texture2D>();
    static Texture2D[] allHeroTextures;
    static readonly HashSet<string> loggedAssets = new HashSet<string>();

    public static GameObject Build(CharacterData data, string name,
                                   bool forceLod0 = false)
    {
        string asset = !string.IsNullOrEmpty(data.heroAsset)
            ? data.heroAsset : data.characterName;
        GameObject prefab = LoadPrefab(asset);
        bool placeholder = false;
        string used = asset;
        if (prefab == null && asset != PlaceholderAsset)
        {
            prefab = LoadPrefab(PlaceholderAsset);
            used = PlaceholderAsset;
            placeholder = prefab != null;
        }
        if (prefab == null)
        {
            Debug.LogWarning($"[Heroes] no sculpted asset for {data.characterName}; " +
                             "using procedural model");
            return CharacterBuilder.Build(data, name);
        }
        GameObject root = null;
        try
        {
            root = BuildSculpted(data, name, prefab, used, placeholder, forceLod0);
            return root;
        }
        catch (Exception e)
        {
            // Never break the match over a hero asset: log and fall
            // back to the proven procedural model.
            Debug.LogWarning($"[Heroes] sculpted build failed for " +
                             $"{data.characterName} ({used}): {e.Message}; " +
                             "using procedural model");
            if (root != null) UnityEngine.Object.Destroy(root);
            return CharacterBuilder.Build(data, name);
        }
    }

    static GameObject LoadPrefab(string asset)
    {
        if (prefabCache.TryGetValue(asset, out var cached)) return cached;
        var prefab = Resources.Load<GameObject>("Heroes/" + asset);
        prefabCache[asset] = prefab;
        return prefab;
    }

    static GameObject BuildSculpted(CharacterData data, string name,
                                    GameObject prefab, string used,
                                    bool placeholder, bool forceLod0 = false)
    {
        var root = new GameObject(name);
        var instance = UnityEngine.Object.Instantiate(prefab);
        instance.name = "SculptedModel";
        instance.transform.SetParent(root.transform, false);
        instance.transform.localPosition = Vector3.zero;
        // Orientation normalisation: toe bones, when present, tell
        // us the authored facing (Rocketbox heroes face -Z and need
        // the 180 flip). Only when no toe/foot bones exist do we
        // fall back to the placeholder default.
        float? detectedYaw = DetectFacingYaw(instance.transform);
        float yaw = data.heroYawOffset
                    + (detectedYaw ?? (placeholder ? 180f : 0f));
        instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        instance.transform.localScale = Vector3.one;

        // Placeholder Sokha is scaled to each hero's height for
        // variety; final heroes are authored at their own height and
        // left alone (only an extreme bounds check guards against a
        // cm/m unit mistake in a future export).
        if (placeholder)
        {
            float s = data.height / PlaceholderHeight;
            instance.transform.localScale = Vector3.one * s;
        }
        else
        {
            // Scale normalisation for licensed models: if the
            // authored height is far from human (cm exports, unit
            // mistakes), rescale to the hero's height. Correctly
            // authored heroes (1.45-1.95 m) are left untouched.
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            float h = bounds.size.y;
            if (!first && (h < 1.45f || h > 1.95f) && h > 0.01f)
            {
                float s = data.height / h;
                instance.transform.localScale = Vector3.one * s;
                Debug.Log($"[Heroes] {used} height {h:0.00} m normalised " +
                          $"x{s:0.000} to {data.height:0.00} m");
            }
        }

        // --- Animator: shared blend tree, hero's own clips ---
        var animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = ControllerFor(used);
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.Normal;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // --- Materials: remap onto NZone/Diffuse ---
        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        int materialCount = 0;
        Renderer heroRifleRenderer = null;
        foreach (var renderer in renderers)
        {
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (renderer is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = false;
                smr.quality = SkinQuality.Bone4;
                // Generous bounds: animated limbs/rifle must never be
                // frustum-culled while the character is on screen.
                smr.localBounds = new Bounds(
                    new Vector3(0f, 0.9f, 0f), new Vector3(1.6f, 2.2f, 1.6f));
            }
            string rName = renderer.gameObject.name.ToLowerInvariant();
            bool separateRifle = (rName.Contains("rifle") ||
                                  rName.Contains("gun") ||
                                  rName.Contains("weapon")) &&
                                 renderer.sharedMaterials.Length <= 2;
            if (separateRifle)
            {
                // The hero's own rifle: IK-baked grip alignment in
                // every animation, so keep it as the weapon visual
                // (the procedural rifle is only for models without
                // one). Fall through to material remap below.
                heroRifleRenderer = renderer;
            }
            var mats = renderer.sharedMaterials;
            var remapped = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                materialCount++;
                string matName = mats[i] != null ? mats[i].name : "Body";
                string lower = matName.ToLowerInvariant();
                if (!separateRifle &&
                    (lower.Contains("rifle") || lower.Contains("gun") ||
                     lower.Contains("weapon")))
                {
                    // Merged-in rifle submesh: hide it, the
                    // hand-parented rifle is the weapon visual.
                    remapped[i] = NZoneMaterials.Invisible();
                    continue;
                }
                Texture2D tex = mats[i] != null
                    ? mats[i].mainTexture as Texture2D : null;
                if (tex == null) tex = ResolveTexture(matName, used);
                Color tint;
                if (placeholder &&
                    PlaceholderOutfit(lower, data, out var outfitTex,
                                      out tint))
                {
                    // Distinct outfit per placeholder slot: neutral
                    // detail textures tinted with the hero's colours
                    // (multiplying Sokha's blue jacket texture could
                    // never become Vannak's green).
                    tex = outfitTex;
                }
                else
                {
                    tint = placeholder
                        ? PlaceholderTint(lower, data)
                        : (tex != null ? Color.white
                           : SafeColour(mats[i] != null ? mats[i].color
                                                        : Color.white, data));
                }
                remapped[i] = NZoneMaterials.ForTexture(tex, tint,
                    separateRifle ? "heroRifle" : matName);
            }
            renderer.sharedMaterials = remapped;
        }

        // --- Bones + hand-parented rifle ---
        Transform hand = FindBone(instance.transform, "hand", "r");
        Transform chest = FindBone(instance.transform, "chest", null)
                          ?? FindBone(instance.transform, "upperchest", null)
                          ?? FindBone(instance.transform, "spine2", null)
                          ?? FindBone(instance.transform, "spine", null);
        GameObject rifle;
        if (heroRifleRenderer != null)
        {
            // Hero's own skinned rifle (weighted to the hand bone,
            // grip IK baked into the animations). Weapon switching
            // scale is a visual no-op on a skinned mesh — the held
            // rifle stays correct for every weapon type.
            rifle = heroRifleRenderer.gameObject;
        }
        else
        {
            rifle = BuildRifle();
            rifle.transform.SetParent(hand != null ? hand : root.transform, false);
            // Local pose in hand-bone space, tuned from screenshots:
            // grip at the palm, barrel along the aim direction. FBX bone
            // hierarchies often carry unit scale (Blender exports at
            // 100x), so position/scale are compensated by the hand's
            // lossy scale — without this the rifle renders ~100x too big.
            Vector3 handScale = hand != null ? hand.lossyScale : Vector3.one;
            rifle.transform.localPosition = new Vector3(
                RifleHandPosition.x / handScale.x,
                RifleHandPosition.y / handScale.y,
                RifleHandPosition.z / handScale.z);
            rifle.transform.localRotation = Quaternion.Euler(RifleHandEuler);
            rifle.transform.localScale = new Vector3(
                1f / handScale.x, 1f / handScale.y, 1f / handScale.z);
        }

        // --- Blob shadow (no shadow maps on the Y21) ---
        var blob = new GameObject("BlobShadow");
        blob.transform.SetParent(root.transform, false);
        blob.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        blob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        blob.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad(1.05f, 1.05f);
        var blobRenderer = blob.AddComponent<MeshRenderer>();
        var blobMat = NZoneMaterials.For("blobShadow",
            new Color(0f, 0f, 0f, 0.5f), Vector2.one, NZMatKind.Transparent);
        if (blobMat != null) blobRenderer.sharedMaterial = blobMat;
        blobRenderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        blobRenderer.receiveShadows = false;

        // --- Hit colliders (triggers; gameplay root owns movement) ---
        var torso = root.AddComponent<CapsuleCollider>();
        torso.isTrigger = true;
        torso.radius = 0.32f;
        torso.height = 1.55f;
        torso.center = new Vector3(0f, 0.85f, 0f);
        var headCol = new GameObject("HeadHit");
        headCol.transform.SetParent(root.transform, false);
        headCol.transform.localPosition = new Vector3(0f, data.height - 0.14f, 0f);
        var headSphere = headCol.AddComponent<SphereCollider>();
        headSphere.isTrigger = true;
        headSphere.radius = 0.17f;

        // Original krama geometry: the licensed heroes carry the
        // check only as paint, so add the recognisable N Zone wrap
        // + knot + tails (merged to two draw calls, driver follows
        // the chest bone so orientation is always correct).
        var krama = BuildKrama(root, data);

        // --- LODGroup: LOD0/1/2 if the FBX has them, else single ---
        SetupLodGroup(root, instance, rifle, blobRenderer, forceLod0,
                      krama);

        // --- Driver ---
        var driver = root.AddComponent<HeroAnimatorDriver>();
        driver.animator = animator;
        driver.chestBone = chest;
        driver.handBone = hand;
        driver.rifle = rifle;
        driver.krama = krama != null ? krama.transform : null;
        var kramaTail = krama != null
            ? krama.transform.Find("KramaTails") : null;
        driver.kramaTail = kramaTail;
        driver.heroName = data.characterName;
        driver.assetUsed = used;
        driver.isPlaceholder = placeholder;
        driver.InitRifleBaseScale();
        driver.SetWeapon(WeaponType.AR);

        if (loggedAssets.Add(used + "|" + data.characterName))
            Debug.Log($"[Heroes] {data.characterName} <- {used}" +
                      $"{(placeholder ? " (placeholder)" : "")}: " +
                      $"{renderers.Length} renderers, {materialCount} materials, " +
                      $"hand={(hand != null ? hand.name : "MISSING")}");
        return root;
    }

    // Hand-bone local rifle pose (see BuildSculpted). Constants so
    // the coordinator can re-tune in one place if the final rig's
    // hand-bone axes differ from the placeholder's.
    static readonly Vector3 RifleHandPosition = new Vector3(0f, 0.02f, 0.02f);
    static readonly Vector3 RifleHandEuler = new Vector3(0f, 0f, 0f);


    static GameObject BuildKrama(GameObject root, CharacterData data)
    {
        var group = new GameObject("Krama");
        group.transform.SetParent(root.transform, false);
        group.transform.localPosition = new Vector3(0f, 1.43f, 0.01f);
        Color tint = Color.Lerp(Color.white, data.scarfColor, 0.85f) * 1.45f;
        tint.a = 1f;
        var mat = NZoneMaterials.For("krama", tint);

        void Finish(string partName, List<CombineInstance> parts,
                    Transform parent)
        {
            var mesh = new Mesh { name = partName };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            if (mat != null) rend.sharedMaterial = mat;
            rend.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        CombineInstance Part(Mesh mesh, Vector3 pos, Vector3 euler,
                             Vector3 scale) => new CombineInstance
        {
            mesh = mesh,
            transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale),
        };

        Finish("KramaWrap", new List<CombineInstance>
        {
            Part(MeshGen.Torus(0.086f, 0.027f), Vector3.zero,
                 new Vector3(8f, 0f, 0f), new Vector3(1.14f, 0.86f, 1.0f)),
            Part(MeshGen.Sphere(0.032f, 12, 9),
                 new Vector3(0.058f, -0.026f, 0.092f), Vector3.zero,
                 new Vector3(1f, 0.82f, 0.82f)),
        }, group.transform);

        var tails = new GameObject("KramaTails");
        tails.transform.SetParent(group.transform, false);
        Finish("KramaTailMesh", new List<CombineInstance>
        {
            Part(MeshGen.SoftBox(0.098f, 0.22f, 0.024f, 0.35f),
                 new Vector3(0.064f, -0.145f, 0.158f),
                 new Vector3(-6f, 0f, 5f), Vector3.one),
            Part(MeshGen.SoftBox(0.102f, 0.21f, 0.026f, 0.35f),
                 new Vector3(-0.052f, -0.115f, -0.155f),
                 new Vector3(8f, 0f, -6f), Vector3.one),
        }, tails.transform);
        return group;
    }

    static void SetupLodGroup(GameObject root, GameObject instance,
                              GameObject rifle, Renderer blobRenderer,
                              bool forceLod0 = false,
                              GameObject krama = null)
    {
        var byLevel = new Dictionary<int, List<Renderer>>();
        bool hasLods = false;
        foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled) continue; // hidden separate rifle
            int level = LodLevelOf(r.gameObject.name);
            if (level > 0) hasLods = true;
            if (!byLevel.TryGetValue(level, out var list))
                byLevel[level] = list = new List<Renderer>();
            list.Add(r);
        }
        // Blob shadow rides with LOD0. The rifle stays visible at
        // every LOD level (it is small, and a vanishing weapon at
        // distance reads as a bug).
        if (!byLevel.TryGetValue(0, out var lod0))
            byLevel[0] = lod0 = new List<Renderer>();
        foreach (var r in rifle.GetComponentsInChildren<Renderer>(true))
            foreach (var list in byLevel.Values)
                if (!list.Contains(r)) list.Add(r);
        if (krama != null)
            foreach (var r in krama.GetComponentsInChildren<Renderer>(true))
                foreach (var list in byLevel.Values)
                    if (!list.Contains(r)) list.Add(r);
        // Blob shadow at EVERY level: distant bots must stay grounded.
        foreach (var list in byLevel.Values)
            if (!list.Contains(blobRenderer)) list.Add(blobRenderer);

        var group = root.AddComponent<LODGroup>();
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        if (hasLods)
        {
            var lods = new List<LOD>();
            float[] thresholds = { 0.38f, 0.16f, 0.0f };
            for (int level = 0; level <= 2; level++)
                if (byLevel.TryGetValue(level, out var list) && list.Count > 0)
                    lods.Add(new LOD(thresholds[Mathf.Min(level, 2)],
                                     list.ToArray()));
            group.SetLODs(lods.ToArray());
        }
        else
        {
            // Single LOD, threshold 0 = never culled by distance.
            group.SetLODs(new[] { new LOD(0f, lod0.ToArray()) });
        }
        group.RecalculateBounds();
        if (forceLod0) group.ForceLOD(0);
    }

    static int LodLevelOf(string objectName)
    {
        string n = objectName.ToLowerInvariant();
        if (n.Contains("lod2") || n.Contains("lod_2")) return 2;
        if (n.Contains("lod1") || n.Contains("lod_1")) return 1;
        return 0;
    }

    // Shared HeroAnimator controller with this hero's own clips
    // swapped in by name (AimIdle/Walk/Run). Cached per asset; if a
    // hero lacks a clip, the placeholder's clip stays (same rig, so
    // transform-path binding still works).
    static RuntimeAnimatorController ControllerFor(string asset)
    {
        if (controllerCache.TryGetValue(asset, out var cached)) return cached;
        var baseController = Resources.Load<RuntimeAnimatorController>(
            "Heroes/HeroAnimator");
        if (baseController == null)
            throw new InvalidOperationException(
                "Heroes/HeroAnimator.controller missing — run " +
                "HeroImportTools.BuildController in the editor");
        var clips = Resources.LoadAll<AnimationClip>("Heroes/" + asset);
        // Clip-name flexibility for licensed sources: AimIdle /
        // Rifle Idle / Idle, Walk / Walking, Run / Running / Sprint.
        AnimationClip Find(params string[] keys)
        {
            foreach (var key in keys)
                foreach (var c in clips)
                    if (c.name.IndexOf(key,
                            StringComparison.OrdinalIgnoreCase) >= 0)
                        return c;
            return null;
        }
        var aim = Find("AimIdle", "Aim", "Idle");
        var walk = Find("Walk");
        var run = Find("Run", "Sprint");
        var over = new AnimatorOverrideController(baseController);
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        over.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            string original = pairs[i].Key.name;
            AnimationClip replacement =
                original.Contains("AimIdle") ? aim :
                original.Contains("Walk") ? walk :
                original.Contains("Run") ? run : null;
            if (replacement != null)
            {
                // Importer loop setting is the primary mechanism;
                // wrapMode is the runtime safety net.
                replacement.wrapMode = WrapMode.Loop;
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(
                    pairs[i].Key, replacement);
            }
        }
        over.ApplyOverrides(pairs);
        controllerCache[asset] = over;
        return over;
    }

    // Texture lookup when the FBX material carries none (Blender FBX
    // export writes no texture paths for these heroes): by material
    // name in Resources/Heroes/Textures, with the placeholder's
    // known aliases and atlas patterns for the final heroes.
    static Texture2D ResolveTexture(string materialName, string asset)
    {
        string key = asset + "|" + materialName;
        if (textureCache.TryGetValue(key, out var cached)) return cached;
        string lower = materialName.ToLowerInvariant();
        string file = lower switch
        {
            "face" => "face",
            "skin" => "skin",
            "eye" => "eye",
            "lips" => null,          // flat lip colour, no texture
            "hair" => "hair",
            "jacket" => "jacket",
            "sleeve" => "jacket",
            "vest" => "vest",
            "pants" => "pants",
            "krama" => "krama",
            "cap" => "cap",
            "backpack" => "backpack",
            "boots" => "boots",
            "fabricdark" => "fabric_dark",
            "fabric" => "fabric_blue",
            _ => lower,
        };
        Texture2D tex = null;
        if (file != null)
        {
            // Exact material-name match first (atlased heroes:
            // material "Sokha_body" -> Textures/Sokha_body.png),
            // then the placeholder alias patterns.
            tex = Resources.Load<Texture2D>("Heroes/Textures/" + materialName)
               ?? Resources.Load<Texture2D>("Heroes/Textures/" + file)
               ?? Resources.Load<Texture2D>(
                      "Heroes/Textures/" + asset + "_" + file)
               ?? Resources.Load<Texture2D>(
                      "Heroes/Textures/" + asset.ToLowerInvariant() + "_" + file)
               ?? Resources.Load<Texture2D>(
                      "Heroes/Textures/" + file + "_" + asset.ToLowerInvariant());
        }
        if (tex == null && file != null)
        {
            // Atlas fallback: hero texture matching the material's
            // suffix (body/head/gear...) so a head material never
            // picks up the body atlas.
            if (allHeroTextures == null)
                allHeroTextures = Resources.LoadAll<Texture2D>("Heroes/Textures");
            string suffix = lower.Contains("_")
                ? lower.Substring(lower.LastIndexOf('_') + 1) : lower;
            foreach (var candidate in allHeroTextures)
            {
                string cn = candidate.name.ToLowerInvariant();
                if (cn.Contains(asset.ToLowerInvariant()) &&
                    cn.Contains(suffix))
                { tex = candidate; break; }
            }
            if (tex == null)
                foreach (var candidate in allHeroTextures)
                {
                    string cn = candidate.name.ToLowerInvariant();
                    if (cn.Contains(asset.ToLowerInvariant()) &&
                        (cn.Contains("atlas") || cn.Contains("body") ||
                         cn.Contains(file)))
                    { tex = candidate; break; }
                }
        }
        textureCache[key] = tex;
        return tex;
    }

    // Per-hero tint so the six placeholder slots read as different
    // heroes (jacket/krama/cap/backpack/pants follow CharacterData).
    // Normalised so the texture's own shading survives the multiply.
    static Color PlaceholderTint(string lowerMat, CharacterData data)
    {
        Color c;
        if (lowerMat.Contains("jacket") || lowerMat.Contains("sleeve"))
            c = data.jacketColor;
        else if (lowerMat.Contains("krama")) c = data.scarfColor;
        else if (lowerMat.Contains("cap")) c = data.accentColor;
        else if (lowerMat.Contains("backpack")) c = data.backpackColor;
        else if (lowerMat.Contains("pants")) c = data.pantsColor;
        else if (lowerMat.Contains("vest")) c = data.vestColor;
        else return Color.white; // face/skin/eye/hair/boots untouched
        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        if (max < 0.01f) return Color.white;
        Color norm = new Color(c.r / max, c.g / max, c.b / max);
        return Color.Lerp(Color.white, norm, 0.65f);
    }

    static bool PlaceholderOutfit(string lowerMat, CharacterData data,
                                  out Texture2D tex, out Color tint)
    {
        tex = null; tint = Color.white;
        string texName = null;
        if (lowerMat.Contains("jacket") || lowerMat.Contains("sleeve"))
        { texName = "jacketDetail"; tint = data.jacketColor * 1.55f; }
        else if (lowerMat.Contains("pants"))
        { texName = data.camoPants ? "camo" : "pantsDetail";
          tint = data.pantsColor * 1.7f; }
        else if (lowerMat.Contains("cap"))
        { texName = "fabric"; tint = data.accentColor * 1.3f; }
        else if (lowerMat.Contains("backpack"))
        { texName = "fabric"; tint = data.backpackColor * 1.7f; }
        else if (lowerMat.Contains("vest"))
        { texName = "vest"; tint = data.vestColor * 1.8f; }
        if (texName == null) return false;
        tex = NZoneMaterials.Tex(texName);
        tint.a = 1f;
        return tex != null;
    }

    static Color SafeColour(Color c, CharacterData data)
    {
        // Never let an untextured material render black.
        if (c.maxColorComponent < 0.08f) return data.jacketColor;
        return new Color(c.r, c.g, c.b, 1f);
    }

    // Toe bones point the way the model faces: if toes sit behind
    // the ankles in root space (-Z), the model faces -Z and needs a
    // 180 flip. No toes (placeholder rig) -> 0, caller defaults.
    static float? DetectFacingYaw(Transform root)
    {
        Transform toe = null, foot = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (toe == null && n.Contains("toe")) toe = t;
            if (foot == null && n.Contains("foot")) foot = t;
        }
        if (toe == null || foot == null) return null;
        Vector3 toeLocal = root.InverseTransformPoint(toe.position);
        Vector3 footLocal = root.InverseTransformPoint(foot.position);
        return toeLocal.z < footLocal.z - 0.02f ? 180f : 0f;
    }

    static Transform FindBone(Transform root, string contains, string side)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains(contains)) continue;
            if (side == null) return t;
            // hand.R / hand_R / handR / righthand / Bip01 R Hand...
            string norm = n.Replace(" ", "").Replace("_", "")
                           .Replace(".", "").Replace(":", "");
            if (n.EndsWith("." + side) || n.EndsWith("_" + side) ||
                n.EndsWith(side) || n.Contains("right") ||
                norm.Contains(side + "hand") ||
                norm.Contains("hand" + side) ||
                n.Contains(" " + side + " "))
                return t;
        }
        return null;
    }

    // Original procedural rifle (merged to 2 draw calls: metal +
    // polymer), grip at origin, barrel along +Z. Parenting it to the
    // hand bone makes weapon switching a scale change (see
    // HeroAnimatorDriver.SetWeapon).
    static GameObject BuildRifle()
    {
        var rifle = new GameObject("HeroRifle");
        var metal = new List<CombineInstance>();
        var polymer = new List<CombineInstance>();
        void Part(List<CombineInstance> list, Mesh mesh, Vector3 pos,
                  Vector3 euler, Vector3 scale)
        {
            list.Add(new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale),
            });
        }
        // Metal: receiver, barrel, muzzle, scope, stock core.
        Part(metal, MeshGen.SoftBox(0.055f, 0.09f, 0.42f),
             new Vector3(0f, 0.03f, 0.02f), Vector3.zero, Vector3.one);
        Part(metal, MeshGen.TaperedCyl(0.015f, 0.013f, 0.36f, 10),
             new Vector3(0f, 0.055f, 0.40f), new Vector3(90f, 0f, 0f), Vector3.one);
        Part(metal, MeshGen.TaperedCyl(0.021f, 0.021f, 0.07f, 10),
             new Vector3(0f, 0.055f, 0.60f), new Vector3(90f, 0f, 0f), Vector3.one);
        Part(metal, MeshGen.TaperedCyl(0.027f, 0.027f, 0.17f, 12),
             new Vector3(0f, 0.115f, 0.0f), new Vector3(90f, 0f, 0f), Vector3.one);
        Part(metal, MeshGen.Box(0.02f, 0.035f, 0.03f),
             new Vector3(0f, 0.085f, 0.06f), Vector3.zero, Vector3.one);
        Part(metal, MeshGen.Box(0.02f, 0.035f, 0.03f),
             new Vector3(0f, 0.085f, -0.07f), Vector3.zero, Vector3.one);
        // Polymer: handguard, stock, grip, magazine, fore grip.
        Part(polymer, MeshGen.SoftBox(0.062f, 0.072f, 0.30f),
             new Vector3(0f, 0.04f, 0.24f), Vector3.zero, Vector3.one);
        Part(polymer, MeshGen.SoftBox(0.048f, 0.105f, 0.25f),
             new Vector3(0f, 0.005f, -0.30f), new Vector3(-7f, 0f, 0f), Vector3.one);
        Part(polymer, MeshGen.SoftBox(0.042f, 0.13f, 0.055f),
             new Vector3(0f, -0.075f, -0.06f), new Vector3(18f, 0f, 0f), Vector3.one);
        Part(polymer, MeshGen.SoftBox(0.038f, 0.17f, 0.065f),
             new Vector3(0f, -0.10f, 0.09f), new Vector3(14f, 0f, 0f), Vector3.one);
        Part(polymer, MeshGen.SoftBox(0.04f, 0.09f, 0.05f),
             new Vector3(0f, -0.045f, 0.28f), new Vector3(10f, 0f, 0f), Vector3.one);

        // Rail teeth, ejection port, charging handle, sling mounts,
        // scope lens ring, muzzle slots — close-up detail.
        for (int i = 0; i < 7; i++)
            Part(metal, MeshGen.Box(0.045f, 0.018f, 0.03f),
                 new Vector3(0f, 0.088f, -0.14f + i * 0.075f),
                 Vector3.zero, Vector3.one);
        Part(metal, MeshGen.Box(0.012f, 0.035f, 0.11f),
             new Vector3(0.032f, 0.045f, 0.02f), Vector3.zero, Vector3.one);
        Part(metal, MeshGen.Box(0.07f, 0.018f, 0.035f),
             new Vector3(0f, 0.075f, -0.20f), Vector3.zero, Vector3.one);
        Part(metal, MeshGen.TaperedCyl(0.030f, 0.030f, 0.018f, 12),
             new Vector3(0f, 0.115f, 0.095f), new Vector3(90f, 0f, 0f),
             Vector3.one);
        for (int i = 0; i < 3; i++)
            Part(polymer, MeshGen.Box(0.066f, 0.014f, 0.05f),
                 new Vector3(0f, 0.005f + i * 0.035f, 0.24f),
                 Vector3.zero, Vector3.one);
        Part(polymer, MeshGen.SoftBox(0.052f, 0.03f, 0.16f),
             new Vector3(0f, -0.055f, -0.34f), new Vector3(-7f, 0f, 0f),
             Vector3.one);

        void Finish(List<CombineInstance> parts, string tex, Color tint,
                    string partName)
        {
            var mesh = new Mesh { name = partName };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(partName);
            go.transform.SetParent(rifle.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var mat = NZoneMaterials.For(tex, tint);
            if (mat != null) renderer.sharedMaterial = mat;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        Finish(metal, "gunMetal", new Color(1.55f, 1.65f, 1.80f), "RifleMetal");
        Finish(polymer, "gunPolymer", new Color(1.35f, 1.32f, 1.28f),
               "RiflePolymer");
        return rifle;
    }
}
