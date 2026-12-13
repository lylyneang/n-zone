// N Zone — BotAI.cs
// Human-like bots: 4 personalities (Rusher, Sniper, Looter, Flanker),
// plus an AI Director feel — loot, flank, retreat when low HP, heal,
// and remember the player's last seen position. 11 bots per match.
//
// Movement is simple steering, NOT NavMesh: the map is built
// procedurally at runtime, and baking a NavMesh at startup blocked the
// main thread for a very long time on weak phones (Vivo Y21 / Helio
// P35) — the game sat on a black screen before the menu ever appeared.
// Steering needs no bake: walk toward a target point, raycast ahead
// and steer around obstacles, stay inside the map bounds.
using UnityEngine;

public enum BotPersonality { Rusher, Sniper, Looter, Flanker }
public enum BotState { Looting, Hunting, Fighting, Retreating, Healing }

[RequireComponent(typeof(Health))]
public class BotAI : MonoBehaviour
{
    public BotPersonality personality = BotPersonality.Rusher;
    public WeaponType weaponType = WeaponType.AR;
    public float sightRange = 40f;
    public float attackRange = 25f;

    Health health;
    WeaponSystem weapon;
    BotState state = BotState.Looting;
    Transform player;
    Vector3 lastSeenPlayerPos;
    float stateTimer;
    float healTimer;
    float seenTimer; // how long the player has been continuously visible
    int skillLevel = 1; // 1 easy, 2 normal, 3 hard — set by GameManager difficulty

    // Steering state.
    float speed = 5f;
    Vector3 moveTarget;
    bool hasTarget;
    float targetTimer;      // give up on a target after a while
    Vector3 lastPos;
    float stuckTimer;
    float sidestepTimer;
    Vector3 sidestepDir;
    const float MapBound = 185f; // map is 400x400, keep bots inside

    void Awake()
    {
        health = GetComponent<Health>();
        weapon = gameObject.AddComponent<WeaponSystem>();
        weapon.Equip(weaponType);
        health.onDeath += _ => GameManager.Instance?.RegisterDeath(false);
        lastPos = transform.position;
    }

    public void Init(BotPersonality p, Difficulty difficulty, Transform playerTransform)
    {
        personality = p;
        player = playerTransform;
        skillLevel = difficulty == Difficulty.Easy ? 1 : difficulty == Difficulty.Normal ? 2 : 3;
        speed = personality == BotPersonality.Rusher ? 6.5f : 5f;
        attackRange = personality == BotPersonality.Sniper ? 50f : 25f;
        sightRange = personality == BotPersonality.Sniper ? 60f : 40f;
        hasTarget = false;
        state = BotState.Looting;
        stateTimer = 0f;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;
        if (health.IsDead || player == null) return;

        float distToPlayer = Vector3.Distance(transform.position, player.position);
        bool canSee = distToPlayer < sightRange && HasLineOfSight();
        if (canSee) { lastSeenPlayerPos = player.position; seenTimer += Time.deltaTime; }
        else seenTimer = 0f;

        // Low HP: retreat and heal, like a real player would.
        if (health.CurrentHealth < 30 && state != BotState.Retreating && state != BotState.Healing)
        {
            state = BotState.Retreating;
            stateTimer = 0f;
            hasTarget = false;
        }

        stateTimer += Time.deltaTime;
        switch (state)
        {
            case BotState.Looting:
                WanderToLoot();
                if (canSee) { state = BotState.Hunting; stateTimer = 0f; }
                break;
            case BotState.Hunting:
                SetTarget(lastSeenPlayerPos);
                MoveTowardTarget(2f);
                if (distToPlayer < attackRange && canSee) { state = BotState.Fighting; stateTimer = 0f; }
                else if (!canSee && stateTimer > 8f) { state = BotState.Looting; stateTimer = 0f; hasTarget = false; }
                break;
            case BotState.Fighting:
                FacePlayer();
                if (distToPlayer > attackRange * 1.5f) { state = BotState.Hunting; stateTimer = 0f; }
                else if (!canSee) { state = BotState.Hunting; stateTimer = 0f; }
                else if (personality == BotPersonality.Flanker && stateTimer > 4f) Flank();
                else FireAtPlayer(distToPlayer);
                break;
            case BotState.Retreating:
                Vector3 away = transform.position + (transform.position - player.position).normalized * 20f;
                SetTarget(away);
                MoveTowardTarget(1f);
                if (stateTimer > 3f) { state = BotState.Healing; stateTimer = 0f; hasTarget = false; }
                break;
            case BotState.Healing:
                healTimer += Time.deltaTime;
                if (healTimer > 2f) { health.Heal(20); healTimer = 0f; }
                if (health.CurrentHealth >= 70 || stateTimer > 6f) { state = BotState.Looting; stateTimer = 0f; hasTarget = false; }
                break;
        }
    }

    // ---------- steering ----------

    void SetTarget(Vector3 target)
    {
        target.y = 0f;
        target.x = Mathf.Clamp(target.x, -MapBound, MapBound);
        target.z = Mathf.Clamp(target.z, -MapBound, MapBound);
        moveTarget = target;
        hasTarget = true;
    }

    // Walk toward moveTarget, steering around obstacles. Returns true
    // when close enough to count as arrived.
    bool MoveTowardTarget(float stopDistance)
    {
        if (!hasTarget) return true;
        Vector3 pos = transform.position;
        Vector3 to = moveTarget - pos;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist < stopDistance) { hasTarget = false; return true; }

        Vector3 dir = to / dist;

        // Sidestepping out of a stuck spot takes priority briefly.
        if (sidestepTimer > 0f)
        {
            sidestepTimer -= Time.deltaTime;
            dir = sidestepDir;
        }
        else
        {
            dir = AvoidObstacles(dir);
        }

        pos += dir * speed * Time.deltaTime;
        pos.y = 0f; // flat ground everywhere on the Phnom map
        pos.x = Mathf.Clamp(pos.x, -MapBound, MapBound);
        pos.z = Mathf.Clamp(pos.z, -MapBound, MapBound);
        transform.position = pos;

        if (dir != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * 6f);

        // Stuck detection: trying to move but barely progressing means
        // we are grinding on a wall — sidestep for a moment.
        stuckTimer += Time.deltaTime;
        if (stuckTimer > 1.2f)
        {
            if (Vector3.Distance(pos, lastPos) < 0.6f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (Random.value < 0.5f) side = -side;
                sidestepDir = (dir * 0.4f + side).normalized;
                sidestepTimer = 0.8f;
            }
            lastPos = pos;
            stuckTimer = 0f;
        }
        return false;
    }

    // If something solid is right ahead, bend the direction around it.
    Vector3 AvoidObstacles(Vector3 dir)
    {
        Vector3 origin = transform.position + Vector3.up * 1.0f;
        // Ignore triggers (character body parts) — only solid map
        // geometry should deflect a bot.
        if (Physics.SphereCast(origin, 0.4f, dir, out RaycastHit hit, 2.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            // Ground-like surfaces (flat tops we can walk over) don't block.
            if (hit.normal.y > 0.6f) return dir;
            Vector3 side = Vector3.Cross(Vector3.up, hit.normal);
            // Steer to whichever side keeps us heading toward the target.
            if (Vector3.Dot(side, dir) < 0f) side = -side;
            Vector3 steered = (dir + side * 1.2f).normalized;
            return steered;
        }
        return dir;
    }

    void WanderToLoot()
    {
        targetTimer -= Time.deltaTime;
        if (!hasTarget || targetTimer <= 0f)
        {
            Vector3 random = transform.position + new Vector3(
                Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
            SetTarget(random);
            targetTimer = 12f; // don't chase one point forever
        }
        MoveTowardTarget(2f);
    }

    bool HasLineOfSight()
    {
        Vector3 origin = transform.position + Vector3.up * 1.6f;
        Vector3 dir = (player.position + Vector3.up * 1.2f - origin).normalized;
        float dist = Vector3.Distance(origin, player.position);
        if (!Physics.Raycast(origin, dir, out RaycastHit hit, dist, LayerMask.GetMask("Default")))
            return true;
        // A hit on the player (or the player's own body model) is not
        // blocking — anything else in the way is.
        return hit.collider.transform.root == player;
    }

    void FacePlayer()
    {
        Vector3 dir = (player.position - transform.position).normalized;
        dir.y = 0f;
        if (dir != Vector3.zero) transform.rotation = Quaternion.Slerp(
            transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 5f);
    }

    void Flank()
    {
        Vector3 side = Vector3.Cross(Vector3.up, (player.position - transform.position).normalized);
        SetTarget(player.position + side * 15f);
        MoveTowardTarget(2f);
        stateTimer = 0f;
    }

    void FireAtPlayer(float dist)
    {
        // Reaction delay: a bot that just spotted the player does not
        // fire instantly (v1.0.3: snipers killed the player at 0:02).
        // Harder difficulty reacts faster, never instantly.
        float reaction = skillLevel == 1 ? 1.6f : skillLevel == 2 ? 1.1f : 0.7f;
        if (seenTimer < reaction) return;
        // Accuracy scales with difficulty: bots miss more on Easy.
        float missChance = skillLevel == 1 ? 0.55f : skillLevel == 2 ? 0.35f : 0.15f;
        if (Random.value > missChance)
        {
            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3 dir = (player.position + Vector3.up * 1.2f - origin).normalized;
            weapon.TryFire(origin, dir);
        }
        else
        {
            weapon.TryFire(transform.position + Vector3.up * 1.5f,
                transform.forward + Vector3.up * 0.1f);
        }
    }
}
