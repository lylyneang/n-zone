// N Zone — PlayerController.cs
// Third-person player: WASD + mouse on desktop, MobileControls joystick
// + fire button on Android. Health, armour, deployable cover wall.
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Health))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 9f;
    public float jumpForce = 5f;
    public float mouseSensitivity = 2f;

    [Header("Combat")]
    public WeaponSystem weapon;
    public int armour = 0; // 0-100, absorbs half damage while > 0
    public int coverWalls = 2;
    public bool IsRunning { get; private set; }
    public float CurrentSpeed { get; private set; }

    CharacterController controller;
    Health health;
    Camera cam;
    float pitch;
    Vector3 velocity;
    Vector3 lastPos;
    float strideAccum;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        cam = Camera.main;
        lastPos = transform.position;
        health.onDeath += _ => GameManager.Instance?.RegisterDeath(true);
        // HUD HP can never go stale, whatever damaged the player.
        health.onChanged += () =>
        {
            if (HUD.Instance != null)
                HUD.Instance.RefreshHealth(health.CurrentHealth, health.maxHealth, armour);
        };
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;

        // Look: mouse on desktop, drag-to-look from MobileControls on phone.
        float lookX = Input.GetAxis("Mouse X") + MobileControls.LookDelta.x;
        float lookY = Input.GetAxis("Mouse Y") + MobileControls.LookDelta.y;
        pitch = Mathf.Clamp(pitch - lookY * mouseSensitivity, -80f, 80f);
        transform.Rotate(0f, lookX * mouseSensitivity, 0f);
        if (cam != null) cam.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);

        // Move: WASD keys + virtual joystick (either source works).
        Vector2 stick = MobileControls.MoveStick;
        Vector3 input = new Vector3(Input.GetAxis("Horizontal") + stick.x, 0f,
                                     Input.GetAxis("Vertical") + stick.y);
        input = Vector3.ClampMagnitude(input, 1f);
        IsRunning = Input.GetKey(KeyCode.LeftShift) || MobileControls.IsRunning;
        float speed = IsRunning ? sprintSpeed : walkSpeed;
        CurrentSpeed = speed * input.magnitude;
        Vector3 move = transform.TransformDirection(input) * speed;
        // Grounded: pin vertical velocity so it cannot accumulate
        // while standing (it used to grow without bound).
        if (controller.isGrounded && velocity.y < 0f) velocity.y = -2f;
        velocity.y -= 20f * Time.deltaTime;
        if (controller.isGrounded && Input.GetButtonDown("Jump")) velocity.y = jumpForce;
        controller.Move((move + new Vector3(0f, velocity.y, 0f)) * Time.deltaTime);
        // Footsteps: distance-based stride while grounded and moving.
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        if (controller.isGrounded)
        {
            strideAccum += new Vector2(delta.x, delta.z).magnitude;
            float stride = speed > walkSpeed ? 3.0f : 2.3f;
            if (strideAccum >= stride)
            {
                strideAccum = 0f;
                NZoneAudio.PlayFootstep(transform.position, true);
            }
        }
        else strideAccum = 0f;
        // Anti-fall safety: if anything ever drops the player through
        // the world, put them back on the ground instead of dying.
        if (transform.position.y < -5f)
        {
            var p = transform.position;
            p.y = 1f;
            transform.position = p;
            velocity.y = 0f;
        }

        // Fire / reload / wall.
        if ((Input.GetButton("Fire1") || MobileControls.FireHeld) && weapon != null)
        {
            Vector3 origin = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            weapon.TryFire(origin, dir);
        }
        if (Input.GetKeyDown(KeyCode.R)) weapon?.StartReload();
        if (Input.GetKeyDown(KeyCode.Q) || MobileControls.WallPressed) DeployWall();
    }

    public void TakeHit(int damage, string attacker)
    {
        int absorbed = Mathf.Min(armour, damage / 2);
        armour -= absorbed;
        int hpBefore = health.CurrentHealth;
        health.TakeDamage(damage - absorbed, attacker);
        if (HUD.Instance != null) HUD.Instance.RefreshHealth(health.CurrentHealth, health.maxHealth, armour);
        // Hurt feedback only when HP actually dropped (spawn
        // protection silently absorbs hits): sound + buzz + red
        // vignette flash, so damage reads even with sound off.
        if (health.CurrentHealth < hpBefore)
        {
            NZoneAudio.PlayHurt();
            NZoneHaptics.Hurt();
            if (HUD.Instance != null) HUD.Instance.FlashHurt();
        }
    }

    public void DeployWall()
    {
        if (coverWalls <= 0) return;
        coverWalls--;
        Vector3 pos = transform.position + transform.forward * 2f;
        CoverWall.Spawn(pos, transform.rotation);
        NZoneAudio.PlayWall();
        if (HUD.Instance != null) HUD.Instance.RefreshWalls(coverWalls);
    }

    public void AddArmour(int amount) { armour = Mathf.Min(100, armour + amount); }
}
