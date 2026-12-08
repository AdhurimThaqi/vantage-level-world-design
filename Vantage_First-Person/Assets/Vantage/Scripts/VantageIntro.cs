using System;
using System.Collections;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The intro cutscene, once at the start of a run (not after a death), and the mission briefing at the same time:
    ///   1. high over the base in on the tower ("VANTAGE");
    ///   2. a deserter walks out past the tower plot; the slab sentry fires a warning shot, he runs; a cut over the
    ///      sentry's shoulder (zoomed in) as the next shot kills him; a cut to his body with the rule ("Stay close to
    ///      the tower"): the warning ring shown before it is told;
    ///   3. the climb: the camera circles up the outside of the tower, one stop per level at its floor height with
    ///      that level's task (level 3 with the slab sentry in frame), and ends on the helipad (the boss, the way out);
    ///   4. down to the pistol on the ground ("First: grab the pistol"), then into the player's own camera; the HUD
    ///      then shows that objective once more as a banner.
    /// From the climb on the camera moves around the tower, never through it (angle, radius and height eased
    /// separately, the radius kept outside the tower's footprint). Every position comes from the scene (the entrance,
    /// the tower's area and floor heights, the ring's plot, the sentries, the helipad, the pistol), so a re-export
    /// moves the shots with the tower. Any key or mouse button skips it after half a second.
    /// Letterbox bars and captions; the HUD and minimap hide while VantageCinematic has the camera.
    /// </summary>
    public class VantageIntro : MonoBehaviour
    {
        public Transform Helipad;
        [Tooltip("Ground point of the main entrance and its outward direction (set by Setup).")]
        public Vector3 EntrancePoint, EntranceFacing = Vector3.back;
        [Header("Sound (empty: none). The music is the sound bank's MUS_Intro, played by VantageMusic.")]
        public AudioClip Whoosh;

        public static VantageIntro Instance { get; private set; }
        public bool Playing { get; private set; }
        /// <summary>Seconds since the intro started.</summary>
        public float Elapsed => Playing ? Time.time - startTime : endedAt;
        /// <summary>The soldier walking out in shot 2 (null when there was no open ground in the sentry's view).</summary>
        public VantageDeserter Deserter { get; private set; }
        /// <summary>The sentry's warning shot at the deserter has been fired.</summary>
        public bool WarningShotFired { get; private set; }
        /// <summary>Raised when it ends: skipped or not, and at which second.</summary>
        public static event Action<bool, float> Finished;

        // Shot ends (seconds) and the deserter's beats (2026-11-16: slower, about 39 s; was 23 s). The deserter shot is
        // three shots: he walks toward the camera (warning shot, he runs), over the sentry's shoulder as it kills him,
        // then his body with the rule. The walk (3.5 s) and the run (2 s) keep their old lengths, so he stays in the
        // warning band. The climb has one beat per stop (three floors, the helipad): a move, then a hold.
        public const float Shot1 = 5f;
        public const float WalkAt = Shot1, AimAt = WarnAt - 0.6f, WarnAt = WalkAt + 3.5f, KillAt = WarnAt + 2f;
        public const float SentryCut = WarnAt + 0.6f, BodyCut = KillAt + 1.4f, ShotDeserter = BodyCut + 3.4f;
        public const float Travel = 2f, Hold = 2.4f, Beat = Travel + Hold;
        public const float ShotClimb = ShotDeserter + 4 * Beat, ShotPistol = ShotClimb + 2.2f + 2.4f, Length = ShotPistol + 2f;
        /// <summary>When the camera arrives at climb stop i (0-2 the floors, 3 the helipad); it holds there for Hold.</summary>
        public static float StopAt(int i) => ShotDeserter + i * Beat + Travel;
        private const float SkipAfter = 0.5f, GlintTime = 0.4f, SentryWide = 42f, MinZoom = 12f, ShotHeight = 95f, ZoomFrom = SentryCut + 0.4f, ZoomTo = KillAt - 0.25f;
        private const string SlabSentry = "SENTRY_Slab";
        // Subtitles in order; captionTime says when each shows.
        private static readonly string[] Kickers =
        {
            "Military training base", "Outside the tower", "Sentry on the roof", "Rule",
            "Level 1: Ground floor", "Level 2: Armory", "Level 3: Destroyed floor", "Finale: Helipad", "Your first step",
        };
        private static readonly string[] Captions =
        {
            "VANTAGE", "A soldier tries to walk away", "Anyone who leaves the tower gets shot", "Stay close to the tower",
            "An alarm locks you in. Kill every soldier to open the stairs",
            "Take the rifle and the key, then use the key slot (E)",
            "The robot is armoured: only the rifle hurts it",
            "Kill the boss. The helicopter is your way out",
            "Pick up the pistol in front of the entrance",
        };
        private const int FirstStopCaption = 4, PistolCaption = 8;

        private Camera cam;
        private Vector3 endPosition;
        private Quaternion endRotation;
        private float fov = 60f;
        private float startTime, endedAt;
        private Vector3 towerCentre, p0, p1;
        private Vector3 heading, across, fallen;
        private float safeRadius;
        private bool fromMenu;
        private const float Margin = 4f;
        private Transform pistol;
        private Vector3 pad;
        private bool walking, killed;
        private VantageLetterbox overlay;
        // The swooshes (2026-11-23): each (cut time, volume), its peak on the cut; built once the deserter is placed.
        private System.Collections.Generic.List<(float at, float volume, bool cut)> swooshTimes;
        private bool impacted;
        private int nextSwoosh, nextBoom;
        private System.Collections.Generic.List<float> boomTimes;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            overlay?.Destroy();
            overlay = null;
        }

        private IEnumerator Start()
        {
            VantageRun.Begin();
            if (VantageRun.Checkpoint != 0 || VantageRun.IntroPlayed) yield break;
            VantageRun.IntroPlayed = true;
            // The title screen comes first, once per session; it covers the first frame itself.
            var menu = VantageRun.MenuShown ? null : GetComponent<VantageMainMenu>();
            if (menu == null)
            {
                Playing = true;
                startTime = Time.time;
                buildOverlay();   // black at first: covers the one frame the gameplay camera shows
            }

            // The player's own camera places itself in its first LateUpdate: that pose is where the intro ends.
            // (One frame, not WaitForEndOfFrame: that never resumes when nothing renders, e.g. in batch mode.)
            yield return null;
            cam = Camera.main;
            if (cam == null) { finish(false); yield break; }
            endPosition = cam.transform.position;
            endRotation = cam.transform.rotation;
            fov = cam.fieldOfView;
            VantageCinematic.Begin();

            var levels = VantageTowerLevels.Instance;
            towerCentre = levels != null ? levels.TowerArea.center : EntrancePoint;
            var facing = EntranceFacing; facing.y = 0;
            facing = facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.back;
            p0 = EntrancePoint + facing * 110f + Vector3.up * 40f;
            p1 = EntrancePoint + facing * 55f + Vector3.up * 25f;
            if (menu != null)
            {
                VantageRun.MenuShown = true;
                yield return menu.Run(cam, towerCentre, levels != null ? levels.TowerArea : new Bounds(towerCentre, Vector3.one * 20f), facing);
                p0 = cam.transform.position;   // the first shot flies on from where the menu left the camera
                VantageRun.StartTime = Time.realtimeSinceStartup;   // the run's clock starts at Play
                Playing = true;
                startTime = Time.time;
                buildOverlay();
                overlay.Cover.color = Color.clear;
                fromMenu = true;
            }
            // Outside every wall: the far corner of the tower's footprint, plus room.
            var area = levels != null ? levels.TowerArea : new Bounds(towerCentre, Vector3.one * 20f);
            safeRadius = 0f;
            foreach (var x in new[] { area.min.x, area.max.x })
                foreach (var z in new[] { area.min.z, area.max.z })
                    safeRadius = Mathf.Max(safeRadius, new Vector2(x - towerCentre.x, z - towerCentre.z).magnitude);
            safeRadius += Margin;
            foreach (var pickup in FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None))
                if (pickup.WeaponName == "Pistol") pistol = pickup.transform;
            pad = padTop();
            placeDeserter();
        }

        private void Update()
        {
            if (!Playing || cam == null) return;
            var t = Time.time - startTime;
            if (t >= SkipAfter && (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) { finish(true); return; }
            if (t >= Length) { finish(false); return; }
        }

        private void LateUpdate()
        {
            if (!Playing || cam == null) return;
            var t = Time.time - startTime;
            swooshes(t);
            runDeserter(t);
            pose(t, out var position, out var rotation);
            cam.transform.SetPositionAndRotation(position, rotation);
            // The sentry shot opens wide (the sentry aiming over its shoulder), then zooms in on the deserter for the kill.
            cam.fieldOfView = t >= SentryCut && t < BodyCut && Deserter != null
                ? Mathf.Lerp(SentryWide, sentryZoom(position), zoomAt(t))
                : fov;
            updateOverlay(t);
        }

        private void pose(float t, out Vector3 position, out Quaternion rotation)
        {
            var sentry = sentryPoint(SlabSentry, 0);
            var sentryAt = framing(sentry, 9f, 3f);
            deserterView(sentry, sentryAt, out var watchAt, out var watch);
            if (t < Shot1)
            {
                position = Vector3.Lerp(p0, p1, Mathf.SmoothStep(0, 1, t / Shot1));
                rotation = Quaternion.LookRotation(towerCentre - position);
                return;
            }
            if (t < SentryCut)
            {
                var k = Mathf.SmoothStep(0, 1, (t - Shot1) / 2f);
                position = Vector3.Lerp(p1, watchAt, k);
                rotation = Quaternion.Slerp(Quaternion.LookRotation(towerCentre - p1), Quaternion.LookRotation(watch - watchAt), k);
                return;
            }
            if (t < BodyCut && Deserter != null)
            {
                // Cut: over the sentry's shoulder, zoomed in on the running man, as it fires.
                var zoom = zoomAt(t);
                sentryShoulder(sentry, zoom, out position, out var target);
                // Wide, the view turns a third of the way toward the sentry (by angle) so it stays in frame; zoomed in,
                // only the deserter.
                rotation = Quaternion.Slerp(Quaternion.LookRotation(target - position), Quaternion.LookRotation(sentry - position), 0.35f * (1f - zoom));
                return;
            }
            if (t < ShotDeserter)
            {
                // Cut back to his body on the ground, the tower and the sentry behind it, a slow push-in while the
                // rule is told.
                var k = Mathf.SmoothStep(0, 1, (t - BodyCut) / (ShotDeserter - BodyCut));
                bodyView(sentry, watchAt, watch, out var from, out var at);
                position = Vector3.Lerp(from, at, k * 0.25f);
                rotation = Quaternion.LookRotation(at - position);
                return;
            }
            if (t >= ShotPistol)
            {
                // From the pistol into the player's own camera (both in front of the entrance).
                pistolView(out var from, out var at);
                var k = Mathf.SmoothStep(0, 1, (t - ShotPistol) / (Length - ShotPistol));
                position = Vector3.Lerp(from, endPosition, k);
                rotation = Quaternion.Slerp(Quaternion.LookRotation(at - from), endRotation, k);
                return;
            }

            // The climb and the pistol: eased from stop to stop around the tower.
            var stops = climbStops(sentry, watchAt, watch);
            var i = 0;
            while (i < stops.Length - 2 && t >= stops[i + 1].time) i++;
            var a = stops[i];
            var b = stops[i + 1];
            var s = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - a.time) / (b.time - a.time)));
            position = around(a.position, b.position, s);
            rotation = Quaternion.LookRotation(Vector3.Lerp(a.look, b.look, s) - position);
        }

        /// <summary>
        /// Where the camera holds, in order: the end of the deserter shot, each floor from outside at its own height
        /// (level 1 on the entrance side, level 3 on the slab sentry's side with the sentry in frame, level 2 between),
        /// the helipad from above, and the pistol.
        /// </summary>
        private (float time, Vector3 position, Vector3 look)[] climbStops(Vector3 sentry, Vector3 watchAt, Vector3 watch)
        {
            var levels = VantageTowerLevels.Instance;
            var pad = this.pad;
            float floor(int n) => levels != null && levels.Levels.Count > n ? levels.Levels[n].FloorY : towerCentre.y + 4f * n;
            var entrance = angleOf(towerCentre + EntranceFacing);
            var slab = angleOf(sentry);
            var middle = Mathf.LerpAngle(entrance, slab, 0.5f);
            var padRadius = Mathf.Max(safeRadius, flat(pad - towerCentre).magnitude + 10f);
            var centre = new Vector3(towerCentre.x, 0, towerCentre.z);
            pistolView(out var pistolFrom, out var pistolAt);
            bodyView(sentry, watchAt, watch, out var bodyFrom, out var bodyAt);
            var level1 = (clear(entrance, safeRadius, floor(0) + 2.2f), centre + Vector3.up * (floor(0) + 1.6f));
            var level2 = (clear(middle, safeRadius, floor(1) + 2.2f), centre + Vector3.up * (floor(1) + 1.6f));
            var level3 = (clear(slab, safeRadius, floor(2) + 2.8f), Vector3.Lerp(centre + Vector3.up * (floor(2) + 1.6f), sentry, 0.5f));
            var helipad = (clear(angleOf(pad), padRadius, pad.y + 7f), pad);
            // Each stop twice: arrive, hold (the caption is read), move on.
            return new[]
            {
                (ShotDeserter, Vector3.Lerp(bodyFrom, bodyAt, 0.25f), bodyAt),
                (StopAt(0), level1.Item1, level1.Item2), (StopAt(0) + Hold, level1.Item1, level1.Item2),
                (StopAt(1), level2.Item1, level2.Item2), (StopAt(1) + Hold, level2.Item1, level2.Item2),
                (StopAt(2), level3.Item1, level3.Item2), (StopAt(2) + Hold, level3.Item1, level3.Item2),
                (StopAt(3), helipad.Item1, helipad.Item2), (ShotClimb, helipad.Item1, helipad.Item2),
                (ShotClimb + 2.2f, pistolFrom, pistolAt),
                (ShotPistol, pistolFrom, pistolAt),
            };
        }

        /// <summary>The pistol from just outside it, looking back past it at the entrance (the entrance if it is gone).</summary>
        private void pistolView(out Vector3 from, out Vector3 at)
        {
            var p = pistol != null && pistol.gameObject.activeInHierarchy ? pistol.position : EntrancePoint;
            var outward = flat(p - towerCentre);
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : EntranceFacing;
            from = p + outward * 4.5f + Vector3.up * 2.4f;
            at = p + Vector3.up * 0.3f;
        }

        /// <summary>
        /// From a to b around the tower: angle, radius and height eased separately, and the radius pushed out to the
        /// safe radius in between when an end is closer in (the pistol), so the camera never passes through the tower.
        /// </summary>
        private Vector3 around(Vector3 a, Vector3 b, float s)
        {
            var ra = flat(a - towerCentre).magnitude;
            var rb = flat(b - towerCentre).magnitude;
            var radius = Mathf.Lerp(ra, rb, s) + Mathf.Max(0f, safeRadius - Mathf.Min(ra, rb)) * Mathf.Sin(Mathf.PI * s);
            return orbit(Mathf.LerpAngle(angleOf(a), angleOf(b), s), radius, Mathf.Lerp(a.y, b.y, s));
        }

        /// <summary>
        /// A stop around the tower, pulled in toward it when something stands between (the base fence, a pole):
        /// searched outward from just past the tower's corners, so the camera always ends up outside the tower.
        /// </summary>
        private Vector3 clear(float angle, float radius, float height)
        {
            var near = orbit(angle, safeRadius - Margin + 1f, height);
            var far = orbit(angle, radius, height);
            var to = far - near;
            if (Physics.SphereCast(near, 0.4f, to.normalized, out var hit, to.magnitude, VantagePhysics.Solid, QueryTriggerInteraction.Ignore))
                return near + to.normalized * Mathf.Max(0f, hit.distance - 0.6f);
            return far;
        }

        /// <summary>The middle of the helipad's top surface (its pivot is not on the pad).</summary>
        private Vector3 padTop()
        {
            if (Helipad == null) return towerCentre + Vector3.up * 12f;
            var renderers = Helipad.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return Helipad.position;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private Vector3 orbit(float angle, float radius, float height)
        {
            var dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            return new Vector3(towerCentre.x, height, towerCentre.z) + dir * radius;
        }

        private float angleOf(Vector3 point)
        {
            var d = flat(point - towerCentre);
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        private static Vector3 flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>Jumps to the player's camera and ends the intro (no-op when it isn't playing).</summary>
        public void Skip()
        {
            if (Playing) finish(true);
        }

        private void finish(bool skipped)
        {
            if (!Playing) return;
            endedAt = Time.time - startTime;
            Playing = false;
            // Skipped early: he still lies out there, the ring's first victim.
            var slab = slabSentry();
            if (slab != null) slab.Glint(0f);
            if (Deserter != null) Deserter.Kill(slab != null ? slab.gameObject : null);
            if (cam != null)
            {
                cam.transform.SetPositionAndRotation(endPosition, endRotation);
                cam.fieldOfView = fov;
            }
            VantageCinematic.End();
            // Skipped: one swoosh into the player's camera (played out, the last scheduled one already covers it).
            if (skipped) VantageAudio.SwooshCut(0f);
            if (Whoosh != null && cam != null && !VantageAudio.Tuning.ProceduralSwoosh && !VantageAudio.Has(VantageSounds.CamSwoosh))VantageAudio.PlayClip(Whoosh, cam.transform.position, "SFX");
            overlay?.Destroy();
            overlay = null;
            Finished?.Invoke(skipped, endedAt);
        }

        /// <summary>
        /// Swooshes only on the big camera changes (2026-12-08, the user: they were overused, ten in 40 s): leaving the
        /// title screen, the hard cut over the sentry's shoulder (peak on the cut, + Tuning.SwooshCutOffset), the start
        /// of the climb and the hand-back to the player (peak Tuning.SwooshMovePeakAt into the move). The cut to the
        /// body has the impact instead; the swing toward the deserter, the other climb stops and the move to the pistol
        /// get a softer CAM_Impact boom instead (2026-12-08, the user: no windy swoosh there, but not silent either;
        /// Tuning.MoveBoomVolume). The camera air was removed the same day.
        /// </summary>
        private void swooshes(float t)
        {
            if (swooshTimes == null)
            {
                var tuning = VantageAudio.Tuning;
                var soft = tuning.SwooshSoftVolume;
                float cut(float at) => at + tuning.SwooshCutOffset;
                float move(float start) => start + tuning.SwooshMovePeakAt;
                swooshTimes = new System.Collections.Generic.List<(float at, float volume, bool cut)>();
                if (fromMenu) swooshTimes.Add((move(0f), soft, false));
                if (Deserter != null) swooshTimes.Add((cut(SentryCut), 1f, true));
                swooshTimes.Add((move(ShotDeserter), soft, false));   // the climb begins
                swooshTimes.Add((move(ShotPistol), 1f, false));       // back to the player
                swooshTimes.Sort((a, b) => a.at.CompareTo(b.at));
                boomTimes = new System.Collections.Generic.List<float> { move(Shot1) };
                for (int i = 1; i < 4; i++) boomTimes.Add(move(ShotDeserter + i * Beat));
                boomTimes.Add(move(ShotClimb));
            }
            while (nextBoom < boomTimes.Count && t >= boomTimes[nextBoom])
            {
                nextBoom++;
                var boom = VantageAudio.Play2D(VantageSounds.CamImpact);
                if (boom != null) boom.volume *= VantageAudio.Tuning.MoveBoomVolume;
            }
            // The hit on the cut to the deserter's body, under "Rule: Stay close to the tower" (CAM_Impact, 2026-12-07).
            if (!impacted && Deserter != null && t >= BodyCut) { impacted = true; VantageAudio.Play2D(VantageSounds.CamImpact); }
            // Started SwooshPeak ahead of its peak (from inside the clip when that is already past).
            var peak = VantageAudio.Tuning.SwooshPeak;
            while (nextSwoosh < swooshTimes.Count && t >= swooshTimes[nextSwoosh].at - peak)
            {
                var s = swooshTimes[nextSwoosh++];
                VantageAudio.Swoosh(Mathf.Max(0f, s.at - t), s.volume, s.cut);
            }
        }

        #region The deserter

        /// <summary>
        /// The deserter walks out from the tower plot, away from the slab sentry's side of the tower, over open
        /// ground in the sentry's view: from just past the free zone to just short of the kill zone (the ring's own
        /// distances). Directions are tried around "straight out" until one is clear.
        /// </summary>
        private void placeDeserter()
        {
            var levels = VantageTowerLevels.Instance;
            var ring = VantageBoundary.Instance;
            var sentry = slabSentry();
            if (levels == null || levels.SoldierPrefab == null || ring == null || sentry == null) return;
            var eye = VantagePhysics.Eye(sentry);
            var head = Vector3.up * levels.SoldierEyeHeight;
            var centre = new Vector3(ring.Plot.center.x, eye.y, ring.Plot.center.y);
            var outward = sentry.transform.position - centre; outward.y = 0;
            if (outward.sqrMagnitude < 0.01f) outward = EntranceFacing;
            outward.Normalize();
            foreach (var angle in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f })
            {
                var dir = Quaternion.Euler(0, angle, 0) * outward;
                if (!ground(along(ring, centre, dir, ring.FreeDistance + 4f), out var from) || !ground(along(ring, centre, dir, ring.WarningDistance - 2f), out var to)) continue;
                var flat = to - from; flat.y = 0;
                if (Mathf.Abs(to.y - from.y) > flat.magnitude * 0.35f) continue;
                // A clear walk (knees and head) and both ends in the sentry's view.
                if (Physics.Linecast(from + head * 0.3f, to + head * 0.3f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)
                    || Physics.Linecast(from + head, to + head, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)
                    || Physics.Linecast(eye, from + head, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)
                    || Physics.Linecast(eye, to + head, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)) continue;
                heading = flat.normalized;
                across = Vector3.Cross(Vector3.up, heading);
                Deserter = VantageDeserter.Spawn(levels.SoldierPrefab, from + Vector3.up * 0.05f, heading);
                Debug.Log($"[Vantage] Intro: deserter walks from {from:F1} to {to:F1} ({ring.OutsidePlot(from):F0}–{ring.OutsidePlot(to):F0} m past the plot).");
                return;
            }
            Debug.Log("[Vantage] Intro: no open ground in the slab sentry's view; the intro runs without the deserter.");
        }

        /// <summary>The point straight out from the plot's centre that is `distance` past the plot.</summary>
        private static Vector3 along(VantageBoundary ring, Vector3 centre, Vector3 dir, float distance)
        {
            var p = centre;
            for (int i = 0; i < 800 && ring.OutsidePlot(p) < distance; i++) p += dir * 0.5f;
            return p;
        }

        private static bool ground(Vector3 above, out Vector3 point)
        {
            var hit = Physics.Raycast(above + Vector3.up * 60f, Vector3.down, out var h, 200f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore);
            point = hit ? h.point : above;
            return hit;
        }

        /// <summary>He walks, the sentry aims and glints, a warning shot (he runs), a glint, the shot that kills him.</summary>
        private void runDeserter(float t)
        {
            if (Deserter == null) return;
            if (!walking && t >= WalkAt) { walking = true; Deserter.Move(0.5f); }
            var sentry = slabSentry();
            if (sentry == null || sentry.IsDead || killed) return;
            if (t >= AimAt) sentry.HoldAim(Deserter.AimPoint, 1f);
            sentry.Glint(Mathf.Max(glint(t, WarnAt), glint(t, KillAt)));
            if (!WarningShotFired && t >= WarnAt)
            {
                WarningShotFired = true;
                var miss = Deserter.transform.position + heading * 1.8f + across * 0.7f;
                if (ground(miss, out var dirt)) miss = dirt;
                sentry.ScriptedShot(miss, true);
                Deserter.Move(1f);
            }
            if (t >= KillAt)
            {
                killed = true;
                sentry.ScriptedShot(Deserter.AimPoint, false);
                Deserter.Kill(sentry.gameObject);
            }
        }

        private static float glint(float t, float shot) => t < shot - GlintTime || t >= shot ? 0f : (t - (shot - GlintTime)) / GlintTime;

        /// <summary>
        /// Shot 2's camera: ahead of the deserter and to one side, low, looking back past him at the tower and the
        /// sentry above; it stops following where he falls. Without a deserter it eases toward the sentry instead.
        /// </summary>
        private void deserterView(Vector3 sentry, Vector3 sentryAt, out Vector3 position, out Vector3 look)
        {
            if (Deserter == null)
            {
                position = Vector3.Lerp(p1, sentryAt, 0.35f);
                look = sentry;
                return;
            }
            if (!killed) fallen = Deserter.transform.position;
            var chest = Deserter.AimPoint - Deserter.transform.position;
            position = fallen + heading * 6.5f + across * 2.2f + chest * 1.2f;
            if (ground(position, out var floor)) position.y = Mathf.Max(position.y, floor.y + chest.y);
            look = Vector3.Lerp(fallen + chest, sentry, 0.35f);
        }

        /// <summary>
        /// Over the sentry's shoulder: behind it and a little above and to the side, looking past it at the deserter
        /// (wide, then zoomed in: sentryZoom), pulled in when the slab or the tower is in the way.
        /// </summary>
        private void sentryShoulder(Vector3 sentry, float zoom, out Vector3 position, out Vector3 target)
        {
            target = Deserter != null && !killed ? Deserter.AimPoint : fallen + (Deserter != null ? (Deserter.AimPoint - Deserter.transform.position) * 0.4f : Vector3.zero);
            var to = flat(target - sentry);
            to = to.sqrMagnitude > 0.01f ? to.normalized : EntranceFacing;
            // Behind and beside it, a little above: in the wide frame the sentry fills the lower corner; zoomed in, only
            // the deserter is left. Low beside it while wide; rising as it zooms, high enough to look past the slab's
            // edge. The side with more room is chosen once, as the shot opens (a wall or crate on one side pulled the
            // camera in so close that the sentry fell out of the frame).
            Vector3 want(float side) => sentry - to * 2.1f + Vector3.Cross(Vector3.up, to) * side + Vector3.up * Mathf.Lerp(0.5f, 1.4f, zoom);
            if (shoulderSide == 0f) shoulderSide = room(sentry, want(1f)) >= room(sentry, want(-1f)) ? 1f : -1f;
            var spot = want(shoulderSide);
            var d = spot - sentry;
            position = sentry + d.normalized * Mathf.Min(d.magnitude, room(sentry, spot));
        }

        /// <summary>How far the camera can go from the sentry toward a spot before something solid is in the way.</summary>
        private static float room(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return Physics.SphereCast(from, 0.3f, d.normalized, out var hit, d.magnitude, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0.4f, hit.distance - 0.3f) : d.magnitude;
        }

        private float shoulderSide;

        private static float zoomAt(float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ZoomFrom, ZoomTo, t));

        /// <summary>The long lens of the sentry shot: the deserter about ShotHeight pixels tall (of 1080), however far.</summary>
        private float sentryZoom(Vector3 from)
        {
            if (Deserter == null) return this.fov;
            var distance = Mathf.Max(1f, Vector3.Distance(from, Deserter.AimPoint));
            var fov = 2f * Mathf.Atan(1.8f * 1080f / ShotHeight / (2f * distance)) * Mathf.Rad2Deg;
            return Mathf.Clamp(fov, MinZoom, SentryWide);
        }

        /// <summary>His body from a little above, close: it in the lower third, the tower and the sentry behind.</summary>
        private void bodyView(Vector3 sentry, Vector3 watchAt, Vector3 watch, out Vector3 position, out Vector3 look)
        {
            if (Deserter == null) { position = watchAt; look = watch; return; }
            var toSentry = flat(sentry - fallen);
            toSentry = toSentry.sqrMagnitude > 0.01f ? toSentry.normalized : -heading;
            position = fallen - toSentry * 4.5f + across * 1.6f + Vector3.up * 1.7f;
            if (ground(position, out var floor)) position.y = Mathf.Max(position.y, floor.y + 1.4f);
            look = fallen + toSentry * 2.5f + Vector3.up * 0.7f;
        }

        #endregion

        private VantageSentry slabSentry()
        {
            foreach (var s in VantageSentries.All)
                if (s != null && s.name == SlabSentry) return s;
            return null;
        }

        /// <summary>A sentry's chest, or the middle of its route when it is missing (dead earlier in the run).</summary>
        private Vector3 sentryPoint(string name, int fallbackRoute)
        {
            foreach (var s in VantageSentries.All)
                if (s != null && s.name == name) return s.transform.position + Vector3.up * 1.4f;
            var spawner = FindAnyObjectByType<VantageSentries>();
            if (spawner != null && spawner.Routes.Count > fallbackRoute && spawner.Routes[fallbackRoute].Points.Count > 0)
            {
                var pts = spawner.Routes[fallbackRoute].Points;
                return pts[pts.Count / 2] + Vector3.up * 1.4f;
            }
            return towerCentre;
        }

        /// <summary>A camera spot looking at `target` from outside the tower: `distance` out and `height` up.</summary>
        private Vector3 framing(Vector3 target, float distance, float height)
        {
            var outward = target - towerCentre; outward.y = 0;
            if (outward.sqrMagnitude < 0.01f) outward = EntranceFacing;
            return target + outward.normalized * distance + Vector3.up * height;
        }

        #region Overlay and sound

        /// <summary>The letterbox and subtitles (VantageLetterbox); black at first unless the menu's camera flies on.</summary>
        private void buildOverlay()
        {
            overlay = new VantageLetterbox("VANTAGE Intro", 60);
            overlay.Cover.color = Color.black;
        }

        /// <summary>Which caption shows when: (start, end) per caption, inside its shot.</summary>
        private static (float start, float end) captionTime(int shot) => shot switch
        {
            0 => (0.3f, Shot1 - 0.3f),
            1 => (Shot1 + 0.6f, SentryCut),
            2 => (SentryCut + 0.1f, BodyCut),
            3 => (BodyCut + 0.3f, ShotDeserter + 0.4f),
            PistolCaption => (ShotClimb + 1.2f, Length - 0.7f),   // gone before the bars slide out
            // A climb stop: shown as the camera slows into it, through the hold, gone as it moves on.
            _ => (StopAt(shot - FirstStopCaption) - 0.7f, StopAt(shot - FirstStopCaption) + Hold + 0.3f),
        };

        private void updateOverlay(float t)
        {
            if (overlay == null) return;
            // Bars slide in over the first half second and out over the last.
            overlay.Bars = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((Length - t) / 0.6f);
            overlay.Cover.color = fromMenu ? Color.clear : new Color(0, 0, 0, 1f - Mathf.Clamp01(t / 0.8f));
            var shot = -1;
            for (int i = 0; i < Captions.Length; i++)
            {
                var (s, e) = captionTime(i);
                if (t >= s && t < e) shot = i;
            }
            var a = 0f;
            if (shot >= 0) { var (start, end) = captionTime(shot); a = VantageLetterbox.Fade(t, start, end); }
            overlay.Subtitle(shot, shot >= 0 ? Kickers[shot] : "", shot >= 0 ? Captions[shot] : "", a, shot == 0);
        }

        #endregion
    }
}
