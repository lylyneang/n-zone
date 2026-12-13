// N Zone — HeroAnimatorDriver.cs
// Drives a Blender-sculpted hero: measures the gameplay root's world
// speed (player CharacterController / bot steering move the parent,
// the model is a child) and feeds the Animator blend tree
// (AimIdle -> Walk -> Run on the "Speed" parameter, m/s). Also owns
// the hand-parented rifle visual (weapon switching scales it per
// weapon type) and a small recoil impulse applied to the chest bone
// after the Animator has posed the rig. Replaces CharacterAnimator
// for sculpted heroes; procedural fallback models keep using
// CharacterAnimator exactly as before.
using UnityEngine;

public class HeroAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public Transform chestBone;
    public Transform handBone;
    public GameObject rifle;
    public string heroName = "";
    public string assetUsed = "";       // FBX actually loaded
    public bool isPlaceholder;          // Sokha standing in for another hero
    public float CurrentSpeed { get; private set; }
    public WeaponType CurrentWeapon { get; private set; } = WeaponType.AR;

    Vector3 lastPos;
    bool hasLastPos;
    float smoothSpeed;
    float recoil, recoilVel;            // degrees of chest kick
    Vector3 rifleBaseScale = Vector3.one;

    // Recoil impulse: call on every shot (WeaponSystem does).
    public void OnFire()
    {
        recoilVel = Mathf.Min(recoilVel + 90f, 260f);
    }

    // Weapon switching visual: one hand-parented rifle mesh, scaled
    // per weapon (short pistol, long sniper...). The sculpted mesh's
    // own merged rifle submesh is hidden by HeroFactory, so there is
    // never a double rifle. Accent tint shifts subtly per type.
    public void SetWeapon(WeaponType type)
    {
        CurrentWeapon = type;
        if (rifle == null) return;
        Vector3 s;
        switch (type)
        {
            case WeaponType.Pistol:  s = new Vector3(0.8f, 0.85f, 0.42f); break;
            case WeaponType.SMG:     s = new Vector3(0.9f, 0.95f, 0.72f); break;
            case WeaponType.Shotgun: s = new Vector3(1.15f, 1.1f, 0.88f); break;
            case WeaponType.Sniper:  s = new Vector3(0.95f, 1.0f, 1.28f); break;
            case WeaponType.Ranger:  s = new Vector3(1.05f, 1.05f, 1.04f); break;
            case WeaponType.Carbine: s = new Vector3(0.95f, 0.98f, 0.92f); break;
            case WeaponType.LMG:     s = new Vector3(1.28f, 1.22f, 1.14f); break;
            case WeaponType.DMR:     s = new Vector3(1.0f, 1.02f, 1.18f); break;
            case WeaponType.Revolver: s = new Vector3(0.85f, 0.9f, 0.52f); break;
            default:                 s = Vector3.one; break; // AR
        }
        rifle.transform.localScale = Vector3.Scale(rifleBaseScale, s);
    }

    public void InitRifleBaseScale()
    {
        if (rifle != null) rifleBaseScale = rifle.transform.localScale;
    }

    void Start()
    {
        lastPos = transform.position;
        hasLastPos = true;
        // Sync with the owner's already-equipped weapon (Equip ran in
        // Awake, before this model was built at Play).
        var weapon = GetComponentInParent<WeaponSystem>();
        if (weapon != null && weapon.Current != null)
            SetWeapon(weapon.Current.type);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        Vector3 pos = transform.position;
        if (!hasLastPos) { lastPos = pos; hasLastPos = true; }
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        float rawSpeed = delta.magnitude / dt;
        if (rawSpeed > 14f) rawSpeed = 0f; // teleport/respawn
        smoothSpeed = Mathf.Lerp(smoothSpeed, rawSpeed,
                                 1f - Mathf.Exp(-10f * dt));
        CurrentSpeed = smoothSpeed;
        if (animator != null)
        {
            animator.SetFloat("Speed", smoothSpeed);
            // Playback rate tracks ground speed so feet don't skate
            // badly at bot/player speeds (5-9 m/s); idle breathing
            // stays at authored rate.
            animator.speed = smoothSpeed < 0.3f ? 1f
                : Mathf.Clamp(0.72f + smoothSpeed * 0.075f, 0.85f, 1.4f);
        }
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        // Recoil spring (~90 ms decay, same feel as procedural rig).
        recoilVel += (-260f * recoil - 29f * recoilVel) * dt;
        recoil = Mathf.Clamp(recoil + recoilVel * dt, -2f, 7f);
        if (chestBone != null && Mathf.Abs(recoil) > 0.01f)
            chestBone.localRotation *=
                Quaternion.Euler(-recoil, 0f, 0f);
    }
}
