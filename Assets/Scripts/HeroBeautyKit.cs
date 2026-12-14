// N Zone — HeroBeautyKit.cs
// People-team round 3: natural adult streetwear at the reference
// style/quality level with original N Zone hero designs (no copied
// character/outfit/assets). Lyly rejected round 2's bold saturated
// toy look (exaggerated head/eyes, dyed hair, saturated jumpsuits).
// This pass: near-natural proportions (head bone x1.02, eyes x1.04
// in HeroFactory), natural hair colours, muted layered streetwear
// geometry — jacket over hoodie (hood lump, drawstrings, collar/
// lapels, open front panels, centre hoodie panel), fashion headgear
// (backwards cap + krama bandana, forwards cap, headband, bucket
// hat), slim daypack or none, jeans waistband + belt. No shoulder
// pads, bedroll, radio or antenna. Same two merged follower groups
// (head + torso, 2 draw calls, one shared material/atlas per hero),
// same LOD inclusion and bone following as before.
//
// Alignment: HeroFactory slims the instance x/z ~0.95 and scales
// the head bone x1.02, so the head group is scaled 1.02 and the
// torso group 0.95 in x/z; authored coordinates below are
// pre-scale. Eye centres x +/-0.033, y +0.015 (natural size — the
// painted face atlas carries the detail, kit eyes only add depth).
// Prone/crouch/death/model yaw are root transforms in
// HeroAnimatorDriver, so they carry the kit automatically.
// Gloves/sneakers cannot live in this kit: hands/feet follow limb
// bones the two chest/head groups cannot track without detaching
// in animation, so glove/sneaker colour comes from CharacterData
// + the body atlas instead.
using System.Collections.Generic;
using UnityEngine;

public class HeroBeautyKit : MonoBehaviour
{
    // Atlas tiles (single material, 8 x 64px tiles):
    // 0 hair, 1 hair streak, 2 primary, 3 accent, 4 pop (light),
    // 5 dark (pupil/lash), 6 eye white, 7 iris.
    const int TileHair = 0, TileStreak = 1, TilePrimary = 2,
              TileAccent = 3, TilePop = 4, TileDark = 5,
              TileEyeWhite = 6, TileIris = 7, TileCount = 8;

    Transform headBone;
    Transform chestBone;
    Transform headGroup;
    Transform torsoGroup;
    Vector3 headBaseLocal;
    Vector3 chestBaseLocal;
    Quaternion headBaseRel = Quaternion.identity;
    Quaternion chestBaseRel = Quaternion.identity;
    Vector3 headBasePos;
    readonly List<Renderer> allRenderers = new List<Renderer>();
    Renderer hairRenderer;

    public Renderer[] Renderers() => allRenderers.ToArray();
    public Renderer HairRenderer => hairRenderer;

    public static HeroBeautyKit Build(GameObject root, CharacterData data,
                                      Transform head, Transform chest)
    {
        if (root == null || data == null) return null;
        var kit = root.AddComponent<HeroBeautyKit>();
        kit.headBone = head;
        kit.chestBone = chest;
        kit.headBaseLocal = head != null
            ? root.transform.InverseTransformPoint(head.position)
            : new Vector3(0f, data.height - 0.20f, 0f);
        kit.chestBaseLocal = chest != null
            ? root.transform.InverseTransformPoint(chest.position)
            : new Vector3(0f, data.height - 0.47f, 0f);
        kit.headBaseRel = head != null
            ? Quaternion.Inverse(root.transform.rotation) * head.rotation
            : Quaternion.identity;
        kit.chestBaseRel = chest != null
            ? Quaternion.Inverse(root.transform.rotation) * chest.rotation
            : Quaternion.identity;
        kit.BuildGroups(data);
        return kit;
    }

    // Muted original colour story per hero. Hair stays natural
    // (dark brown/black with a subtle warm variation), colour
    // lives in the layered streetwear, not in dyed hair.
    struct Palette
    {
        public Color Hair, Streak, Primary, Accent, Pop, Iris;
    }

    static bool IsFeaturedHero(string name) =>
        name == "Sokha" || name == "Vannak" ||
        name == "Dara" || name == "Rith";

    static Palette GetPalette(CharacterData data)
    {
        // Equipped shop clothes/krama visibly restyle the hero:
        // primary = jacket, accent = hoodie/krama/headgear trim.
        if (data.useCosmeticColors)
            return new Palette {
                Hair = data.hairColor * 1.15f,
                Streak = Color.Lerp(data.hairColor, data.cosmeticAccent, 0.35f),
                Primary = data.cosmeticPrimary,
                Accent = data.cosmeticAccent,
                Pop = new Color(0.92f, 0.90f, 0.86f),
                Iris = new Color(0.30f, 0.18f, 0.10f) };
        // Bot-only Maly/Piseth keep their existing muted look this
        // round (Lyly: selectable four first, bots for later).
        if (!IsFeaturedHero(data.characterName))
            return new Palette {
                Hair = data.hairColor * 1.15f,
                Streak = data.accentColor,
                Primary = data.jacketColor * 1.15f,
                Accent = data.accentColor,
                Pop = Color.white,
                Iris = new Color(0.30f, 0.18f, 0.10f) };
        switch (data.characterName)
        {
            case "Sokha": // grey-blue jacket, burnt-orange accent
                return new Palette {
                    Hair = new Color(0.16f, 0.11f, 0.08f),
                    Streak = new Color(0.34f, 0.22f, 0.14f),
                    Primary = new Color(0.34f, 0.42f, 0.50f),
                    Accent = new Color(0.78f, 0.42f, 0.18f),
                    Pop = new Color(0.88f, 0.88f, 0.86f),
                    Iris = new Color(0.30f, 0.18f, 0.10f) };
            case "Vannak": // charcoal jacket over red hoodie
                return new Palette {
                    Hair = new Color(0.10f, 0.08f, 0.07f),
                    Streak = new Color(0.24f, 0.18f, 0.14f),
                    Primary = new Color(0.21f, 0.22f, 0.24f),
                    Accent = new Color(0.62f, 0.20f, 0.18f),
                    Pop = new Color(0.90f, 0.88f, 0.84f),
                    Iris = new Color(0.26f, 0.16f, 0.10f) };
            case "Dara": // cream-olive jacket, crimson accent
                return new Palette {
                    Hair = new Color(0.20f, 0.12f, 0.09f),
                    Streak = new Color(0.38f, 0.20f, 0.13f),
                    Primary = new Color(0.56f, 0.55f, 0.42f),
                    Accent = new Color(0.58f, 0.16f, 0.20f),
                    Pop = new Color(0.90f, 0.85f, 0.72f),
                    Iris = new Color(0.32f, 0.19f, 0.11f) };
            case "Rith": // navy jacket, amber hoodie/accent
                return new Palette {
                    Hair = new Color(0.09f, 0.07f, 0.06f),
                    Streak = new Color(0.22f, 0.16f, 0.12f),
                    Primary = new Color(0.16f, 0.22f, 0.36f),
                    Accent = new Color(0.78f, 0.52f, 0.20f),
                    Pop = new Color(0.90f, 0.88f, 0.84f),
                    Iris = new Color(0.24f, 0.15f, 0.09f) };
            case "Maly": // violet + teal
                return new Palette {
                    Hair = new Color(0.42f, 0.16f, 0.86f),
                    Streak = new Color(0.05f, 0.85f, 0.78f),
                    Primary = new Color(0.48f, 0.20f, 0.90f),
                    Accent = new Color(0.04f, 0.82f, 0.72f),
                    Pop = new Color(0.93f, 0.90f, 1.00f),
                    Iris = new Color(0.05f, 0.48f, 0.44f) };
            case "Piseth": // navy/red + white
                return new Palette {
                    Hair = new Color(0.07f, 0.13f, 0.42f),
                    Streak = new Color(0.92f, 0.16f, 0.18f),
                    Primary = new Color(0.08f, 0.16f, 0.48f),
                    Accent = new Color(0.92f, 0.14f, 0.16f),
                    Pop = new Color(0.97f, 0.97f, 0.99f),
                    Iris = new Color(0.14f, 0.20f, 0.42f) };
            default: // derive a saturated story from the hero data
                return new Palette {
                    Hair = data.hairColor * 1.6f,
                    Streak = data.accentColor * 1.25f,
                    Primary = data.jacketColor * 1.45f,
                    Accent = data.accentColor * 1.3f,
                    Pop = Color.white,
                    Iris = new Color(0.30f, 0.18f, 0.10f) };
        }
    }

    void BuildGroups(CharacterData data)
    {
        float s = data.height / 1.72f;
        float headY = data.height - 0.135f;
        headBasePos = new Vector3(0f, headY, 0f);

        Palette pal = GetPalette(data);
        Material material = KitMaterial(data, new[]
        {
            pal.Hair, pal.Streak, pal.Primary, pal.Accent, pal.Pop,
            new Color(0.05f, 0.04f, 0.05f),          // pupil / lash
            new Color(0.98f, 0.97f, 0.94f),          // eye white
            pal.Iris,
        });

        var hair = new PartBag { Tile = TileHair };
        var streak = new PartBag { Tile = TileStreak };
        var headPrimary = new PartBag { Tile = TilePrimary };
        var headAccent = new PartBag { Tile = TileAccent };
        var headPop = new PartBag { Tile = TilePop };
        var dark = new PartBag { Tile = TileDark };
        var eyeWhite = new PartBag { Tile = TileEyeWhite };
        var iris = new PartBag { Tile = TileIris };
        var torsoPrimary = new PartBag { Tile = TilePrimary };
        var torsoAccent = new PartBag { Tile = TileAccent };
        var torsoPop = new PartBag { Tile = TilePop };
        var torsoStreak = new PartBag { Tile = TileStreak };

        if (IsFeaturedHero(data.characterName))
            BuildEyes(data, s, eyeWhite, iris, dark, headPop);
        BuildHair(data, s, hair, streak, headAccent);
        BuildHeadgear(data, s, headPrimary, headAccent, headPop);
        BuildTorso(data, s, torsoPrimary, torsoAccent, torsoPop,
                   torsoStreak);

        var head = PartBag.Merge(eyeWhite, iris, dark, hair, streak,
                                 headPrimary, headAccent, headPop);
        var torso = PartBag.Merge(torsoPrimary, torsoAccent, torsoPop,
                                  torsoStreak);

        // Head kit x1.02 tracks the near-natural head bone; torso
        // kit x/z x0.95 tracks the slimmed instance.
        bool featured = IsFeaturedHero(data.characterName);
        headGroup = FinishGroup("BeautyHeadKit", head, material,
                                headBasePos,
                                featured ? new Vector3(1.02f, 1.02f, 1.02f)
                                         : Vector3.one);
        torsoGroup = FinishGroup("BeautyTorsoKit", torso, material,
                                 Vector3.zero,
                                 featured ? new Vector3(0.95f, 1f, 0.95f)
                                          : Vector3.one);
        hairRenderer = headGroup != null
            ? headGroup.GetComponent<Renderer>() : null;
    }

    // Natural-size eyes, integrated on the face (not floating
    // discs): almond white half-embedded in the face plane,
    // brown iris + pupil proud of it, tiny catchlight, thin upper
    // lash and a natural brow. Round 2's oversized eyes were the
    // main "toy" tell; the face atlas carries the detail now.
    // Centres at x +/-0.033, y +0.015, white front z ~0.094.
    static void BuildEyes(CharacterData data, float s, PartBag white,
                          PartBag iris, PartBag dark, PartBag pop)
    {
        bool female = data.gender == Gender.Female;
        float eyeScale = female ? 0.94f : 0.86f;
        float lashThick = (female ? 0.0048f : 0.0038f) * s;
        for (int side = -1; side <= 1; side += 2)
        {
            float cx = side * 0.033f * s;
            float cy = 0.015f * s;
            white.Add(MeshGen.Sphere(0.0135f * eyeScale * s, 14, 10),
                new Vector3(cx, cy, 0.089f * s),
                new Vector3(0f, side * 14f, side * 5f),
                new Vector3(1.30f, 0.72f, 0.36f), 1.0f);
            iris.Add(MeshGen.Sphere(0.0068f * eyeScale * s, 12, 9),
                new Vector3(cx, cy, 0.0955f * s),
                new Vector3(0f, side * 14f, 0f),
                new Vector3(1f, 1.05f, 0.34f), 1.0f);
            dark.Add(MeshGen.Sphere(0.0032f * eyeScale * s, 10, 8),
                new Vector3(cx, cy, 0.098f * s),
                new Vector3(0f, side * 14f, 0f),
                new Vector3(1f, 1.05f, 0.30f), 1.0f);
            pop.Add(MeshGen.Sphere(0.0018f * s, 8, 6),
                new Vector3(cx - side * 0.0026f * s, cy + 0.0034f * s,
                            0.0995f * s),
                Vector3.zero, new Vector3(1f, 1f, 0.4f), 1.0f);
            // Thin upper lash line (no cartoon wing).
            dark.Add(MeshGen.SoftBox(0.031f * eyeScale * s, lashThick,
                    0.007f * s, 0.35f),
                new Vector3(cx, cy + 0.0098f * eyeScale * s, 0.093f * s),
                new Vector3(0f, side * 14f, side * 6f), Vector3.one, 0.95f);
            // Natural brow, clear of the lash.
            dark.Add(MeshGen.SoftBox(0.042f * s, 0.0055f * s, 0.009f * s, 0.35f),
                new Vector3(side * 0.034f * s, 0.040f * s, 0.088f * s),
                new Vector3(-4f, side * -8f, side * -3f), Vector3.one, 0.95f);
        }
    }

    static void BuildHair(CharacterData data, float s, PartBag hair,
                          PartBag streak, PartBag accent)
    {
        switch (data.hairStyle)
        {
            case HairStyle.Ponytail:
                // Sokha: natural dark ponytail (slim, waist-length
                // fall), warm-brown variation clump, orange tie,
                // face-framing locks. Cap sits over the crown.
                AddHairCap(hair, s, true);
                hair.Add(MeshGen.Clump(0.047f * s, 0.42f * s),
                    new Vector3(0f, -0.055f * s, -0.140f * s),
                    new Vector3(-16f, 0f, 0f), new Vector3(1f, 1f, 0.72f), 0.92f);
                streak.Add(MeshGen.Clump(0.020f * s, 0.38f * s),
                    new Vector3(0.026f * s, -0.062f * s, -0.148f * s),
                    new Vector3(-16f, 0f, -4f), new Vector3(1f, 1f, 0.7f), 0.96f);
                hair.Add(MeshGen.Sphere(0.048f * s, 14, 10),
                    new Vector3(0f, 0.082f * s, -0.074f * s),
                    Vector3.zero, new Vector3(1f, 0.85f, 1f), 0.95f);
                accent.Add(MeshGen.Torus(0.038f * s, 0.012f * s),
                    new Vector3(0f, 0.072f * s, -0.088f * s),
                    new Vector3(24f, 0f, 0f), Vector3.one, 0.97f);
                AddSideLocks(hair, streak, s, 0.30f, 0.034f, true);
                break;
            case HairStyle.Long:
                // Dara: natural long dark hair — slim back sheet,
                // subtle auburn variation, front locks, swept fringe
                // under the crimson headband.
                AddHairCap(hair, s, true);
                hair.Add(MeshGen.SoftBox(0.205f * s, 0.42f * s, 0.068f * s, 0.42f),
                    new Vector3(0f, -0.165f * s, -0.102f * s),
                    new Vector3(4f, 0f, 0f), Vector3.one, 0.90f);
                streak.Add(MeshGen.SoftBox(0.060f * s, 0.39f * s, 0.024f * s, 0.4f),
                    new Vector3(0.052f * s, -0.170f * s, -0.136f * s),
                    new Vector3(4f, 0f, -3f), Vector3.one, 0.95f);
                AddFringe(hair, streak, s, true);
                AddSideLocks(hair, streak, s, 0.38f, 0.038f, true);
                break;
            case HairStyle.Bun:
                // Maly: oversized violet bun with teal wrap streak,
                // nape volume, fringe and side locks.
                AddHairCap(hair, s);
                hair.Add(MeshGen.Sphere(0.080f * s, 16, 11),
                    new Vector3(0f, 0.122f * s, -0.072f * s),
                    Vector3.zero, new Vector3(1f, 0.90f, 1f), 0.96f);
                streak.Add(MeshGen.Torus(0.068f * s, 0.018f * s),
                    new Vector3(0f, 0.118f * s, -0.072f * s),
                    new Vector3(18f, 0f, 24f), new Vector3(1f, 0.9f, 1f), 0.97f);
                hair.Add(MeshGen.Clump(0.052f * s, 0.27f * s),
                    new Vector3(0f, -0.080f * s, -0.118f * s),
                    new Vector3(-12f, 0f, 0f), new Vector3(1f, 1f, 0.70f), 0.92f);
                AddFringe(hair, streak, s);
                AddSideLocks(hair, streak, s, 0.29f, 0.040f);
                break;
            case HairStyle.Spiky:
                // Piseth: tall navy spikes with red-dipped tips and a
                // front fringe spike; trimmed youthful beard.
                AddHairCap(hair, s);
                float[] xs = { -0.062f, -0.032f, 0f, 0.032f, 0.062f };
                float[] hs = { 0.125f, 0.170f, 0.195f, 0.170f, 0.125f };
                for (int i = 0; i < xs.Length; i++)
                {
                    hair.Add(MeshGen.Cone(0.037f * s, hs[i] * s, 10),
                        new Vector3(xs[i] * s, (0.100f + hs[i] * 0.32f) * s,
                            (-0.016f + Mathf.Abs(xs[i]) * 0.18f) * s),
                        new Vector3(-13f, 0f, -xs[i] * 270f),
                        new Vector3(1f, 1f, 0.80f), 0.95f);
                    streak.Add(MeshGen.Cone(0.020f * s, hs[i] * 0.42f * s, 8),
                        new Vector3(xs[i] * 1.12f * s,
                            (0.100f + hs[i] * 0.72f) * s,
                            (-0.026f + Mathf.Abs(xs[i]) * 0.18f) * s),
                        new Vector3(-13f, 0f, -xs[i] * 270f),
                        new Vector3(1f, 1f, 0.80f), 0.97f);
                }
                hair.Add(MeshGen.Cone(0.030f * s, 0.11f * s, 9),
                    new Vector3(0.018f * s, 0.105f * s, 0.055f * s),
                    new Vector3(38f, 0f, -12f), new Vector3(1f, 1f, 0.75f), 0.95f);
                AddBeard(hair, s, 0.55f);
                break;
            case HairStyle.Short:
                // Vannak: natural short crop at the sides (backwards
                // cap + krama bandana cover the crown/forehead),
                // light trimmed beard.
                AddHairCap(hair, s, true);
                AddSideLocks(hair, streak, s, 0.14f, 0.030f, true);
                AddBeard(hair, s, 0.55f);
                break;
            case HairStyle.Buzz:
                // Rith: natural buzz sides under the bucket hat,
                // trimmed beard.
                hair.Add(MeshGen.HairCap(0.117f * s, 1.30f, 1.62f, 1.85f),
                    new Vector3(0f, 0.010f * s, -0.004f * s),
                    Vector3.zero, new Vector3(0.97f, 1f, 1.03f), 0.94f);
                AddBeard(hair, s, 0.62f);
                break;
        }
    }

    // Hair volume shell over the baked hair. Round 3 (natural):
    // slimmer shell hugging the skull; bots keep the round-2 shell.
    static void AddHairCap(PartBag hair, float s, bool natural = false)
    {
        hair.Add(MeshGen.HairCap((natural ? 0.118f : 0.126f) * s,
                1.02f, 1.48f, 1.80f),
            new Vector3(0f, 0.014f * s, -0.005f * s),
            Vector3.zero,
            natural ? new Vector3(0.96f, 0.99f, 1.02f)
                    : new Vector3(0.98f, 1.02f, 1.04f), 0.94f);
    }

    // Swept fringe above the brows (y ~0.062), streak on one side.
    static void AddFringe(PartBag hair, PartBag streak, float s,
                          bool natural = false)
    {
        hair.Add(MeshGen.SoftBox((natural ? 0.138f : 0.150f) * s,
                (natural ? 0.038f : 0.045f) * s, 0.045f * s, 0.4f),
            new Vector3(-0.012f * s, 0.068f * s, 0.082f * s),
            new Vector3(-10f, 0f, 7f), Vector3.one, 0.94f);
        streak.Add(MeshGen.Clump(0.022f * s, 0.13f * s),
            new Vector3(0.068f * s, 0.030f * s, 0.080f * s),
            new Vector3(6f, 0f, -8f), new Vector3(0.8f, 1f, 0.6f), 0.96f);
    }

    static void AddSideLocks(PartBag hair, PartBag streak, float s,
                             float length, float radius,
                             bool natural = false)
    {
        float x = natural ? 0.094f : 0.100f;
        for (int side = -1; side <= 1; side += 2)
        {
            hair.Add(MeshGen.Clump(radius * s, length * s),
                new Vector3(side * x * s, -length * 0.24f * s, 0.020f * s),
                new Vector3(7f, 0f, side * 7f),
                new Vector3(0.80f, 1f, 0.74f), 0.92f);
        }
        // One variation lock (asymmetry reads as style, not uniform).
        streak.Add(MeshGen.Clump(radius * 0.55f * s, length * 0.92f * s),
            new Vector3((x + 0.004f) * s, -length * 0.26f * s, 0.038f * s),
            new Vector3(7f, 0f, 7f), new Vector3(0.8f, 1f, 0.7f), 0.96f);
    }

    static void AddBeard(PartBag hair, float s, float strength)
    {
        // Trimmed youthful beard: slimmer jaw ring + short chin mass,
        // front stays below the mouth; krama visible underneath.
        hair.Add(MeshGen.Torus(0.068f * s, 0.021f * strength * s),
            new Vector3(0f, -0.080f * s, 0.016f * s),
            new Vector3(8f, 0f, 0f), new Vector3(1f, 0.70f, 0.82f), 0.90f);
        hair.Add(MeshGen.Clump(0.034f * strength * s, 0.095f * s),
            new Vector3(0f, -0.105f * s, 0.070f * s),
            new Vector3(12f, 0f, 0f), new Vector3(1.05f, 1f, 0.62f), 0.92f);
        hair.Add(MeshGen.SoftBox(0.056f * s, 0.013f * s, 0.016f * s, 0.35f),
            new Vector3(0f, -0.050f * s, 0.094f * s),
            Vector3.zero, Vector3.one, 0.94f);
    }

    // Fashion headgear, distinct per hero (original designs):
    // Sokha forwards cap, Vannak backwards cap over a krama
    // bandana, Dara crimson headband, Rith bucket hat. Bot-only
    // Maly (bandana) and Piseth (headset) keep their round-2 gear.
    // Enum values are legacy slots: Cap/Boonie/Headset/Helmet now
    // map to the four fashion pieces above.
    static void BuildHeadgear(CharacterData data, float s,
                              PartBag gear, PartBag accent, PartBag pop)
    {
        switch (data.headgear)
        {
            case Headgear.Cap:
                // Sokha: grey-blue cap worn forwards, slightly
                // tilted; burnt-orange brim underside edge + button,
                // small off-white front patch. Ponytail exits below
                // the back panel.
                gear.Add(MeshGen.HairCap(0.124f * s, 0.92f, 1.34f, 1.66f),
                    new Vector3(0f, 0.030f * s, -0.002f * s),
                    new Vector3(0f, 0f, -4f),
                    new Vector3(0.97f, 1.0f, 1.04f), 0.94f);
                gear.Add(MeshGen.SoftBox(0.170f * s, 0.016f * s, 0.130f * s, 0.30f),
                    new Vector3(0f, 0.062f * s, 0.142f * s),
                    new Vector3(9f, 0f, -4f), Vector3.one, 0.94f);
                accent.Add(MeshGen.SoftBox(0.172f * s, 0.008f * s, 0.040f * s, 0.3f),
                    new Vector3(0f, 0.052f * s, 0.188f * s),
                    new Vector3(9f, 0f, -4f), Vector3.one, 0.97f);
                accent.Add(MeshGen.Sphere(0.016f * s, 10, 8),
                    new Vector3(0f, 0.148f * s, -0.002f * s),
                    Vector3.zero, new Vector3(1f, 0.6f, 1f), 0.97f);
                pop.Add(MeshGen.SoftBox(0.052f * s, 0.036f * s, 0.012f * s, 0.35f),
                    new Vector3(0f, 0.094f * s, 0.108f * s),
                    new Vector3(-16f, 0f, -4f), Vector3.one, 0.98f);
                break;
            case Headgear.Boonie:
                // Vannak: charcoal cap worn BACKWARDS over a red
                // krama bandana — bandana band across the forehead
                // with a side knot, cap crown above it, brim
                // pointing back and slightly up, red button.
                accent.Add(MeshGen.Torus(0.112f * s, 0.021f * s),
                    new Vector3(0f, 0.058f * s, 0.002f * s),
                    new Vector3(-5f, 0f, 3f),
                    new Vector3(0.95f, 0.70f, 1.04f), 0.94f);
                accent.Add(MeshGen.Sphere(0.030f * s, 12, 9),
                    new Vector3(0.104f * s, 0.050f * s, -0.040f * s),
                    Vector3.zero, Vector3.one, 0.95f);
                accent.Add(MeshGen.SoftBox(0.042f * s, 0.13f * s, 0.014f * s, 0.35f),
                    new Vector3(0.112f * s, -0.018f * s, -0.062f * s),
                    new Vector3(-6f, 0f, 8f), Vector3.one, 0.93f);
                gear.Add(MeshGen.HairCap(0.126f * s, 0.98f, 1.38f, 1.70f),
                    new Vector3(0f, 0.040f * s, -0.004f * s),
                    new Vector3(-4f, 0f, 3f),
                    new Vector3(0.97f, 1.0f, 1.05f), 0.94f);
                gear.Add(MeshGen.SoftBox(0.168f * s, 0.016f * s, 0.125f * s, 0.30f),
                    new Vector3(0f, 0.082f * s, -0.148f * s),
                    new Vector3(-13f, 0f, 3f), Vector3.one, 0.94f);
                pop.Add(MeshGen.SoftBox(0.120f * s, 0.020f * s, 0.014f * s, 0.35f),
                    new Vector3(0f, 0.088f * s, 0.104f * s),
                    new Vector3(-14f, 0f, 3f), Vector3.one, 0.96f);
                accent.Add(MeshGen.Sphere(0.016f * s, 10, 8),
                    new Vector3(0f, 0.158f * s, -0.006f * s),
                    Vector3.zero, new Vector3(1f, 0.6f, 1f), 0.97f);
                break;
            case Headgear.Helmet:
                // Rith: navy bucket hat — soft crown, sloping brim
                // all round, amber band, small cream label.
                gear.Add(MeshGen.HairCap(0.128f * s, 1.02f, 1.42f, 1.72f),
                    new Vector3(0f, 0.034f * s, -0.002f * s),
                    Vector3.zero, new Vector3(0.97f, 1.02f, 1.05f), 0.94f);
                gear.Add(MeshGen.Torus(0.152f * s, 0.030f * s),
                    new Vector3(0f, 0.058f * s, 0f),
                    new Vector3(3f, 0f, -2f),
                    new Vector3(0.96f, 0.42f, 1.04f), 0.92f);
                accent.Add(MeshGen.Torus(0.120f * s, 0.015f * s),
                    new Vector3(0f, 0.082f * s, 0f),
                    new Vector3(3f, 0f, -2f),
                    new Vector3(0.95f, 0.66f, 1.04f), 0.96f);
                pop.Add(MeshGen.SoftBox(0.046f * s, 0.032f * s, 0.012f * s, 0.35f),
                    new Vector3(0.052f * s, 0.090f * s, 0.104f * s),
                    new Vector3(-12f, 22f, -2f), Vector3.one, 0.98f);
                break;
            case Headgear.Bandana:
                // Maly (bot, unchanged): TEAL forehead band above
                // the fringe, side knot, long tails behind the bun.
                accent.Add(MeshGen.Torus(0.116f * s, 0.024f * s),
                    new Vector3(0f, 0.062f * s, 0.002f * s),
                    new Vector3(-6f, 0f, 4f), new Vector3(0.95f, 0.72f, 1.04f), 0.95f);
                accent.Add(MeshGen.Sphere(0.046f * s, 14, 10),
                    new Vector3(0.110f * s, 0.052f * s, -0.055f * s),
                    Vector3.zero, Vector3.one, 0.96f);
                gear.Add(MeshGen.SoftBox(0.058f * s, 0.24f * s, 0.018f * s, 0.35f),
                    new Vector3(0.120f * s, -0.065f * s, -0.088f * s),
                    new Vector3(-8f, 0f, 9f), Vector3.one, 0.94f);
                accent.Add(MeshGen.SoftBox(0.052f * s, 0.19f * s, 0.018f * s, 0.35f),
                    new Vector3(0.142f * s, -0.045f * s, -0.080f * s),
                    new Vector3(-8f, 0f, 17f), Vector3.one, 0.92f);
                break;
            case Headgear.Headset:
                if (IsFeaturedHero(data.characterName))
                {
                    // Dara: crimson fabric headband over long hair —
                    // wide soft band, small side knot, cream stitch
                    // stripe. (Enum slot shared with Piseth.)
                    accent.Add(MeshGen.Torus(0.114f * s, 0.026f * s),
                        new Vector3(0f, 0.066f * s, 0.002f * s),
                        new Vector3(-7f, 0f, 5f),
                        new Vector3(0.95f, 0.78f, 1.04f), 0.94f);
                    pop.Add(MeshGen.Torus(0.115f * s, 0.007f * s),
                        new Vector3(0f, 0.082f * s, 0.002f * s),
                        new Vector3(-7f, 0f, 5f),
                        new Vector3(0.95f, 0.78f, 1.04f), 0.97f);
                    accent.Add(MeshGen.Sphere(0.032f * s, 12, 9),
                        new Vector3(-0.106f * s, 0.058f * s, -0.030f * s),
                        Vector3.zero, Vector3.one, 0.95f);
                    accent.Add(MeshGen.SoftBox(0.040f * s, 0.11f * s, 0.014f * s, 0.35f),
                        new Vector3(-0.114f * s, -0.002f * s, -0.048f * s),
                        new Vector3(-6f, 0f, -8f), Vector3.one, 0.93f);
                    break;
                }
                // Piseth (bot, unchanged): oversized fashion headset.
                gear.Add(MeshGen.Torus(0.122f * s, 0.017f * s),
                    new Vector3(0f, 0.022f * s, -0.004f * s),
                    new Vector3(0f, 0f, 90f), new Vector3(1f, 1f, 0.92f), 0.94f);
                for (int side = -1; side <= 1; side += 2)
                {
                    accent.Add(MeshGen.SoftBox(0.042f * s, 0.118f * s, 0.118f * s, 0.42f),
                        new Vector3(side * 0.117f * s, -0.006f * s, 0f),
                        Vector3.zero, Vector3.one, 0.92f);
                    gear.Add(MeshGen.Torus(0.048f * s, 0.010f * s),
                        new Vector3(side * 0.140f * s, -0.006f * s, 0f),
                        new Vector3(0f, 0f, 90f), Vector3.one, 0.97f);
                    pop.Add(MeshGen.Sphere(0.024f * s, 12, 9),
                        new Vector3(side * 0.142f * s, -0.006f * s, 0f),
                        new Vector3(0f, 0f, 90f), new Vector3(0.35f, 1f, 1f), 0.98f);
                }
                gear.Add(MeshGen.SoftBox(0.013f * s, 0.013f * s, 0.140f * s, 0.35f),
                    new Vector3(-0.084f * s, -0.060f * s, 0.070f * s),
                    new Vector3(0f, -24f, 0f), Vector3.one, 0.94f);
                accent.Add(MeshGen.Sphere(0.019f * s, 10, 8),
                    new Vector3(-0.052f * s, -0.062f * s, 0.130f * s),
                    Vector3.zero, Vector3.one, 0.97f);
                break;
        }
    }

    // Round-3 streetwear torso for the four selectable heroes:
    // jacket layered over hoodie. Hood lump behind the neck,
    // collar + lapels, open jacket front panels with zipper
    // trim, centre hoodie panel with drawstrings, slim daypack
    // (none for Dara), jeans waistband + belt. No shoulder pads,
    // bedroll, radio, antenna or hip pouch. Bots keep the legacy
    // torso below unchanged.
    static void BuildStreetwearTorso(CharacterData data, float s,
        PartBag gear, PartBag accent, PartBag pop, PartBag streak)
    {
        float build = Mathf.Clamp01(data.build);
        float shoulderX = (0.192f + 0.028f * build) * s;
        float shoulderY = data.height - 0.315f;
        float chestY = data.height - 0.47f;
        float waistY = data.height - 0.74f;
        // Hoodie colour: red for Vannak, amber for Rith, light
        // neutral for Sokha/Dara (accent tile vs pop tile).
        PartBag hoodie = (data.characterName == "Vannak" ||
                          data.characterName == "Rith") ? accent : pop;
        bool pack = data.characterName != "Dara";

        // Jacket shoulder seams: thin sloped strips following the
        // shoulder line (tailoring, not armour) + accent piping.
        for (int side = -1; side <= 1; side += 2)
        {
            gear.Add(MeshGen.SoftBox(0.150f * s, 0.034f * s, 0.170f * s, 0.42f),
                new Vector3(side * shoulderX, shoulderY + 0.026f * s,
                            -0.005f * s),
                new Vector3(0f, side * -5f, side * -16f), Vector3.one, 0.92f);
            accent.Add(MeshGen.SoftBox(0.140f * s, 0.012f * s, 0.150f * s, 0.38f),
                new Vector3(side * (shoulderX + 0.002f * s),
                    shoulderY + 0.046f * s, -0.004f * s),
                new Vector3(0f, side * -5f, side * -16f), Vector3.one, 0.96f);
        }

        // Hood lump resting behind the neck (hoodie layer) +
        // jacket collar ring around it. Krama sits inside both.
        hoodie.Add(MeshGen.SoftBox(0.205f * s, 0.125f * s, 0.095f * s, 0.45f),
            new Vector3(0f, shoulderY + 0.038f * s, -0.128f * s),
            new Vector3(16f, 0f, 0f), Vector3.one, 0.90f);
        gear.Add(MeshGen.Torus(0.112f * s, 0.022f * s),
            new Vector3(0f, shoulderY + 0.052f * s, -0.008f * s),
            new Vector3(7f, 0f, 0f), new Vector3(1.05f, 0.72f, 0.95f), 0.93f);

        // Centre hoodie panel visible between the open jacket
        // fronts, with two drawstrings + aglets.
        hoodie.Add(MeshGen.SoftBox(0.105f * s, 0.330f * s, 0.030f * s, 0.40f),
            new Vector3(0f, chestY + 0.010f * s, 0.158f * s),
            Vector3.zero, Vector3.one, 0.94f);
        for (int side = -1; side <= 1; side += 2)
        {
            pop.Add(MeshGen.TaperedCyl(0.006f * s, 0.006f * s, 0.115f * s, 8),
                new Vector3(side * 0.026f * s, chestY + 0.105f * s, 0.182f * s),
                new Vector3(4f, 0f, side * 5f), Vector3.one, 0.97f);
            accent.Add(MeshGen.Sphere(0.010f * s, 8, 6),
                new Vector3(side * 0.031f * s, chestY + 0.046f * s, 0.186f * s),
                Vector3.zero, Vector3.one, 0.97f);
        }
        // Small chest logo patch on the hoodie.
        pop.Add(MeshGen.Sphere(0.020f * s, 12, 9),
            new Vector3(-0.030f * s, chestY + 0.128f * s, 0.178f * s),
            Vector3.zero, new Vector3(1f, 1f, 0.35f), 0.98f);

        // Open jacket front panels (primary) with lapels folded
        // back at the chest and zipper trim down the inner edge;
        // panels run to the waist like a real jacket.
        for (int side = -1; side <= 1; side += 2)
        {
            gear.Add(MeshGen.SoftBox(0.122f * s, 0.360f * s, 0.036f * s, 0.40f),
                new Vector3(side * 0.112f * s, chestY - 0.005f * s, 0.158f * s),
                new Vector3(0f, side * 11f, side * -6f), Vector3.one, 0.92f);
            gear.Add(MeshGen.SoftBox(0.070f * s, 0.150f * s, 0.024f * s, 0.40f),
                new Vector3(side * 0.082f * s, chestY + 0.128f * s, 0.172f * s),
                new Vector3(-8f, side * 24f, side * -18f), Vector3.one, 0.95f);
            pop.Add(MeshGen.SoftBox(0.014f * s, 0.340f * s, 0.014f * s, 0.35f),
                new Vector3(side * 0.058f * s, chestY - 0.005f * s, 0.176f * s),
                new Vector3(0f, side * 6f, side * -6f), Vector3.one, 0.96f);
            // Jacket pocket flap low on each panel.
            accent.Add(MeshGen.SoftBox(0.072f * s, 0.020f * s, 0.018f * s, 0.38f),
                new Vector3(side * 0.118f * s, waistY + 0.105f * s, 0.172f * s),
                new Vector3(0f, side * 10f, side * -6f), Vector3.one, 0.95f);
        }
        // Jacket hem band at the waist.
        gear.Add(MeshGen.Torus(0.164f * s, 0.020f * s),
            new Vector3(0f, waistY + 0.045f * s, 0f), Vector3.zero,
            new Vector3(1.04f, 0.72f, 0.90f), 0.90f);

        if (pack)
        {
            // Slim fashion daypack: narrow body hugging the back,
            // accent top flap, small cream logo patch, top handle,
            // thin shoulder straps over the jacket front.
            gear.Add(MeshGen.SoftBox(0.230f * s, 0.330f * s, 0.105f * s, 0.46f),
                new Vector3(0f, chestY - 0.015f * s, -0.192f * s),
                Vector3.zero, Vector3.one, 0.90f);
            accent.Add(MeshGen.SoftBox(0.200f * s, 0.110f * s, 0.032f * s, 0.42f),
                new Vector3(0f, chestY + 0.082f * s, -0.240f * s),
                Vector3.zero, Vector3.one, 0.94f);
            pop.Add(MeshGen.SoftBox(0.070f * s, 0.050f * s, 0.016f * s, 0.38f),
                new Vector3(0f, chestY - 0.055f * s, -0.248f * s),
                Vector3.zero, Vector3.one, 0.97f);
            accent.Add(MeshGen.Torus(0.040f * s, 0.011f * s),
                new Vector3(0f, shoulderY + 0.018f * s, -0.190f * s),
                Vector3.zero, new Vector3(1f, 1f, 0.55f), 0.95f);
            for (int side = -1; side <= 1; side += 2)
                gear.Add(MeshGen.SoftBox(0.042f * s, 0.300f * s, 0.020f * s, 0.38f),
                    new Vector3(side * 0.138f * s, chestY + 0.020f * s, 0.168f * s),
                    new Vector3(0f, side * 12f, side * -4f), Vector3.one, 0.91f);
        }
        else
        {
            // Dara: no backpack — clean jacket back panel with a
            // crimson yoke stripe so she reads from behind too.
            gear.Add(MeshGen.SoftBox(0.270f * s, 0.340f * s, 0.040f * s, 0.44f),
                new Vector3(0f, chestY - 0.010f * s, -0.168f * s),
                Vector3.zero, Vector3.one, 0.90f);
            accent.Add(MeshGen.SoftBox(0.250f * s, 0.045f * s, 0.022f * s, 0.40f),
                new Vector3(0f, chestY + 0.120f * s, -0.186f * s),
                Vector3.zero, Vector3.one, 0.95f);
        }

        // Jeans waistband (darkened primary via AO) + belt with a
        // small buckle and belt loops; slim silhouette, no pouch.
        gear.Add(MeshGen.Torus(0.166f * s, 0.026f * s),
            new Vector3(0f, waistY - 0.012f * s, 0f), Vector3.zero,
            new Vector3(1.04f, 0.72f, 0.90f), 0.68f);
        accent.Add(MeshGen.Torus(0.168f * s, 0.013f * s),
            new Vector3(0f, waistY + 0.008f * s, 0f), Vector3.zero,
            new Vector3(1.04f, 0.72f, 0.90f), 0.92f);
        pop.Add(MeshGen.SoftBox(0.062f * s, 0.042f * s, 0.024f * s, 0.38f),
            new Vector3(0f, waistY + 0.008f * s, 0.166f * s), Vector3.zero,
            Vector3.one, 0.97f);
        for (int i = -2; i <= 2; i++)
        {
            if (i == 0) continue;
            gear.Add(MeshGen.SoftBox(0.020f * s, 0.052f * s, 0.016f * s, 0.38f),
                new Vector3(i * 0.072f * s, waistY - 0.004f * s,
                            (0.150f - Mathf.Abs(i) * 0.020f) * s),
                new Vector3(0f, i * -14f, 0f), Vector3.one, 0.80f);
        }
    }

    static void BuildTorso(CharacterData data, float s, PartBag gear,
                           PartBag accent, PartBag pop, PartBag streak)
    {
        if (IsFeaturedHero(data.characterName))
        {
            BuildStreetwearTorso(data, s, gear, accent, pop, streak);
            return;
        }
        float build = Mathf.Clamp01(data.build);
        float shoulderX = (0.198f + 0.032f * build) * s;
        float shoulderY = data.height - 0.315f;
        float chestY = data.height - 0.47f;
        float waistY = data.height - 0.74f;
        // Signature asymmetric shoulder: one accent pauldron, one
        // slim primary pad (fashion asymmetry, not uniform armour).
        int heroSide = data.gender == Gender.Female ? 1 : -1;

        for (int side = -1; side <= 1; side += 2)
        {
            bool hero = side == heroSide;
            PartBag pad = hero ? accent : gear;
            pad.Add(MeshGen.SoftBox((hero ? 0.135f : 0.110f) * s
                    + 0.028f * build * s, 0.072f * s, 0.165f * s, 0.42f),
                new Vector3(side * shoulderX, shoulderY + 0.012f * s,
                            -0.005f * s),
                new Vector3(0f, side * -5f, side * -14f), Vector3.one, 0.90f);
            pop.Add(MeshGen.SoftBox((hero ? 0.120f : 0.098f) * s
                    + 0.024f * build * s, 0.020f * s, 0.140f * s, 0.38f),
                new Vector3(side * (shoulderX + 0.004f * s),
                    shoulderY + 0.052f * s, -0.004f * s),
                new Vector3(0f, side * -5f, side * -14f), Vector3.one, 0.97f);
        }

        // Hood lump behind the neck + accent collar ring: streetwear
        // silhouette around the krama (krama itself handled elsewhere).
        gear.Add(MeshGen.SoftBox(0.230f * s, 0.150f * s, 0.110f * s, 0.45f),
            new Vector3(0f, shoulderY + 0.045f * s, -0.135f * s),
            new Vector3(14f, 0f, 0f), Vector3.one, 0.88f);
        accent.Add(MeshGen.Torus(0.118f * s, 0.026f * s),
            new Vector3(0f, shoulderY + 0.055f * s, -0.010f * s),
            new Vector3(6f, 0f, 0f), new Vector3(1.05f, 0.72f, 0.95f), 0.95f);

        // Cropped open-jacket front panels (primary) with accent
        // inner trim; centre stays open for krama/vest underneath.
        for (int side = -1; side <= 1; side += 2)
        {
            gear.Add(MeshGen.SoftBox(0.128f * s, 0.315f * s, 0.038f * s, 0.40f),
                new Vector3(side * 0.108f * s, chestY + 0.015f * s, 0.162f * s),
                new Vector3(0f, side * 10f, side * -7f), Vector3.one, 0.92f);
            accent.Add(MeshGen.SoftBox(0.026f * s, 0.300f * s, 0.020f * s, 0.35f),
                new Vector3(side * 0.052f * s, chestY + 0.015f * s, 0.178f * s),
                new Vector3(0f, side * 6f, side * -7f), Vector3.one, 0.97f);
        }
        // Cropped hem band at the waist.
        gear.Add(MeshGen.Torus(0.168f * s, 0.024f * s),
            new Vector3(0f, waistY + 0.055f * s, 0f), Vector3.zero,
            new Vector3(1.04f, 0.72f, 0.90f), 0.90f);

        // Compact daypack (was huge military pack + bedroll +
        // pouches): slim body, accent flap, pop back emblem, streak
        // stripe, small top handle.
        gear.Add(MeshGen.SoftBox(0.270f * s, 0.380f * s, 0.140f * s, 0.46f),
            new Vector3(0f, chestY - 0.020f * s, -0.208f * s),
            Vector3.zero, Vector3.one, 0.90f);
        accent.Add(MeshGen.SoftBox(0.235f * s, 0.150f * s, 0.040f * s, 0.42f),
            new Vector3(0f, chestY + 0.095f * s, -0.272f * s),
            Vector3.zero, Vector3.one, 0.94f);
        streak.Add(MeshGen.SoftBox(0.045f * s, 0.300f * s, 0.025f * s, 0.38f),
            new Vector3(0.075f * s, chestY - 0.045f * s, -0.278f * s),
            new Vector3(0f, 0f, 6f), Vector3.one, 0.96f);
        pop.Add(MeshGen.Sphere(0.052f * s, 14, 10),
            new Vector3(-0.045f * s, chestY - 0.055f * s, -0.280f * s),
            Vector3.zero, new Vector3(1f, 1f, 0.32f), 0.98f);
        accent.Add(MeshGen.Torus(0.045f * s, 0.013f * s),
            new Vector3(0f, shoulderY + 0.028f * s, -0.205f * s),
            new Vector3(0f, 0f, 0f), new Vector3(1f, 1f, 0.55f), 0.95f);

        // Diagonal graphic strap: wide accent band + parallel pop
        // pinstripe + pop buckle at the hip. No radio/antenna.
        accent.Add(MeshGen.SoftBox(0.092f * s, 0.450f * s, 0.034f * s, 0.38f),
            new Vector3(0.016f * s, chestY + 0.030f * s, 0.186f * s),
            new Vector3(0f, 0f, 34f), Vector3.one, 0.96f);
        pop.Add(MeshGen.SoftBox(0.024f * s, 0.450f * s, 0.020f * s, 0.35f),
            new Vector3(0.075f * s, chestY + 0.062f * s, 0.190f * s),
            new Vector3(0f, 0f, 34f), Vector3.one, 0.98f);
        pop.Add(MeshGen.SoftBox(0.075f * s, 0.060f * s, 0.032f * s, 0.38f),
            new Vector3(-0.108f * s, waistY + 0.115f * s, 0.182f * s),
            new Vector3(0f, 0f, 34f), Vector3.one, 0.98f);
        // Small chest badge instead of the radio brick.
        pop.Add(MeshGen.Sphere(0.028f * s, 12, 9),
            new Vector3(-0.128f * s, chestY + 0.115f * s, 0.178f * s),
            new Vector3(0f, -14f, 0f), new Vector3(1f, 1f, 0.35f), 0.98f);

        // Slim belt + accent buckle + ONE small hip pouch and a pop
        // charm on the other side (hip height only, so running legs
        // never separate from the kit).
        gear.Add(MeshGen.Torus(0.170f * s, 0.021f * s),
            new Vector3(0f, waistY, 0f), Vector3.zero,
            new Vector3(1.04f, 0.72f, 0.90f), 0.90f);
        accent.Add(MeshGen.SoftBox(0.085f * s, 0.058f * s, 0.032f * s, 0.38f),
            new Vector3(0f, waistY, 0.172f * s), Vector3.zero,
            Vector3.one, 0.97f);
        gear.Add(MeshGen.SoftBox(0.082f * s, 0.125f * s, 0.082f * s, 0.42f),
            new Vector3(heroSide * 0.192f * s, waistY - 0.045f * s,
                        -0.010f * s),
            new Vector3(0f, heroSide * -8f, heroSide * 4f), Vector3.one, 0.90f);
        accent.Add(MeshGen.SoftBox(0.085f * s, 0.030f * s, 0.085f * s, 0.38f),
            new Vector3(heroSide * 0.192f * s, waistY + 0.012f * s,
                        -0.010f * s),
            new Vector3(0f, heroSide * -8f, heroSide * 4f), Vector3.one, 0.96f);
        pop.Add(MeshGen.Sphere(0.030f * s, 12, 9),
            new Vector3(-heroSide * 0.190f * s, waistY - 0.055f * s,
                        0.035f * s),
            Vector3.zero, new Vector3(1f, 1.15f, 0.8f), 0.98f);
    }

    Transform FinishGroup(string groupName, PartBag bag, Material material,
                          Vector3 localPosition, Vector3 localScale)
    {
        if (bag.Count == 0) return null;
        var go = new GameObject(groupName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = bag.Combine(groupName + "Mesh");
        var renderer = go.AddComponent<MeshRenderer>();
        if (material != null) renderer.sharedMaterial = material;
        renderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        allRenderers.Add(renderer);
        return go.transform;
    }

    void LateUpdate()
    {
        if (headBone != null)
        {
            Vector3 now = transform.InverseTransformPoint(headBone.position);
            Vector3 delta = (now - headBaseLocal) * 0.82f;
            Quaternion rel = Quaternion.Inverse(transform.rotation) *
                             headBone.rotation;
            Quaternion turn = Quaternion.Slerp(Quaternion.identity,
                rel * Quaternion.Inverse(headBaseRel), 0.42f);
            if (headGroup != null)
            {
                headGroup.localPosition = headBasePos + delta;
                headGroup.localRotation = turn;
            }
        }
        if (chestBone != null)
        {
            Vector3 now = transform.InverseTransformPoint(chestBone.position);
            Vector3 delta = (now - chestBaseLocal) * 0.72f;
            Quaternion rel = Quaternion.Inverse(transform.rotation) *
                             chestBone.rotation;
            Quaternion turn = Quaternion.Slerp(Quaternion.identity,
                rel * Quaternion.Inverse(chestBaseRel), 0.30f);
            if (torsoGroup != null)
            {
                torsoGroup.localPosition = delta;
                torsoGroup.localRotation = turn;
            }
        }
    }

    static readonly Dictionary<string, Material> kitMaterials =
        new Dictionary<string, Material>();

    static Material KitMaterial(CharacterData data, Color[] tiles)
    {
        string key = data.characterName;
        if (kitMaterials.TryGetValue(key, out var cached) && cached != null)
            return cached;
        // 512x64 atlas, eight 64px tiles. Cloth/hair tiles get a
        // woven micro-pattern so they never read as flat plastic;
        // eye tiles stay clean. Generated once per hero and cached;
        // ~128 KB GPU with mips.
        var tex = new Texture2D(TileCount * 64, 64, TextureFormat.RGB24, true)
        {
            name = "HeroBeautyKit_" + key,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4,
        };
        var pixels = new Color[TileCount * 64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < TileCount * 64; x++)
        {
            int tile = x / 64;
            Color c = tiles[tile];
            float weave = tile < TileDark
                ? 0.96f + 0.04f * (((x / 2 + y / 2) % 2 == 0) ? 1f : -1f)
                : 1f;
            float shade = tile < TileDark ? 0.97f + 0.05f * (y / 63f) : 1f;
            pixels[y * TileCount * 64 + x] = new Color(
                Mathf.Clamp01(c.r * weave * shade),
                Mathf.Clamp01(c.g * weave * shade),
                Mathf.Clamp01(c.b * weave * shade), 1f);
        }
        tex.SetPixels(pixels);
        tex.Apply(true, true);
        var material = NZoneMaterials.ForTexture(tex, Color.white,
            key + "_gear", 0f, 0.02f);
        kitMaterials[key] = material;
        return material;
    }

    sealed class PartBag
    {
        public int Tile;
        readonly List<CombineInstance> parts = new List<CombineInstance>();
        readonly List<int> tiles = new List<int>();
        public int Count => parts.Count;

        public void Add(Mesh mesh, Vector3 pos, Vector3 euler,
                        Vector3 scale, float ao)
        {
            parts.Add(new CombineInstance
            {
                mesh = MeshGen.WithAO(mesh, ao),
                transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale),
            });
            tiles.Add(Tile);
        }

        public static PartBag Merge(params PartBag[] bags)
        {
            var merged = new PartBag();
            foreach (var bag in bags)
            {
                merged.parts.AddRange(bag.parts);
                merged.tiles.AddRange(bag.tiles);
            }
            return merged;
        }

        public Mesh Combine(string meshName)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i < parts.Count; i++)
            {
                Mesh src = parts[i].mesh;
                Matrix4x4 m = parts[i].transform;
                Matrix4x4 normalMatrix = m.inverse.transpose;
                int offset = verts.Count;
                Vector3[] sv = src.vertices;
                Vector3[] sn = src.normals;
                Vector2[] suv = src.uv;
                Color[] scol = src.colors;
                for (int v = 0; v < sv.Length; v++)
                {
                    verts.Add(m.MultiplyPoint3x4(sv[v]));
                    normals.Add(sn != null && v < sn.Length
                        ? normalMatrix.MultiplyVector(sn[v]).normalized
                        : Vector3.up);
                    Vector2 uv = suv != null && v < suv.Length
                        ? suv[v] : Vector2.zero;
                    float u = uv.x - Mathf.Floor(uv.x);
                    float w = uv.y - Mathf.Floor(uv.y);
                    uvs.Add(new Vector2(
                        (tiles[i] + 0.04f + 0.92f * u) / TileCount,
                        0.04f + 0.92f * w));
                    colours.Add(scol != null && v < scol.Length
                        ? scol[v] : Color.white);
                }
                foreach (int t in src.triangles) tris.Add(offset + t);
            }
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
