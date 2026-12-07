using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The finale's boss reveal: when the mech appears on the helipad, an 8 s cutscene in the intro's style takes
    /// the camera (letterbox, subtitles in the bottom bar):
    ///   1. low in front of the machine, pushing in and tilting up at it ("It was waiting for you");
    ///   2. a slow arc around it at head height; it roars and its eye flares (the rifle-only rule, the way out);
    ///   3. back to the player's camera, and the fight starts with the STG_BossFight stinger.
    /// Sounds: BOSS_Reveal under the whole cutscene (faded out as the fight starts), BOSS_Roar at the machine.
    /// The boss stands still and the player takes no damage meanwhile (VantageCinematic); Space, Enter or Esc skip
    /// it after a second. Started by VantageTowerLevels.ReachHelipad; stopped at once if the boss dies (Stop),
    /// before the extraction takes the camera. Every position comes from the boss's own bounds and facing; the
    /// camera is kept in front of walls and railings by a sphere cast from the machine outwards.
    /// </summary>
    public class VantageBossReveal : MonoBehaviour
    {
        public const float ShotLow = 3.4f, ShotArc = 6.6f, Length = 8f, RoarAt = 3.8f;
        private const float SkipAfter = 1f, CameraRadius = 0.3f;

        public static VantageBossReveal Instance { get; private set; }
        /// <summary>Reveals started since Play mode began (the bot).</summary>
        public static int Count { get; private set; }
        public static bool Playing => Instance != null && Instance.playing;
        public float Elapsed => Time.time - startTime;

        private VantageHeavyRobot boss;
        private Camera cam;
        private Vector3 endPosition, centre, forward;
        private Quaternion endRotation;
        private float feet, height, radius, startTime, clearance = -1f, side = 1f;
        private int shot = -1;
        private bool playing, roared;
        private Vector3 arcEndPosition;
        private Quaternion arcEndRotation;
        private VantageLetterbox letterbox;
        private AudioSource sound;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void resetCount() => Count = 0;

        /// <summary>Starts the reveal for a boss that just spawned (no-op without a camera, a living player, or during another cutscene).</summary>
        public static void Play(VantageHeavyRobot boss)
        {
            if (boss == null || Instance != null || VantageCinematic.Active || Camera.main == null || VantageEvents.ActivePlayer() == null) return;
            new GameObject("VANTAGE Boss Reveal").AddComponent<VantageBossReveal>().begin(boss);
        }

        /// <summary>Ends a running reveal at once (the boss died): control back before anything else takes the camera.</summary>
        public static void Stop()
        {
            if (Instance != null) Instance.finish();
        }

        private void begin(VantageHeavyRobot boss)
        {
            Instance = this;
            Count++;
            this.boss = boss;
            cam = Camera.main;
            endPosition = cam.transform.position;
            endRotation = cam.transform.rotation;

            // The machine's size from its renderers (the model under it), its facing towards the player.
            var bounds = new Bounds(boss.transform.position, Vector3.one);
            var any = false;
            foreach (var r in boss.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (any) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; any = true; }
            }
            centre = new Vector3(bounds.center.x, 0f, bounds.center.z);
            feet = boss.transform.position.y;
            height = Mathf.Max(2f, bounds.max.y - feet);
            radius = Mathf.Max(1.5f, Mathf.Max(bounds.extents.x, bounds.extents.z));
            forward = boss.transform.forward; forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            // The machine faces the player, so straight in front the player stands in the shot: the low shot looks
            // from 60° to one side, the side with more room (railings, the platform's edge).
            side = room(Quaternion.AngleAxis(60f, Vector3.up) * forward) >= room(Quaternion.AngleAxis(-60f, Vector3.up) * forward) ? 1f : -1f;

            VantageCinematic.Begin();
            letterbox = new VantageLetterbox("VANTAGE Boss Reveal", 60);
            sound = VantageAudio.PlayLoop(VantageSounds.BossReveal, null);
            if (sound != null) sound.loop = false;
            VantageAudio.SwooshCut(0f);   // into the cutscene: the cut is now
            swooshArc = swooshBack = impacted = false;
            startTime = Time.time;
            playing = true;
            Debug.Log($"[Vantage] Boss reveal: {height:0.0} m tall, {radius:0.0} m wide.");
        }

        private bool swooshArc, swooshBack, impacted;

        private void Update()
        {
            if (!playing) return;
            var t = Elapsed;
            if (boss == null || boss.IsDead || VantageEvents.ActivePlayer() == null || t >= Length) { finish(); return; }
            if (t >= SkipAfter && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))) { finish(); return; }
            // The cut to the arc (peak on the cut) and the move back to the player (peak SwooshMovePeakAt into it).
            var tuning = VantageAudio.Tuning;
            var arcPeak = ShotLow + tuning.SwooshCutOffset;
            if (!swooshArc && t >= arcPeak - tuning.SwooshPeak) { swooshArc = true; VantageAudio.Swoosh(Mathf.Max(0f, arcPeak - t), 1f, true); }
            // The hit on the cut to the arc, just before the roar (CAM_Impact, 2026-12-07).
            if (!impacted && t >= ShotLow) { impacted = true; VantageAudio.Play2D(VantageSounds.CamImpact); }
            if (!swooshBack && t >= ShotArc + tuning.SwooshMovePeakAt - tuning.SwooshPeak) { swooshBack = true; VantageAudio.SwooshMove(ShotArc - t, tuning.SwooshSoftVolume); }
            if (!roared && t >= RoarAt)
            {
                roared = true;
                VantageAudio.Play(VantageSounds.BossRoar, boss.transform.position + Vector3.up * height * 0.8f);
            }
            // The eye flares with the roar and dies down over two seconds.
            boss.Glow(t < RoarAt ? 0.15f : Mathf.Clamp01(1f - (t - RoarAt - 0.6f) / 2f));
        }

        private void LateUpdate()
        {
            if (!playing || cam == null) return;
            var t = Elapsed;
            pose(t, out var position, out var rotation);
            cam.transform.SetPositionAndRotation(position, rotation);
            overlay(t);
        }

        private void pose(float t, out Vector3 position, out Quaternion rotation)
        {
            var feet = centre + Vector3.up * this.feet;
            if (t < ShotLow)
            {
                // 1. Low at its front corner (off the player's line), pushing in and tilting up from its chest to its head.
                var u = Mathf.SmoothStep(0f, 1f, t / ShotLow);
                var at = feet + Vector3.up * Mathf.Lerp(height * 0.55f, height * 0.85f, u);
                var dirLow = Quaternion.AngleAxis(side * Mathf.Lerp(65f, 50f, u), Vector3.up) * forward;
                var want = feet + dirLow * Mathf.Lerp(radius + 9f, radius + 5f, u) + Vector3.up * Mathf.Lerp(0.6f, 1.4f, u);
                position = clear(at, want, 0, t);
                rotation = Quaternion.LookRotation(at - position);
                return;
            }
            if (t < ShotArc)
            {
                // 2. A slow arc around it at head height (it roars half way).
                var u = Mathf.SmoothStep(0f, 1f, (t - ShotLow) / (ShotArc - ShotLow));
                var at = feet + Vector3.up * height * 0.6f;
                var dir = Quaternion.AngleAxis(side * Mathf.Lerp(45f, -45f, u), Vector3.up) * forward;
                var want = feet + dir * (radius + 8f) + Vector3.up * (height * 0.9f + 1.5f);
                position = clear(at, want, 1, t);
                rotation = Quaternion.LookRotation(at - position);
                arcEndPosition = position;
                arcEndRotation = rotation;
                return;
            }
            // 3. Back to the player's own camera.
            var k = Mathf.SmoothStep(0f, 1f, (t - ShotArc) / (Length - ShotArc));
            position = Vector3.Lerp(arcEndPosition, endPosition, k);
            rotation = Quaternion.Slerp(arcEndRotation, endRotation, k);
        }

        /// <summary>
        /// The wanted camera position pulled in front of anything solid between the machine and it (not the machine
        /// itself, not the player). The distance closes at once and opens again smoothly, so railings don't make it jump.
        /// </summary>
        private Vector3 clear(Vector3 from, Vector3 want, int shot, float t)
        {
            var dir = want - from;
            var distance = dir.magnitude;
            dir /= Mathf.Max(0.001f, distance);
            var free = distance;
            var player = VantageEvents.ActivePlayer();
            var n = Physics.SphereCastNonAlloc(from, CameraRadius, dir, hits, distance, VantagePhysics.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider.transform;
                if (hits[i].distance <= 0f || c.IsChildOf(boss.transform) || (player != null && c.IsChildOf(player.transform))) continue;
                free = Mathf.Min(free, hits[i].distance - 0.1f);
            }
            free = Mathf.Max(free, radius + 1f);
            if (shot != this.shot || clearance < 0f || free < clearance) { this.shot = shot; clearance = free; }
            else clearance = Mathf.MoveTowards(clearance, free, 6f * Time.deltaTime);
            return from + dir * clearance;
        }

        /// <summary>Free distance from the machine's chest along a direction (up to 15 m), for picking the low shot's side.</summary>
        private float room(Vector3 dir)
        {
            var from = centre + Vector3.up * (feet + height * 0.5f);
            var free = 15f;
            var n = Physics.SphereCastNonAlloc(from, CameraRadius, dir, hits, free, VantagePhysics.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance > 0f && !hits[i].collider.transform.IsChildOf(boss.transform)) free = Mathf.Min(free, hits[i].distance);
            return free;
        }

        private void overlay(float t)
        {
            if (letterbox == null) return;
            letterbox.Bars = Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((Length - t) / 0.6f);
            if (t >= 0.5f && t < ShotLow - 0.1f)
                letterbox.Subtitle(0, "Finale: Helipad", "It was waiting for you", VantageLetterbox.Fade(t, 0.5f, ShotLow - 0.1f));
            else if (t >= RoarAt + 0.2f && t < ShotArc + 0.6f)
                letterbox.Subtitle(1, boss.RifleOnly ? "Only the rifle hurts it" : "The last machine",
                                  "Bring it down: the helicopter is your way out", VantageLetterbox.Fade(t, RoarAt + 0.2f, ShotArc + 0.6f));
            else letterbox.Subtitle(-1, "", "", 0f);
        }

        /// <summary>Camera back, controls back, the fight's stinger; the reveal's sound fades under it.</summary>
        private void finish()
        {
            if (!playing) return;
            playing = false;
            if (cam != null) cam.transform.SetPositionAndRotation(endPosition, endRotation);
            if (boss != null && !boss.IsDead) boss.Glow(0f);
            VantageCinematic.End();
            VantageAudio.Stop(sound, VantageAudio.Tuning.RevealFade);
            sound = null;
            letterbox?.Destroy();
            letterbox = null;
            if (boss != null && !boss.IsDead)
            {
                var music = FindAnyObjectByType<VantageMusic>();
                if (music != null) music.Stinger(VantageSounds.StgBossFight);
                else VantageAudio.Play2D(VantageSounds.StgBossFight);
            }
            Debug.Log($"[Vantage] Boss reveal ended at {Elapsed:0.0} s.");
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            letterbox?.Destroy();   // a scene reload mid-reveal: VantageCinematic resets itself on load
        }
    }
}
