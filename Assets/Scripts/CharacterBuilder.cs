// N Zone — CharacterBuilder.cs
// Builds a human-like character at runtime from original procedural
// meshes + original procedural textures: shaped head with painted
// face, layered hair, muscle-profile limbs, shirt/vest/backpack/
// belt/cargo pants/knee pads/boots and a detailed held rifle.
// Male and female bodies differ (shoulders, chest, waist, hips,
// jaw, build) and face/hair/skin/clothes/accent come from
// CharacterData, so every character looks distinct — including from
// behind, where the backpack, ponytail/long hair and rifle stock
// carry the silhouette in third-person view.
// Limbs are separate pivots animated by CharacterAnimator.
// Shared cached meshes + shared materials, no real-time shadows:
// ~87 small renderers per character, 12 characters max.
// No external models, no third-party assets, no branded gun design.
using UnityEngine;

public static class CharacterBuilder
{
    // Texture names (Resources/Textures). If a texture is missing,
    // NZoneMaterials falls back to the flat tint colour, so these
    // are safe to reference ahead of the art landing.
    const string TexShirt = "shirtDetail";
    const string TexPants = "pantsDetail";
    const string TexVest = "vest";
    const string TexBoot = "boot";
    const string TexGunMetal = "gunMetal";
    const string TexGunPolymer = "gunPolymer";
    const string TexJacket = "jacketDetail";
    const string TexKrama = "krama";   // original checked scarf weave
    const string TexCamo = "camo";

    public static GameObject Build(CharacterData data, string name)
    {
        var root = new GameObject(name);
        root.transform.localScale = Vector3.one * (data.height / 1.75f);
        bool male = data.gender == Gender.Male;
        float build = Mathf.Clamp01(data.build);
        float bf = 0.90f + 0.20f * build;              // torso bulk
        float armB = (male ? 1f : 0.88f) * (0.88f + 0.24f * build);
        float legB = (male ? 1f : 0.96f) * (0.90f + 0.20f * build);
        float shoulderW = male ? 0.41f : 0.37f;
        float hipW = male ? 0.20f : 0.23f;
        // Skin texture is neutral near-white; tint with the true
        // tone so limbs match the painted face (whose base colour
        // IS skinTone) exactly.
        Color skin = data.skinTone;
        Color shirt = data.jacketColor;   // hero jacket colour
        string texPants = data.camoPants ? TexCamo : TexPants;
        Color pants = data.pantsColor;
        Color accent = data.accentColor;

        var hips = Group(root, "Hips", new Vector3(0, 0.95f, 0));

        // Pelvis/hips in pants: wider than the waist, fuller for
        // female characters, flattened front-to-back like a body.
        float hipR = (male ? 0.160f : 0.172f) * bf;
        float waistR = (male ? 0.150f : 0.128f) * bf;
        Part(hips, "Pelvis", LatheQ("pelvis", new[]
             {
                 new Vector2(0.105f * bf, -0.12f), new Vector2(hipR * 0.94f, -0.06f),
                 new Vector2(hipR, 0.01f), new Vector2(hipR * 0.92f, 0.08f),
                 new Vector2(waistR, 0.13f),
             }),
             new Vector3(0, 0.02f, 0), new Vector3(1f, 1f, 0.76f),
             texPants, pants, ao: 0.88f);

        var chest = Group(hips, "Chest", new Vector3(0, 0.10f, 0));

        // Torso: waist -> chest -> trapezius slope into the neck.
        // Males taper chest-to-waist; females have a narrower waist
        // and a bust under the vest.
        float chestR = (male ? 0.185f : 0.160f) * bf;
        float upperR = (male ? 0.178f : 0.148f) * bf;
        var torso = Part(chest, "Torso", LatheQ("torso", new[]
             {
                 new Vector2(waistR * 0.97f, -0.25f), new Vector2(waistR, -0.15f),
                 new Vector2(chestR * 0.93f, -0.02f), new Vector2(chestR, 0.09f),
                 new Vector2(upperR, 0.18f),
                 new Vector2(male ? 0.068f : 0.058f, 0.25f),
             }),
             new Vector3(0, 0.20f, 0), new Vector3(1f, 1f, 0.70f),
             TexJacket, shirt);
        var torsoCol = MakeTrigger<CapsuleCollider>(torso);
        torsoCol.radius = 0.34f; torsoCol.height = 0.85f; // generous hitbox (v1.5.0)
        torsoCol.direction = 1; // Y axis
        if (!male)
            Part(chest, "Bust", MeshGen.Sphere(0.10f, 14, 10),
                 new Vector3(0, 0.235f, 0.072f), new Vector3(1.28f, 0.85f, 0.78f),
                 TexJacket, shirt);

        var gearSprings = BuildGear(chest, data, male, bf);

        // Neck: tapered, slightly forward, with a shirt collar.
        // Visible neck length is a strong adult cue — collar and
        // scarf sit low enough to show it.
        Part(chest, "Neck", MeshGen.TaperedCyl(0.052f, 0.043f, 0.18f),
             new Vector3(0, 0.455f, 0.008f), new Vector3(1f, 1f, 0.92f),
             "skin", skin, ao: 0.62f);
        var collar = Part(chest, "Collar", MeshGen.Torus(0.072f, 0.020f),
             new Vector3(0, 0.418f, 0.002f), new Vector3(1.18f, 0.75f, 0.95f),
             TexJacket, Darken(shirt, 0.72f), ao: 0.85f);
        collar.transform.localRotation = Quaternion.Euler(7f, 0, 0);

        // Head v2: real adult proportions (0.155 wide x 0.235 tall
        // x 0.19 deep, ~7.4 heads tall overall), painted face with
        // anatomical landmarks, separate eyeballs/lids, nose/brow/
        // ear geometry. Head centre at headG+0.10, chin at -0.0175.
        var headG = Group(chest, "HeadGroup", new Vector3(0, 0.48f, 0.01f));
        float faceW = 0.92f + data.faceWidth * 0.16f;
        var head = Part(headG, "Head",
             MeshGen.Head(0.0775f * faceW, Mathf.Clamp01(data.jawWidth),
                          Mathf.Clamp01(data.faceWidth)),
             new Vector3(0, 0.10f, 0), Vector3.one,
             data.faceTexture, Color.white);
        var headCol = MakeTrigger<SphereCollider>(head);
        headCol.radius = 0.17f; // headshot hitbox (v1.5.0)
        var face = BuildFace(headG, data, faceW);
        var hairSprings = BuildHair(headG, data, faceW);
        BuildHeadgear(headG, data, faceW);

        // Arms: shoulder pivot -> sleeved upper arm -> elbow ->
        // forearm -> gloved hand. Right hand grips the rifle.
        GameObject MakeArm(string side, float sign, out GameObject fore)
        {
            var shoulder = Group(chest, "Arm" + side,
                                 new Vector3(sign * (shoulderW / 2f + 0.01f), 0.40f, 0));
            // Sleeve with a deltoid bulge at the top.
            Part(shoulder, "Sleeve" + side,
                 MeshGen.ProfileLimb(0.24f, 0.052f * armB, 0.058f * armB,
                                     0.066f * armB, 0.076f * armB, 0.068f * armB),
                 new Vector3(0, -0.10f, 0), new Vector3(1f, 1f, 0.94f),
                 TexJacket, shirt);
            // Long jacket sleeve to the elbow (hero outfit, not a tee).
            Part(shoulder, "UpperArm" + side,
                 MeshGen.ProfileLimb(0.24f, 0.042f * armB, 0.048f * armB,
                                     0.055f * armB, 0.059f * armB, 0.060f * armB),
                 new Vector3(0, -0.23f, 0), Vector3.one, TexJacket,
                 Darken(shirt, 0.94f), ao: 0.88f);
            // Accent arm band + plain shoulder patch (no insignia).
            var band = Part(shoulder, "ArmBand" + side,
                 MeshGen.Torus(0.056f * armB, 0.016f),
                 new Vector3(0, -0.165f, 0), new Vector3(1f, 0.75f, 0.94f),
                 "fabric", accent);
            if (side == "L")
            {
                var patch = Part(shoulder, "ShoulderPatch",
                     MeshGen.TaperedCyl(0.042f, 0.042f, 0.014f, 14),
                     new Vector3(sign * 0.068f * armB, -0.075f, 0),
                     Vector3.one, "fabric", accent);
                patch.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            }
            var cuff = Part(shoulder, "SleeveCuff" + side,
                 MeshGen.Torus(0.052f * armB, 0.014f),
                 new Vector3(0, -0.275f, 0), new Vector3(1f, 0.8f, 0.94f),
                 TexJacket, Darken(shirt, 0.78f));
            fore = Group(shoulder, "Fore" + side, new Vector3(0, -0.33f, 0));
            Part(fore, "ElbowPad" + side, MeshGen.SoftBox(0.085f, 0.11f, 0.04f),
                 new Vector3(0, -0.03f, -0.048f * armB), Vector3.one,
                 TexVest, Darken(data.vestColor, 0.9f));
            // Forearm: muscle belly near the elbow, narrow wrist.
            Part(fore, "Forearm" + side,
                 MeshGen.ProfileLimb(0.30f, 0.030f * armB, 0.037f * armB,
                                     0.047f * armB, 0.054f * armB, 0.049f * armB),
                 new Vector3(0, -0.14f, 0), new Vector3(1f, 1f, 0.92f),
                 "skin", skin, ao: 0.92f);
            // Jacket sleeve continues over the upper forearm.
            Part(fore, "ForeSleeve" + side,
                 MeshGen.ProfileLimb(0.17f, 0.041f * armB, 0.046f * armB,
                                     0.052f * armB, 0.057f * armB, 0.053f * armB),
                 new Vector3(0, -0.075f, 0), new Vector3(1f, 1f, 0.92f),
                 TexJacket, Darken(shirt, 0.90f));
            Part(fore, "WristWrap" + side,
                 MeshGen.Torus(0.033f * armB, 0.012f),
                 new Vector3(0, -0.262f, 0), new Vector3(1f, 0.85f, 0.92f),
                 "fabric", Darken(accent, 0.75f));
            BuildHand(fore, side, sign, data, grip: side == "R");
            return shoulder;
        }
        var armL = MakeArm("L", -1f, out var foreL);
        var armR = MakeArm("R", 1f, out var foreR);
        var gun = BuildGun(foreR, data);

        // Legs: hip pivot -> thigh -> knee -> shin -> boot on a
        // foot pivot (ankle flex in the animator). Feet end at y=0.
        GameObject MakeLeg(string side, float sign, out GameObject shin,
                           out GameObject foot)
        {
            var hip = Group(root, "Leg" + side,
                            new Vector3(sign * hipW / 2f, 0.95f, 0));
            Part(hip, "Thigh" + side,
                 MeshGen.ProfileLimb(0.50f, 0.057f * legB, 0.068f * legB,
                                     0.082f * legB, 0.092f * legB, 0.087f * legB),
                 new Vector3(0, -0.24f, 0), new Vector3(0.95f, 1f, 1.08f),
                 texPants, pants, ao: 0.94f);
            // Cargo pocket on the outer thigh.
            Part(hip, "Cargo" + side, MeshGen.SoftBox(0.04f, 0.15f, 0.12f),
                 new Vector3(sign * 0.080f * legB, -0.21f, 0.008f), Vector3.one,
                 texPants, Darken(pants, 0.85f));
            if (side == "R") // thigh holster + sidearm grip
            {
                Part(hip, "Holster", MeshGen.SoftBox(0.055f, 0.19f, 0.10f),
                     new Vector3(sign * 0.095f * legB, -0.30f, 0.01f),
                     Vector3.one, TexVest, Darken(data.vestColor, 0.85f));
                var grip = Part(hip, "HolsterGrip",
                     MeshGen.SoftBox(0.04f, 0.09f, 0.05f),
                     new Vector3(sign * 0.098f * legB, -0.185f, -0.01f),
                     Vector3.one, TexGunPolymer,
                     new Color(0.22f, 0.22f, 0.23f));
                grip.transform.localRotation = Quaternion.Euler(16f, 0, 0);
            }
            shin = Group(hip, "Shin" + side, new Vector3(0, -0.46f, 0));
            // Knee pad rides with the shin so it bends at the knee.
            Part(shin, "KneePad" + side, MeshGen.SoftBox(0.115f, 0.14f, 0.05f),
                 new Vector3(0, -0.02f, 0.060f * legB), Vector3.one,
                 TexVest, data.vestColor);
            // Shin: calf bulge high, narrow ankle.
            Part(shin, "ShinMesh" + side,
                 MeshGen.ProfileLimb(0.46f, 0.037f * legB, 0.045f * legB,
                                     0.059f * legB, 0.062f * legB, 0.053f * legB),
                 new Vector3(0, -0.22f, 0), new Vector3(0.94f, 1f, 1.06f),
                 texPants, pants);
            var pantCuff = Part(shin, "PantCuff" + side,
                 MeshGen.Torus(0.056f * legB, 0.016f),
                 new Vector3(0, -0.295f, -0.002f), new Vector3(1f, 0.8f, 1.05f),
                 texPants, Darken(pants, 0.8f));
            // Accent shin guard over the boot shaft.
            Part(shin, "ShinGuard" + side, MeshGen.SoftBox(0.095f, 0.20f, 0.035f),
                 new Vector3(0, -0.30f, 0.058f * legB), Vector3.one,
                 TexVest, Darken(accent, 0.82f));
            // Boot shaft.
            Part(shin, "BootShaft" + side,
                 MeshGen.TaperedCyl(0.053f, 0.060f, 0.18f),
                 new Vector3(0, -0.365f, -0.004f), new Vector3(1f, 1f, 1.12f),
                 TexBoot, data.bootColor, ao: 0.88f);
            foot = Group(shin, "Foot" + side, new Vector3(0, -0.43f, 0));
            BuildBoot(foot, side, data);
            return hip;
        }
        var legL = MakeLeg("L", -1f, out var shinL, out var footL);
        var legR = MakeLeg("R", 1f, out var shinR, out var footR);

        // Soft blob shadow grounds the character (no shadow maps).
        // Leg hitbox (trigger; movement untouched).
        var legHit = Group(root, "LegHit", Vector3.zero);
        var legCol = MakeTrigger<CapsuleCollider>(legHit);
        legCol.radius = 0.30f; legCol.height = 1.0f;
        legCol.center = new Vector3(0f, 0.50f, 0f);

        var blob = Part(root, "BlobShadow", MeshGen.Quad(1.05f, 1.05f),
             new Vector3(0, 0.012f, 0), Vector3.one, "blobShadow",
             new Color(0f, 0f, 0f, 0.5f), NZMatKind.Transparent);
        blob.transform.localRotation = Quaternion.Euler(90f, 0, 0);

        var anim = root.AddComponent<CharacterAnimator>();
        anim.hips = hips.transform; anim.chest = chest.transform;
        anim.head = headG.transform;
        anim.armL = armL.transform; anim.armR = armR.transform;
        anim.foreL = foreL.transform; anim.foreR = foreR.transform;
        anim.legL = legL.transform; anim.legR = legR.transform;
        anim.shinL = shinL.transform; anim.shinR = shinR.transform;
        anim.footL = footL.transform; anim.footR = footR.transform;
        anim.gun = gun.transform;
        anim.eyeL = face.eyeL; anim.eyeR = face.eyeR;
        anim.lidL = face.lidL; anim.lidR = face.lidR;
        var springs = new System.Collections.Generic.List<Transform>();
        springs.AddRange(hairSprings);
        springs.AddRange(gearSprings);
        anim.springParts = springs.ToArray();
        return root;
    }

    // Vest, belt and backpack — the gear that sells the character
    // from the front (pouches/patch) and behind (backpack/bedroll).
    static System.Collections.Generic.List<Transform> BuildGear(
        GameObject chest, CharacterData data, bool male, float bf)
    {
        Color vest = data.vestColor;
        Color pack = data.backpackColor;
        Color accent = data.accentColor;

        // Belt with metal buckle and two back pouches.
        Part(chest, "Belt", MeshGen.TaperedCyl(0.160f * bf, 0.154f * bf, 0.065f),
             new Vector3(0, -0.018f, 0), new Vector3(1.06f, 1f, 0.78f),
             "fabric", new Color(0.16f, 0.12f, 0.09f));
        BoxPart(chest, "Buckle", new Vector3(0, -0.018f, 0.126f * bf),
                new Vector3(0.072f, 0.046f, 0.02f), "metal",
                new Color(0.85f, 0.85f, 0.88f));
        for (int s = -1; s <= 1; s += 2)
            Part(chest, "BeltPouch" + (s < 0 ? "L" : "R"),
                 MeshGen.SoftBox(0.11f, 0.13f, 0.06f),
                 new Vector3(s * 0.095f, -0.045f, -0.132f), Vector3.one,
                 TexVest, Darken(vest, 0.9f));

        // Vest front panel, three magazine pouches and
        // an accent chest patch (plain colour, no insignia/logo).
        var vestUpper = Part(chest, "VestFront",
             MeshGen.SoftBox(0.305f * bf, 0.20f, 0.075f, 0.38f),
             new Vector3(0, 0.298f, 0.118f), Vector3.one, TexVest, vest, ao: 0.94f);
        vestUpper.transform.localRotation = Quaternion.Euler(7f, 0, 0);
        var vestLower = Part(chest, "VestLower",
             MeshGen.SoftBox(0.325f * bf, 0.19f, 0.085f, 0.38f),
             new Vector3(0, 0.112f, 0.124f), Vector3.one, TexVest,
             Darken(vest, 0.94f), ao: 0.90f);
        vestLower.transform.localRotation = Quaternion.Euler(-2f, 0, 0);
        for (int s = -1; s <= 1; s += 2) // wrap-around side panels
        {
            var side = Part(chest, "VestSide" + (s < 0 ? "L" : "R"),
                 MeshGen.SoftBox(0.055f, 0.33f, 0.20f),
                 new Vector3(s * 0.168f * bf, 0.20f, 0.01f), Vector3.one,
                 TexVest, Darken(vest, 0.88f));
            side.transform.localRotation = Quaternion.Euler(2f, s * -8f, 0);
            var pad = Part(chest, "ShoulderPad" + (s < 0 ? "L" : "R"),
                 MeshGen.SoftBox(0.13f, 0.05f, 0.17f),
                 new Vector3(s * 0.175f, 0.428f, 0.005f), Vector3.one,
                 TexVest, Darken(vest, 1.05f));
            pad.transform.localRotation = Quaternion.Euler(4f, 0, s * -10f);
        }
        for (int i = -1; i <= 1; i++)
            Part(chest, "Pouch" + (i + 1), MeshGen.SoftBox(0.088f, 0.115f, 0.052f, 0.38f),
                 new Vector3(i * 0.102f, 0.065f, 0.172f), Vector3.one,
                 TexVest, Darken(vest, i == 0 ? 1.12f : 0.95f));
        BoxPart(chest, "ChestPatch", new Vector3(-0.088f, 0.325f, 0.166f),
                new Vector3(0.075f, 0.048f, 0.014f), "fabric", accent);

        // Backpack: main body, top flap, back pocket, side pouches,
        // bedroll on top, accent patch. Under a spring group so it
        // lags/bounces with movement (secondary motion).
        // This is most of what the player sees of their character.
        var packG = Group(chest, "BackpackGroup", new Vector3(0, 0.42f, -0.19f));
        var packMain = Part(packG, "Backpack",
             MeshGen.SoftBox(0.34f, 0.45f, 0.175f, 0.38f),
             new Vector3(0, -0.205f, -0.018f), Vector3.one, "fabric", pack,
             ao: 0.92f);
        packMain.transform.localRotation = Quaternion.Euler(-3f, 0, 0);
        var flap = Part(packG, "PackFlap", MeshGen.SoftBox(0.30f, 0.17f, 0.055f, 0.38f),
             new Vector3(0, -0.055f, -0.098f), Vector3.one,
             "fabric", Darken(pack, 0.82f));
        flap.transform.localRotation = Quaternion.Euler(-9f, 0, 0);
        Part(packG, "PackPocket", MeshGen.SoftBox(0.20f, 0.24f, 0.06f, 0.38f),
             new Vector3(0, -0.285f, -0.108f), Vector3.one,
             "fabric", Darken(pack, 0.9f));
        for (int s = -1; s <= 1; s += 2)
            Part(packG, "PackSide" + (s < 0 ? "L" : "R"),
                 MeshGen.SoftBox(0.075f, 0.21f, 0.14f, 0.38f),
                 new Vector3(s * 0.202f, -0.265f, -0.01f), Vector3.one,
                 "fabric", Darken(pack, 0.88f));
        var roll = Part(packG, "Bedroll", MeshGen.TaperedCyl(0.056f, 0.056f, 0.31f),
             new Vector3(0, 0.058f, -0.025f), Vector3.one,
             "fabric", Darken(accent, 0.72f));
        roll.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        BoxPart(packG, "PackPatch", new Vector3(0, -0.12f, -0.132f),
                new Vector3(0.095f, 0.062f, 0.014f), "fabric", accent);
        // Shoulder straps over the trapezius, front to back.
        for (int s = -1; s <= 1; s += 2)
        {
            var shoulderStrap = Part(chest, "ShoulderStrap" + (s < 0 ? "L" : "R"),
                 MeshGen.SoftBox(0.078f, 0.032f, 0.32f),
                 new Vector3(s * 0.112f, 0.432f, -0.015f), Vector3.one,
                 "fabric", Darken(pack, 0.85f));
            shoulderStrap.transform.localRotation = Quaternion.Euler(5f, 0, s * -4f);
        }

        // MOLLE webbing rows across the vest front.
        for (int i = 0; i < 3; i++)
            BoxPart(chest, "Molle" + i, new Vector3(0, 0.245f + i * 0.052f, 0.163f),
                    new Vector3(0.26f * bf, 0.020f, 0.014f), "fabric",
                    Darken(vest, 0.72f));
        // Shoulder radio with antenna (left strap).
        Part(chest, "Radio", MeshGen.SoftBox(0.062f, 0.105f, 0.042f),
             new Vector3(-0.128f, 0.415f, 0.105f), Vector3.one,
             TexGunPolymer, new Color(0.14f, 0.14f, 0.15f));
        var antenna = Part(chest, "Antenna",
             MeshGen.TaperedCyl(0.004f, 0.0025f, 0.17f, 6),
             new Vector3(-0.148f, 0.545f, 0.105f), Vector3.one,
             "metal", new Color(0.10f, 0.10f, 0.11f));
        antenna.transform.localRotation = Quaternion.Euler(0, 0, 7f);
        BoxPart(chest, "RadioLight", new Vector3(-0.112f, 0.452f, 0.128f),
                new Vector3(0.014f, 0.014f, 0.008f), "fabric", accent);
        // Backpack accent stripe, water bottle and carabiner: the
        // third-person silhouette details.
        BoxPart(packG, "PackStripe", new Vector3(0, -0.205f, -0.140f),
                new Vector3(0.30f, 0.045f, 0.012f), "fabric", accent);
        var bottle = Part(packG, "Bottle",
             MeshGen.TaperedCyl(0.034f, 0.030f, 0.17f, 12),
             new Vector3(0.205f, -0.22f, -0.01f), Vector3.one,
             "metal", new Color(0.25f, 0.55f, 0.70f));
        Part(packG, "BottleCap", MeshGen.TaperedCyl(0.018f, 0.018f, 0.035f, 10),
             new Vector3(0.205f, -0.12f, -0.01f), Vector3.one,
             "fabric", accent);
        var biner = Part(packG, "Carabiner", MeshGen.Torus(0.028f, 0.006f),
             new Vector3(-0.205f, -0.16f, -0.05f), new Vector3(0.8f, 1.15f, 1f),
             "metal", new Color(0.80f, 0.82f, 0.85f));
        biner.transform.localRotation = Quaternion.Euler(90f, 24f, 0);

        // v1.5.0 gear detail: diagonal chest strap, thigh holster
        // with sidearm grip, forearm guards, neck gaiter ring.
        var strap = BoxPart(chest, "ChestStrap",
            new Vector3(0, 0.20f, 0.168f),
            new Vector3(0.34f * bf, 0.045f, 0.016f), "fabric",
            Darken(pack, 0.78f));
        strap.transform.localRotation = Quaternion.Euler(0, 0, -24f);
        BoxPart(chest, "StrapBuckle", new Vector3(0.02f, 0.19f, 0.180f),
                new Vector3(0.05f, 0.05f, 0.018f), "metal",
                new Color(0.80f, 0.80f, 0.83f));
        var gaiter = Part(chest, "NeckGaiter",
             MeshGen.Torus(0.068f, 0.020f),
             new Vector3(0, 0.405f, 0.006f), new Vector3(1.1f, 0.8f, 0.95f),
             "fabric", Darken(accent, 0.62f), ao: 0.9f);
        gaiter.transform.localRotation = Quaternion.Euler(6f, 0, 0);

        // Krama scarf: checked wrap around the neck with a knot and
        // a hanging tail over the vest (original Cambodian-inspired
        // design element, each hero in their own colour).
        var scarf = Part(chest, "KramaScarf", MeshGen.Torus(0.088f, 0.034f),
             new Vector3(0, 0.438f, 0.004f), new Vector3(1.12f, 0.82f, 0.98f),
             TexKrama, data.scarfColor);
        scarf.transform.localRotation = Quaternion.Euler(9f, 0, 0);
        Part(chest, "KramaKnot", MeshGen.Sphere(0.036f, 12, 9),
             new Vector3(0.055f, 0.414f, 0.088f),
             new Vector3(1f, 0.82f, 0.82f), TexKrama, data.scarfColor);
        var tail = Part(chest, "KramaTail",
             MeshGen.SoftBox(0.105f, 0.24f, 0.028f, 0.35f),
             new Vector3(0.062f, 0.30f, 0.158f), Vector3.one,
             TexKrama, data.scarfColor);
        tail.transform.localRotation = Quaternion.Euler(-6f, 0, 5f);
        var tail2 = Part(chest, "KramaTailBack",
             MeshGen.SoftBox(0.10f, 0.20f, 0.026f, 0.35f),
             new Vector3(-0.05f, 0.33f, -0.155f), Vector3.one,
             TexKrama, Darken(data.scarfColor, 0.9f));
        tail2.transform.localRotation = Quaternion.Euler(8f, 0, -6f);
        return new System.Collections.Generic.List<Transform>
            { packG.transform, tail.transform, tail2.transform };
    }

    // Face geometry over the painted texture: separate eyeballs
    // with upper lids (moving catchlight + blink = alive), brow
    // ridges, nose, lips and ears at anatomical positions on the
    // v2 head (centre headG+0.10, chin -0.0175, crown +0.2175).
    static (Transform eyeL, Transform eyeR, Transform lidL, Transform lidR)
        BuildFace(GameObject headG, CharacterData data, float faceW)
    {
        Color skin = data.skinTone;
        Color lip = new Color(skin.r * 0.78f, skin.g * 0.46f,
                              skin.b * 0.42f);
        Transform eyeL = null, eyeR = null, lidL = null, lidR = null;
        for (int s = -1; s <= 1; s += 2)
        {
            string side = s < 0 ? "L" : "R";
            // Ear at the rear third, spanning brow to nose-base.
            var ear = Part(headG, "Ear" + side, MeshGen.Sphere(0.028f, 10, 8),
                 new Vector3(s * 0.073f * faceW, 0.092f, -0.020f),
                 new Vector3(0.38f, 1.05f, 0.62f), "ear", skin,
                 ao: 0.92f, thick: 0.30f);
            ear.transform.localRotation = Quaternion.Euler(0, 0, s * -6f);
            var brow = Part(headG, "Brow" + side,
                 MeshGen.SoftBox(0.042f, 0.011f, 0.016f, 0.4f),
                 new Vector3(s * 0.032f, 0.120f, 0.076f), Vector3.one,
                 "skin", Darken(skin, 0.94f), ao: 0.95f);
            brow.transform.localRotation = Quaternion.Euler(-10f, s * 12f, s * -5f);
            // Eyeball in its socket + upper lid shell over it.
            var eyeG = Group(headG, "Eye" + side,
                             new Vector3(s * 0.031f, 0.0995f, 0.070f));
            Part(eyeG, "Eyeball" + side, MeshGen.Sphere(0.0125f, 16, 12),
                 Vector3.zero, Vector3.one, "eye", Color.white);
            var lidG = Group(headG, "Lid" + side,
                             new Vector3(s * 0.031f, 0.0995f, 0.070f));
            var lid = Part(lidG, "UpperLid" + side,
                 MeshGen.HairCap(0.0138f, 1.30f, 1.30f, 1.30f),
                 Vector3.zero, new Vector3(1.05f, 1f, 1f),
                 "skin", Darken(skin, 0.96f), ao: 0.90f);
            lid.transform.localRotation = Quaternion.Euler(-52f, 0, 0);
            if (s < 0) { eyeL = eyeG.transform; lidL = lidG.transform; }
            else { eyeR = eyeG.transform; lidR = lidG.transform; }
        }
        var bridge = Part(headG, "NoseBridge",
             MeshGen.SoftBox(0.018f, 0.058f, 0.020f, 0.4f),
             new Vector3(0, 0.082f, 0.080f), Vector3.one, "skin", skin,
             thick: 0.6f);
        bridge.transform.localRotation = Quaternion.Euler(-13f, 0, 0);
        Part(headG, "NoseTip", MeshGen.Sphere(0.0155f, 12, 9),
             new Vector3(0, 0.058f, 0.090f), new Vector3(1.15f, 0.80f, 0.85f),
             "skin", skin, thick: 0.35f);
        Part(headG, "Lips", MeshGen.Sphere(0.020f, 14, 9),
             new Vector3(0, 0.0345f, 0.076f), new Vector3(1.45f, 0.40f, 0.48f),
             "lips", lip, thick: 0.5f);
        return (eyeL, eyeR, lidL, lidR);
    }

    // Layered hair on the v2 head: cap with a real hairline
    // (forehead ~0.06 m, never over the eyes) plus strand clumps
    // per style. Alternating tints fake strand depth; contrast is
    // gentler than before (banding reads as stripes at gameplay
    // distance). Returns spring parts (ponytail/long panels) for
    // secondary motion.
    static System.Collections.Generic.List<Transform> BuildHair(
        GameObject headG, CharacterData data, float faceW)
    {
        Color c = data.hairColor;
        Color cDark = Darken(c, 0.82f);
        Color cLight = Lighten(c, 1.14f);
        float vol = Mathf.Clamp01(data.hairVolume);
        var springs = new System.Collections.Generic.List<Transform>();

        void Cap(float front, float side, float back, float grow)
        {
            Part(headG, "Hair", MeshGen.HairCap(0.082f, front, side, back),
                 new Vector3(0, 0.102f, -0.005f),
                 new Vector3(faceW * (grow + 0.03f * vol), 1.44f,
                             1.16f * (grow + 0.02f * vol)),
                 "hair", c, ao: 0.96f);
        }
        GameObject Clump(string n, Vector3 pos, Vector3 rot, float len,
                         float r, Color col, float flat = 0.55f)
        {
            var go = Part(headG, n, MeshGen.Clump(r, len), pos,
                          new Vector3(1f, 1f, flat), "hair", col, ao: 0.96f);
            go.transform.localRotation = Quaternion.Euler(rot.x, rot.y, rot.z);
            return go;
        }

        switch (data.hairStyle)
        {
            case HairStyle.Buzz:
                Cap(0.98f, 1.62f, 2.10f, 0.995f); // close-cropped
                for (int s = -1; s <= 1; s += 2) // tapered sideburns
                    Clump("Sideburn" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.074f * faceW, 0.078f, 0.012f),
                          new Vector3(0, 0, s * 5f), 0.075f, 0.020f, cDark, 0.45f);
                break;
            case HairStyle.Short:
                Cap(0.92f, 1.72f, 2.25f, 1.015f);
                for (int i = -2; i <= 2; i++) // swept fringe strands
                    Clump("Fringe" + (i + 2),
                          new Vector3(i * 0.026f * faceW, 0.198f - Mathf.Abs(i) * 0.005f, 0.058f),
                          new Vector3(-44f, 0, i * -10f), 0.105f, 0.026f,
                          i % 2 == 0 ? cLight : c);
                for (int i = -1; i <= 1; i++) // crown sweep strands
                    Clump("CrownStrand" + (i + 1),
                          new Vector3(i * 0.036f * faceW, 0.216f, -0.008f),
                          new Vector3(38f, 0, i * -8f), 0.14f, 0.029f,
                          i == 0 ? c : cDark, 0.6f);
                for (int s = -1; s <= 1; s += 2)
                    Clump("SideHair" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.076f * faceW, 0.118f, -0.010f),
                          new Vector3(0, 0, s * 9f), 0.12f, 0.029f, cDark, 0.5f);
                Clump("NapeHair", new Vector3(0, 0.052f, -0.088f),
                      new Vector3(16f, 0, 0), 0.115f, 0.045f, cDark, 0.5f);
                break;
            case HairStyle.NeonSwept:
                Cap(0.92f, 1.72f, 2.25f, 1.015f);
                Clump("NeonStreak", new Vector3(0.038f * faceW, 0.196f, 0.060f),
                      new Vector3(-44f, 0, -14f), 0.13f, 0.024f,
                      data.accentColor);
                Clump("FringeSweep", new Vector3(-0.030f * faceW, 0.198f, 0.058f),
                      new Vector3(-44f, 0, 12f), 0.11f, 0.028f, c);
                break;
            case HairStyle.Spiky:
                Cap(0.90f, 1.70f, 2.20f, 1.01f);
                var spikes = new[]
                {
                    new Vector3(-0.042f, 0.204f, 0.040f), new Vector3(0f, 0.216f, 0.045f),
                    new Vector3(0.042f, 0.204f, 0.040f), new Vector3(-0.033f, 0.222f, -0.014f),
                    new Vector3(0.033f, 0.222f, -0.014f), new Vector3(-0.027f, 0.208f, -0.064f),
                    new Vector3(0.027f, 0.208f, -0.064f),
                };
                for (int i = 0; i < spikes.Length; i++)
                {
                    var p = spikes[i];
                    var spike = Part(headG, "Spike" + i,
                        MeshGen.Cone(0.028f + 0.007f * vol, 0.11f + 0.03f * vol, 8),
                        new Vector3(p.x * faceW, p.y, p.z),
                        new Vector3(1f, 1f, 0.62f), "hair",
                        i % 2 == 0 ? c : cLight, ao: 0.96f);
                    spike.transform.localRotation = Quaternion.Euler(
                        p.z > 0.03f ? -20f : p.z < -0.05f ? 14f : -4f, 0,
                        -p.x * 380f);
                }
                break;
            case HairStyle.Ponytail:
                Cap(0.88f, 1.66f, 2.20f, 1.01f);
                var tie = Part(headG, "HairTie", MeshGen.Torus(0.032f, 0.013f),
                     new Vector3(0, 0.182f, -0.080f), Vector3.one,
                     "fabric", data.accentColor);
                tie.transform.localRotation = Quaternion.Euler(62f, 0, 0);
                // Segmented tail curving out over the backpack;
                // spring-animated so it lags and swings.
                springs.Add(Clump("Ponytail1", new Vector3(0, 0.082f, -0.130f),
                      new Vector3(15f, 0, 0), 0.27f, 0.046f, c, 0.7f).transform);
                springs.Add(Clump("Ponytail2", new Vector3(0, -0.105f, -0.205f),
                      new Vector3(20f, 0, 0), 0.26f, 0.041f, cDark, 0.7f).transform);
                springs.Add(Clump("Ponytail3", new Vector3(0, -0.275f, -0.235f),
                      new Vector3(8f, 0, 0), 0.22f, 0.033f, c, 0.7f).transform);
                for (int s = -1; s <= 1; s += 2) // loose tail strands
                    Clump("TailStrand" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.038f, -0.14f, -0.215f),
                          new Vector3(14f, 0, s * 7f), 0.30f, 0.022f,
                          s < 0 ? cLight : cDark, 0.6f);
                for (int s = -1; s <= 1; s += 2) // face-framing wisps
                    Clump("Wisp" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.073f * faceW, 0.052f, 0.020f),
                          new Vector3(-6f, 0, s * 6f), 0.13f, 0.020f, cDark, 0.5f);
                break;
            case HairStyle.Long:
                Cap(0.94f, 1.95f, 2.55f, 1.02f);
                springs.Add(Clump("HairBackL", new Vector3(-0.100f, -0.11f, -0.168f),
                      new Vector3(9f, 0, -5f), 0.54f, 0.058f, cDark, 0.5f).transform);
                springs.Add(Clump("HairBackC", new Vector3(0, -0.13f, -0.238f),
                      new Vector3(7f, 0, 0), 0.58f, 0.070f, c, 0.45f).transform);
                springs.Add(Clump("HairBackR", new Vector3(0.100f, -0.11f, -0.168f),
                      new Vector3(9f, 0, 5f), 0.54f, 0.058f, c, 0.5f).transform);
                for (int i = -1; i <= 1; i++) // layered back strands
                    Clump("HairStrand" + (i + 1),
                          new Vector3(i * 0.058f, -0.17f, -0.225f),
                          new Vector3(8f, 0, i * -4f), 0.47f, 0.036f,
                          i == 0 ? cLight : cDark, 0.5f);
                for (int s = -1; s <= 1; s += 2)
                    Clump("HairSide" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.088f * faceW, -0.06f, 0.032f),
                          new Vector3(-4f, 0, s * 5f), 0.40f, 0.040f,
                          s < 0 ? c : cDark, 0.55f);
                break;
            case HairStyle.Bun:
                Cap(0.90f, 1.68f, 2.25f, 1.01f);
                Part(headG, "Bun", MeshGen.Sphere(0.054f, 14, 10),
                     new Vector3(0, 0.214f, -0.070f),
                     new Vector3(1f, 0.92f, 1f), "hair", c, ao: 0.96f);
                var wrap = Part(headG, "BunWrap", MeshGen.Torus(0.040f, 0.012f),
                     new Vector3(0, 0.194f, -0.058f), Vector3.one,
                     "hair", cDark, ao: 0.96f);
                wrap.transform.localRotation = Quaternion.Euler(68f, 0, 0);
                Clump("FringeSweep", new Vector3(0.022f, 0.192f, 0.062f),
                      new Vector3(-40f, 0, -20f), 0.11f, 0.029f, cLight);
                for (int i = 0; i < 3; i++) // bun twist strands
                    Clump("BunStrand" + i,
                          new Vector3((i - 1) * 0.032f, 0.226f, -0.074f),
                          new Vector3(24f, 0, (i - 1) * -26f), 0.09f, 0.024f,
                          i == 1 ? cLight : cDark, 0.65f);
                for (int s = -1; s <= 1; s += 2)
                    Clump("NapeWisp" + (s < 0 ? "L" : "R"),
                          new Vector3(s * 0.050f, 0.030f, -0.082f),
                          new Vector3(15f, 0, s * 8f), 0.10f, 0.026f, cDark, 0.5f);
                break;
        }
        return springs;
    }

    // Original hero headgear, rescaled to the v2 head. Sits over
    // the hair; each style keeps the face fully visible.
    static void BuildHeadgear(GameObject headG, CharacterData data, float faceW)
    {
        Color jacket = data.jacketColor;
        Color accent = data.accentColor;
        switch (data.headgear)
        {
            case Headgear.None:
                if (data.neonTechwear)
                    Part(headG, "Headgear", MeshGen.Torus(0.088f, 0.020f),
                         new Vector3(0, 0.070f, -0.010f), Vector3.one,
                         TexJacket, jacket);
                break;
            case Headgear.Cap:
            {
                Part(headG, "Headgear", MeshGen.HairCap(0.087f, 0.86f, 1.42f, 1.78f),
                     new Vector3(0, 0.106f, -0.003f),
                     new Vector3(faceW * 1.02f, 1.40f, 1.14f), TexJacket, jacket);
                var brim = Part(headG, "CapBrim",
                     MeshGen.SoftBox(0.145f, 0.016f, 0.115f, 0.4f),
                     new Vector3(0, 0.168f, 0.122f), Vector3.one,
                     TexJacket, Darken(jacket, 0.85f));
                brim.transform.localRotation = Quaternion.Euler(4f, 0, 0);
                Part(headG, "CapButton", MeshGen.Sphere(0.017f, 10, 8),
                     new Vector3(0, 0.232f, -0.003f),
                     new Vector3(1f, 0.6f, 1f), "fabric", accent);
                BoxPart(headG, "CapStripe", new Vector3(0, 0.180f, 0.096f),
                        new Vector3(0.026f, 0.065f, 0.014f), "fabric", accent);
                break;
            }
            case Headgear.Helmet:
            {
                Part(headG, "Headgear", MeshGen.HairCap(0.094f, 1.02f, 1.58f, 1.94f),
                     new Vector3(0, 0.104f, -0.005f),
                     new Vector3(faceW * 1.04f, 1.36f, 1.12f),
                     data.camoPants ? TexCamo : TexVest,
                     Darken(data.vestColor, 1.15f));
                var rim = Part(headG, "HelmetRim", MeshGen.Torus(0.092f, 0.014f),
                     new Vector3(0, 0.128f, -0.002f),
                     new Vector3(faceW, 0.8f, 1.10f), TexVest,
                     Darken(data.vestColor, 0.8f));
                rim.transform.localRotation = Quaternion.Euler(4f, 0, 0);
                BoxPart(headG, "HelmetMount", new Vector3(0, 0.178f, 0.104f),
                        new Vector3(0.040f, 0.050f, 0.022f), TexGunPolymer,
                        new Color(0.16f, 0.16f, 0.17f));
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    BoxPart(headG, "HelmetRail" + (sd < 0 ? "L" : "R"),
                            new Vector3(sd * 0.092f * faceW, 0.142f, 0.008f),
                            new Vector3(0.016f, 0.027f, 0.11f), TexGunPolymer,
                            new Color(0.16f, 0.16f, 0.17f));
                    var strap = BoxPart(headG, "ChinStrap" + (sd < 0 ? "L" : "R"),
                            new Vector3(sd * 0.066f * faceW, 0.045f, 0.036f),
                            new Vector3(0.014f, 0.10f, 0.026f), "fabric",
                            new Color(0.15f, 0.13f, 0.11f));
                    strap.transform.localRotation = Quaternion.Euler(0, 0, sd * 12f);
                }
                BoxPart(headG, "HelmetStripe", new Vector3(0, 0.220f, 0.036f),
                        new Vector3(0.030f, 0.013f, 0.15f), "fabric", accent);
                break;
            }
            case Headgear.Bandana:
            {
                var band = Part(headG, "Headgear", MeshGen.Torus(0.084f, 0.029f),
                     new Vector3(0, 0.160f, -0.002f),
                     new Vector3(faceW * 0.98f, 0.78f, 1.08f),
                     TexKrama, data.scarfColor);
                band.transform.localRotation = Quaternion.Euler(7f, 0, 0);
                Part(headG, "BandanaKnot", MeshGen.Sphere(0.026f, 10, 8),
                     new Vector3(0.058f * faceW, 0.160f, -0.078f),
                     Vector3.one, TexKrama, data.scarfColor);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var bt = Part(headG, "BandanaTail" + (sd < 0 ? "L" : "R"),
                         MeshGen.SoftBox(0.040f, 0.14f, 0.014f, 0.35f),
                         new Vector3((0.058f + sd * 0.024f) * faceW, 0.078f, -0.094f),
                         Vector3.one, TexKrama, Darken(data.scarfColor, 0.92f));
                    bt.transform.localRotation = Quaternion.Euler(10f, 0, sd * 9f);
                }
                break;
            }
            case Headgear.Headset:
            {
                var arc = Part(headG, "Headgear", MeshGen.Torus(0.090f, 0.011f, 180f, -90f),
                     new Vector3(0, 0.098f, -0.003f),
                     new Vector3(faceW, 1.28f, 1.10f), TexGunPolymer,
                     new Color(0.15f, 0.15f, 0.16f));
                arc.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var cup = Part(headG, "EarCup" + (sd < 0 ? "L" : "R"),
                         MeshGen.TaperedCyl(0.042f, 0.046f, 0.034f, 14),
                         new Vector3(sd * 0.086f * faceW, 0.092f, -0.004f),
                         Vector3.one, TexGunPolymer,
                         new Color(0.18f, 0.18f, 0.19f));
                    cup.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    var ring = Part(headG, "EarRing" + (sd < 0 ? "L" : "R"),
                         MeshGen.Torus(0.035f, 0.007f),
                         new Vector3(sd * 0.104f * faceW, 0.092f, -0.004f),
                         Vector3.one, "fabric", accent);
                    ring.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                }
                var boom = BoxPart(headG, "MicBoom",
                        new Vector3(0.060f * faceW, 0.038f, 0.062f),
                        new Vector3(0.009f, 0.009f, 0.11f), TexGunPolymer,
                        new Color(0.15f, 0.15f, 0.16f));
                boom.transform.localRotation = Quaternion.Euler(18f, -32f, 0);
                Part(headG, "MicTip", MeshGen.Sphere(0.014f, 10, 8),
                     new Vector3(0.038f * faceW, 0.022f, 0.098f),
                     new Vector3(1f, 0.8f, 1.3f), "fabric", accent);
                break;
            }
            case Headgear.Boonie:
            {
                Part(headG, "Headgear", MeshGen.HairCap(0.088f, 0.88f, 1.45f, 1.80f),
                     new Vector3(0, 0.108f, -0.003f),
                     new Vector3(faceW * 1.02f, 1.38f, 1.12f),
                     TexCamo, Darken(jacket, 1.1f));
                var brim = Part(headG, "BoonieBrim",
                     MeshGen.TaperedCyl(0.175f, 0.128f, 0.018f, 20),
                     new Vector3(0, 0.146f, -0.002f),
                     new Vector3(faceW, 1f, 1.06f), TexCamo,
                     Darken(jacket, 0.95f));
                brim.transform.localRotation = Quaternion.Euler(3f, 0, 0);
                var hband = Part(headG, "BoonieBand", MeshGen.Torus(0.088f, 0.016f),
                     new Vector3(0, 0.160f, -0.003f),
                     new Vector3(faceW, 0.8f, 1.08f), TexKrama, data.scarfColor);
                hband.transform.localRotation = Quaternion.Euler(3f, 0, 0);
                break;
            }
        }
    }

    // Gloved hand: palm, merged finger mesh (separation
    // silhouette) and thumb. The right hand wraps the rifle grip;
    // the left supports the handguard.
    static void BuildHand(GameObject fore, string side, float sign,
                          CharacterData data, bool grip)
    {
        Color glove = data.gloveColor;
        var palm = Part(fore, "Hand" + side, MeshGen.SoftBox(0.082f, 0.10f, 0.044f, 0.42f),
             new Vector3(0, -0.315f, 0.006f), Vector3.one, "fabric", glove,
             ao: 0.92f);
        palm.transform.localRotation = Quaternion.Euler(grip ? -24f : -10f, 0, 0);
        var fingers = Part(fore, "Fingers" + side, MeshGen.Fingers(grip),
             new Vector3(0, grip ? -0.352f : -0.362f, grip ? 0.026f : 0.012f),
             Vector3.one, "fabric", Darken(glove, 0.94f), ao: 0.90f);
        fingers.transform.localRotation =
            Quaternion.Euler(grip ? -38f : -14f, 0, 0);
        var thumb = Part(fore, "Thumb" + side, MeshGen.Sphere(0.019f, 8, 6),
             new Vector3(-sign * 0.042f, -0.330f, 0.024f),
             new Vector3(0.72f, 1.65f, 0.72f), "fabric", glove, ao: 0.92f);
        thumb.transform.localRotation = Quaternion.Euler(-22f, 0, sign * 28f);
    }

    // Boot on the foot pivot: rounded toe, toe cap, lace panel and
    // a thick sole with an accent-coloured midsole line. Sole
    // bottom sits at local y=-0.06 (ankle height), so feet touch
    // the ground at root y=0.
    static void BuildBoot(GameObject foot, string side, CharacterData data)
    {
        Color boot = data.bootColor;
        Part(foot, "Shoe" + side, MeshGen.SoftBox(0.106f, 0.088f, 0.27f, 0.45f),
             new Vector3(0, -0.006f, 0.045f), Vector3.one, TexBoot, boot);
        Part(foot, "ToeCap" + side, MeshGen.SoftBox(0.100f, 0.070f, 0.095f, 0.4f),
             new Vector3(0, -0.014f, 0.152f), Vector3.one,
             TexBoot, Darken(boot, 0.82f));
        var laces = BoxPart(foot, "Laces" + side,
             new Vector3(0, 0.032f, 0.062f),
             new Vector3(0.056f, 0.014f, 0.135f), TexBoot, Darken(boot, 0.65f));
        laces.transform.localRotation = Quaternion.Euler(-17f, 0, 0);
        BoxPart(foot, "Sole" + side, new Vector3(0, -0.046f, 0.042f),
                new Vector3(0.112f, 0.016f, 0.295f), "fabric",
                Darken(data.shoeColor, 0.55f));
        BoxPart(foot, "Outsole" + side, new Vector3(0, -0.054f, 0.040f),
                new Vector3(0.108f, 0.012f, 0.29f), "fabric",
                new Color(0.10f, 0.09f, 0.08f));
    }

    // Original generic carbine (no branded design): receiver with
    // top rail, vented handguard, barrel with
    // muzzle brake, front sight, tube optic, curved magazine,
    // trigger + guard, pistol grip, foregrip, stock with buttpad
    // and a sling. Origin at the pistol grip in the right hand;
    // barrel along gun-local +Z. The gun group is rotated so +Z
    // continues the forearm direction (see CharacterAnimator).
    static GameObject BuildGun(GameObject hand, CharacterData data)
    {
        var gun = Group(hand, "Gun", new Vector3(0, -0.345f, 0.035f));
        gun.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        Color metal = new Color(0.42f, 0.44f, 0.47f);
        Color metalDark = new Color(0.26f, 0.27f, 0.29f);
        Color polymer = new Color(0.30f, 0.31f, 0.28f);
        // Equipped gun skin recolours the fallback gun too
        // (skin tints multiply dark textures; scale to final).
        var gunSkin = GunSkins.Equipped;
        if (!gunSkin.IsDefault)
        {
            metal = gunSkin.MetalTint * 0.24f;
            metalDark = gunSkin.MetalTint * 0.17f;
            polymer = gunSkin.PolymerTint * 0.18f;
        }

        Part(gun, "Receiver", MeshGen.SoftBox(0.056f, 0.092f, 0.34f, 0.35f),
             new Vector3(0, 0.02f, 0.10f), Vector3.one, TexGunMetal, metalDark);
        BoxPart(gun, "TopRail", new Vector3(0, 0.076f, 0.13f),
                new Vector3(0.040f, 0.018f, 0.38f), TexGunMetal, metal);
        Part(gun, "Handguard", MeshGen.SoftBox(0.064f, 0.074f, 0.23f, 0.4f),
             new Vector3(0, 0.016f, 0.348f), Vector3.one, TexGunPolymer, polymer);
        var barrel = Part(gun, "Barrel", MeshGen.TaperedCyl(0.0135f, 0.0135f, 0.20f, 10),
             new Vector3(0, 0.032f, 0.532f), Vector3.one, TexGunMetal, metal);
        barrel.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        var muzzle = Part(gun, "MuzzleBrake",
             MeshGen.TaperedCyl(0.021f, 0.019f, 0.075f, 10),
             new Vector3(0, 0.032f, 0.648f), Vector3.one, TexGunMetal, metalDark);
        muzzle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        BoxPart(gun, "FrontSight", new Vector3(0, 0.088f, 0.438f),
                new Vector3(0.013f, 0.052f, 0.022f), TexGunMetal, metalDark);
        var optic = Part(gun, "Optic", MeshGen.TaperedCyl(0.027f, 0.027f, 0.115f, 12),
             new Vector3(0, 0.108f, 0.10f), Vector3.one, TexGunMetal, metalDark);
        optic.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        var lens = Part(gun, "OpticLens", MeshGen.TaperedCyl(0.022f, 0.022f, 0.014f, 12),
             new Vector3(0, 0.108f, 0.162f), Vector3.one, "metal",
             new Color(0.15f, 0.30f, 0.55f));
        lens.transform.localRotation = Quaternion.Euler(90f, 0, 0);

        var stock = Part(gun, "Stock", MeshGen.SoftBox(0.050f, 0.088f, 0.23f, 0.4f),
             new Vector3(0, -0.012f, -0.175f), Vector3.one, TexGunPolymer, polymer);
        stock.transform.localRotation = Quaternion.Euler(6f, 0, 0);
        var butt = BoxPart(gun, "Buttpad", new Vector3(0, -0.024f, -0.292f),
                new Vector3(0.056f, 0.115f, 0.026f), TexGunPolymer,
                Darken(polymer, 0.7f));
        butt.transform.localRotation = Quaternion.Euler(6f, 0, 0);
        var grip = Part(gun, "Grip", MeshGen.SoftBox(0.046f, 0.115f, 0.056f, 0.4f),
             new Vector3(0, -0.078f, -0.012f), Vector3.one, TexGunPolymer,
             Darken(polymer, 0.9f));
        grip.transform.localRotation = Quaternion.Euler(18f, 0, 0);
        var guard = Part(gun, "TriggerGuard",
             MeshGen.Torus(0.034f, 0.0065f, 210f, -15f),
             new Vector3(0, -0.042f, 0.052f), new Vector3(1f, 1f, 1.45f),
             TexGunMetal, metalDark);
        guard.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        var trigger = BoxPart(gun, "Trigger", new Vector3(0, -0.040f, 0.038f),
                new Vector3(0.010f, 0.042f, 0.013f), TexGunMetal, metal);
        trigger.transform.localRotation = Quaternion.Euler(16f, 0, 0);
        Part(gun, "Magazine", MeshGen.CurvedMag(0.043f, 0.066f, 0.205f, 0.058f),
             new Vector3(0, -0.028f, 0.155f), Vector3.one, TexGunPolymer,
             Darken(polymer, 0.85f));
        var fore = Part(gun, "Foregrip", MeshGen.SoftBox(0.041f, 0.092f, 0.052f, 0.4f),
             new Vector3(0, -0.072f, 0.298f), Vector3.one, TexGunPolymer,
             Darken(polymer, 0.9f));
        fore.transform.localRotation = Quaternion.Euler(12f, 0, 0);
        // Hero accent trim: handguard rail cover + magazine band in
        // the character's accent colour (original outfit-matched skin).
        BoxPart(gun, "AccentRail", new Vector3(0, 0.058f, 0.348f),
                new Vector3(0.068f, 0.016f, 0.20f), "fabric", Darken(data.accentColor, 0.55f));
        var magBand = BoxPart(gun, "AccentMagBand",
                new Vector3(0, -0.118f, 0.188f),
                new Vector3(0.052f, 0.030f, 0.078f), "fabric", Darken(data.accentColor, 0.55f));
        magBand.transform.localRotation = Quaternion.Euler(18f, 0, 0);
        // Sling sagging along the right side, stock to handguard.
        var sling = BoxPart(gun, "Sling", new Vector3(0.048f, -0.105f, 0.06f),
                new Vector3(0.011f, 0.026f, 0.58f), "fabric",
                new Color(0.18f, 0.17f, 0.15f));
        sling.transform.localRotation = Quaternion.Euler(7f, 0, 0);
        return gun;
    }

    // Lathe with radii quantised to 5mm so characters with similar
    // builds share one cached mesh instead of minting new ones.
    static Mesh LatheQ(string key, Vector2[] profile)
    {
        var q = new Vector2[profile.Length];
        string k = key;
        for (int i = 0; i < profile.Length; i++)
        {
            q[i] = new Vector2(Mathf.Round(profile[i].x * 200f) / 200f,
                               profile[i].y);
            k += "_" + q[i].x.ToString("0.000");
        }
        return MeshGen.Lathe(k, q, 16);
    }

    static Color Darken(Color c, float f) =>
        new Color(c.r * f, c.g * f, c.b * f, c.a);

    static Color Lighten(Color c, float f) =>
        new Color(Mathf.Min(1f, c.r * f), Mathf.Min(1f, c.g * f),
                  Mathf.Min(1f, c.b * f), c.a);

    static GameObject Group(GameObject parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        return go;
    }

    static GameObject Part(GameObject parent, string name, Mesh mesh, Vector3 pos,
                           Vector3 scale, string tex, Color c,
                           NZMatKind kind = NZMatKind.Diffuse,
                           float ao = 1f, float thick = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh =
            MeshGen.WithAO(mesh, ao, thick);
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, tex, c, Vector2.one, kind);
        return go;
    }

    // Flat box part from the shared MeshGen.Box (no Cube primitive,
    // so no collider class for engine stripping to remove).
    static GameObject BoxPart(GameObject parent, string name, Vector3 pos,
                              Vector3 size, string tex, Color c)
    {
        return Part(parent, name, MeshGen.Box(size.x, size.y, size.z),
                    pos, Vector3.one, tex, c);
    }

    // Trigger, not solid: the model must not block the owner's
    // CharacterController, but shooting raycasts still hit triggers.
    // Naming concrete collider types anchors them against engine
    // stripping on Android (the v1.0.2 lesson).
    static T MakeTrigger<T>(GameObject go) where T : Collider
    {
        var col = go.GetComponent<Collider>();
        if (col == null) col = go.AddComponent<T>();
        col.isTrigger = true;
        return (T)col;
    }
}
