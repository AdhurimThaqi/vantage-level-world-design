using CoverShooter;
using UnityEngine;
using UnityEngine.AI;

namespace Vantage
{
    /// <summary>
    /// The tower's automated defence. One prefab, two behaviours (concept doc):
    /// Mobile = hovering drone that strafes around the player, otherwise a fixed turret that only turns.
    /// Uses Cover Shooter's Hit / CharacterHealth so every weapon in the project can damage it,
    /// and damages whichever player view (first or third person) is active.
    /// </summary>
    [RequireComponent(typeof(CharacterHealth))]
    public class VantageDrone : MonoBehaviour, IVantageEnemy
    {
        [Header("Behaviour")]
        public bool Mobile = true;
        public float DetectRange = 16f;
        [Tooltip("Once alerted it keeps hunting up to this range.")]
        public float ChaseRange = 30f;
        public float PreferredDistance = 9f;
        public float Speed = 3.5f;
        public float HoverHeight = 2.2f;
        [Tooltip("How far it wanders from its post while idle.")]
        public float PatrolRadius = 3f;

        [Header("Weapon")]
        public float Damage = 8f;
        public float FireInterval = 1.1f;
        [Tooltip("Seconds the eye glows before each shot, so the player can react.")]
        public float WindUp = 0.35f;
        [Range(0, 1)] public float Accuracy = 0.55f;
        public float Range = 35f;

        [Header("Parts")]
        public Transform Head;
        public Transform Muzzle;
        public Transform[] Rotors;
        [Tooltip("Barrels that kick back along the aim on each shot (turret model).")]
        public Transform[] Recoil;
        public float RecoilDistance = 0.08f;
        public Renderer Eye;
        public Light EyeLight;
        public LineRenderer Tracer;
        public GameObject MuzzleFlash;
        public GameObject HitEffect;
        public GameObject DeathExplosion;
        public AudioClip FireSound;
        public AudioClip DeathSound;

        public bool IsDead { get; private set; }

        /// <summary>
        /// Every drone and turret in the scene, so ambience can react to them being alive.
        /// </summary>
        public static readonly System.Collections.Generic.List<VantageDrone> All = new System.Collections.Generic.List<VantageDrone>();

        /// <summary>
        /// Is a living drone or turret within the given horizontal distance of a point, on roughly the same floor?
        /// </summary>
        public static bool AnyAliveNear(Vector3 point, float distance, float maxHeightDifference)
        {
            foreach (var drone in All)
            {
                if (drone == null || drone.IsDead)
                    continue;
                var offset = drone.transform.position - point;
                if (Mathf.Abs(offset.y) > maxHeightDifference)
                    continue;
                offset.y = 0;
                if (offset.sqrMagnitude <= distance * distance)
                    return true;
            }
            return false;
        }

        private CharacterHealth health;
        private Vector3 home;
        private Vector3 patrolTarget;
        private BaseActor target;
        private Vector3 lastKnown;
        private bool alerted;
        private float nextShot;
        private float windUpStart = -1f;
        private float strafeSign = 1f;
        private float nextStrafeFlip;
        private float tracerOff;
        private Color eyeIdle = new Color(1f, 0.25f, 0.1f);
        private Material eyeMaterial;
        private float shownCharge = -1f;
        private static readonly RaycastHit[] hits = new RaycastHit[16];
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private bool engaging;
        public bool Engaging => !IsDead && engaging;

        private void Awake()
        {
            health = GetComponent<CharacterHealth>();
            home = transform.position;
            patrolTarget = home;
            nextShot = Time.time + Random.Range(0.5f, FireInterval);
            if (Tracer != null)
                Tracer.enabled = false;
            // One material instance per drone, made once (Renderer.material copies on first access).
            if (Eye != null && Eye.material.HasProperty(EmissionColor))
                eyeMaterial = Eye.material;
            if (Recoil != null)
            {
                recoilRest = new Vector3[Recoil.Length];
                for (int i = 0; i < Recoil.Length; i++)
                    if (Recoil[i] != null) recoilRest[i] = Recoil[i].localPosition;
            }
        }

        private Vector3[] recoilRest;
        private float recoil;

        /// <summary>Barrels back by RecoilDistance at a shot, easing forward again over ~0.15 s.</summary>
        private void applyRecoil()
        {
            if (recoilRest == null || recoil <= 0f)
                return;
            recoil = Mathf.Max(0f, recoil - Time.deltaTime / 0.15f);
            var back = -(Head != null ? Head : transform).forward * (RecoilDistance * recoil * recoil);
            for (int i = 0; i < Recoil.Length; i++)
                if (Recoil[i] != null)
                    Recoil[i].localPosition = recoilRest[i] + Recoil[i].parent.InverseTransformVector(back);
        }

        private void Start()
        {
            // The produced hum (when the bank has it) replaces the synthesised one. Turrets don't hum (2026-11-16: they
            // played the drone's hum too).
            var synth = GetComponentInChildren<VantageProceduralAudio>();
            if (!Mobile)
            {
                if (synth != null) synth.gameObject.SetActive(false);
                return;
            }
            hum = VantageAudio.PlayLoop(VantageSounds.DroneHum, transform);
            if (hum != null && synth != null) synth.gameObject.SetActive(false);
        }

        private AudioSource hum;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            if (IsDead)
                return;

            if (health.Health <= 0)
            {
                die();
                return;
            }

            spinRotors();
            applyRecoil();
            if (Tracer != null && Tracer.enabled && Time.time > tracerOff)
                Tracer.enabled = false;

            // The whole decision: in sight → attack and hold position; lost → follow to where it was last seen;
            // last enemies of the level → come to the player; otherwise guard the post.
            target = VantageEvents.ActivePlayer();
            var canSee = target != null && inSightRange(target) && canSeeTarget(out _);
            engaging = canSee;
            if (canSee)
            {
                alerted = true;
                lastKnown = aimPoint(target);
            }

            if (Mobile)
                move(canSee);

            aim(canSee);
            shoot(canSee);
        }

        #region Senses

        private bool inSightRange(BaseActor target)
        {
            var range = alerted ? ChaseRange : DetectRange;
            return (target.transform.position - transform.position).sqrMagnitude <= range * range;
        }

        private bool canSeeTarget(out Vector3 point)
        {
            point = aimPoint(target);
            var origin = Muzzle != null ? Muzzle.position : transform.position;
            var direction = point - origin;
            var count = Physics.RaycastNonAlloc(origin, direction.normalized, hits, direction.magnitude + 0.5f, VantagePhysics.Sight, QueryTriggerInteraction.Ignore);

            var closest = float.MaxValue;
            Transform first = null;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform) || hits[i].distance >= closest)
                    continue;
                closest = hits[i].distance;
                first = hits[i].collider.transform;
            }

            return first != null && first.IsChildOf(target.transform);
        }

        private static Vector3 aimPoint(BaseActor actor) => VantagePhysics.AimPoint(actor);

        #endregion

        #region Movement

        private void move(bool canSee)
        {
            var levels = VantageTowerLevels.Instance;
            Vector3 step;
            if (canSee)
                step = towards(combatPosition(), Speed);                          // attack: hold distance, strafe
            else if (target != null && levels != null && levels.Hunting)
                step = alongPath(target.transform.position, Speed);              // last enemies come to the player
            else if (alerted)
                step = followLastKnown();                                         // lost sight: go where it was seen
            else
                step = guard();

            transform.position += avoid(step);
            // Gentle bob so it never looks parked.
            transform.position += Vector3.up * Mathf.Sin(Time.time * 2.1f + GetInstanceID()) * 0.002f;
        }

        /// <summary>In sight: keep the preferred distance, circle sideways, stay a little above the player's eyes.</summary>
        private Vector3 combatPosition()
        {
            var targetPos = aimPoint(target);
            var away = transform.position - targetPos;
            away.y = 0;
            if (away.sqrMagnitude < 0.01f)
                away = transform.forward;
            away.Normalize();

            if (Time.time > nextStrafeFlip)
            {
                strafeSign = Random.value < 0.5f ? -1f : 1f;
                nextStrafeFlip = Time.time + Random.Range(1.5f, 3.5f);
            }
            var position = targetPos + away * PreferredDistance + Vector3.Cross(Vector3.up, away) * strafeSign * 2.5f;
            position.y = targetPos.y + HoverHeight * 0.6f;
            return position;
        }

        private Vector3 followLastKnown()
        {
            var step = alongPath(lastKnown, Speed);
            var flat = lastKnown - transform.position;
            flat.y = 0;
            if (flat.sqrMagnitude < 2.25f)
                alerted = false; // reached the spot and the player is gone: back to the post
            return step;
        }

        /// <summary>Idle: drift around the post; if chasing took it far away, fly back along the NavMesh.</summary>
        private Vector3 guard()
        {
            if ((transform.position - home).sqrMagnitude > PatrolRadius * PatrolRadius * 4f)
                return alongPath(home, Speed * 0.6f);
            if ((transform.position - patrolTarget).sqrMagnitude < 0.25f)
                patrolTarget = home + new Vector3(Random.Range(-PatrolRadius, PatrolRadius), Random.Range(-0.4f, 0.4f), Random.Range(-PatrolRadius, PatrolRadius));
            return towards(patrolTarget, Speed * 0.4f);
        }

        private Vector3 towards(Vector3 point, float speed) => Vector3.ClampMagnitude(point - transform.position, speed * Time.deltaTime);

        // ---- path following: the NavMesh path the soldiers walk, flown at PathHeight above its corners ----

        [Tooltip("Height above the walkable floor while following a path (low enough to pass under door frames).")]
        public float PathHeight = 1.5f;
        private const float RepathInterval = 0.5f;
        private NavMeshPath path;
        private readonly Vector3[] corners = new Vector3[24];
        private int cornerCount, corner;
        private float nextRepath;
        private Vector3 pathGoal;

        private Vector3 alongPath(Vector3 goal, float speed)
        {
            if (Time.time >= nextRepath || (goal - pathGoal).sqrMagnitude > 4f)
                repath(goal);
            if (cornerCount == 0)
                return towards(goal + Vector3.up * PathHeight, speed); // no path (off the NavMesh): fly straight

            while (corner < cornerCount - 1 && (corners[corner] + Vector3.up * PathHeight - transform.position).sqrMagnitude < 0.36f)
                corner++;
            return towards(corners[corner] + Vector3.up * PathHeight, speed);
        }

        private void repath(Vector3 goal)
        {
            nextRepath = Time.time + RepathInterval;
            pathGoal = goal;
            cornerCount = 0;
            path ??= new NavMeshPath();
            if (NavMesh.SamplePosition(transform.position + Vector3.down * PathHeight, out var from, 2.5f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(goal, out var to, 2.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
                cornerCount = path.GetCornersNonAlloc(corners);
            corner = Mathf.Min(1, Mathf.Max(0, cornerCount - 1)); // corner 0 is where the drone already is
        }

        /// <summary>
        /// Slide along walls instead of flying through them.
        /// </summary>
        private Vector3 avoid(Vector3 step)
        {
            var distance = step.magnitude;
            if (distance < 0.0001f)
                return step;

            if (Physics.SphereCast(transform.position, 0.5f, step / distance, out var hit, distance + 0.3f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore))
            {
                step = Vector3.ProjectOnPlane(step, hit.normal);
                if (Physics.SphereCast(transform.position, 0.5f, step.normalized, out _, step.magnitude + 0.3f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore))
                    return Vector3.zero;
            }

            return step;
        }

        private void spinRotors()
        {
            if (Rotors == null)
                return;
            foreach (var rotor in Rotors)
                if (rotor != null)
                    rotor.Rotate(0, 1800f * Time.deltaTime, 0, Space.Self);
        }

        #endregion

        #region Combat

        private void aim(bool canSee)
        {
            var head = Head != null ? Head : transform;
            Vector3 look;

            if (alerted && target != null)
                look = (canSee ? aimPoint(target) : lastKnown) - head.position;
            else
                look = Mobile ? transform.forward : Quaternion.Euler(0, Time.time * 20f, 0) * Vector3.forward;

            if (look.sqrMagnitude < 0.001f)
                return;

            var turn = Mobile ? 6f : 4f;
            head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(look), Time.deltaTime * turn);

            if (Mobile && head != transform)
            {
                var flat = new Vector3(look.x, 0, look.z);
                if (flat.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 4f);
            }
        }

        private void shoot(bool canSee)
        {
            if (!canSee || Vector3.Distance(transform.position, target.transform.position) > Range)
            {
                windUpStart = -1f;
                setEye(0f);
                return;
            }

            if (Time.time < nextShot)
                return;

            if (windUpStart < 0)
                windUpStart = Time.time;

            var charge = (Time.time - windUpStart) / Mathf.Max(0.01f, WindUp);
            setEye(charge);
            if (charge < 1f)
                return;

            windUpStart = -1f;
            nextShot = Time.time + FireInterval * Random.Range(0.85f, 1.15f);
            fire();
        }

        private void fire()
        {
            var origin = Muzzle != null ? Muzzle.position : transform.position;
            var point = aimPoint(this.target);
            var distance = Vector3.Distance(origin, point);

            // Accuracy drops with distance; a miss goes past the player's head.
            var chance = Accuracy * Mathf.Clamp01(1.3f - distance / Range);
            var hit = Random.value < chance;
            var target = hit ? point : point + Random.onUnitSphere * Random.Range(0.6f, 1.4f);
            var direction = (target - origin).normalized;
            var end = origin + direction * Range;

            if (Physics.Raycast(origin, direction, out var rayHit, Range, VantagePhysics.Sight, QueryTriggerInteraction.Ignore))
            {
                end = rayHit.point;
                if (!rayHit.collider.transform.IsChildOf(transform))
                {
                    var info = new Hit(rayHit.point, -direction, Damage, gameObject, rayHit.collider.gameObject, HitType.Pistol, 0);
                    rayHit.collider.SendMessage("OnHit", info, SendMessageOptions.DontRequireReceiver);

                    if (HitEffect != null && CharacterHealth.Get(rayHit.collider.gameObject) == null)
                        Destroy(Instantiate(HitEffect, rayHit.point, Quaternion.LookRotation(rayHit.normal)), 3f);
                }
            }

            if (Tracer != null)
            {
                Tracer.enabled = true;
                Tracer.SetPosition(0, origin);
                Tracer.SetPosition(1, end);
                tracerOff = Time.time + 0.06f;
            }

            recoil = 1f;
            if (MuzzleFlash != null && Muzzle != null)
                Destroy(Instantiate(MuzzleFlash, Muzzle.position, Muzzle.rotation, Muzzle), 1.5f);

            fireSound();
        }

        /// <summary>
        /// The shot's sound from the muzzle, through the sound bank (2026-11-16: the old path needed an AudioSource on the
        /// root, which the prefabs don't have, so drones and turrets fired silently). DRONE_Fire / TURRET_Fire; while
        /// empty, the robot's laser (ROBOT_Fire) pitched up for the small drone and down for the turret's cannon, and
        /// without that the prefab's FireSound.
        /// </summary>
        private void fireSound()
        {
            var name = Mobile ? VantageSounds.DroneFire : VantageSounds.TurretFire;
            var at = Muzzle != null ? Muzzle.position : transform.position;
            if (VantageAudio.Has(name)) { VantageAudio.Play(name, at); return; }
            var laser = VantageAudio.Clips(VantageSounds.RobotFire);
            var clip = laser != null && laser.Length > 0 ? laser[0] : FireSound;
            var source = VantageAudio.Play(name, at, clip);
            var pitch = Mobile ? VantageAudio.Tuning.DroneFirePitch : VantageAudio.Tuning.TurretFirePitch;
            if (source != null) source.pitch = Random.Range(pitch.x, pitch.y);
        }

        private void setEye(float charge)
        {
            charge = Mathf.Clamp01(charge);
            if (charge == shownCharge)
                return; // idle drones would otherwise rewrite the same colour every frame
            shownCharge = charge;
            var glow = Color.Lerp(eyeIdle, new Color(1f, 0.95f, 0.6f), charge);
            if (eyeMaterial != null)
                eyeMaterial.SetColor(EmissionColor, glow * (2f + charge * 6f));
            if (EyeLight != null)
            {
                EyeLight.color = glow;
                EyeLight.intensity = 1f + charge * 4f;
            }
        }

        /// <summary>
        /// Called by every Cover Shooter and Vantage weapon through SendMessage.
        /// </summary>
        public void OnHit(Hit hit)
        {
            if (IsDead)
                return;

            health.Deal(hit.Damage);

            if (HitEffect != null)
                Destroy(Instantiate(HitEffect, hit.Position, Quaternion.LookRotation(hit.Normal)), 3f);

            // Getting shot always gives the attacker away.
            if (hit.Attacker != null)
            {
                var attacker = hit.Attacker.GetComponentInParent<BaseActor>();
                if (attacker != null && attacker.Side != VantageTowerLevels.EnemySide)
                {
                    alerted = true;
                    lastKnown = aimPoint(attacker);
                }
            }

            if (health.Health <= 0)
                die();
        }

        private void die()
        {
            if (IsDead)
                return;

            IsDead = true;
            if (eyeMaterial != null)
                eyeMaterial.SetColor(EmissionColor, Color.black);
            if (EyeLight != null)
                EyeLight.enabled = false;
            if (Tracer != null)
                Tracer.enabled = false;

            var hum = GetComponentInChildren<VantageProceduralAudio>();
            if (hum != null)
                hum.GetComponent<AudioSource>().Stop();
            VantageAudio.Stop(this.hum, 0.3f);
            this.hum = null;

            if (DeathExplosion != null)
                Destroy(Instantiate(DeathExplosion, transform.position, Quaternion.identity), 5f);
            if (DeathSound != null)
                VantageAudio.PlayClip(DeathSound, transform.position, "SFX");

            VantageEvents.RaiseEnemyKilled(Mobile ? "Drone" : "Turret", transform.position);

            if (Mobile)
            {
                // Falls out of the air and tumbles.
                var body = GetComponent<Rigidbody>();
                if (body == null)
                    body = gameObject.AddComponent<Rigidbody>();
                body.isKinematic = false;
                body.useGravity = true;
                body.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
                Destroy(gameObject, 8f);
            }
        }

        #endregion

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, DetectRange);
        }
    }
}
