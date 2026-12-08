using System.Collections.Generic;
using CoverShooter;
using UnityEngine;
using UnityEngine.AI;

namespace Vantage
{
    /// <summary>
    /// The soldier's decision, twice a second:
    ///   player visible  → attack (the template's FighterBrain then fights, follows and searches on its own);
    ///   alerted or level hunting → run to the player along the NavMesh (alarm, patrol alert, the last enemies);
    ///   patrol route    → walk it back and forth (the L3 outside patrols);
    ///   otherwise       → keep guarding.
    /// It also turns down the template's urge to retreat, so soldiers hold their floor instead of running off.
    /// Attack turns (lecturer's feedback, 2026-11-16): at most <see cref="VantageTowerLevels.AttackSlots"/> soldiers fire
    /// at once. The others keep aiming and reload but hold fire until a turn comes free; a turn is handed on after
    /// <see cref="VantageTowerLevels.AttackTurn"/> seconds when someone waits, or as soon as its holder loses sight.
    /// Until it has fought, a soldier doesn't notice a player outside the tower or anyone during a cutscene (its own
    /// and the template's senses off): the tower is quiet on the approach, and nobody walks out of the open entrance
    /// to shoot a player who has just been handed control after the intro. A hit wakes it at once.
    /// </summary>
    /// Runs before FighterBrain (2026-11-30): that reads its start state in its own Awake, so "stand guard" set from here
    /// came too late and every soldier began its level searching (wandering, piling up in doorways, aiming at points).
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(FighterBrain))]
    public class VantageEnemyAggression : MonoBehaviour
    {
        [Tooltip("The soldier engages the player inside this range when it has line of sight.")]
        public float EngageRange = 32f;
        [Tooltip("Cover this close is used. 0 (default): soldiers don't take cover. In the tower they picked cover they "
                 + "couldn't reach (a desk or corner in the way), stood in 'take cover' without firing, pressed into walls.")]
        public float CoverRange = 0f;
        [Tooltip("Players more than this far above or below are on another floor and can't be seen.")]
        public float FloorTolerance = 2.6f;
        [Tooltip("Seconds between decisions.")]
        public float ThinkInterval = 0.5f;

        [Tooltip("Set by the level brain: this soldier comes for the player (alarm, alert trigger).")]
        public bool Alerted;
        [Tooltip("Set by the level brain (2026-12-08, the user: not everyone passive): one of the few soldiers per level that "
                 + "look for the player from the moment the player is on its level.")]
        public bool Seeking;
        [Tooltip("Walked back and forth while nothing is happening (world points).")]
        public List<Vector3> PatrolPoints;

        private const float ReorderInterval = 3f;
        private const float PatrolReach = 1.2f;
        // Walking fixes (2026-11-23, the user: soldiers slid, walked into walls, stopped and started). A soldier ordered
        // somewhere that stands still this long is ordered again at once (not after ReorderInterval); one that moves
        // but gets less than StuckDistance further in StuckTime is stuck (a wall, a desk, a friend) and goes elsewhere.
        private const float RestartAfter = 0.6f, StuckTime = 2f, StuckDistance = 0.4f, NavSearch = 2.5f, FloorStep = 1f;
        private float stillSince = -1f, progressAt;
        private Vector3 progressFrom;
        private bool ordered;
        private int patrolIndex, patrolStep = 1;
        // Walking in place in a fight (2026-12-08, the user: a helipad soldier walked on the spot): the template's own
        // fight states move the soldier there, so the order-based stuck check never saw it. Pushing into something for
        // StuckTime: it holds where it stands and fights from there for StuckHold seconds.
        private const float StuckHold = 4f;
        private float blockAt = -1f, holdUntil;
        private Vector3 blockFrom;
        private bool loggedBlocked;

        private FighterBrain brain;
        private BaseActor actor;
        private AISight sight;
        private AIListener listener;
        private bool engaged, sensesOn = true;
        private float nextThink;
        private float lastOrder = -10f;
        /// <summary>Guards this place (2026-11-30): never hunts, waits for the player to come; fights what it sees from there.</summary>
        public Vector3? Post;
        private const float PostReach = 1.5f;

        // Attack turns, shared by every level soldier in the scene.
        private static readonly List<VantageEnemyAggression> Turns = new List<VantageEnemyAggression>();
        private static int waitingCount;
        /// <summary>Soldiers holding an attack turn now (for the bot).</summary>
        public static int AttackersNow => Turns.Count;
        /// <summary>Soldiers that see the player but wait for a turn (for the bot).</summary>
        public static int WaitingNow => waitingCount;
        /// <summary>This soldier may fire (holds a turn, or turns are off).</summary>
        public bool HasTurn => Turns.Contains(this);
        /// <summary>Sees the player but holds fire until a turn comes free.</summary>
        public bool Waiting { get; private set; }
        private bool loggedHighAim;
        private const float LostSightRelease = 1.5f;
        private const float ChaseAfter = 2f;
        private float turnSince, turnAgainAt, lastSawPlayer = -10f;
        private AIFire fire;
        private CharacterMotor motor;

        private void Awake()
        {
            brain = GetComponent<FighterBrain>();
            actor = GetComponent<BaseActor>();
            sight = GetComponent<AISight>();
            listener = GetComponent<AIListener>();
            fire = GetComponent<AIFire>();
            motor = GetComponent<CharacterMotor>();
            setSenses(false);   // until the first decision: the template's sight would lock on in the first frame

            // Guard the spawn room instead of wandering ("searchAround" is the template's default).
            var start = brain.Start;
            start.Mode = AIStartMode.idle;
            brain.Start = start;

            brain.AvoidDistance = 1.2f;
            brain.DistanceToGoToCoverFromStandOrCircle = 3f;
            brain.ImmediateThreatReaction = true;
            brain.AttackAggressors = true;
            var retreat = brain.Retreat;
            retreat.Health = 0f;
            brain.Retreat = retreat;

            // The template's soldiers throw grenades: at this range they all ran from their own (2026-11-30).
            var grenades = brain.Grenades;
            grenades.GrenadeCount = 0;
            brain.Grenades = grenades;

            var cover = GetComponent<AICover>();
            if (cover != null)
            {
                cover.MaxCoverDistance = CoverRange;
                cover.AvoidDistance = 1.5f;
            }
        }

        private void OnDisable()
        {
            releaseTurn();
            setWaiting(false);
        }

        private void Update()
        {
            if (actor == null) return;
            if (!actor.IsAlive) { releaseTurn(); return; }
            // A soldier waiting for its turn holds its aim (the pose firing soldiers have), standing still and never
            // through a reload (2026-11-25: aiming through the reload it was told to do bent the body back, and the
            // pistol idle pose without aiming tilted the Low Poly body up: L2's waiting pistol soldiers stared at the
            // ceiling either way).
            if (Waiting && motor != null && !motor.IsMoving && !motor.IsReloading) motor.InputAim();
            if (Time.time < nextThink)
                return;
            nextThink = Time.time + ThinkInterval;

            var player = VantageEvents.ActivePlayer();
            if (player == null)
                return;

            // Diagnostic (2026-11-25, also downwards and by angle since 2026-11-30): a soldier on the player's floor aiming
            // steeply up or down, once each.
            if (!loggedHighAim && motor != null)
            {
                var eye = VantagePhysics.Eye(actor);
                var aim = motor.AimTarget - eye;
                var flat = new Vector2(aim.x, aim.z).magnitude;
                var sameFloor = Mathf.Abs(player.transform.position.y - transform.position.y) < FloorStep;
                if (sameFloor && Mathf.Abs(aim.y) > Mathf.Max(0.8f, flat * 0.6f) && (player.transform.position - transform.position).sqrMagnitude > 9f)
                {
                    loggedHighAim = true;
                    Debug.Log($"[Vantage] {name} aims {(aim.y > 0f ? "high" : "low")} ({brain.State}): target {motor.AimTarget:F1}, eye {eye:F1}, threat {(brain.Threat != null ? brain.Threat.name : "none")} at {brain.LastKnownThreatPosition:F1}, waiting {Waiting}, aiming {motor.IsAiming}, moving {motor.IsMoving}.");
                }
            }

            var levels = VantageTowerLevels.Instance;
            if (!engaged && brain.Threat != null) wake();   // the template found a fight on its own (a friend was hit)
            var quiet = !engaged && (VantageCinematic.Active || (levels != null && !levels.PlayerOnCurrentLevel && !Alerted));
            setSenses(!quiet);
            if (quiet)
            {
                releaseTurn();
                setWaiting(false);
                return;
            }

            var sees = canSee(player);
            if (sees) lastSawPlayer = Time.time;
            else if (Time.time - lastSawPlayer > LostSightRelease) { releaseTurn(); setWaiting(false); }
            if (Post.HasValue)
                guard(sees ? player : null);
            else if (sees)
                attack(player);
            // A soldier that has fought comes after a player it lost (2026-11-30): the template's own search walked it around
            // the covers instead, so soldiers didn't really fight.
            else if (levels != null && levels.PlayerOnCurrentLevel && (Alerted || Seeking || levels.Hunting || (engaged && Time.time - lastSawPlayer > ChaseAfter)))
                hunt(player);
            else if (PatrolPoints != null && PatrolPoints.Count > 1)
                patrol();
            // The player is gone (another floor): hold here instead of the template's search (2026-11-30).
            else if ((brain.State == FighterState.search || brain.State == FighterState.investigate) && Time.time - lastSawPlayer > ChaseAfter)
                brain.SetIdleAlertedState();
        }

        /// <summary>
        /// Holds its place (2026-12-01, the user: too many pushed): fires at what it sees from there. In the template's
        /// other fight states it assaults and circles, so it came after the player as soon as it saw them, or when a
        /// friend did; "maintain position" ignores both.
        /// </summary>
        private void guard(BaseActor seen)
        {
            if (seen != null)
            {
                updateTurn();
                if (brain.Threat != seen || !brain.CanSeeTheThreat)
                {
                    if (!engaged) wake();
                    brain.ToAttack(seen);   // leaves the hold: taken up again below
                }
            }
            var state = brain.State;
            if (state == FighterState.maintainPosition)
            {
                brain.Message("ToStopCrouching");   // the template crouches there
                var to = Post.Value - transform.position;
                to.y = 0;
                if (to.sqrMagnitude > PostReach * PostReach && Time.time - lastOrder > ReorderInterval) hold();
            }
            else if (state != FighterState.none && state != FighterState.idle && state != FighterState.idleButAlerted || seen != null)
                hold();
        }

        private void hold()
        {
            lastOrder = Time.time;
            brain.ToHoldPosition(onNavMesh(Post.Value));
        }

        /// <summary>Walks the route back and forth; the next point is ordered on arrival or every few seconds.</summary>
        private void patrol()
        {
            var to = PatrolPoints[patrolIndex] - transform.position;
            to.y = 0;
            var arrived = to.sqrMagnitude < PatrolReach * PatrolReach;
            if (arrived)
            {
                if (patrolIndex + patrolStep < 0 || patrolIndex + patrolStep >= PatrolPoints.Count) patrolStep = -patrolStep;
                patrolIndex += patrolStep;
            }
            if (!arrived && stuck())
            {
                // Can't get there (a wall, a desk, a friend in the way): on to the next point instead of pushing.
                if (patrolIndex + patrolStep < 0 || patrolIndex + patrolStep >= PatrolPoints.Count) patrolStep = -patrolStep;
                patrolIndex += patrolStep;
                arrived = true;
            }
            if (!arrived && !standingStill() && Time.time - lastOrder < ReorderInterval)
                return;
            // Broadcast like the template's brains do: AIMovement walks; FighterBrain.ToWalkTo alone only records it.
            order("ToWalkTo", onNavMesh(PatrolPoints[patrolIndex]));
        }

        /// <summary>Shot: awake for good (the template's brain turns to the attacker itself).</summary>
        private void OnHit(Hit hit)
        {
            if (!enabled) return;   // SendMessage reaches disabled scripts too (the intro's deserter)
            if (!engaged) wake();
            setSenses(true);
        }

        private static float nextBark;

        /// <summary>Awake for good, with a bark ("Contact!") unless another soldier just barked.</summary>
        private void wake()
        {
            engaged = true;
            if (Time.time < nextBark) return;
            nextBark = Time.time + VantageAudio.Tuning.BarkGap;
            VantageAudio.Play(VantageSounds.VoContact, VantagePhysics.Eye(actor));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void clearOnPlay()
        {
            nextBark = 0f;
            Turns.Clear();
            waitingCount = 0;
        }

        /// <summary>
        /// Takes or keeps an attack turn and lets the gun fire only with one. Without a turn the template's AIFire is
        /// switched off (it fires by itself whenever the brain says "open fire"), the soldier holds its aim on the player.
        /// </summary>
        private void updateTurn()
        {
            var levels = VantageTowerLevels.Instance;
            var slots = levels != null ? levels.AttackSlots : 0;
            var turn = levels != null ? levels.AttackTurn : 5f;
            if (slots <= 0) { setWaiting(false); return; }
            Turns.RemoveAll(t => t == null || t.actor == null || !t.actor.IsAlive);
            if (HasTurn && waitingCount > 0 && Time.time - turnSince > turn)
            {
                releaseTurn();
                turnAgainAt = Time.time + turn * 0.5f;   // let the waiting ones go first
            }
            if (!HasTurn && Turns.Count < slots && Time.time >= turnAgainAt)
            {
                Turns.Add(this);
                turnSince = Time.time;
            }
            setWaiting(!HasTurn);
        }

        private void releaseTurn()
        {
            Turns.Remove(this);
            if (!actor || !actor.IsAlive) setWaiting(false);
        }

        private void setWaiting(bool waiting)
        {
            if (fire != null && fire.enabled == waiting)
            {
                fire.enabled = !waiting;
            }
            if (waiting == Waiting) return;
            Waiting = waiting;
            waitingCount += waiting ? 1 : -1;
        }

        /// <summary>The template's own sight and hearing, which lock on without asking this component.</summary>
        private void setSenses(bool on)
        {
            if (on == sensesOn) return;
            sensesOn = on;
            if (sight != null) sight.enabled = on;
            if (listener != null) listener.enabled = on;
        }

        private bool canSee(BaseActor player)
        {
            var to = player.transform.position - transform.position;
            if (Mathf.Abs(to.y) > FloorTolerance || to.sqrMagnitude > EngageRange * EngageRange)
                return false;
            var eye = VantagePhysics.Eye(actor);
            // The head counts too, as for the template's own sight and fire (2026-11-30): with only the chest, a desk between
            // them left the template "seeing" the player and this component not, and the soldier just stood there.
            return clearLine(eye, VantagePhysics.AimPoint(player), player) || clearLine(eye, VantagePhysics.Eye(player), player);
        }

        /// <summary>Nothing but people between the two points (a friend in the way doesn't hide the player).</summary>
        private static bool clearLine(Vector3 from, Vector3 to, BaseActor player)
        {
            for (int i = 0; i < 4; i++)
            {
                if (!Physics.Linecast(from, to, out var hit, VantagePhysics.Sight, QueryTriggerInteraction.Ignore)) return true;
                var seen = hit.collider.GetComponentInParent<BaseActor>();
                if (seen == null) return false;
                if (seen == player) return true;
                from = hit.point + (to - from).normalized * 0.6f;   // through this one
                if ((to - from).sqrMagnitude < 0.4f) return true;
            }
            return false;
        }

        /// <summary>Lock on and fire. Re-issued only when the brain lost the player or every few seconds.</summary>
        private void attack(BaseActor player)
        {
            updateTurn();
            if (Time.time < holdUntil) return;   // was stuck: the brain keeps the hold, it fires from here
            if (blockedInFight())
            {
                if (!loggedBlocked)
                {
                    loggedBlocked = true;
                    Debug.Log($"[Vantage] {name} walked in place at {transform.position:F1} ({brain.State}): something blocks it; it holds and fights from there.");
                }
                holdUntil = Time.time + StuckHold;
                lastOrder = Time.time;
                if (!this.engaged) wake();
                brain.ToHoldPosition(onNavMesh(transform.position));
                return;
            }
            var engaged = brain.Threat == player && brain.CanSeeTheThreat;
            if (engaged && Time.time - lastOrder < ReorderInterval)
                return;
            lastOrder = Time.time;
            ordered = false;   // the template's fight states move it now
            if (!this.engaged) wake();
            brain.ToAttack(player);
            brain.ToOpenFire();
        }

        /// <summary>
        /// Path to the player's current position; refreshed every few seconds as the player moves. The brain is set
        /// to alerted first: its own fight states (circling, cover) would keep it near the last place it saw the player.
        /// </summary>
        private void hunt(BaseActor player)
        {
            var target = onNavMesh(player.transform.position);
            var isStuck = stuck();
            if (isStuck)
            {
                // Blocked: try a reachable point a few metres around the player instead of the same wall.
                var side = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * 3f;
                target = onNavMesh(player.transform.position + side);
            }
            if (!isStuck && !standingStill() && Time.time - lastOrder < ReorderInterval)
                return;
            var state = brain.State;
            if (state != FighterState.idleButAlerted && state != FighterState.process)
                brain.SetIdleAlertedState();
            order("ToRunTo", target);
        }

        /// <summary>Orders a walk or run (broadcast: AIMovement acts on it) and starts watching its progress.</summary>
        private void order(string move, Vector3 to)
        {
            lastOrder = Time.time;
            brain.Message(move, to);
            brain.Message("ToFaceWalkDirection");
            ordered = true;
            stillSince = -1f;
            progressAt = Time.time;
            progressFrom = transform.position;
        }

        /// <summary>
        /// The point on the NavMesh nearest to 'p' at this soldier's floor (the player on a crate, a stair or a desk
        /// isn't on it: a path there ended short, against a wall, and AIMovement gave up a target 1 m above or below).
        /// </summary>
        /// Only ever on this floor (2026-11-25): with the player on a stair flight (kept off the soldiers' NavMesh) the old
        /// fallback took the nearest NavMesh at all, the top of the flight one floor up, and soldiers stood under it
        /// aiming at the ceiling. Searched at the soldier's height, wider each try; nothing on this floor: stay put.
        private Vector3 onNavMesh(Vector3 p)
        {
            var floor = transform.position.y;
            var at = new Vector3(p.x, floor, p.z);
            for (float radius = NavSearch; radius <= NavSearch * 4f; radius *= 2f)
                if (NavMesh.SamplePosition(at, out var hit, radius, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - floor) < FloorStep)
                    return hit.position;
            return transform.position;
        }

        /// <summary>Ordered to move but has stood still for RestartAfter: AIMovement dropped the order, give a new one.</summary>
        private bool standingStill()
        {
            if (!ordered || motor == null) return false;
            if (motor.IsMoving) { stillSince = -1f; return false; }
            if (stillSince < 0f) stillSince = Time.time;
            return Time.time - stillSince >= RestartAfter;
        }

        /// <summary>Moving in a fight (any order, the template's included) but less than StuckDistance further in StuckTime.</summary>
        private bool blockedInFight()
        {
            if (motor == null || !motor.IsMoving) { blockAt = -1f; return false; }
            if (blockAt < 0f) { blockAt = Time.time; blockFrom = transform.position; return false; }
            if (Time.time - blockAt < StuckTime) return false;
            var moved = transform.position - blockFrom; moved.y = 0;
            blockAt = Time.time; blockFrom = transform.position;
            return moved.sqrMagnitude < StuckDistance * StuckDistance;
        }

        /// <summary>Moving, but less than StuckDistance further in StuckTime: walking into something.</summary>
        private bool stuck()
        {
            if (!ordered || motor == null || !motor.IsMoving) return false;
            if (Time.time - progressAt < StuckTime) return false;
            var moved = transform.position - progressFrom; moved.y = 0;
            progressAt = Time.time;
            progressFrom = transform.position;
            return moved.sqrMagnitude < StuckDistance * StuckDistance;
        }
    }
}
