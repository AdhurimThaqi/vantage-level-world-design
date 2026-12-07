using CoverShooter;
using UnityEngine;
using UnityEngine.AI;

namespace Vantage
{
    /// <summary>
    /// The heavy robot of level 3 and, with IsBoss, the helipad boss. Slow and armoured: only the Armory rifle hurts
    /// it (pistol hits bounce off with "You need a better gun"). It walks towards the player once it has seen them,
    /// stops to fire telegraphed bursts (the eye charges first, as with the drones), and the boss adds a charge:
    /// a visible wind-up, then a dash at the player that hits hard on contact.
    /// The look is a model under "Model" (a placeholder, or a rigged model). A rigged model's Animator gets the
    /// walking speed ("Speed") and a "Die" trigger; with one, the death is its animation instead of the tip-over.
    /// </summary>
    [RequireComponent(typeof(CharacterHealth))]
    public class VantageHeavyRobot : MonoBehaviour, IVantageEnemy
    {
        [Header("Behaviour")]
        public bool IsBoss;
        public bool RifleOnly = true;
        public float MaxHealth = 600f;
        public float Speed = 1.6f;
        public float EngageRange = 25f;
        public float ThinkInterval = 0.2f;

        [Header("Weapon")]
        public float Damage = 9f;
        public int BurstShots = 3;
        public float BurstSpacing = 0.12f;
        [Tooltip("Seconds the eye charges before each burst.")]
        public float WindUp = 0.8f;
        public float FireInterval = 2.2f;
        [Range(0, 1)] public float Accuracy = 0.6f;
        public float Range = 35f;

        [Header("Boss charge")]
        public float ChargeInterval = 10f;
        public float ChargeWindUp = 1f;
        public float ChargeDistance = 8f;
        public float ChargeSpeed = 9f;
        public float ChargeDamage = 25f;

        [Header("Parts")]
        public Transform Model;
        [Tooltip("Optional: the model's Animator (float Speed, trigger Die).")]
        public Animator Animator;
        public Transform Muzzle;
        public Renderer Eye;
        public Light EyeLight;
        public LineRenderer Tracer;
        public GameObject MuzzleFlash;
        public GameObject HitEffect;
        public GameObject DeathExplosion;
        public AudioClip FireSound;
        public AudioClip DeathSound;

        public bool IsDead { get; private set; }
        public float Health => health != null ? health.Health : 0f;

        private CharacterHealth health;
        private NavMeshAgent agent;
        private BaseActor target;
        private bool alerted, canSee;
        private Vector3 lastKnown;
        private float nextThink, nextBurst, windUpStart = -1f, nextShotInBurst, tracerOff, nextMessage;
        private int shotsLeft;
        private float nextCharge, chargeWindUp = -1f, chargeLeft;
        private float neededClearance = -1f;
        private int explosionFrame = -1;

        [Tooltip("Share of a grenade's damage that gets through the armour (2026-11-25: grenades hurt the robots too).")]
        [Range(0f, 1f)] public float ExplosionDamage = 0.6f;

        [Header("Boss room (2026-11-25)")]
        [Tooltip("Boss only: extra room kept between the model and the NavMesh edge (walls, railings), on top of what its width needs.")]
        public float WallMargin = 0.3f;
        [Tooltip("Radius the NavMesh was baked with (the soldiers' body): its edges are already this far from walls.")]
        public float BakedAgentRadius = 0.3f;
        private Vector3 chargeDir;
        private bool chargeHit;
        private float diedAt = -1f;
        private Quaternion deathFrom;
        private Vector3 deathPos;
        private Material eyeMaterial;
        private float shownCharge = -1f;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int SpeedParam = Animator.StringToHash("Speed"), DieParam = Animator.StringToHash("Die");

        public bool Engaging => !IsDead && canSee;

        // The helicopter in the boss fight (VantageHelicopterSupport, 2026-11-16).
        private Transform distraction;
        private float distractedUntil;
        /// <summary>Turned to the helicopter: fires at it, not at the player, and doesn't charge.</summary>
        public bool Distracted => !IsDead && distraction != null && Time.time < distractedUntil;
        /// <summary>Damage taken from the helicopter so far (for the bot).</summary>
        public float SupportDamageTaken { get; private set; }
        /// <summary>Bursts fired at the helicopter (for the bot).</summary>
        public int ShotsAtDistraction { get; private set; }

        /// <summary>Turns the machine to something else for a while (the helicopter's pass): a window for the player.</summary>
        public void Distract(Transform by, float seconds)
        {
            if (IsDead || by == null) return;
            distraction = by;
            distractedUntil = Time.time + seconds;
            windUpStart = -1f;
            if (chargeWindUp >= 0) { chargeWindUp = -1f; setEye(0f); if (agent != null && agent.isOnNavMesh) agent.isStopped = false; }
        }

        /// <summary>
        /// Damage the armour doesn't stop (the helicopter's cannon), but never below <paramref name="floorFraction"/> of
        /// its health: the kill stays the player's. Returns the damage dealt.
        /// </summary>
        public float SupportDamage(float amount, float floorFraction, Vector3 at)
        {
            if (IsDead || health == null) return 0f;
            var dealt = Mathf.Min(amount, Mathf.Max(0f, health.Health - MaxHealth * Mathf.Clamp01(floorFraction)));
            if (dealt <= 0f) return 0f;
            health.Deal(dealt);
            SupportDamageTaken += dealt;
            if (Time.time >= nextHitSound)
            {
                nextHitSound = Time.time + VantageAudio.Tuning.RobotHitGap;
                VantageAudio.Play(VantageSounds.RobotHit, at);
            }
            if (HitEffect != null) Destroy(Instantiate(HitEffect, at, Quaternion.identity), 3f);
            return dealt;
        }

        private AudioSource servoLoop;

        /// <summary>The servo loop while it walks (the boss lower and slower).</summary>
        private void servo()
        {
            var moving = chargeLeft > 0 || (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f);
            if (moving && servoLoop == null)
            {
                servoLoop = VantageAudio.PlayLoop(VantageSounds.RobotServo, transform);
                if (servoLoop != null && IsBoss) servoLoop.pitch *= VantageAudio.Tuning.BossServoPitch;
            }
            else if (!moving && servoLoop != null) { VantageAudio.Stop(servoLoop, VantageAudio.Tuning.ServoFade); servoLoop = null; }
        }

        /// <summary>The robots in the scene (the L3 robot, the boss): read by the HUD's health bar (VantageBossBar).</summary>
        public static readonly System.Collections.Generic.List<VantageHeavyRobot> All = new System.Collections.Generic.List<VantageHeavyRobot>();
        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        private void Awake()
        {
            health = GetComponent<CharacterHealth>();
            health.MaxHealth = MaxHealth;
            health.Health = MaxHealth;
            agent = GetComponent<NavMeshAgent>();
            if (agent != null) { agent.speed = Speed; agent.stoppingDistance = 6f; }
            if (Eye != null && Eye.material.HasProperty(EmissionColor)) eyeMaterial = Eye.material;
            if (Tracer != null) Tracer.enabled = false;
            ForwardChildHits();
            nextBurst = Time.time + 1.5f;
            nextCharge = Time.time + ChargeInterval * 0.5f;
            setEye(0f);
        }

        /// <summary>Hits on any child collider (a replacement model's own colliders) reach OnHit on the robot.</summary>
        public void ForwardChildHits()
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.gameObject != gameObject && c.GetComponent<VantageHitForwarder>() == null)
                    c.gameObject.AddComponent<VantageHitForwarder>().Target = gameObject;
        }

        private void Update()
        {
            if (IsDead) { collapse(); return; }
            if (VantageCinematic.Active) { hold(); return; }
            if (held) resume();
            if (Tracer != null && Tracer.enabled && Time.time > tracerOff) Tracer.enabled = false;
            if (Animator != null) Animator.SetFloat(SpeedParam, chargeLeft > 0 ? ChargeSpeed : agent != null && agent.enabled ? agent.velocity.magnitude : 0f);

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + ThinkInterval;
                think();
                servo();
            }
            if (target == null) return;

            if (IsBoss && charge()) return;
            face(Distracted ? distraction.position : canSee ? target.transform.position : lastKnown);
            shoot();
        }

        private bool held;
        private float nextHitSound;

        /// <summary>A cutscene has the camera (the boss reveal): stand still, no shots, no charge; the eye is the cutscene's.</summary>
        private void hold()
        {
            if (held) return;
            held = true;
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
            if (Animator != null) Animator.SetFloat(SpeedParam, 0f);
            if (servoLoop != null) { VantageAudio.Stop(servoLoop, VantageAudio.Tuning.ServoFade); servoLoop = null; }
            shotsLeft = 0;
            windUpStart = -1f;
            chargeLeft = 0f;
            chargeWindUp = -1f;
        }

        /// <summary>Back from a cutscene: a moment before the first burst and the first charge.</summary>
        private void resume()
        {
            held = false;
            setEye(0f);
            nextBurst = Mathf.Max(nextBurst, Time.time + 1.5f);
            nextCharge = Mathf.Max(nextCharge, Time.time + ChargeInterval * 0.5f);
        }

        /// <summary>Alerted; the L3 robot powers up audibly the first time (ROBOT_Wake; the boss has its reveal).</summary>
        private void wake()
        {
            if (!alerted && !IsBoss) VantageAudio.Play(VantageSounds.RobotWake, Eye != null ? Eye.transform.position : transform.position);
            alerted = true;
        }

        /// <summary>The eye's glow, 0..1 (the boss reveal flares it when the machine roars).</summary>
        public void Glow(float amount) => setEye(amount);

        /// <summary>Looks for the player and decides where to walk (a few times a second).</summary>
        private void think()
        {
            var player = VantageEvents.ActivePlayer();
            target = player;
            if (player == null) { canSee = false; return; }
            var eye = Eye != null ? Eye.transform.position : transform.position + Vector3.up * 1.6f;
            var aim = VantagePhysics.AimPoint(player);
            var to = aim - eye;
            canSee = to.sqrMagnitude < EngageRange * EngageRange
                      && (!Physics.Linecast(eye, aim, out var hit, VantagePhysics.Sight, QueryTriggerInteraction.Ignore)
                          || hit.transform.IsChildOf(player.transform));
            if (canSee) { wake(); lastKnown = player.transform.position; }
            if (agent == null || !agent.isOnNavMesh || chargeLeft > 0) return;
            // Walks up to firing range of where the player was last seen; stands still while it has them in sight.
            agent.isStopped = !alerted || (canSee && to.magnitude < EngageRange * 0.6f);
            if (agent.isStopped) return;
            if (!IsBoss) { agent.SetDestination(lastKnown); return; }
            // The boss is much wider than its agent: it only goes where its whole body fits (2026-11-25: it followed
            // the player to the L3 exit and stood half inside the tower's wall).
            if (roomyPointToward(lastKnown, out var goal)) agent.SetDestination(goal);
            else agent.isStopped = true;
        }

        /// <summary>Boss: half its model's width beyond what the baked NavMesh edge already keeps from walls.</summary>
        private float wallClearance()
        {
            if (neededClearance >= 0f) return neededClearance;
            var root = Model != null ? Model : transform;
            var half = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                var e = r.bounds.max - transform.position; var f = transform.position - r.bounds.min;
                half = Mathf.Max(half, Mathf.Max(Mathf.Max(e.x, e.z), Mathf.Max(f.x, f.z)));
            }
            neededClearance = Mathf.Max(0f, half * 0.75f - BakedAgentRadius) + WallMargin;
            return neededClearance;
        }

        private bool fits(Vector3 at)
        {
            if (!NavMesh.SamplePosition(at, out var hit, 1f, NavMesh.AllAreas)) return false;
            return NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) && edge.distance >= wallClearance();
        }

        /// <summary>The roomy point nearest the target on the way from the boss to it (none: it holds where it is).</summary>
        private bool roomyPointToward(Vector3 target, out Vector3 goal)
        {
            goal = transform.position;
            var back = transform.position - target; back.y = 0;
            var distance = back.magnitude;
            if (distance < 0.01f) return false;
            back /= distance;
            for (float d = 0f; d < distance; d += 0.75f)
            {
                if (!NavMesh.SamplePosition(target + back * d, out var hit, 1f, NavMesh.AllAreas)) continue;
                if (!NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) || edge.distance < wallClearance()) continue;
                goal = hit.position;
                return true;
            }
            return false;
        }

        private void face(Vector3 point)
        {
            var flat = point - transform.position; flat.y = 0;
            if (flat.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 120f * Time.deltaTime);
        }

        /// <summary>Telegraphed burst: the eye charges for WindUp seconds, then BurstShots rounds.</summary>
        private void shoot()
        {
            if (shotsLeft > 0)
            {
                if (Time.time >= nextShotInBurst) { fire(); shotsLeft--; nextShotInBurst = Time.time + BurstSpacing; }
                if (shotsLeft == 0) setEye(0f);
                return;
            }
            if ((!canSee && !Distracted) || Time.time < nextBurst) { windUpStart = -1f; setEye(0f); return; }
            if (windUpStart < 0) { windUpStart = Time.time; VantageAudio.Play(VantageSounds.RobotTelegraph, transform.position); }
            var charge = (Time.time - windUpStart) / Mathf.Max(0.01f, WindUp);
            setEye(charge);
            if (charge < 1f) return;
            windUpStart = -1f;
            shotsLeft = BurstShots;
            if (Distracted) ShotsAtDistraction++;
            nextShotInBurst = Time.time;
            nextBurst = Time.time + FireInterval * Random.Range(0.85f, 1.15f);
        }

        private void fire()
        {
            var origin = Muzzle != null ? Muzzle.position : transform.position + Vector3.up * 1.4f;
            var point = Distracted ? distraction.position : VantagePhysics.AimPoint(this.target);
            var distance = Vector3.Distance(origin, point);
            var chance = Accuracy * Mathf.Clamp01(1.3f - distance / Range);
            var target = Random.value < chance ? point : point + Random.onUnitSphere * Random.Range(0.6f, 1.4f);
            var direction = (target - origin).normalized;
            var end = origin + direction * Range;
            if (Physics.Raycast(origin, direction, out var rayHit, Range, VantagePhysics.Sight, QueryTriggerInteraction.Ignore))
            {
                end = rayHit.point;
                if (!rayHit.collider.transform.IsChildOf(transform))
                {
                    var info = new Hit(rayHit.point, -direction, Damage, gameObject, rayHit.collider.gameObject, HitType.Rifle, 0);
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
            if (MuzzleFlash != null && Muzzle != null)
                Destroy(Instantiate(MuzzleFlash, Muzzle.position, Muzzle.rotation, Muzzle), 1.5f);
            // ROBOT_Fire (the prefab's FireSound until it has clips); the boss sounds heavier.
            var shot = VantageAudio.Play(VantageSounds.RobotFire, origin, FireSound);
            if (shot != null && IsBoss) shot.pitch *= VantageAudio.Tuning.BossShotPitch;
        }

        /// <summary>Boss only: wind-up (eye full red, standing still), then a dash at the player. True while charging.</summary>
        private bool charge()
        {
            if (chargeLeft > 0)
            {
                var step = ChargeSpeed * Time.deltaTime;
                chargeLeft -= step;
                var next = transform.position + chargeDir * step;
                if (IsBoss && !fits(next))
                {
                    // The wall ahead ends the charge here, before the model reaches it.
                    chargeLeft = 0f;
                    setEye(0f);
                    if (agent != null && agent.isOnNavMesh) agent.isStopped = false;
                    return true;
                }
                if (agent != null && agent.isOnNavMesh) agent.Move(chargeDir * step);
                else transform.position = next;
                var player = target;
                if (!chargeHit && player != null && Vector3.Distance(player.transform.position, transform.position) < 1.8f)
                {
                    chargeHit = true;
                    var health = CharacterHealth.Get(player.gameObject);
                    if (health != null) health.Deal(ChargeDamage);
                }
                if (chargeLeft <= 0) { setEye(0f); if (agent != null && agent.isOnNavMesh) agent.isStopped = false; }
                return true;
            }
            if (chargeWindUp >= 0)
            {
                setEye(1f);
                face(target.transform.position);
                if (Time.time - chargeWindUp < ChargeWindUp) return true;
                chargeWindUp = -1f;
                chargeDir = target.transform.position - transform.position; chargeDir.y = 0; chargeDir.Normalize();
                chargeLeft = ChargeDistance;
                chargeHit = false;
                nextCharge = Time.time + ChargeInterval;
                return true;
            }
            if (canSee && !Distracted && shotsLeft == 0 && Time.time >= nextCharge)
            {
                chargeWindUp = Time.time;
                windUpStart = -1f;
                if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
                VantageEvents.RaiseMessage("It's charging!");
                return true;
            }
            return false;
        }

        private void setEye(float charge)
        {
            charge = Mathf.Clamp01(charge);
            if (charge == shownCharge) return;
            shownCharge = charge;
            var glow = Color.Lerp(new Color(1f, 0.25f, 0.1f), IsBoss ? new Color(1f, 0.05f, 0.02f) : new Color(1f, 0.95f, 0.6f), charge);
            if (eyeMaterial != null) eyeMaterial.SetColor(EmissionColor, glow * (2f + charge * 6f));
            if (EyeLight != null) { EyeLight.color = glow; EyeLight.intensity = 1f + charge * 4f; }
        }

        /// <summary>Called by every weapon through SendMessage. Only rifle rounds get through the armour.</summary>
        public void OnHit(Hit hit)
        {
            if (IsDead) return;
            var attacker = hit.Attacker != null ? hit.Attacker.GetComponentInParent<BaseActor>() : null;
            // Stray rounds from the soldiers fighting beside it don't hurt it.
            if (attacker != null && attacker.Side == VantageTowerLevels.EnemySide) return;
            if (attacker != null)
            {
                wake();
                lastKnown = attacker.transform.position;
            }
            var explosion = hit.Type == HitType.Explosion;
            if (explosion)
            {
                // One explosion reaches every collider of the model: it counts once, through the armour at a share.
                if (Time.frameCount == explosionFrame) return;
                explosionFrame = Time.frameCount;
                hit.Damage *= ExplosionDamage;
            }
            if (RifleOnly && !explosion && pistolRound(hit, attacker))
            {
                VantageAudio.Play(VantageSounds.RobotDeflect, hit.Position);
                if (Time.time >= nextMessage)
                {
                    nextMessage = Time.time + 2f;
                    VantageEvents.RaiseMessage("You need a better gun");
                }
                return;
            }
            health.Deal(hit.Damage);
            if (Time.time >= nextHitSound)
            {
                nextHitSound = Time.time + VantageAudio.Tuning.RobotHitGap;   // the rifle fires fast: one armour clank per gap
                VantageAudio.Play(VantageSounds.RobotHit, hit.Position);
            }
            if (HitEffect != null) Destroy(Instantiate(HitEffect, hit.Position, Quaternion.LookRotation(hit.Normal)), 3f);
            if (health.Health <= 0) die();
        }

        /// <summary>
        /// A round the armour stops. A character's round is judged by the gun in its hand, not by the hit's type: the
        /// template rig's drum rifle is set up as a pistol-type gun (that picks its hold animation and IK), so all its
        /// rounds arrive as pistol hits and the robot said "better gun" to the best gun. Only the pistol bounces off.
        /// </summary>
        private static bool pistolRound(Hit hit, BaseActor attacker)
        {
            var motor = attacker != null ? attacker.GetComponent<CharacterMotor>() : null;
            if (motor != null && motor.IsEquipped && motor.Weapon.RightItem != null)
                return motor.Weapon.RightItem.name.StartsWith("Pistol");
            return hit.Type != HitType.Rifle && hit.Type != HitType.RifleMelee;
        }

        private void die()
        {
            IsDead = true;
            VantageAudio.Stop(servoLoop, VantageAudio.Tuning.ServoFade);
            servoLoop = null;
            setEye(0f);
            if (eyeMaterial != null) eyeMaterial.SetColor(EmissionColor, Color.black);
            if (EyeLight != null) EyeLight.enabled = false;
            if (Tracer != null) Tracer.enabled = false;
            if (agent != null) agent.enabled = false;
            // The wreck lies down but its body collider stood on as an invisible pillar (the boss's 3.4 m wide): walked through.
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (DeathExplosion != null) Destroy(Instantiate(DeathExplosion, transform.position + Vector3.up, Quaternion.identity), 5f);
            if (DeathSound != null) VantageAudio.PlayClip(DeathSound, transform.position, "SFX");
            diedAt = Time.time;
            deathFrom = transform.rotation;
            deathPos = transform.position;
            if (Animator != null) { Animator.SetFloat(SpeedParam, 0f); Animator.SetTrigger(DieParam); enabled = false; }
            VantageEvents.RaiseEnemyKilled(IsBoss ? "Boss" : "Heavy robot", transform.position);
        }

        /// <summary>Tips over and sinks a little over a second; the wreck stays.</summary>
        private void collapse()
        {
            var t = Mathf.Clamp01((Time.time - diedAt) / 1f);
            if (t >= 1f) enabled = false;
            transform.SetPositionAndRotation(deathPos + Vector3.down * (0.35f * t), deathFrom * Quaternion.Euler(70f * t * t, 0, 0));
        }
    }
}
