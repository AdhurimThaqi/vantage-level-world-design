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

        private FighterBrain brain;
        private BaseActor actor;
        private AISight sight;
        private AIListener listener;
        private bool engaged, sensesOn = true;
        private float nextThink;
        private float lastOrder = -10f;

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

            // Diagnostic (2026-11-25): a soldier aiming far above its head while the player isn't up there, once each.
            if (!loggedHighAim && motor != null)
            {
                var eye = VantagePhysics.Eye(actor);
                if (motor.AimTarget.y > eye.y + 2.5f && VantagePhysics.AimPoint(player).y < eye.y + 1f)
                {
                    loggedHighAim = true;
                    Debug.Log($"[Vantage] {name} aims high: target {motor.AimTarget:F1}, eye {eye:F1}, threat {(brain.Threat != null ? brain.Threat.name : "none")} at {brain.LastKnownThreatPosition:F1}, waiting {Waiting}, aiming {motor.IsAiming}, moving {motor.IsMoving}.");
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
            if (sees)
                attack(player);
            else if (levels != null && levels.PlayerOnCurrentLevel && (Alerted || levels.Hunting))
                hunt(player);
            else if (PatrolPoints != null && PatrolPoints.Count > 1)
                patrol();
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
            var target = VantagePhysics.AimPoint(player);
            return !Physics.Linecast(eye, target, out var hit, VantagePhysics.Sight, QueryTriggerInteraction.Ignore)
                   || hit.transform.IsChildOf(player.transform);
        }

        /// <summary>Lock on and fire. Re-issued only when the brain lost the player or every few seconds.</summary>
        private void attack(BaseActor player)
        {
            updateTurn();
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
