// N Zone — DeathLootBox.cs
// Lyly: "ពេលបត ស្លាប់ ត្រូវដាក់ប្រអប់មួយនៅទីតាំងពេលស្លាប់នោះ" —
// when a bot dies, a loot box appears where it died. Original N Zone
// crate: wooden box with metal bands, gold glow ring + light beam so
// it is easy to spot, gentle pulse. Walk close to loot ammo, health
// and armour (sound + haptic + HUD prompt, Khmer/English), then the
// box opens and disappears. Persists until looted or match end.
using System.Collections.Generic;
using UnityEngine;

public class DeathLootBox : MonoBehaviour
{
    public static readonly List<DeathLootBox> Active =
        new List<DeathLootBox>();

    public WeaponType Weapon { get; private set; }
    Transform visual;
    Transform beam;
    float bornAt;
    bool looted;

    public static DeathLootBox Spawn(Vector3 position, WeaponType weapon)
    {
        var go = new GameObject("DeathLootBox");
        position.y = 0f;
        go.transform.position = position;
        var box = go.AddComponent<DeathLootBox>();
        box.Weapon = weapon;
        box.BuildVisual();
        Active.Add(box);
        return box;
    }

    void BuildVisual()
    {
        bornAt = Time.time;
        visual = new GameObject("CrateVisual").transform;
        visual.SetParent(transform, false);
        void Part(string partName, Mesh mesh, Vector3 pos, Vector3 scale,
                  string tex, Color c, NZMatKind kind = NZMatKind.Diffuse)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(visual, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            NZoneMaterials.Apply(go, tex, c, Vector2.one, kind);
            rend.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        // Crate body + lid + metal bands + gold trim (original).
        // Bright crate art + boosted colour: the old wood texture
        // read as a black box on Neang's phone (2026-12-16).
        Part("CrateBody", MeshGen.SoftBox(0.85f, 0.55f, 0.65f, 0.25f),
             new Vector3(0f, 0.32f, 0f), Vector3.one, "crate",
             new Color(1.45f, 1.25f, 1.0f));
        Part("CrateLid", MeshGen.SoftBox(0.92f, 0.16f, 0.72f, 0.3f),
             new Vector3(0f, 0.66f, 0f), Vector3.one, "crate",
             new Color(1.30f, 1.05f, 0.75f));
        for (int s = -1; s <= 1; s += 2)
            Part("CrateBand", MeshGen.Box(0.07f, 0.58f, 0.68f),
                 new Vector3(s * 0.30f, 0.34f, 0f), Vector3.one,
                 "metal", new Color(1.25f, 0.95f, 0.35f));
        Part("CrateLatch", MeshGen.Box(0.16f, 0.20f, 0.06f),
             new Vector3(0f, 0.55f, 0.36f), Vector3.one, "metal",
             new Color(1.05f, 0.78f, 0.30f));
        Part("CrateGlowRing", MeshGen.Torus(0.72f, 0.035f),
             new Vector3(0f, 0.06f, 0f), new Vector3(1f, 0.4f, 1f),
             "fabric", new Color(1.15f, 0.82f, 0.34f));
        // Light beam so the box reads across the map.
        var beamGo = new GameObject("CrateBeam");
        beamGo.transform.SetParent(transform, false);
        beamGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        beamGo.AddComponent<MeshFilter>().sharedMesh =
            MeshGen.TaperedCyl(0.30f, 0.55f, 6.4f, 12);
        var beamRend = beamGo.AddComponent<MeshRenderer>();
        var beamMat = NZoneMaterials.For("sunGlow",
            new Color(1f, 0.80f, 0.38f, 0.48f), Vector2.one,
            NZMatKind.Transparent);
        if (beamMat != null) beamRend.sharedMaterial = beamMat;
        beamRend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        beamRend.receiveShadows = false;
        beam = beamGo.transform;
    }

    void Update()
    {
        if (looted) return;
        float t = Time.time - bornAt;
        if (visual != null)
        {
            visual.localPosition = new Vector3(0f,
                Mathf.Sin(t * 2.2f) * 0.045f, 0f);
            visual.localRotation = Quaternion.Euler(0f,
                Mathf.Sin(t * 0.7f) * 14f, 0f);
        }
        if (beam != null)
        {
            float pulse = 1f + Mathf.Sin(t * 3.2f) * 0.16f;
            beam.localScale = new Vector3(pulse, 1f, pulse);
        }
        var player = GameObject.Find("Player");
        if (player == null) return;
        float dist = Vector3.Distance(
            new Vector3(player.transform.position.x, 0f,
                        player.transform.position.z),
            transform.position);
        if (HUD.Instance != null)
            HUD.Instance.SetLootPrompt(dist < 7f);
        if (dist < 2.3f) TryLoot(player);
    }

    public bool TryLoot(GameObject player)
    {
        if (looted || player == null) return false;
        looted = true;
        var weapon = player.GetComponent<WeaponSystem>();
        if (weapon != null)
        {
            weapon.AddAmmo(60);
            // The dead bot's weapon if it is an upgrade in class:
            // equip it so the box always feels rewarding.
            if (Weapon == WeaponType.Sniper ||
                Weapon == WeaponType.DMR ||
                Weapon == WeaponType.LMG)
                weapon.Equip(Weapon);
        }
        var health = player.GetComponent<Health>();
        if (health != null && !health.IsDead)
            health.Heal(40);
        var pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.AddArmour(25);
        NZoneAudio.PlayPickup(transform.position);
        NZoneHaptics.Pickup();
        if (HUD.Instance != null) HUD.Instance.SetLootPrompt(false);
        Active.Remove(this);
        Destroy(gameObject);
        return true;
    }

    void OnDestroy() => Active.Remove(this);
}
