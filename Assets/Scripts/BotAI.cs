// N Zone — BotAI.cs
// Human-like bots: 4 personalities (Rusher, Sniper, Looter, Flanker),
// plus an AI Director feel — loot, flank, retreat when low HP, heal,
// and remember the player's last seen position. 5 bots per match.
//
// Memory + pattern adaptation (v1.2.0, secret research team tech):
//   * A bot remembers the player's last SEEN position for 45 s,
//     investigates it after losing sight, and searches around it.
//   * Repeated camping (seen again in the same ~6 m area after a
//     loss of sight) -> the bot flanks the spot, keeps its preferred
//     distance, and pre-aims at the last seen point while searching.
//   * Repeated rushing (player closing fast toward the bot on two
//     separate approaches) -> the bot backpedals/strafes while
//     fighting and reacts a little faster (never below the floor).
//   * FAIRNESS / NO WALL-HACK: memory and adaptation come ONLY from
//     actual sightings (range + line of sight). When the player is
//     not visible, every decision uses the last seen position —
//     never the player's current position. The only uses of the
//     live player position are the perception check itself (range +
//     LOS raycast) and aiming/facing while the player IS visible.
//   * AIDirector multipliers nudge accuracy/reaction/aggression;
//     reaction time has a 0.70 s floor and miss chance a 0.12 floor,
//     so bots always remain beatable.
//
// Movement is simple steering, NOT NavMesh: the map is built
// procedurally at runtime, and baking a NavMesh at startup blocked the
// main thread for a very long time on weak phones (Vivo Y21 / Helio
// P35) — the game sat on a black screen before the menu ever appeared.
// Steering needs no bake: walk toward a target point, raycast ahead
// and steer around obstacles, stay inside the map bounds.
//
// MULTIPLAYER NOTE (design only): perception/memory/adaptation are
// per-bot local state and would run on the server (or host) with
// the bots; the AIDirector multipliers would be server-authoritative
// (see AIDirector.cs). Never trust a client's reported HP/kills.
using UnityEngine;

public enum BotPersonality { Rusher, Sniper, Looter, Flanker }
public enum BotState { Looting, Hunting, Fighting, Retreating, Healing }
public enum PatternAdaptation { None, Camper, Rusher, CamperAndRusher }

[RequireComponent(typeof(Health))]
public class BotAI : MonoBehaviour
{
    public BotPersonality personality = BotPersonality.Rusher;
    public WeaponType weaponType = WeaponType.AR;
    public float sightRange = 40f;
    public float attackRange = 25f;

    // ---------- memory / adaptation tuning ----------
    public const float MemoryDuration = 45f;   // remember last seen pos
    const float PatternMemory = 60f;           // forget pattern after this
    const float CampAreaRadius = 6f;           // "same area" for camping
    const float EpisodeGap = 0.5f;             // sight loss that ends an episode
    const float CampContinuousTime = 6f;       // seen camping this long counts too
    const float RushCloseDistance = 7f;        // metres closed toward bot...
    const float RushWindow = 1.6f;             // ...within this many seconds
    const float ReactionFloor = 0.70f;         // never react faster than this
    const float MissFloor = 0.12f;             // bots always miss sometimes

    // ---- bot lethality balance (Lyly 2026-12-14) ----
    // Bots were killing the player in under a second of contact
    // (AR 26 dmg x 8.3 shots/s x 65% hits). Now: bot-only damage
    // scale, higher miss chance, burst pauses, range falloff and
    // a gentle first 30 s. Player damage is untouched.
    // Expected Normal AR time-to-kill at 15 m: ~4.5 s of
    // continuous exposure + 1.5 s reaction; Easy ~11 s; Hard ~2 s.
    public static float BotDamageScaleFor(int skill) =>
        skill == 1 ? 0.30f : skill == 2 ? 0.42f : skill == 3 ? 0.52f : 0.60f;
    public static float BotMissChanceFor(int skill, float dist) =>
        Mathf.Clamp((skill == 1 ? 0.70f : skill == 2 ? 0.58f : skill == 3 ? 0.45f : 0.38f) +
                    Mathf.Clamp01(dist / 60f) * 0.25f, MissFloor, 0.90f);
    public static float BotBurstDutyFor(int skill) =>
        skill == 1 ? 0.30f : skill == 2 ? 0.36f : skill == 3 ? 0.42f : 0.46f;
    int burstShotsLeft;
    float burstPauseUntil;

    Health health;
    WeaponSystem weapon;
    BotState state = BotState.Looting;
    Transform player;
    AIDirector director;
    float stateTimer;
    float healTimer;
    float seenTimer; // how long the player has been continuously visible
    int skillLevel = 4; // 1 easy, 2 normal, 3 hard, 4 Pro Plus (default) — set by GameManager difficulty

    // Steering state.
    float speed = 5f;
    VehicleController driving;
    float driveCooldown;
    Vector3 moveTarget;
    bool hasTarget;
    float targetTimer;      // give up on a target after a while
    Vector3 lastPos;
    float stuckTimer;
    float sidestepTimer;
    Vector3 sidestepDir;
    float footstepTimer;
    ZoneManager zone;
    float hopTimer, hopPhase; // Pro Plus jump-strafe
    Vector3 coverTarget; float coverUntil;
    float grenadeAt, smokeAt, meleeAt, peekTimer, baseY;
    bool revivedOnce; BotAI reviveTarget; float reviveTimer;
    Vector3[] climbPath; int climbIdx;
    bool ProPlus => skillLevel == 4;
    // Known cover spots (cars, building, houses, market) for Pro Plus.
    static readonly Vector3[] CoverSpots = {
        new Vector3(52,0,-31), new Vector3(73,0,-50), new Vector3(64,0,-40),
        new Vector3(9,0,-34), new Vector3(38,0,7), new Vector3(-52,0,-7),
        new Vector3(-34,0,-104), new Vector3(16,0,58), new Vector3(-64,0,34),
        new Vector3(0,0,-120), new Vector3(46,0,0), new Vector3(-46,0,0),
        new Vector3(0,0,46), new Vector3(0,0,-46) };
    const float MapBound = 185f; // map is 400x400, keep bots inside

    // Memory state (sightings only — see fairness note above).
    Vector3 lastSeenPlayerPos;
    float lastSeenTime = -1000f;
    bool hasMemory;
    bool searching;
    float searchTimer;

    // Pattern adaptation state.
    int campCount;
    Vector3 campAnchor;
    float lastCampTime = -1000f;
    int rushCount;
    float lastRushTime = -1000f;
    bool episodeActive;
    Vector3 episodeAnchor;
    float sameAreaSince;
    bool countedContinuousCamp;
    bool simulatedLoss;          // ClearMemory() between sightings
    float lastNoteTime = -1000f;
    Vector3 rushWindowStartPos;
    float rushWindowStartTime = -1000f;
    bool rushArmed = true;
    float rushEndDist;

    // ---------- public test / integration API ----------

    public BotState CurrentState => state;
    public bool IsSearching => searching;

    public bool HasMemory =>
        hasMemory && Time.time - lastSeenTime <= MemoryDuration;

    public Vector3 LastSeenPosition => lastSeenPlayerPos;

    // Seconds since the last sighting, or -1 when there is no memory.
    public float MemoryAgeSeconds =>
        HasMemory ? Time.time - lastSeenTime : -1f;

    public bool AdaptedToCamper =>
        campCount >= 2 && Time.time - lastCampTime <= PatternMemory;

    public bool AdaptedToRusher =>
        rushCount >= 2 && Time.time - lastRushTime <= PatternMemory;

    public int CampSightingCount => campCount;
    public int RushSightingCount => rushCount;

    public PatternAdaptation Adaptation =>
        AdaptedToCamper && AdaptedToRusher ? PatternAdaptation.CamperAndRusher
        : AdaptedToCamper ? PatternAdaptation.Camper
        : AdaptedToRusher ? PatternAdaptation.Rusher
        : PatternAdaptation.None;

    // Record an actual sighting. Gameplay calls this ONLY when the
    // player is inside sight range with line of sight; tests may
    // call it directly to simulate sightings.
    public void NoteSighting(Vector3 pos)
    {
        float now = Time.time;
        // A new sighting episode starts after a real loss of sight
        // (>= EpisodeGap), after ClearMemory() (simulated loss), or
        // on a repeated call at the identical timestamp — gameplay
        // notes at most one sighting per frame, so that can only be
        // an external re-sighting. This makes camping testable
        // without waiting out the 45 s memory.
        bool lossEpisode = !episodeActive
            || now - lastSeenTime >= EpisodeGap
            || simulatedLoss;
        // Camping treats a same-frame re-note as a fresh sighting of
        // the area; rushing must instead see it as closing movement
        // within the current approach, so it only resets on a loss.
        DetectCamping(pos, now, lossEpisode || now == lastNoteTime);
        DetectRushing(pos, now, lossEpisode);

        lastSeenPlayerPos = pos;
        lastSeenTime = now;
        lastNoteTime = now;
        hasMemory = true;
        episodeActive = true;
        simulatedLoss = false;
    }

    // Forget the last seen position (HasMemory becomes false).
    // Pattern learning is longer-term and is kept: a camper/rusher
    // read survives one lost trail, expiring after PatternMemory.
    // Init and death clear everything (ClearMemoryAndPattern).
    public void ClearMemory()
    {
        hasMemory = false;
        searching = false;
        episodeActive = false;
        simulatedLoss = true;
        seenTimer = 0f;
    }

    void ClearMemoryAndPattern()
    {
        hasMemory = false;
        searching = false;
        episodeActive = false;
        simulatedLoss = false;
        seenTimer = 0f;
        campCount = 0;
        rushCount = 0;
        lastCampTime = -1000f;
        lastRushTime = -1000f;
        rushArmed = true;
        rushWindowStartTime = -1000f;
        lastSeenTime = -1000f;
        lastNoteTime = -1000f;
    }

    // ---------- pattern detection (sightings only) ----------

    void DetectCamping(Vector3 pos, float now, bool newEpisode)
    {
        if (campCount > 0 && now - lastCampTime > PatternMemory) campCount = 0;

        if (newEpisode)
        {
            episodeAnchor = pos;
            sameAreaSince = now;
            countedContinuousCamp = false;
            CountCampSighting(pos, now);
        }
        else if (HorizontalDistance(pos, episodeAnchor) > CampAreaRadius)
        {
            // Player moved to a new area while watched: restart the
            // same-area clock (not a camp sighting by itself).
            episodeAnchor = pos;
            sameAreaSince = now;
            countedContinuousCamp = false;
        }
        else if (!countedContinuousCamp && now - sameAreaSince >= CampContinuousTime)
        {
            // Watched sitting in one area for a long stretch.
            countedContinuousCamp = true;
            CountCampSighting(pos, now);
        }
    }

    void CountCampSighting(Vector3 pos, float now)
    {
        if (campCount == 0 || HorizontalDistance(pos, campAnchor) > CampAreaRadius)
        {
            campAnchor = pos;
            campCount = 1;
        }
        else
        {
            campCount++;
            campAnchor = (campAnchor + pos) * 0.5f;
        }
        lastCampTime = now;
    }

    void DetectRushing(Vector3 pos, float now, bool newEpisode)
    {
        if (rushCount > 0 && now - lastRushTime > PatternMemory) rushCount = 0;

        float dist = HorizontalDistance(transform.position, pos);
        if (newEpisode)
        {
            // A fresh approach after losing sight is a separate rush.
            rushArmed = true;
            rushWindowStartPos = pos;
            rushWindowStartTime = now;
            return;
        }
        // Re-arm once the player has backed off well past where the
        // last rush ended, so one long charge counts only once.
        if (!rushArmed && dist > rushEndDist + 10f)
        {
            rushArmed = true;
            rushWindowStartPos = pos;
            rushWindowStartTime = now;
            return;
        }
        if (!rushArmed) return;

        // Displacement of the PLAYER toward the bot since the window
        // opened. Using player displacement (not shrinking distance)
        // means the bot's own approach never counts as a rush.
        Vector3 toBot = transform.position - rushWindowStartPos;
        toBot.y = 0f;
        float toward = toBot.sqrMagnitude > 0.01f
            ? Vector3.Dot(pos - rushWindowStartPos, toBot.normalized)
            : 0f;

        if (now - rushWindowStartTime > RushWindow || toward < -2f)
        {
            rushWindowStartPos = pos;      // window expired / retreating
            rushWindowStartTime = now;
        }
        else if (toward >= RushCloseDistance)
        {
            rushCount++;
            lastRushTime = now;
            rushArmed = false;
            rushEndDist = dist;
            rushWindowStartPos = pos;
            rushWindowStartTime = now;
        }
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------- lifecycle ----------

    void Awake()
    {
        health = GetComponent<Health>();
        weapon = gameObject.AddComponent<WeaponSystem>();
        weapon.Equip(weaponType);
        health.onDeath += _ =>
        {
            GetComponentInChildren<HeroAnimatorDriver>()?.OnDeath();
            GetComponentInChildren<CutoutCharacter>()?.OnDeath();
            // Corpse must not block bullets (raycasts also skip
            // dead characters; belt and braces).
            foreach (var col in GetComponentsInChildren<Collider>())
                col.enabled = false;
            // Lyly: loot box where the bot died.
            DeathLootBox.Spawn(transform.position,
                weapon != null && weapon.Current != null
                    ? weapon.Current.type : WeaponType.AR);
            ClearMemoryAndPattern();
            GameManager.Instance?.RegisterDeath(false);
            StartCoroutine(CorpseCleanup());
        };
        lastPos = transform.position;
    }

    // Neang 2026-12-16: dead bots left a black box behind.
    // Corpse falls (animator), blob shadow off at once, then the
    // body sinks and hides — only the bright loot crate remains.
    System.Collections.IEnumerator CorpseCleanup()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "BlobShadow") t.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.6f);
        float sink = 0f;
        var start = transform.position;
        while (sink < 1f)
        {
            sink += Time.deltaTime * 0.8f;
            transform.position = start + Vector3.down * (sink * 1.4f);
            yield return null;
        }
        foreach (var rend in GetComponentsInChildren<Renderer>(true))
            rend.enabled = false;
    }

    public void Init(BotPersonality p, Difficulty difficulty, Transform playerTransform)
    {
        personality = p;
        player = playerTransform;
        skillLevel = difficulty == Difficulty.Easy ? 1 : difficulty == Difficulty.Normal ? 2 : difficulty == Difficulty.Hard ? 3 : 4;
        speed = personality == BotPersonality.Rusher ? 6.5f : 5f;
        if (skillLevel == 4) speed *= 1.12f; // Pro Plus pace
        // Per-bot pace variation +-8% (deterministic, no RNG use).
        speedVariation = 0.92f + ((GetInstanceID() & 15) / 15f) * 0.16f;
        driver = GetComponentInChildren<HeroAnimatorDriver>();
        attackRange = personality == BotPersonality.Sniper ? 50f : 25f;
        sightRange = personality == BotPersonality.Sniper ? 60f : 40f;
        if (skillLevel == 4) { attackRange *= 1.15f; sightRange *= 1.15f; }
        hasTarget = false;
        state = BotState.Looting;
        stateTimer = 0f;
        healTimer = 0f;
        footstepTimer = 0f;
        ClearMemoryAndPattern();
        // Director self-creates here if scene-load creation was
        // missed; registering the player gives it the Health to poll.
        director = AIDirector.EnsureExists(playerTransform);
    }

    // Director multipliers, neutral if the director is unavailable.
    float AccuracyMult => director != null ? director.AccuracyMultiplier : 1f;
    float ReactionMult => director != null ? director.ReactionMultiplier : 1f;
    float AggressionMult => director != null ? director.AggressionMultiplier : 1f;

    // Aggression nudges are modest: speed within ±15%, attack range
    // within about ±7%, so EaseOff/PushHard never feel like a
    // different game and spawn safety distances are untouched.
    float EffectiveSpeed => speed * speedVariation * Mathf.Clamp(AggressionMult, 0.85f, 1.15f);
    float currentSpeed; // acceleration-smoothed (research)
    bool steppedThisFrame;
    public float CurrentMoveSpeed => currentSpeed;
    Vector3 lastMoveDir;
    float strafeTimer, strafeDir = 1f;
    bool strafePausing;
    HeroAnimatorDriver driver;
    float botCrouch, botProne, crouchTarget, proneTarget;
    // For the overhead name/HP label: it must sit above the
    // lowered body when crouching/prone (Lyly v1.8.0).
    public float CrouchAmount => botCrouch;
    public float ProneAmount => botProne;
    float speedVariation = 1f;
    static BotAI[] allBots;
    float speedScale = 1f; // arrival slowdown
    float EffectiveAttackRange =>
        attackRange * (1f + (Mathf.Clamp(AggressionMult, 0.85f, 1.15f) - 1f) * 0.5f);

    void Update()
    {
        steppedThisFrame = false;
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;
        if (health.IsDead || player == null) return;
        if (director == null) director = AIDirector.Instance;

        // Perception: the ONLY place the live player position is
        // read for decisions, and only to test range + line of sight.
        float distToPlayer = Vector3.Distance(transform.position, player.position);
        bool canSee = distToPlayer < sightRange && HasLineOfSight();
        if (canSee)
        {
            NoteSighting(player.position);
            seenTimer += Time.deltaTime;
        }
        else
        {
            seenTimer = 0f;
            if (Time.time - lastSeenTime >= EpisodeGap) episodeActive = false;
        }

        // Memory expiry: forget the trail after MemoryDuration.
        if (hasMemory && !HasMemory)
        {
            hasMemory = false;
            searching = false;
            if (state == BotState.Hunting) { state = BotState.Looting; hasTarget = false; }
        }
        // Pattern expiry.
        if (campCount > 0 && Time.time - lastCampTime > PatternMemory) campCount = 0;
        if (rushCount > 0 && Time.time - lastRushTime > PatternMemory) rushCount = 0;

        // Low HP: retreat and heal, like a real player would.
        if (health.CurrentHealth < (skillLevel == 4 ? 42 : 30) && state != BotState.Retreating && state != BotState.Healing)
        {
            state = BotState.Retreating;
            stateTimer = 0f;
            hasTarget = false;
            searching = false;
        }

        // Drivable vehicles (Neang): bots drive too. Far from
        // the zone centre / target and a free vehicle is near:
        // get in and drive; get out when close or arrived.
        driveCooldown -= Time.deltaTime;
        if (driving != null)
        {
            Vector3 dest = zone != null && zone.CurrentRadius < 175f
                ? zone.Centre : (HasMemory ? lastSeenPlayerPos
                    : transform.position + transform.forward * 40f);
            float dd = HorizontalDistance(transform.position, dest);
            if (dd < 16f || (canSee && distToPlayer < 25f))
            {
                driving.Exit();
                driving = null;
                driveCooldown = 20f;
            }
            else
            {
                driving.DriveToward(dest, Time.deltaTime, 10f);
                currentSpeed = Mathf.Abs(driving.Speed);
                steppedThisFrame = true;
                return;
            }
        }
        else if (driveCooldown <= 0f && zone != null &&
                 zone.CurrentRadius < 150f)
        {
            float dz0 = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(zone.Centre.x, zone.Centre.z));
            if (dz0 > zone.CurrentRadius * 0.75f)
            {
                var v = VehicleController.NearestFree(
                    transform.position, 14f);
                if (v != null && v.Enter(transform)) driving = v;
                else driveCooldown = 5f;
            }
        }

        // Zone-aware (all difficulties, vital on Pro Plus): outside
        // the safe zone or about to be caught by the shrink, run
        // inside first — fighting/looting waits.
        if (zone == null) zone = FindObjectOfType<ZoneManager>();
        if (zone != null && zone.CurrentRadius < 175f)
        {
            float dz = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(zone.Centre.x, zone.Centre.z));
            float margin = zone.IsShrinking ? 14f : 4f;
            if (dz > zone.CurrentRadius - margin)
            {
                Vector3 toCentre = zone.Centre - transform.position;
                toCentre.y = 0f;
                float runTo = Mathf.Max(4f, zone.CurrentRadius * 0.55f);
                SetTarget(zone.Centre - toCentre.normalized *
                          Mathf.Min(runTo, dz * 0.6f));
                speedScale = 1.15f;
                MoveTowardTarget(2f);
                if (canSee && distToPlayer < EffectiveAttackRange)
                    FireAtPlayer(distToPlayer);
                return;
            }
        }

        if (ProPlus && ExtraAbilities(canSee, distToPlayer)) return;

        stateTimer += Time.deltaTime;
        crouchTarget = 0f; proneTarget = 0f;
        switch (state)
        {
            case BotState.Looting:
                if (canSee || HasMemory) { state = BotState.Hunting; stateTimer = 0f; }
                else WanderToLoot();
                break;
            case BotState.Hunting:
                if (canSee && distToPlayer < EffectiveAttackRange)
                {
                    state = BotState.Fighting; stateTimer = 0f; searching = false;
                }
                else if (HasMemory) InvestigateLastSeen(canSee);
                else { state = BotState.Looting; stateTimer = 0f; hasTarget = false; }
                break;
            case BotState.Fighting:
                if (!canSee)
                {
                    // Lost sight: hunt the memory, never the live pos.
                    state = HasMemory ? BotState.Hunting : BotState.Looting;
                    stateTimer = 0f;
                }
                else if (distToPlayer > EffectiveAttackRange * 1.5f)
                {
                    state = BotState.Hunting; stateTimer = 0f;
                }
                else FightVisiblePlayer(distToPlayer);
                break;
            case BotState.Retreating:
                // Flee from the last SEEN threat position; with no
                // memory, flee opposite the way we are facing.
                Vector3 threat = HasMemory
                    ? lastSeenPlayerPos
                    : transform.position - transform.forward * 10f;
                Vector3 awayDir = transform.position - threat;
                awayDir.y = 0f;
                if (awayDir.sqrMagnitude < 0.01f) awayDir = -transform.forward;
                SetTarget(transform.position + awayDir.normalized * 20f);
                MoveTowardTarget(1f);
                if (stateTimer > 3f) { state = BotState.Healing; stateTimer = 0f; hasTarget = false; }
                break;
            case BotState.Healing:
                // Healing cannot erase a fight: any damage in the
                // last 4 s interrupts/delays it, then +10 per
                // 2.5 s up to 70 HP.
                crouchTarget = 1f; proneTarget = 0f;
                if (health.TimeSinceDamage < 4f) healTimer = 0f;
                else
                {
                    healTimer += Time.deltaTime;
                    if (healTimer > 2.5f)
                    {
                        health.Heal(Mathf.Min(10,
                            70 - health.CurrentHealth));
                        healTimer = 0f;
                    }
                }
                if (health.CurrentHealth >= 70 || stateTimer > 10f) { state = BotState.Looting; stateTimer = 0f; hasTarget = false; }
                break;
        }
    }

    // Smooth stance pose + aim scan fed to the hero driver.
    void LateUpdate()
    {
        // Speed decays when not stepping so move-and-shoot
        // accuracy reads the bot's real current pace.
        if (!steppedThisFrame)
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f,
                                             15f * Time.deltaTime);
        if (driver == null)
            driver = GetComponentInChildren<HeroAnimatorDriver>();
        float dt = Time.deltaTime;
        botCrouch = Mathf.MoveTowards(botCrouch, crouchTarget, dt / 0.3f);
        botProne = Mathf.MoveTowards(botProne, proneTarget, dt / 0.65f);
        float botAds = state == BotState.Fighting ? 0.85f :
                       state == BotState.Hunting ? 0.4f : 0.1f;
        if (driver != null)
        {
            driver.SetStance(botCrouch, botProne);
            driver.SetAds(botAds);
        }
        // Cutout picture puppet (gameplay model) gets the same pose.
        var cutout = GetComponentInChildren<CutoutCharacter>();
        if (cutout != null)
        {
            cutout.SetStance(botCrouch, botProne);
            cutout.SetAds(botAds);
            cutout.SetFiringHeld(state == BotState.Fighting);
        }
        if (driver == null) return;
        // Searching: irregular head scan (summed sines, per-bot
        // phase); fighting/hunting: eyes on the threat point.
        float scan = searching
            ? Mathf.Sin(Time.time * 0.9f + GetInstanceID()) * 18f +
              Mathf.Sin(Time.time * 0.37f + GetInstanceID() * 2f) * 10f
            : 0f;
        driver.SetAimYaw(scan);
        GetComponentInChildren<CutoutCharacter>()?.SetAimYaw(scan);
    }

    // Move to the last seen position (from a flank offset against a
    // known camper), then search around it until memory expires.
    void InvestigateLastSeen(bool canSee)
    {
        Vector3 investigate = lastSeenPlayerPos;
        if (AdaptedToCamper && !canSee
            && HorizontalDistance(transform.position, lastSeenPlayerPos) > 14f)
        {
            // Approach the camp spot from the side, not head-on into
            // the camper's pre-aimed angle.
            Vector3 toSpot = lastSeenPlayerPos - transform.position;
            toSpot.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, toSpot.normalized);
            if ((GetInstanceID() & 1) == 0) side = -side;
            investigate = lastSeenPlayerPos + side * 9f;
        }

        float distToSpot = HorizontalDistance(transform.position, investigate);
        float distToLastSeen = HorizontalDistance(transform.position, lastSeenPlayerPos);
        if (!canSee && distToSpot < 2.5f && distToLastSeen < 10f)
        {
            SearchAroundLastSeen();
            return;
        }

        searching = false;
        SetTarget(investigate);
        MoveTowardTarget(1.5f);
    }

    void SearchAroundLastSeen()
    {
        searching = true;
        searchTimer -= Time.deltaTime;
        // Search radius grows slightly when the director pushes.
        float radius = 7f * Mathf.Clamp(AggressionMult, 0.85f, 1.15f);
        if (!hasTarget || searchTimer <= 0f)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(3f, radius);
            SetTarget(lastSeenPlayerPos + new Vector3(
                Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            searchTimer = 2.2f;
        }
        // Between search points, pre-aim at the last seen spot —
        // exactly where a camper would reappear.
        if (MoveTowardTarget(1.2f)) FacePoint(lastSeenPlayerPos);
    }

    // Player is visible: face, keep adapted spacing, and fire.
    void FightVisiblePlayer(float distToPlayer)
    {
        FacePlayer();
        // Cover stance by personality/situation (visual + smaller
        // profile): snipers go prone at range, looters and
        // reloading bots crouch instead of standing in the open.
        if (personality == BotPersonality.Sniper && distToPlayer > 24f)
            proneTarget = 1f;
        else if (personality == BotPersonality.Looter ||
                 (weapon != null && weapon.IsReloading) ||
                 health.CurrentHealth < 45)
            crouchTarget = 1f;
        bool repositioned = false;

        if (AdaptedToRusher && distToPlayer < 15f)
        {
            // Give ground and strafe so the rusher cannot simply
            // run the bot down; keep facing (and firing) throughout.
            Vector3 back = transform.position - lastSeenPlayerPos;
            back.y = 0f;
            // Strafe bursts with aim pauses (not a sine glide).
            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f)
            {
                strafePausing = !strafePausing;
                if (!strafePausing && Random.value < 0.6f)
                    strafeDir = -strafeDir;
                strafeTimer = strafePausing
                    ? Random.Range(0.25f, 0.6f)
                    : Random.Range(0.5f, 0.95f);
            }
            Vector3 strafe = strafePausing ? Vector3.zero
                : Vector3.Cross(Vector3.up, back.normalized) * strafeDir;
            Step((back.normalized + strafe * 0.85f).normalized, faceMovement: false);
            repositioned = true;
        }
        else if (AdaptedToCamper)
        {
            // Hold the range this personality fights best at instead
            // of walking into the camper's angle.
            float preferred = personality == BotPersonality.Sniper ? 30f : 16f;
            if (distToPlayer < preferred - 3f)
            {
                Vector3 back = transform.position - lastSeenPlayerPos;
                back.y = 0f;
                Step(back.normalized, faceMovement: false);
                repositioned = true;
            }
            else if (distToPlayer > preferred + 6f
                     && distToPlayer > EffectiveAttackRange)
            {
                SetTarget(lastSeenPlayerPos);
                MoveTowardTarget(preferred);
                repositioned = true;
            }
        }

        // Pro Plus weapon-range behaviour + peek + drop-shot.
        if (ProPlus && weapon != null && weapon.Current != null)
        {
            var wt = weapon.Current.type;
            if ((wt == WeaponType.Shotgun || wt == WeaponType.SMG) &&
                distToPlayer > 11f)
            { SetTarget(lastSeenPlayerPos); MoveTowardTarget(8f);
              repositioned = true; }
            else if ((wt == WeaponType.Sniper || wt == WeaponType.DMR) &&
                     distToPlayer < 20f)
            {
                Vector3 back = transform.position - lastSeenPlayerPos;
                back.y = 0f;
                Step(back.normalized, faceMovement: false);
                repositioned = true;
            }
            // Drop-shot: hit recently at close range -> go prone burst.
            if (health.TimeSinceDamage < 0.8f && distToPlayer < 16f &&
                Random.value < 0.03f)
                proneTarget = 1f;
            // Peek cycle at cover: crouch, rise, fire, crouch.
            peekTimer -= Time.deltaTime;
            if (peekTimer <= 0f) peekTimer = Random.Range(1.4f, 2.4f);
            if (peekTimer > 0.9f && health.CurrentHealth < 70)
                crouchTarget = 1f;
        }

        // Pro Plus: when hurt or reloading, break to nearest cover
        // instead of standing in the open; jump-strafe in bursts.
        if (skillLevel == 4 && !repositioned &&
            (health.CurrentHealth < 55 ||
             (weapon != null && weapon.IsReloading)))
        {
            if (Time.time > coverUntil)
            {
                float best = 1e9f;
                foreach (var c in CoverSpots)
                {
                    float d = HorizontalDistance(transform.position, c);
                    if (d < best) { best = d; coverTarget = c; }
                }
                coverUntil = Time.time + 2.5f;
            }
            if (HorizontalDistance(transform.position, coverTarget) > 2.2f)
            {
                SetTarget(coverTarget);
                MoveTowardTarget(2.2f);
                repositioned = true;
            }
            else crouchTarget = 1f;
        }
        if (skillLevel == 4 && distToPlayer < 18f)
        {
            hopTimer -= Time.deltaTime;
            if (hopTimer <= 0f && Random.value < 0.5f)
            { hopPhase = 0.001f; hopTimer = Random.Range(1.6f, 3.2f); }
        }

        // Move-and-shoot (Lyly run-and-shoot): standing bots no
        // longer plant like statues while firing — short lateral
        // strafe bursts at combat pace, facing (and firing at)
        // the player throughout. Prone/crouch-stance bots hold
        // their position instead. Moving bots miss more (see
        // FireAtPlayer), so lethality fairness is preserved.
        if (!repositioned && proneTarget < 0.5f &&
            crouchTarget < 0.5f && distToPlayer > 6f)
        {
            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f)
            {
                strafePausing = !strafePausing;
                if (!strafePausing && Random.value < 0.55f)
                    strafeDir = -strafeDir;
                strafeTimer = strafePausing
                    ? Random.Range(0.35f, 0.8f)
                    : Random.Range(0.6f, 1.2f);
            }
            if (!strafePausing)
            {
                Vector3 side = Vector3.Cross(Vector3.up,
                    (transform.position - lastSeenPlayerPos)
                    .normalized);
                speedScale = 0.55f; // combat strafe ~2.7 m/s
                Step(side * strafeDir, faceMovement: false);
            }
        }

        if (personality == BotPersonality.Flanker && stateTimer > 4f && !repositioned)
            Flank();
        else
            FireAtPlayer(distToPlayer);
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
        Vector3 to = moveTarget - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist < stopDistance) { hasTarget = false; return true; }
        speedScale = Mathf.Clamp(dist / 4f, 0.35f, 1f);
        Step(to / dist, faceMovement: true);
        return false;
    }

    // One frame of steering movement in a desired direction.
    void Step(Vector3 dir, bool faceMovement)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        // Prone snipers hold position and fire; no prone sliding.
        if (botProne > 0.6f && state == BotState.Fighting) return;
        dir.y = 0f;
        dir.Normalize();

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

        // Corner slowdown: sharp heading change caps speed until
        // aligned (no instant direction flips at full pace).
        if (lastMoveDir.sqrMagnitude > 0.01f &&
            Vector3.Dot(lastMoveDir, dir) < 0.5f)
            speedScale = Mathf.Min(speedScale, 0.62f);
        lastMoveDir = dir;
        // Acceleration + separation (research bot believability).
        steppedThisFrame = true;
        float targetSpeed = EffectiveSpeed * speedScale;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed,
            (targetSpeed > currentSpeed ? 10f : 15f) * Time.deltaTime);
        Vector3 pos = transform.position;
        pos += dir * currentSpeed * Time.deltaTime;
        if (allBots == null || allBots.Length == 0)
            allBots = FindObjectsOfType<BotAI>();
        foreach (var other in allBots)
        {
            if (other == this || other == null) continue;
            Vector3 away = pos - other.transform.position;
            away.y = 0f;
            float d = away.magnitude;
            float sepR = ProPlus ? 2.4f : 1.2f;
            if (d > 0.01f && d < sepR)
                pos += away / d * (sepR - d) * 0.6f;
        }
        // Pro Plus hop: brief jump arc while strafing/fighting.
        if (hopPhase > 0f)
        {
            hopPhase += Time.deltaTime / 0.55f;
            if (hopPhase >= 1f) hopPhase = 0f;
        }
        pos.y = baseY + (hopPhase > 0f
            ? Mathf.Sin(hopPhase * Mathf.PI) * 0.85f : 0f);
        pos.x = Mathf.Clamp(pos.x, -MapBound, MapBound);
        pos.z = Mathf.Clamp(pos.z, -MapBound, MapBound);
        transform.position = pos;

        if (faceMovement && dir != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * 6f);

        // Footsteps at stride intervals (~0.38 s at base run speed,
        // faster stride when moving faster). Audio throttles and
        // spatialises internally.
        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            NZoneAudio.PlayFootstep(transform.position, false);
            footstepTimer = Mathf.Clamp(0.38f * 5f / EffectiveSpeed, 0.28f, 0.5f);
        }

        // Stuck detection: trying to move but barely progressing means
        // we are grinding on a wall — sidestep for a moment.
        speedScale = 1f; // arrival/corner cap is per-step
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
        Vector3 dir = (player.position + Vector3.up * 0.2f - origin).normalized;
        float dist = Vector3.Distance(origin, player.position);
        if (!Physics.Raycast(origin, dir, out RaycastHit hit, dist, LayerMask.GetMask("Default")))
            return true;
        // A hit on the player (or the player's own body model) is not
        // blocking — anything else in the way is.
        return hit.collider.transform.root == player;
    }

    // Only called while the player is visible.
    void FacePlayer()
    {
        FacePoint(player.position);
    }

    void FacePoint(Vector3 point)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(
            transform.rotation, Quaternion.LookRotation(dir.normalized),
            Time.deltaTime * 5f);
    }

    void Flank()
    {
        // Flank the last seen position (== current position while
        // visible, since sightings update it every frame).
        Vector3 side = Vector3.Cross(Vector3.up,
            (lastSeenPlayerPos - transform.position).normalized);
        SetTarget(lastSeenPlayerPos + side * 15f);
        MoveTowardTarget(2f);
        stateTimer = 0f;
    }

    void FireAtPlayer(float dist)
    {
        // Reaction delay: a bot that just spotted the player does not
        // fire instantly (v1.0.3: snipers killed the player at 0:02).
        // Harder difficulty reacts faster, the director nudges it,
        // and a known rusher is anticipated slightly — but never
        // below the reaction floor.
        float reaction = skillLevel == 1 ? 2.0f : skillLevel == 2 ? 1.5f : skillLevel == 3 ? 1.1f : 0.9f;
        reaction *= ReactionMult;
        if (AdaptedToRusher) reaction *= 0.85f;
        // Gentle opening: first 30 s bots react slower and miss
        // more, so the player can loot and learn the match.
        bool earlyMatch = GameManager.Instance != null &&
                          GameManager.Instance.MatchTime < 30f;
        if (earlyMatch) reaction *= 1.4f;
        reaction = Mathf.Max(skillLevel == 4 ? 0.75f : ReactionFloor, reaction);
        if (seenTimer < reaction) return;
        // Burst fire with pauses: short bursts, then a beat to
        // re-aim — the player gets windows to move/heal/fight.
        if (Time.time < burstPauseUntil) return;
        if (burstShotsLeft <= 0)
            burstShotsLeft = skillLevel == 1 ? 3 : skillLevel == 2 ? 3 : skillLevel == 3 ? 4 : 5;
        // Accuracy scales with difficulty, range and the director.
        float missChance = BotMissChanceFor(skillLevel, dist);
        if (earlyMatch) missChance += 0.15f;
        // Move-and-shoot tradeoff: a bot firing on the move is
        // less accurate, keeping player TTK fairness (~5 s Normal
        // @15 m) even though bots now strafe while firing.
        missChance += Mathf.Clamp01(currentSpeed / 5f) * 0.12f;
        // Smaller target: crouched/prone player is harder to hit,
        // especially at range (Lyly stance system).
        var pcStance = player != null
            ? player.GetComponent<PlayerController>() : null;
        if (pcStance != null)
        {
            float rangeFactor = Mathf.Clamp01(dist / 45f);
            if (pcStance.Stance == PlayerStance.Prone)
                missChance += 0.10f + 0.22f * rangeFactor;
            else if (pcStance.Stance == PlayerStance.Crouch)
                missChance += 0.05f + 0.10f * rangeFactor;
        }
        missChance = Mathf.Clamp(missChance / Mathf.Max(0.1f, AccuracyMult),
            MissFloor, 0.90f);
        // Bot-only damage: difficulty scale x range falloff
        // (full to 30 m, 60% at 70 m+); heavy weapons capped so
        // no single bot hit deletes the player.
        float falloff = Mathf.Lerp(1f, 0.6f,
            Mathf.Clamp01((dist - 30f) / 40f));
        float scale = BotDamageScaleFor(skillLevel) * falloff;
        if (weapon != null && weapon.Current != null &&
            weapon.Current.damage * scale > 42f)
            scale = 42f / weapon.Current.damage;
        if (weapon != null) weapon.DamageScale = scale;
        bool fired;
        if (Random.value > missChance)
        {
            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3 dir = (player.position + Vector3.up * 0.2f - origin).normalized;
            fired = weapon.TryFire(origin, dir);
        }
        else
        {
            fired = weapon.TryFire(transform.position + Vector3.up * 1.5f,
                transform.forward + Vector3.up * 0.1f);
        }
        if (fired && --burstShotsLeft <= 0)
            burstPauseUntil = Time.time +
                (skillLevel == 1 ? Random.Range(0.8f, 1.2f)
                 : skillLevel == 2 ? Random.Range(0.55f, 0.9f)
                 : skillLevel == 3 ? Random.Range(0.35f, 0.6f)
                 : Random.Range(0.45f, 0.70f));
    }

    // ---------- Pro Plus extra abilities ----------
    // Returns true when an ability took over this frame's movement.
    bool ExtraAbilities(bool canSee, float distToPlayer)
    {
        // Revive a dead teammate once (channel 4 s beside them).
        if (!revivedOnce && state != BotState.Fighting)
        {
            if (reviveTarget == null && allBots != null)
                foreach (var o in allBots)
                    if (o != null && o != this &&
                        o.GetComponent<Health>() != null &&
                        o.GetComponent<Health>().IsDead &&
                        HorizontalDistance(transform.position,
                                           o.transform.position) < 45f)
                    { reviveTarget = o; break; }
            if (reviveTarget != null)
            {
                var rh = reviveTarget.GetComponent<Health>();
                if (rh == null || !rh.IsDead) { reviveTarget = null; }
                else if (HorizontalDistance(transform.position,
                             reviveTarget.transform.position) > 2.2f)
                {
                    SetTarget(reviveTarget.transform.position);
                    MoveTowardTarget(2.2f);
                    return true;
                }
                else
                {
                    crouchTarget = 1f;
                    reviveTimer += Time.deltaTime;
                    if (reviveTimer > 4f)
                    {
                        rh.Revive();
                        foreach (var col in reviveTarget
                                     .GetComponentsInChildren<Collider>(true))
                            col.enabled = true;
                        revivedOnce = true;
                        reviveTarget = null;
                        reviveTimer = 0f;
                    }
                    return true;
                }
            }
        }

        // Sniper climb: take the 2-story building balcony.
        if (personality == BotPersonality.Sniper && baseY < 0.1f &&
            state == BotState.Looting &&
            HorizontalDistance(transform.position,
                               new Vector3(64f, 0f, -40f)) < 55f &&
            Random.value < 0.002f)
        {
            // Waypoints: door (west front) -> hall -> stairs -> upper -> balcony.
            climbPath = new[] {
                new Vector3(56.5f, 0f, -42.6f), new Vector3(60.5f, 0f, -42.6f),
                new Vector3(66.8f, 0f, -44.5f), new Vector3(67.2f, 1.6f, -43.4f),
                new Vector3(67.2f, 3.5f, -41.5f), new Vector3(62f, 3.5f, -42.6f),
                new Vector3(58.6f, 3.5f, -42.6f) };
            climbIdx = 0;
        }
        if (climbPath != null && climbIdx < climbPath.Length)
        {
            Vector3 wp = climbPath[climbIdx];
            baseY = Mathf.MoveTowards(baseY, wp.y, Time.deltaTime * 2.2f);
            SetTarget(wp);
            if (MoveTowardTarget(0.7f)) climbIdx++;
            if (climbIdx >= climbPath.Length) climbPath = null;
            return true;
        }

        // Grenade: flush a camper / remembered position behind cover.
        if (Time.time > grenadeAt && HasMemory && !canSee &&
            HorizontalDistance(transform.position, lastSeenPlayerPos)
                is var gd && gd > 8f && gd < 32f &&
            (AdaptedToCamper || Random.value < 0.004f))
        {
            grenadeAt = Time.time + 18f;
            StartCoroutine(ThrowGrenade(lastSeenPlayerPos));
        }

        // Smoke escape while retreating at low HP.
        if (state == BotState.Retreating && Time.time > smokeAt)
        {
            smokeAt = Time.time + 20f;
            StartCoroutine(SmokePuffs());
        }

        // Melee when very close and gun is empty/reloading.
        if (canSee && distToPlayer < 2.3f && Time.time > meleeAt &&
            weapon != null && (weapon.AmmoInMag <= 0 || weapon.IsReloading))
        {
            meleeAt = Time.time + 0.9f;
            FacePlayer();
            player.GetComponent<Health>()?.TakeDamage(18, "BotMelee");
            return true;
        }

        // React to being shot from unseen direction: investigate.
        if (!canSee && health.TimeSinceDamage < 0.4f && HasMemory &&
            state == BotState.Looting)
        {
            state = BotState.Hunting; stateTimer = 0f;
        }

        // Loot a better gun nearby while looting.
        if (state == BotState.Looting && weapon != null &&
            weapon.Current != null &&
            weapon.Current.type == WeaponType.Pistol)
        {
            LootItem best = null; float bd = 34f;
            foreach (var li in FindObjectsOfType<LootItem>())
            {
                if (li == null || li.kind != LootKind.Weapon) continue;
                float d = HorizontalDistance(transform.position,
                                             li.transform.position);
                if (d < bd) { bd = d; best = li; }
            }
            if (best != null)
            {
                if (bd < 1.8f)
                {
                    weapon.Equip(best.weaponType);
                    weaponType = best.weaponType;
                    Destroy(best.gameObject);
                }
                else { SetTarget(best.transform.position);
                       MoveTowardTarget(1.8f); return true; }
            }
        }
        return false;
    }

    System.Collections.IEnumerator ThrowGrenade(Vector3 target)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "BotGrenade";
        Destroy(g.GetComponent<Collider>());
        g.transform.localScale = Vector3.one * 0.22f;
        var rend = g.GetComponent<Renderer>();
        rend.material = new Material(Shader.Find("Sprites/Default"));
        rend.material.color = new Color(0.25f, 0.4f, 0.2f);
        Vector3 from = transform.position + Vector3.up * 1.6f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 1.1f;
            Vector3 pos = Vector3.Lerp(from, target, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * 4.5f;
            if (g != null) g.transform.position = pos;
            yield return null;
        }
        if (g != null)
        {
            g.transform.localScale = Vector3.one * 3.2f;
            rend.material.color = new Color(1f, 0.55f, 0.15f, 0.75f);
        }
        if (player != null)
        {
            float d = Vector3.Distance(player.position, target);
            if (d < 5.5f)
                player.GetComponent<Health>()?.TakeDamage(
                    Mathf.RoundToInt(Mathf.Lerp(38f, 8f, d / 5.5f)),
                    "BotGrenade");
        }
        NZoneAudio.PlayGunshot(WeaponType.Shotgun, target, false);
        yield return new WaitForSeconds(0.35f);
        if (g != null) Destroy(g);
    }

    System.Collections.IEnumerator SmokePuffs()
    {
        for (int i = 0; i < 7; i++)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = "BotSmoke";
            Destroy(puff.GetComponent<Collider>());
            puff.transform.position = transform.position +
                Vector3.up * (0.6f + i * 0.35f) +
                new Vector3(Random.Range(-0.8f, 0.8f), 0f,
                            Random.Range(-0.8f, 0.8f));
            puff.transform.localScale = Vector3.one * (1.6f + i * 0.45f);
            var rend = puff.GetComponent<Renderer>();
            rend.material = new Material(Shader.Find("Sprites/Default"));
            rend.material.color = new Color(0.85f, 0.88f, 0.92f, 0.42f);
            Destroy(puff, 4.5f);
            yield return new WaitForSeconds(0.12f);
        }
    }
}
