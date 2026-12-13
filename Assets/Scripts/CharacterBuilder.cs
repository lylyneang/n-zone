// N Zone — CharacterBuilder.cs
// Builds a human-like character at runtime from original procedural
// meshes + original procedural textures (face, fabric, denim, hair):
// male and female bodies differ, and face / hair / skin / clothes
// come from CharacterData, so every character looks distinct.
// Limbs are separate pivots animated by CharacterAnimator
// (walk/run swing, idle breathing, gun arm). No external models,
// no third-party assets.
using UnityEngine;

public static class CharacterBuilder
{
    public static GameObject Build(CharacterData data, string name)
    {
        var root = new GameObject(name);
        root.transform.localScale = Vector3.one * (data.height / 1.75f);
        bool male = data.gender == Gender.Male;
        float shoulderW = male ? 0.46f : 0.40f;
        float hipW = male ? 0.20f : 0.23f;
        Color skin = data.skinTone;

        var hips = Group(root, "Hips", new Vector3(0, 0.95f, 0));
        // Pelvis (pants) + chest (shirt), tapered and flattened.
        Part(hips, "Pelvis", MeshGen.TaperedCyl(0.155f, 0.14f, 0.22f),
             new Vector3(0, 0.02f, 0), new Vector3(1.15f, 1f, 0.78f),
             "denim", data.pantsColor);
        var chest = Group(hips, "Chest", new Vector3(0, 0.10f, 0));
        var torso = Part(chest, "Torso",
             MeshGen.TaperedCyl(male ? 0.15f : 0.135f, shoulderW * 0.5f, 0.46f),
             new Vector3(0, 0.23f, 0), new Vector3(1f, 1f, 0.72f),
             "fabric", data.shirtColor);
        MakeTrigger<CapsuleCollider>(torso);
        // Belt + chest pocket stripe for clothing detail.
        Part(chest, "Belt", MeshGen.TaperedCyl(0.152f, 0.152f, 0.05f),
             new Vector3(0, 0.02f, 0), new Vector3(1.12f, 1f, 0.76f),
             "fabric", new Color(0.16f, 0.12f, 0.09f));

        // Neck + head with painted face texture.
        Part(chest, "Neck", MeshGen.TaperedCyl(0.05f, 0.045f, 0.12f),
             new Vector3(0, 0.50f, 0), Vector3.one, "skin", skin);
        var headG = Group(chest, "HeadGroup", new Vector3(0, 0.55f, 0));
        float faceW = 0.92f + data.faceWidth * 0.18f;
        var head = Part(headG, "Head", MeshGen.Sphere(0.135f, 20, 14),
             new Vector3(0, 0.10f, 0), new Vector3(faceW, 1.14f, 0.98f),
             data.faceTexture, Color.white);
        MakeTrigger<SphereCollider>(head);
        // Ears.
        Part(headG, "EarL", MeshGen.Sphere(0.028f, 8, 6),
             new Vector3(-0.128f * faceW, 0.09f, 0), new Vector3(0.5f, 1f, 0.7f), "skin", skin);
        Part(headG, "EarR", MeshGen.Sphere(0.028f, 8, 6),
             new Vector3(0.128f * faceW, 0.09f, 0), new Vector3(0.5f, 1f, 0.7f), "skin", skin);
        BuildHair(headG, data, faceW);

        // Arms: shoulder pivot -> upper arm (sleeve) -> elbow -> forearm + hand.
        GameObject MakeArm(string side, float x, out GameObject fore)
        {
            var shoulder = Group(chest, "Arm" + side, new Vector3(x, 0.42f, 0));
            Part(shoulder, "UpperArm" + side, MeshGen.Limb(male ? 0.058f : 0.05f, 0.32f),
                 new Vector3(0, -0.15f, 0), Vector3.one, "fabric", data.shirtColor);
            fore = Group(shoulder, "Fore" + side, new Vector3(0, -0.30f, 0));
            Part(fore, "Forearm" + side, MeshGen.Limb(0.045f, 0.30f),
                 new Vector3(0, -0.14f, 0), Vector3.one, "skin", skin);
            Part(fore, "Hand" + side, MeshGen.Sphere(0.05f, 10, 8),
                 new Vector3(0, -0.30f, 0.01f), new Vector3(0.8f, 1.15f, 0.9f), "skin", skin);
            return shoulder;
        }
        var armL = MakeArm("L", -shoulderW / 2f - 0.03f, out var foreL);
        var armR = MakeArm("R", shoulderW / 2f + 0.03f, out var foreR);
        BuildGun(foreR);

        // Legs: hip pivot -> thigh -> knee -> shin + shoe.
        GameObject MakeLeg(string side, float x, out GameObject shin)
        {
            var hip = Group(root, "Leg" + side, new Vector3(x, 0.95f, 0));
            Part(hip, "Thigh" + side, MeshGen.Limb(male ? 0.082f : 0.078f, 0.48f),
                 new Vector3(0, -0.23f, 0), Vector3.one, "denim", data.pantsColor);
            shin = Group(hip, "Shin" + side, new Vector3(0, -0.46f, 0));
            Part(shin, "ShinMesh" + side, MeshGen.Limb(0.058f, 0.46f),
                 new Vector3(0, -0.22f, 0), Vector3.one, "denim", data.pantsColor);
            var shoe = BoxPart(shin, "Shoe" + side,
                 new Vector3(0, -0.465f, 0.05f), new Vector3(0.10f, 0.07f, 0.26f),
                 "fabric", data.shoeColor);
            shoe.transform.localRotation = Quaternion.Euler(-2f, 0, 0);
            return hip;
        }
        var legL = MakeLeg("L", -hipW / 2f, out var shinL);
        var legR = MakeLeg("R", hipW / 2f, out var shinR);

        // Soft blob shadow grounds the character (no shadow maps).
        var blob = Part(root, "BlobShadow", MeshGen.Quad(0.95f, 0.95f),
             new Vector3(0, 0.02f, 0), Vector3.one, "blobShadow",
             new Color(0f, 0f, 0f, 0.42f), NZMatKind.Transparent);
        blob.transform.localRotation = Quaternion.Euler(90f, 0, 0);

        var anim = root.AddComponent<CharacterAnimator>();
        anim.hips = hips.transform; anim.chest = chest.transform;
        anim.head = headG.transform;
        anim.armL = armL.transform; anim.armR = armR.transform;
        anim.foreL = foreL.transform; anim.foreR = foreR.transform;
        anim.legL = legL.transform; anim.legR = legR.transform;
        anim.shinL = shinL.transform; anim.shinR = shinR.transform;
        return root;
    }

    static void BuildGun(GameObject hand)
    {
        var gun = Group(hand, "Gun", new Vector3(0, -0.30f, 0.06f));
        gun.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        BoxPart(gun, "GunBody", new Vector3(0, 0, 0.10f),
                new Vector3(0.05f, 0.09f, 0.42f), "metal", Color.white);
        var barrel = Part(gun, "Barrel", MeshGen.TaperedCyl(0.016f, 0.016f, 0.24f, 8),
             new Vector3(0, 0.025f, 0.42f), Vector3.one, "metal", Color.white);
        barrel.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        BoxPart(gun, "Magazine", new Vector3(0, -0.09f, 0.12f),
                new Vector3(0.04f, 0.13f, 0.07f), "metal", new Color(0.7f, 0.7f, 0.72f));
        BoxPart(gun, "Stock", new Vector3(0, -0.02f, -0.16f),
                new Vector3(0.045f, 0.08f, 0.16f), "woodDark", Color.white);
        BoxPart(gun, "Sight", new Vector3(0, 0.07f, 0.16f),
                new Vector3(0.02f, 0.045f, 0.06f), "metal", Color.white);
    }

    static void BuildHair(GameObject headG, CharacterData data, float faceW)
    {
        Color c = data.hairColor;
        // Hair cap: sphere slightly bigger than the head, pushed back/up
        // so the face stays visible.
        GameObject Cap(float y, float z, float sy)
        {
            return Part(headG, "Hair", MeshGen.Sphere(0.142f, 18, 12),
                new Vector3(0, y, z), new Vector3(faceW * 1.02f, sy, 1.02f),
                "hair", c);
        }
        switch (data.hairStyle)
        {
            case HairStyle.Buzz:
                Cap(0.115f, -0.012f, 1.10f);
                break;
            case HairStyle.Short:
                Cap(0.13f, -0.02f, 1.12f);
                break;
            case HairStyle.Spiky:
                Cap(0.13f, -0.02f, 1.10f);
                for (int i = -1; i <= 1; i++)
                {
                    var spike = Part(headG, "Spike" + i, MeshGen.Cone(0.035f, 0.11f, 8),
                        new Vector3(i * 0.06f, 0.27f, -0.01f), Vector3.one, "hair", c);
                    spike.transform.localRotation = Quaternion.Euler(-8f, 0, i * -14f);
                }
                break;
            case HairStyle.Ponytail:
                Cap(0.13f, -0.025f, 1.12f);
                var tail = Part(headG, "Ponytail", MeshGen.Limb(0.045f, 0.42f),
                    new Vector3(0, 0.02f, -0.17f), Vector3.one, "hair", c);
                tail.transform.localRotation = Quaternion.Euler(14f, 0, 0);
                break;
            case HairStyle.Long:
                Cap(0.10f, -0.045f, 1.45f);
                var back = Part(headG, "HairBack", MeshGen.Limb(0.11f, 0.55f),
                    new Vector3(0, -0.12f, -0.11f), new Vector3(1.15f, 1f, 0.55f),
                    "hair", c);
                back.transform.localRotation = Quaternion.Euler(4f, 0, 0);
                break;
            case HairStyle.Bun:
                Cap(0.13f, -0.025f, 1.12f);
                Part(headG, "Bun", MeshGen.Sphere(0.065f, 12, 10),
                    new Vector3(0, 0.25f, -0.09f), Vector3.one, "hair", c);
                break;
        }
    }

    static GameObject Group(GameObject parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        return go;
    }

    static GameObject Part(GameObject parent, string name, Mesh mesh, Vector3 pos,
                           Vector3 scale, string tex, Color c,
                           NZMatKind kind = NZMatKind.Diffuse)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, tex, c, Vector2.one, kind);
        return go;
    }

    static GameObject BoxPart(GameObject parent, string name, Vector3 pos,
                              Vector3 size, string tex, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        NZoneMaterials.Apply(go, tex, c);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        return go;
    }

    // Trigger, not solid: the model must not block the owner's
    // CharacterController, but shooting raycasts still hit triggers.
    // Defensive ensure (v1.0.2: engine stripping removed collider
    // classes on Android; naming concrete types anchors them).
    static void MakeTrigger<T>(GameObject go) where T : Collider
    {
        var col = go.GetComponent<Collider>();
        if (col == null) col = go.AddComponent<T>();
        col.isTrigger = true;
    }
}
