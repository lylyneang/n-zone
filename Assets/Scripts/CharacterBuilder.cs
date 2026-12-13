// N Zone — CharacterBuilder.cs
// Builds a human-like character from primitives at runtime, so the project
// needs no external FBX models to open. Male and female bodies differ,
// and face / hair / skin / clothes come from CharacterData, so every
// character looks distinct. Replace the primitive parts with rigged
// Mixamo / Quaternius models later for higher realism.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class CharacterBuilder
{
    // Materials cached per colour (shared across all characters) —
    // far cheaper on a weak GPU than a fresh material per body part.
    static readonly Dictionary<Color, Material> materialCache = new Dictionary<Color, Material>();
    static Material Mat(Color c)
    {
        if (materialCache.TryGetValue(c, out var cached)) return cached;
        var shader = Shader.Find("Standard");
        if (shader == null) return null;
        var mat = new Material(shader) { color = c };
        materialCache[c] = mat;
        return mat;
    }

    static void Finish(GameObject go, Material mat)
    {
        var renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;
        if (mat != null) renderer.sharedMaterial = mat;
        // No real-time shadows (see MapBuilder / GameBootstrap).
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    public static GameObject Build(CharacterData data, string name)
    {
        var root = new GameObject(name);
        root.transform.localScale = Vector3.one * (data.height / 1.75f);

        // Legs, torso, arms — proportions differ slightly by gender.
        float shoulderW = data.gender == Gender.Male ? 0.52f : 0.44f;
        AddPart(root, "LegL", new Vector3(-0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), Mat(data.pantsColor));
        AddPart(root, "LegR", new Vector3(0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), Mat(data.pantsColor));
        AddPart(root, "Torso", new Vector3(0, 1.15f, 0), new Vector3(shoulderW, 0.6f, 0.28f), Mat(data.shirtColor));
        AddPart(root, "ArmL", new Vector3(-shoulderW / 2 - 0.08f, 1.15f, 0), new Vector3(0.13f, 0.6f, 0.15f), Mat(data.skinTone));
        AddPart(root, "ArmR", new Vector3(shoulderW / 2 + 0.08f, 1.15f, 0), new Vector3(0.13f, 0.6f, 0.15f), Mat(data.skinTone));

        // Head: width from faceWidth, eyes spaced by eyeSpacing — distinct faces.
        var head = AddPart(root, "Head", new Vector3(0, 1.68f, 0),
            new Vector3(0.26f + data.faceWidth * 0.06f, 0.28f, 0.26f), Mat(data.skinTone));
        float eyeGap = 0.03f + data.eyeSpacing * 0.04f;
        AddSphere(head, "EyeL", new Vector3(-eyeGap, 0.02f, 0.13f), 0.02f, Color.black);
        AddSphere(head, "EyeR", new Vector3(eyeGap, 0.02f, 0.13f), 0.02f, Color.black);

        // Hair by style and gender.
        BuildHair(head, data);
        return root;
    }

    static GameObject AddPart(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        Finish(go, mat);
        // Trigger, not solid: the model must not block the owner's
        // CharacterController / NavMeshAgent, but raycasts (shooting)
        // still hit triggers, so hits on the body still register.
        go.GetComponent<Collider>().isTrigger = true;
        return go;
    }

    static void AddSphere(GameObject parent, string name, Vector3 pos, float r, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * r * 2f;
        Finish(go, Mat(c));
        go.GetComponent<Collider>().isTrigger = true;
    }

    static void BuildHair(GameObject head, CharacterData data)
    {
        var mat = Mat(data.hairColor);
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
