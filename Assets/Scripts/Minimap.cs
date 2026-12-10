// N Zone — Minimap.cs
// Top-down minimap: draws player, bots, zone circle and loot on a RawImage
// using a second orthographic camera rendering to a RenderTexture.
using UnityEngine;
using UnityEngine.UI;

public class Minimap : MonoBehaviour
{
    public Camera minimapCamera; // orthographic, looking down, assigned in scene
    public RawImage minimapImage;
    public ZoneManager zone;

    void Start()
    {
        if (minimapCamera != null)
        {
            minimapCamera.orthographic = true;
            minimapCamera.orthographicSize = 200f;
            minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }

    void LateUpdate()
    {
        if (minimapCamera == null) return;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
            minimapCamera.transform.position = player.transform.position + Vector3.up * 120f;
    }
}
