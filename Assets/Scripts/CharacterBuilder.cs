// N Zone — CharacterBuilder.cs
// Builds a human-like character from primitives at runtime, so the project
// needs no external FBX models to open. Male and female bodies differ,
// and face / hair / skin / clothes come from CharacterData, so every
// character looks distinct. Replace the primitive parts with rigged
// Mixamo / Quaternius models later for higher realism.
using UnityEngine;

public static class CharacterBuilder
{
    static Material Mat(Color c) => new Material(Shader.Find("Standard")) { color = c };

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
        head.transform.localScale = new Vector3(1f, 1f, 1f);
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
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    static void AddSphere(GameObject parent, string name, Vector3 pos, float r, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * r * 2f;
        go.GetComponent<Renderer>().material = Mat(c);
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
