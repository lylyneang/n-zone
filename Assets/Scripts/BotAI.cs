// N Zone — BotAI.cs
// Human-like bots: 4 personalities (Rusher, Sniper, Looter, Flanker),
// plus an AI Director feel — loot, flank, retreat when low HP, heal,
// and remember the player's last seen position. 11 bots per match.
using UnityEngine;
using UnityEngine.AI;

public enum BotPersonality { Rusher, Sniper, Looter, Flanker }
public enum BotState { Looting, Hunting, Fighting, Retreating, Healing }

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public class BotAI : MonoBehaviour
{
    public BotPersonality personality = BotPersonality.Rusher;
    public WeaponType weaponType = WeaponType.AR;
    public float sightRange = 40f;
    public float attackRange = 25f;

    NavMeshAgent agent;
    Health health;
    WeaponSystem weapon;
    BotState state = BotState.Looting;
    Transform player;
    Vector3 lastSeenPlayerPos;
    float stateTimer;
    float healTimer;
    int skillLevel = 1; // 1 easy, 2 normal, 3 hard — set by GameManager difficulty

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        weapon = gameObject.AddComponent<WeaponSystem>();
        weapon.Equip(weaponType);
        health.onDeath += _ => GameManager.Instance?.RegisterDeath(false);
    }

    public void Init(BotPersonality p, Difficulty difficulty, Transform playerTransform)
    {
        personality = p;
        player = playerTransform;
        skillLevel = difficulty == Difficulty.Easy ? 1 : difficulty == Difficulty.Normal ? 2 : 3;
        agent.speed = personality == BotPersonality.Rusher ? 6.5f : 5f;
        attackRange = personality == BotPersonality.Sniper ? 60f : 25f;
        sightRange = personality == BotPersonality.Sniper ? 70f : 40f;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;
        if (health.IsDead || player == null) return;

        float distToPlayer = Vector3.Distance(transform.position, player.position);
        bool canSee = distToPlayer < sightRange && HasLineOfSight();
        if (canSee) lastSeenPlayerPos = player.position;

        // Low HP: retreat and heal, like a real player would.
        if (health.CurrentHealth < 30 && state != BotState.Retreating && state != BotState.Healing)
        {
            state = BotState.Retreating;
            stateTimer = 0f;
        }

        stateTimer += Time.deltaTime;
        switch (state)
        {
            case BotState.Looting:
                WanderToLoot();
                if (canSee) state = BotState.Hunting;
                break;
            case BotState.Hunting:
                agent.SetDestination(lastSeenPlayerPos);
                if (distToPlayer < attackRange && canSee) state = BotState.Fighting;
                else if (!canSee && stateTimer > 8f) state = BotState.Looting;
                break;
            case BotState.Fighting:
                FacePlayer();
                if (distToPlayer > attackRange * 1.5f) state = BotState.Hunting;
                else if (!canSee) state = BotState.Hunting;
                else if (personality == BotPersonality.Flanker && stateTimer > 4f) Flank();
                else FireAtPlayer(distToPlayer);
                break;
            case BotState.Retreating:
                agent.SetDestination(transform.position + (transform.position - player.position).normalized * 20f);
                if (stateTimer > 3f) { state = BotState.Healing; stateTimer = 0f; }
                break;
            case BotState.Healing:
                healTimer += Time.deltaTime;
                if (healTimer > 2f) { health.Heal(20); healTimer = 0f; }
                if (health.CurrentHealth >= 70 || stateTimer > 6f) { state = BotState.Looting; stateTimer = 0f; }
                break;
        }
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

    void WanderToLoot()
    {
        if (!agent.hasPath || agent.remainingDistance < 2f)
        {
            Vector3 random = transform.position + new Vector3(
                Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
            if (NavMesh.SamplePosition(random, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }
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
        agent.SetDestination(player.position + side * 15f);
        stateTimer = 0f;
    }

    void FireAtPlayer(float dist)
    {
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
