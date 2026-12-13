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

    Transform cachedPlayer;
    Vector3 lastCameraPos = new Vector3(9999f, 9999f, 9999f);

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
        // Cached player: no per-frame tag search. (The in-game HUD
        // minimap is the 2D disc in MenuUI/HUD; this legacy camera
        // path only runs if a scene wires it up.)
        if (cachedPlayer == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            cachedPlayer = player != null ? player.transform : null;
        }
        if (cachedPlayer == null) return;
        Vector3 target = cachedPlayer.position + Vector3.up * 120f;
        if ((target - lastCameraPos).sqrMagnitude > 0.01f)
        {
            lastCameraPos = target;
            minimapCamera.transform.position = target;
        }
    }
}
