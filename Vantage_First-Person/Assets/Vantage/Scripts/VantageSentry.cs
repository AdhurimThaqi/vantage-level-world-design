using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// A sentry on the outside of the tower's top (spawned by VantageSentries). Decides four times a second:
    ///   dead                                  → remembered for the run (VantageSentries won't spawn it again);
    ///   player in the ring's warning/kill zone, in sight → stop, face the player, fire ring shots: warning shots
    ///                                           (misses that kick up dust near the feet) or, in the kill zone, hits;
    ///   player on the sentry's level, in sight within EngageRange → the template's own combat;
    ///   too far from the route                → walk back to it;
    ///   otherwise                             → patrol the route back and forth, scanning outward at each end.
    /// Ring shots are scripted (the template's guns don't reach 40–80 m downhill and can't miss on purpose): a red
    /// glint at the eye, then a tracer and a crack. The template's own sight and hearing are only on while the
    /// player is on the sentry's level, so the template brain never starts a fight with the player down below.
    /// Never hunts and never takes stairs.
    /// </summary>
    [RequireComponent(typeof(FighterBrain))]
    public class VantageSentry : MonoBehaviour
    {
        [Tooltip("Degrees the sentry turns either way from 'outward' while scanning at the end of its route.")]
        public float ScanAngle = 60f;
        [Tooltip("Seconds it stands and scans at each end of its route.")]
        public float EndPause = 3f;
        [Tooltip("Farther than this from its route it walks back.")]
        public float Leash = 6f;
        [Tooltip("The template's combat starts when the player is on the sentry's level and in sight within this range.")]
        public float EngageRange = 32f;
        public float ThinkInterval = 0.25f;
        [Header("Ring shots")]
        public float ShotInterval = 1.2f;
        public float ShotDamage = 25f;
        [Tooltip("Seconds the eye glints before a shot, so the player sees where it comes from.")]
        public float GlintTime = 0.35f;
        [Tooltip("Warning shots land this far from the player (min, max metres).")]
        public Vector2 MissRadius = new Vector2(1f, 3f);
        [Header("Sounds (empty: synthesized)")]
        public AudioClip WarningCall;
        public AudioClip RadioLoop;
        public AudioClip ShotCrack;

        public bool IsDead => motor != null && !motor.IsAlive;
        /// <summary>Warning shots fired so far (for the autoplay bot).</summary>
        public int WarningShots { get; private set; }
        /// <summary>Ring shots that hit the player so far.</summary>
        public int Hits { get; private set; }

        private const float PatrolReach = 1.2f;
        private const float ReorderInterval = 3f;
        private static bool warnedThisScene;

        private VantageSentries.Route route;
        private CharacterMotor motor;
        private FighterBrain brain;
        private AISight sight;
        private AIListener listener;
        private Material tracerMaterial;
        private LineRenderer tracer;
        private Light glint;
        private ParticleSystem dust;
        private AudioSource voice, radio;
        private readonly RaycastHit[] hits = new RaycastHit[8];

        private int index, step = 1;
        private float nextThink, lastOrder = -10f, pauseUntil = -1f, nextShot, tracerUntil, scriptedUntil = -1f;
        private Vector3 scriptedAim;
        private bool remembered, inCombat, firing;

        /// <summary>Distance on the ground to the route's polyline.</summary>
        public float DistanceFromRoute => route == null ? 0f : distanceToRoute(transform.position, out _);

        public void Init(VantageSentries.Route route, Material tracerMaterial = null)
        {
            this.route = route;
            this.tracerMaterial = tracerMaterial;
            motor = GetComponent<CharacterMotor>();
            brain = GetComponent<FighterBrain>();
            sight = GetComponent<AISight>();
            listener = GetComponent<AIListener>();

            // Same tuning as the level soldiers (VantageEnemyAggression): guard, never retreat, no cover.
            var start = brain.Start;
            start.Mode = AIStartMode.idle;
            brain.Start = start;
            brain.AvoidDistance = 1.2f;
            brain.ImmediateThreatReaction = true;
            brain.AttackAggressors = true;
            var retreat = brain.Retreat;
            retreat.Health = 0f;
            brain.Retreat = retreat;
            var cover = GetComponent<AICover>();
            if (cover != null) cover.MaxCoverDistance = 0f;
            setTemplateSenses(false);
            buildEffects();
        }

        private void Update()
        {
            if (tracer != null && tracer.enabled && Time.time > tracerUntil) tracer.enabled = false;
            if (route == null || Time.time < nextThink) return;
            nextThink = Time.time + ThinkInterval;

            if (IsDead) { die(); return; }

            // The intro has it: stand and aim where it says.
            if (Time.time < scriptedUntil)
            {
                stopFiring();
                brain.Message("ToStopMoving");
                brain.Message("ToTurnAt", scriptedAim);
                brain.Message("ToAimAt", scriptedAim);
                return;
            }

            var player = VantageEvents.ActivePlayer();
            var ring = VantageBoundary.Instance;
            var levels = VantageTowerLevels.Instance;
            var sees = player != null && player.IsAlive && canSee(player);

            // The player on the sentry's level: the template's combat (its own eyes and ears on).
            // Not while the level below the finale is still being fought (2026-11-25): the slab sentry shot the player in
            // the back during the L3 robot fight. It joins once its level is cleared; the helipad sentry fights the finale.
            var holds = levels != null && route.Level < levels.Levels.Count - 1 && !levels.IsCleared(route.Level);
            var onLevel = !holds && player != null && levels != null && levels.LevelAt(player.transform.position) == route.Level;
            var fight = onLevel && sees && (player.transform.position - transform.position).sqrMagnitude <= EngageRange * EngageRange;
            if (onLevel != inCombat) { inCombat = onLevel; setTemplateSenses(onLevel); }

            var zone = ring != null && ring.Enforcing ? ring.PlayerZone : VantageBoundary.Zone.Free;
            if (!onLevel && sees && (zone == VantageBoundary.Zone.Warning || zone == VantageBoundary.Zone.Kill))
                ringFire(player, zone == VantageBoundary.Zone.Kill);
            else
            {
                stopFiring();
                if (fight) attack(player);
                else if (DistanceFromRoute > Leash) backToRoute();
                else patrol();
            }
        }

        #region Ring shots

        private void ringFire(BaseActor player, bool kill)
        {
            if (!firing)
            {
                firing = true;
                brain.Message("ToStopMoving");
                nextShot = Time.time + Mathf.Max(GlintTime, ShotInterval * 0.5f);
                if (!warnedThisScene)
                {
                    warnedThisScene = true;
                    if (VantageAudio.Play(VantageSounds.SentryWarningCall, transform.position) == null)
                        play(voice, WarningCall, VantageAudio.Tuning.WarningCallVolume);
                }
            }
            brain.Message("ToTurnAt", player.transform.position);
            brain.Message("ToAimAt", VantagePhysics.AimPoint(player));

            var glint = Mathf.Clamp01(1f - (nextShot - Time.time) / GlintTime);
            setGlint(glint);
            if (Time.time < nextShot) return;
            nextShot = Time.time + ShotInterval;
            if (this.glint != null) this.glint.enabled = false;

            var eye = VantagePhysics.Eye(motor);
            if (kill)
            {
                var target = VantagePhysics.AimPoint(player);
                if (firstHit(eye, target, out var hit) && hit.transform.IsChildOf(player.transform))
                {
                    var info = new Hit(hit.point, (target - eye).normalized * -1f, ShotDamage, gameObject, hit.collider.gameObject, HitType.Rifle, 0);
                    hit.collider.SendMessage("OnHit", info, SendMessageOptions.DontRequireReceiver);
                    Hits++;
                    shotEffects(eye, hit.point, false);
                }
            }
            else
            {
                // A miss on the ground between the sentry and the player, a little to one side.
                var toSentry = transform.position - player.transform.position; toSentry.y = 0;
                var side = Vector3.Cross(Vector3.up, toSentry.normalized);
                var miss = player.transform.position + toSentry.normalized * Random.Range(MissRadius.x, MissRadius.y)
                           + side * Random.Range(-1f, 1f);
                if (Physics.Raycast(miss + Vector3.up * 3f, Vector3.down, out var ground, 8f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore))
                    miss = ground.point;
                WarningShots++;
                shotEffects(eye, miss, true);
            }
        }

        #region Scripted (the intro)

        /// <summary>Stands and aims at a point for a while instead of patrolling (the intro's deserter).</summary>
        public void HoldAim(Vector3 at, float seconds)
        {
            scriptedAim = at;
            scriptedUntil = Time.time + seconds;
            nextThink = 0f;
        }

        /// <summary>The red glint at the eye, 0..1 (it warns of a shot).</summary>
        public void Glint(float amount)
        {
            setGlint(amount);
        }

        /// <summary>The glint light; its warning tick plays as it comes on.</summary>
        private void setGlint(float amount)
        {
            if (amount > 0f && !glintOn) VantageAudio.Play2D(VantageSounds.SentryGlint);
            glintOn = amount > 0f;
            if (glint == null) return;
            glint.enabled = glintOn;
            glint.intensity = 6f * amount;
        }

        private bool glintOn;

        /// <summary>
        /// A scripted shot (the intro's deserter), no damage: since 2026-11-23 a real shot's look and sound. The
        /// sentry's own rifle fires its template effects (muzzle flash, shell) and its report, the tracer leaves the
        /// muzzle, and the crack also plays where the bullet arrives, so a camera next to the target hears the snap.
        /// The template's gun alerts are left out: the tower's soldiers must not hear the intro.
        /// </summary>
        public void ScriptedShot(Vector3 to, bool miss)
        {
            Glint(0f);
            var item = motor != null ? motor.Weapon.RightItem : null;
            var gun = item != null ? item.GetComponent<BaseGun>() : null;
            var from = gun != null && gun.Aim != null ? gun.Aim.transform.position : VantagePhysics.Eye(motor);
            if (gun != null)
            {
                foreach (var effects in gun.GetComponents<GunEffects>()) effects.OnFire(0f);
                foreach (var sounds in gun.GetComponents<GunSounds>()) sounds.OnFire(0f);
            }
            shotEffects(from, to, miss, true);
            VantageAudio.Carry(VantageAudio.Play(VantageSounds.SentryCrack, to));
        }

        #endregion

        private void stopFiring()
        {
            if (!firing) return;
            firing = false;
            if (glint != null) glint.enabled = false;
            lastOrder = -10f;   // resume the route at once
        }

        private void shotEffects(Vector3 from, Vector3 to, bool dust, bool cinematic = false)
        {
            if (tracer != null)
            {
                tracer.SetPosition(0, from);
                tracer.SetPosition(1, to);
                tracer.enabled = true;
                // A cutscene's camera is far off: a thicker tracer that stays a little longer.
                tracer.widthMultiplier = cinematic ? 0.14f : 0.05f;
                tracerUntil = Time.time + (cinematic ? 0.14f : 0.08f);
            }
            if (dust && this.dust != null)
            {
                this.dust.transform.position = to;
                this.dust.Emit(cinematic ? 40 : 14);
            }
            if (VantageAudio.Play(VantageSounds.SentryCrack, from) == null) play(voice, ShotCrack, 1f);
        }

        #endregion

        #region Movement and fighting

        private void attack(BaseActor player)
        {
            if (brain.Threat == player && brain.CanSeeTheThreat && Time.time - lastOrder < ReorderInterval) return;
            lastOrder = Time.time;
            brain.ToAttack(player);
            brain.ToOpenFire();
        }

        private void backToRoute()
        {
            if (Time.time - lastOrder < ReorderInterval) return;
            lastOrder = Time.time;
            distanceToRoute(transform.position, out var nearest);
            index = nearest;
            brain.Message("ToWalkTo", route.Points[nearest]);
            brain.Message("ToFaceWalkDirection");
        }

        /// <summary>Back and forth along the route; at either end it stands and scans away from the tower.</summary>
        private void patrol()
        {
            if (Time.time < pauseUntil)
            {
                // Scan: sweep ±ScanAngle around "outward" (away from the tower) over the pause.
                var outward = transform.position - towerCentre(); outward.y = 0;
                if (outward.sqrMagnitude < 0.01f) outward = transform.forward;
                var phase = 1f - (pauseUntil - Time.time) / EndPause;
                var look = Quaternion.Euler(0, Mathf.Sin(phase * Mathf.PI * 2f) * ScanAngle, 0) * outward.normalized;
                brain.Message("ToSlowlyTurnTo", look);
                return;
            }
            var to = route.Points[index] - transform.position; to.y = 0;
            var arrived = to.sqrMagnitude < PatrolReach * PatrolReach;
            if (arrived)
            {
                var end = index + step < 0 || index + step >= route.Points.Count;
                if (end)
                {
                    step = -step;
                    pauseUntil = Time.time + EndPause;
                    brain.Message("ToStopMoving");
                    lastOrder = -10f;
                    return;
                }
                index += step;
            }
            if (!arrived && Time.time - lastOrder < ReorderInterval) return;
            lastOrder = Time.time;
            brain.Message("ToWalkTo", route.Points[index]);
            brain.Message("ToFaceWalkDirection");
        }

        private void die()
        {
            if (remembered) return;
            remembered = true;
            VantageRun.DeadSentries.Add(name);
            if (radio != null) radio.Stop();
            if (glint != null) glint.enabled = false;
            enabled = false;
        }

        #endregion

        #region Senses and geometry

        /// <summary>Line of sight from the eye to the player's chest (the sentry's own colliders ignored).</summary>
        private bool canSee(BaseActor player)
        {
            var eye = VantagePhysics.Eye(motor);
            return firstHit(eye, VantagePhysics.AimPoint(player), out var hit) && hit.transform.IsChildOf(player.transform);
        }

        private bool firstHit(Vector3 from, Vector3 to, out RaycastHit first)
        {
            first = default;
            var dir = to - from;
            var count = Physics.RaycastNonAlloc(from, dir.normalized, hits, dir.magnitude + 0.5f, VantagePhysics.Sight, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].transform.IsChildOf(transform) || hits[i].distance >= best) continue;
                best = hits[i].distance;
                first = hits[i];
            }
            return best < float.MaxValue;
        }

        /// <summary>The template's own sight and hearing: on only while the player is on the sentry's level.</summary>
        private void setTemplateSenses(bool on)
        {
            if (sight != null) sight.enabled = on;
            if (listener != null) listener.enabled = on;
        }

        private float distanceToRoute(Vector3 position, out int nearestPoint)
        {
            var best = float.MaxValue;
            nearestPoint = 0;
            var p = position; p.y = 0;
            for (int i = 1; i < route.Points.Count; i++)
            {
                var a = route.Points[i - 1]; a.y = 0;
                var b = route.Points[i]; b.y = 0;
                var ab = b - a;
                var t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                var d = Vector3.Distance(p, a + ab * t);
                if (d < best) { best = d; nearestPoint = t < 0.5f ? i - 1 : i; }
            }
            return best;
        }

        private Vector3 towerCentre()
        {
            var levels = VantageTowerLevels.Instance;
            return levels != null ? levels.TowerArea.center : transform.position - transform.forward;
        }

        #endregion

        #region Effects and sound

        private void buildEffects()
        {
            var eye = VantagePhysics.Eye(motor);
            var glint = new GameObject("Glint");
            glint.transform.SetParent(transform, false);
            glint.transform.position = eye;
            this.glint = glint.AddComponent<Light>();
            this.glint.type = LightType.Point;
            this.glint.color = new Color(1f, 0.15f, 0.1f);
            this.glint.range = 4f;
            this.glint.shadows = LightShadows.None;
            this.glint.enabled = false;

            if (tracerMaterial != null)
            {
                var tracer = new GameObject("Tracer");
                tracer.transform.SetParent(transform, false);
                this.tracer = tracer.AddComponent<LineRenderer>();
                this.tracer.sharedMaterial = tracerMaterial;
                this.tracer.useWorldSpace = true;
                this.tracer.positionCount = 2;
                this.tracer.widthMultiplier = 0.05f;
                this.tracer.startColor = this.tracer.endColor = new Color(1f, 0.85f, 0.5f);
                this.tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                this.tracer.enabled = false;

                var dust = new GameObject("Dust");
                dust.transform.SetParent(transform, false);
                this.dust = dust.AddComponent<ParticleSystem>();
                this.dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = this.dust.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = 0.6f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
                main.startColor = new Color(0.55f, 0.45f, 0.32f, 0.8f);
                main.gravityModifier = 0.6f;
                var emission = this.dust.emission;
                emission.rateOverTime = 0f;
                var shape = this.dust.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.15f;
                dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = tracerMaterial;
            }

            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            var tuning = VantageAudio.Tuning;
            voice.minDistance = tuning.SentryVoiceDistance.x;
            voice.maxDistance = tuning.SentryVoiceDistance.y;
            voice.playOnAwake = false;

            radio = gameObject.AddComponent<AudioSource>();
            // Only a real radio loop: the synthesised static was a constant crackle from the top of the tower (2026-11-16).
            radio.clip = RadioLoop;
            radio.loop = true;
            radio.spatialBlend = 1f;
            radio.minDistance = tuning.SentryRadioDistance.x;
            radio.maxDistance = tuning.SentryRadioDistance.y;
            radio.volume = tuning.SentryRadioVolume;
            radio.outputAudioMixerGroup = VantageAudio.Group("Voice");
            voice.outputAudioMixerGroup = VantageAudio.Group("Voice");
            if (radio.clip != null) radio.Play();
        }

        private static void play(AudioSource source, AudioClip clip, float volume)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }

        // A new play session or scene: the first warning call plays again.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void clearOnPlay() => warnedThisScene = false;

        #endregion
    }
}
