// N Zone — CoverWall.cs
// Deployable cover wall (original N Zone mechanic, not a Free Fire copy:
// a plain panel barrier with ribs + top rail, no branding).
using UnityEngine;

public class CoverWall : MonoBehaviour
{
    public float lifetime = 20f;

    // pos is the player root position (1 m above ground) pushed
    // forward; the panel centre sits at pos.y so it spans ground
    // to 2 m. (Old code added +1 m and the wall floated.)
    public static GameObject Spawn(Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("CoverWall");
        go.transform.position = pos;
        go.transform.rotation = rot;
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(3f, 2f, 0.3f);

        void Part(string name, Vector3 localPos, Vector3 scale,
                  string tex, Color tint)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            p.transform.SetParent(go.transform, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = scale;
            var c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
            var mat = NZoneMaterials.For(tex, tint);
            if (mat != null)
                p.GetComponent<Renderer>().sharedMaterial = mat;
        }

        var panel = new Color(1.15f, 1.45f, 1.80f);
        var rib = new Color(0.55f, 0.75f, 1.05f);
        var rail = new Color(2.20f, 1.55f, 0.45f);
        Part("WallPanel", Vector3.zero,
            new Vector3(3f, 2f, 0.18f), "gunMetal", panel);
        for (int i = -1; i <= 1; i++)
            Part("WallRib", new Vector3(i * 1.0f, 0f, -0.14f),
                new Vector3(0.22f, 2f, 0.12f), "gunMetal", rib);
        Part("WallTopRail", new Vector3(0f, 1.02f, 0f),
            new Vector3(3.1f, 0.14f, 0.30f), "gunMetal", rail);
        Part("WallBase", new Vector3(0f, -0.96f, 0f),
            new Vector3(3.1f, 0.16f, 0.42f), "gunPolymer", rib);
        foreach (float sx in new[] { -1.45f, 1.45f })
            Part("WallPost", new Vector3(sx, 0f, 0f),
                new Vector3(0.20f, 2.1f, 0.34f), "gunMetal", rib);

        var wall = go.AddComponent<CoverWall>();
        Destroy(go, wall.lifetime);
        return go;
    }
}
