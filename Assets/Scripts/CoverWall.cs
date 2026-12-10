// N Zone — CoverWall.cs
// Deployable cover wall (original N Zone mechanic, not a Free Fire copy:
// a plain wooden/metal barrier, no Gloo Wall branding or look).
using UnityEngine;

public class CoverWall : MonoBehaviour
{
    public float lifetime = 20f;

    public static void Spawn(Vector3 pos, Quaternion rot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "CoverWall";
        go.transform.position = pos + Vector3.up * 1f;
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(3f, 2f, 0.3f);
        go.GetComponent<Renderer>().material = new Material(Shader.Find("Standard"))
        {
            color = new Color(0.3f, 0.45f, 0.6f)
        };
        var wall = go.AddComponent<CoverWall>();
        Destroy(go, wall.lifetime);
    }
}
