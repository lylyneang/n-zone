// N Zone — CharacterBuilder.cs
// Builds a human-like character from primitives at runtime, so the project
// needs no external FBX models to open. Male and female bodies differ,
// and face / hair / skin / clothes come from CharacterData, so every
// character looks distinct. Replace the primitive parts with rigged
// Mixamo / Quaternius models later for higher realism.
using UnityEngine;

public static class CharacterBuilder
{
    // Flat-colour materials come from NZoneMaterials (tiny custom
    // diffuse shader — the built-in Standard shader can stall/hang
    // weak PowerVR drivers when it first compiles on device).
    static void Finish(GameObject go, Color c) => NZoneMaterials.Apply(go, c);

    public static GameObject Build(CharacterData data, string name)
    {
        var root = new GameObject(name);
        root.transform.localScale = Vector3.one * (data.height / 1.75f);

        // Legs, torso, arms — proportions differ slightly by gender.
        float shoulderW = data.gender == Gender.Male ? 0.52f : 0.44f;
        AddPart(root, "LegL", new Vector3(-0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), data.pantsColor);
        AddPart(root, "LegR", new Vector3(0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), data.pantsColor);
        AddPart(root, "Torso", new Vector3(0, 1.15f, 0), new Vector3(shoulderW, 0.6f, 0.28f), data.shirtColor);
        AddPart(root, "ArmL", new Vector3(-shoulderW / 2 - 0.08f, 1.15f, 0), new Vector3(0.13f, 0.6f, 0.15f), data.skinTone);
        AddPart(root, "ArmR", new Vector3(shoulderW / 2 + 0.08f, 1.15f, 0), new Vector3(0.13f, 0.6f, 0.15f), data.skinTone);

        // Head: width from faceWidth, eyes spaced by eyeSpacing — distinct faces.
        var head = AddPart(root, "Head", new Vector3(0, 1.68f, 0),
            new Vector3(0.26f + data.faceWidth * 0.06f, 0.28f, 0.26f), data.skinTone);
        float eyeGap = 0.03f + data.eyeSpacing * 0.04f;
        AddSphere(head, "EyeL", new Vector3(-eyeGap, 0.02f, 0.13f), 0.02f, Color.black);
        AddSphere(head, "EyeR", new Vector3(eyeGap, 0.02f, 0.13f), 0.02f, Color.black);

        // Hair by style and gender.
        BuildHair(head, data);
        return root;
    }

    // Trigger, not solid: the model must not block the owner's
    // CharacterController, but raycasts (shooting) still hit
    // triggers, so hits on the body still register.
    //
    // Defensive: GameObject.CreatePrimitive normally adds the
    // collider, but with engine code stripping enabled the concrete
    // collider classes were stripped from the Android build (nothing
    // in code or scene named them), so primitives arrived with NO
    // collider and GetComponent<Collider>().isTrigger threw
    // NullReferenceException for the player and every bot on device
    // (v1.0.2, Vivo Y21). BuildScript now disables engine stripping,
    // and this ensures the collider exists either way — naming the
    // concrete types here also anchors them against stripping.
    static void MakeTrigger<T>(GameObject go) where T : Collider
    {
        var col = go.GetComponent<Collider>();
        if (col == null) col = go.AddComponent<T>();
        col.isTrigger = true;
    }

    static GameObject AddPart(GameObject parent, string name, Vector3 pos, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        Finish(go, color);
        MakeTrigger<BoxCollider>(go);
        return go;
    }

    static void AddSphere(GameObject parent, string name, Vector3 pos, float r, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * r * 2f;
        Finish(go, c);
        MakeTrigger<SphereCollider>(go);
    }

    static void BuildHair(GameObject head, CharacterData data)
    {
        var mat = data.hairColor;
        switch (data.hairStyle)
        {
            case HairStyle.Buzz:
                AddPart(head, "Hair", new Vector3(0, 0.13f, 0), new Vector3(0.28f, 0.05f, 0.28f), mat);
                break;
            case HairStyle.Short:
            case HairStyle.Spiky:
                AddPart(head, "Hair", new Vector3(0, 0.14f, 0), new Vector3(0.28f, 0.1f, 0.28f), mat);
                break;
            case HairStyle.Ponytail:
                AddPart(head, "Hair", new Vector3(0, 0.14f, 0), new Vector3(0.28f, 0.1f, 0.28f), mat);
                AddPart(head, "Ponytail", new Vector3(0, 0.05f, -0.16f), new Vector3(0.08f, 0.35f, 0.08f), mat);
                break;
            case HairStyle.Long:
                AddPart(head, "Hair", new Vector3(0, 0.1f, -0.05f), new Vector3(0.28f, 0.3f, 0.3f), mat);
                break;
            case HairStyle.Bun:
                AddPart(head, "Hair", new Vector3(0, 0.14f, 0), new Vector3(0.28f, 0.1f, 0.28f), mat);
                AddSphere(head, "Bun", new Vector3(0, 0.2f, -0.1f), 0.06f, data.hairColor);
                break;
        }
    }
}
