// N Zone — HeroImportTools.cs (editor only)
// Import pipeline for the Blender-sculpted heroes.
//
// WHY Resources/Heroes/: HeroFactory loads heroes by name at runtime
// (Resources.Load<GameObject>("Heroes/" + assetName)), so swapping in
// the six final heroes is a file drop — Sokha.fbx, Vannak.fbx, ... in
// Assets/Resources/Heroes/ plus their textures in
// Assets/Resources/Heroes/Textures/ — with no scene/prefab rewiring.
// The Animator controller also lives there so it ships in the build.
//
// WHY Generic rig (not Humanoid): the heroes use a compact 19-bone
// rig with Blender-style names (hips/spine/chest/neck/head,
// clavicle/upper_arm/forearm/hand, thigh/shin/foot per side). Unity's
// Humanoid auto-mapping expects its own bone naming/required set
// (shoulders, toes, ...) and would need a hand-built Avatar per hero
// with T-pose risk; Generic plays the authored Walk/Run/AimIdle clips
// exactly as keyframed in Blender, needs no Avatar, and is cheaper on
// the Vivo Y21. All six heroes share the rig, so clips also retarget
// by transform path if one hero is ever missing a clip.
//
// The AssetPostprocessor below applies the import settings to EVERY
// hero FBX/texture dropped into Resources/Heroes automatically — the
// coordinator does not need to hand-set anything in the Inspector.
// HeroFactory additionally remaps materials onto the dependency-free
// NZone/Diffuse shader at runtime (vertex-colour AO already in that
// shader), so imported Standard materials never reach the phone.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class HeroImportPostprocessor : AssetPostprocessor
{
    const string HeroDir = "Assets/Resources/Heroes/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(HeroDir)) return;
        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.importBlendShapes = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.importConstraints = false;
        importer.preserveHierarchy = true;   // bone paths = clip binding
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.isReadable = false;         // save RAM on the Y21
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;
        importer.importNormals = ModelImporterNormals.Import;
        // NZone/Diffuse derives its hair tangent from the normal, so
        // tangents are dead weight in the skinned mesh.
        importer.importTangents = ModelImporterTangents.None;
        importer.generateSecondaryUV = false;
        importer.weldVertices = true;
        importer.skinWeights = ModelImporterSkinWeights.Standard;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        importer.materialSearch = ModelImporterMaterialSearch.Everywhere;
        importer.importAnimation = true;
        // Default Generic (placeholder rig). PrepareAllHeroes
        // upgrades Humanoid-compatible licensed rigs (Rocketbox /
        // MakeHuman / Mixamo bone naming) to Humanoid + Avatar so
        // their clips retarget correctly.
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.animationCompression =
            ModelImporterAnimationCompression.KeyframeReduction;
        importer.animationRotationError = 0.5f;
        importer.animationPositionError = 0.5f;
        importer.animationScaleError = 0.5f;

        // All three hero clips loop; root motion is locked so the
        // gameplay transform (player/bot steering) owns movement and
        // the clips animate in place (Animator.applyRootMotion=false
        // at runtime too — belt and braces).
        var clips = importer.defaultClipAnimations;
        if (clips != null && clips.Length > 0)
        {
            foreach (var clip in clips)
            {
                clip.loopTime = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.heightOffset = 0f;
            }
            importer.clipAnimations = clips;
        }
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(HeroDir)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 4;
        // Clamp, not Repeat: hero UVs are atlased islands — wrapping
        // would bleed the opposite edge into seams.
        importer.wrapMode = TextureWrapMode.Clamp;
        string name = Path.GetFileNameWithoutExtension(assetPath)
                          .ToLowerInvariant();
        // Face/atlas sheets carry the close-up detail; everything else
        // is capped at 512 to protect the Y21's memory bandwidth.
        bool isHead = name.EndsWith("_head");
        int maxSize = (isHead || name.Contains("face") ||
                       name.Contains("jacket") || name.Contains("atlas") ||
                       name.Contains("body")) ? 1024 : 512;
        importer.mipMapBias = isHead ? -0.35f : 0f;
        importer.maxTextureSize = maxSize;
        // Android: ASTC (supported by PowerVR GE8320 / GLES3). 4x4 for
        // the face/atlas (quality where the player looks), 6x6 for the
        // rest (roughly half the memory of 4x4).
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = maxSize;
        // Face detail gets ASTC 4x4 at full quality; body/gear
        // use 6x6 to keep the Y21 memory budget balanced.
        android.format = isHead
            ? TextureImporterFormat.ASTC_4x4
            : TextureImporterFormat.ASTC_6x6;
        android.compressionQuality = isHead ? 100 : 50;
        importer.SetPlatformTextureSettings(android);
    }
}

public static class HeroImportTools
{
    public const string ControllerPath =
        "Assets/Resources/Heroes/HeroAnimator.controller";
    public const string PlaceholderPath =
        "Assets/Resources/Heroes/Sokha.fbx";

    [MenuItem("N Zone/Rebuild Hero Animator Controller")]
    public static void RebuildControllerMenu() => BuildController();

    // Generates Resources/Heroes/HeroAnimator.controller: a 1D blend
    // tree on the "Speed" parameter (m/s) — AimIdle at rest, Walk at
    // bot-stroll speed, Run at combat speed. The tree's clips come
    // from the Sokha placeholder; at runtime HeroFactory wraps this
    // controller in an AnimatorOverrideController per hero and swaps
    // in that hero's own Walk/Run/AimIdle clips by name, so the six
    // final heroes need no controller work at all.
    // Run headless:
    //   Unity -batchmode -nographics -quit -projectPath <project>
    //         -executeMethod HeroImportTools.BuildController
    public static void BuildController()
    {
        AssetDatabase.ImportAsset(PlaceholderPath,
            ImportAssetOptions.ForceUpdate);
        var clips = LoadClips(PlaceholderPath);
        AnimationClip aim = FindClip(clips, "AimIdle");
        AnimationClip walk = FindClip(clips, "Walk");
        AnimationClip run = FindClip(clips, "Run");
        if (aim == null || walk == null || run == null)
        {
            Debug.LogError("[Heroes] placeholder clips missing: " +
                $"AimIdle={aim} Walk={walk} Run={run}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(
                ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(
            ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var stateMachine = controller.layers[0].stateMachine;
        var tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false,
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        tree.AddChild(aim, 0f);
        tree.AddChild(walk, 2.0f);
        tree.AddChild(run, 5.0f);
        var state = stateMachine.AddState("Locomotion");
        state.motion = tree;
        stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[Heroes] HeroAnimator.controller built: " +
                  $"AimIdle={aim.name} ({aim.length:0.00}s) " +
                  $"Walk={walk.name} ({walk.length:0.00}s) " +
                  $"Run={run.name} ({run.length:0.00}s)");
        ValidateAll();
    }

    static List<AnimationClip> LoadClips(string path)
    {
        var list = new List<AnimationClip>();
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip &&
                !clip.name.StartsWith("__preview__"))
                list.Add(clip);
        return list;
    }

    static AnimationClip FindClip(List<AnimationClip> clips, string key)
    {
        foreach (var c in clips)
            if (c.name == key) return c;
        foreach (var c in clips)
            if (c.name.Contains(key)) return c;
        return null;
    }

    // One-command preparation after dropping hero FBXs/textures into
    // Resources/Heroes: force-reimports everything (so the
    // postprocessor's Generic-rig/ASTC settings apply even to assets
    // Unity imported before the postprocessor compiled), sets the
    // Walk/Run/AimIdle clips to loop in the importer (the takes are
    // not visible to OnPreprocessModel, so this step owns looping;
    // HeroFactory also sets wrapMode at runtime as a safety net),
    // rebuilds the shared Animator controller and validates.
    //   Unity -batchmode -nographics -quit -projectPath <project>
    //         -executeMethod HeroImportTools.PrepareAllHeroes
    [MenuItem("N Zone/Prepare All Heroes (import + controller)")]
    public static void PrepareAllHeroes()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D",
                     new[] { "Assets/Resources/Heroes" }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid),
                ImportAssetOptions.ForceUpdate);
        foreach (string guid in AssetDatabase.FindAssets("t:Model",
                     new[] { "Assets/Resources/Heroes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;
            // Rig-type detection from bone naming.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null && IsHumanoidRig(prefab) &&
                importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup =
                    ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
                Debug.Log("[Heroes] Humanoid rig detected, Avatar " +
                          "created for " + path);
            }
            var clips = importer.defaultClipAnimations;
            bool changed = false;
            foreach (var clip in clips)
            {
                if (!clip.loopTime) { clip.loopTime = true; changed = true; }
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                Debug.Log("[Heroes] clip looping set for " + path);
            }
        }
        BuildController();
    }

    // Humanoid-compatible naming: Unity/Rocketbox/MakeHuman style
    // (Hips/Spine/Chest/LeftUpperArm...) or Mixamo (mixamorig:...).
    static bool IsHumanoidRig(GameObject prefab)
    {
        int hits = 0;
        foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("mixamorig:")) return true;
            if (n == "hips" || n.Contains("leftupperarm") ||
                n.Contains("rightupperarm") || n.Contains("leftupperleg") ||
                n.Contains("rightupperleg") || n.Contains("leftforearm") ||
                n.Contains("rightforearm"))
                hits++;
        }
        return hits >= 4;
    }

    // Logs every hero FBX in Resources/Heroes: hierarchy size,
    // renderers, materials (+ whether textures resolved), clips and
    // instantiated bounds — the coordinator's swap-in checklist in
    // log form. Run headless with -executeMethod HeroImportTools.ValidateAll
    [MenuItem("N Zone/Validate Hero Assets")]
    public static void ValidateAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model",
            new[] { "Assets/Resources/Heroes" });
        Debug.Log($"[Heroes] {guids.Length} hero model(s) in Resources/Heroes");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[Heroes] cannot load " + path);
                continue;
            }
            var clips = LoadClips(path);
            var clipNames = new List<string>();
            foreach (var c in clips)
                clipNames.Add($"{c.name}({c.length:0.00}s,loop={c.isLooping})");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var allTransforms = instance.GetComponentsInChildren<Transform>(true);
            int transforms = allTransforms.Length;
            var transformNames = new List<string>();
            foreach (var t in allTransforms) transformNames.Add(t.name);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            int tris = 0;
            var matInfo = new List<string>();
            var bounds = new Bounds(instance.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in renderers)
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh
                    : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null)
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        tris += (int)mesh.GetIndexCount(s) / 3;
                foreach (var m in r.sharedMaterials)
                    matInfo.Add(m == null ? "<null>"
                        : $"{m.name}[{(m.mainTexture != null ? m.mainTexture.name : "NO-TEXTURE")}]");
            }
            Debug.Log($"[Heroes] {path}: transforms={transforms} " +
                      $"renderers={renderers.Length} tris={tris} " +
                      $"bounds size={bounds.size} centre={bounds.center} " +
                      $"clips=[{string.Join(", ", clipNames)}] " +
                      $"materials({matInfo.Count})=[{string.Join(", ", matInfo)}] " +
                      $"hierarchy=[{string.Join("/", transformNames)}]");
            Object.DestroyImmediate(instance);
        }
    }
}
