using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Sound as wayfinding: one diegetic loop at the player's next goal (a PA speaker at the end of the lockdown route,
    /// a radio by the rifle, a phone by the key, the key slot beeping, the stairs up, wind through the L3 breach, the
    /// helicopter's radio on the pad). Only the current step plays, only while the player is on that step's floor, and
    /// never in a cutscene, on the title screen or while dead. Fights have none: the enemies lead there.
    /// The steps' anchors are set by Vantage → Tower → Set Up Tower (Blender names); the order is <see cref="evaluate"/>.
    /// Design: docs/superpowers/specs/2026-11-09-guide-sound-design.md.
    /// </summary>
    public class VantageGoalSound : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            public string Name;
            public string Event;
            [Tooltip("The object the sound plays from (set by Setup).")]
            public Transform Anchor;
            [Tooltip("The level the player must be on to hear it (0 = level 1, 3 = the helipad).")]
            public int Floor;
        }

        // Indices into Steps (the spec's order).
        public const int L1Lockdown = 0, L1Cleared = 1, FindRifle = 2, FindKey = 3, UseKey = 4, L2GateOpen = 5, RobotRoomOpen = 6, L3Cleared = 7, ReachPad = 8;

        public List<Step> Steps = new List<Step>
        {
            new Step { Name = "L1 lockdown", Event = VantageSounds.GuidePa, Floor = 0 },
            new Step { Name = "L1 cleared", Event = VantageSounds.GuideStairs, Floor = 0 },
            new Step { Name = "Find the rifle", Event = VantageSounds.GuideRadio, Floor = 1 },
            new Step { Name = "Find the key", Event = VantageSounds.GuidePhone, Floor = 1 },
            new Step { Name = "Use the key", Event = VantageSounds.KeySlotBeep, Floor = 1 },
            new Step { Name = "L2 gate open", Event = VantageSounds.GuideStairs, Floor = 1 },
            new Step { Name = "Robot room open", Event = VantageSounds.GuideWind, Floor = 2 },
            new Step { Name = "L3 cleared", Event = VantageSounds.GuideStairs, Floor = 2 },
            new Step { Name = "Reach the pad", Event = VantageSounds.GuideHeliRadio, Floor = 3 },
        };

        [Tooltip("Blender names the state is read from (doors, trigger, key slot).")]
        public string RobotRoomDoor = "L3_DOOR_RobotRoom_LOCKED";
        public string OpenAreaTrigger = "TRIGGER_L3_OpenArea_Enter";
        public string Rifle = "Rifle";
        public string Key = "Key";
        public float PollInterval = 0.25f;
        public float StepFade = 1f;
        public float FloorFade = 0.5f;
        [Tooltip("A new floor under the player counts after it has held this long (no churn when the player hesitates on the stairs between two floors).")]
        public float FloorDelay = 0.75f;

        [Header("Level 3 wind (2026-12-09, the user: it started too early; it should blast as the player steps out)")]
        [Tooltip("GUIDE_Wind no longer leads to the breach. It bursts in when the player enters the open area: up in this many seconds, ...")]
        public float WindBlastIn = 0.3f;
        [Tooltip("... at this many times its Sound Board volume (at most full volume), held this long, ...")]
        public float WindBlastGain = 1.6f;
        public float WindBlastHold = 1.2f;
        [Tooltip("... then down over this many seconds to this fraction of its Sound Board volume.")]
        public float WindSettleTime = 4f;
        [Range(0f, 1f)] public float WindSettle = 0.75f;
        [Tooltip("Back inside (out of the open area, still on level 3): this fraction of the settled wind.")]
        [Range(0f, 1f)] public float WindInside = 0.3f;
        [Tooltip("How far around the open-area trigger counts as outside (m).")]
        public float WindAreaMargin = 3f;

        public static VantageGoalSound Instance { get; private set; }
        /// <summary>The current step (−1 = none).</summary>
        public int Current { get; private set; } = -1;
        public string CurrentName => Current >= 0 ? Steps[Current].Name : "none";
        public Transform Anchor => Current >= 0 ? Steps[Current].Anchor : null;
        /// <summary>Whether the current step is heard now (on its floor, not silenced).</summary>
        public bool Audible { get; private set; }
        /// <summary>Step changes since the scene loaded (for the bot).</summary>
        public int Changes { get; private set; }
        public AudioSource Source => source;
        /// <summary>The player has gone out into the L3 open area.</summary>
        public bool OpenAreaEntered => openArea != null && openArea.Fired;

        private AudioSource source;
        private float baseVolume = 1f, nextPoll, floorSince;
        private string sourceEvent;
        private int floor = int.MinValue, rawFloor = int.MinValue;
        private VantageArsenal arsenal;
        private VantageInteract slot;
        private VantageTrigger openArea;
        private VantageDoor robotDoor;
        private AudioSource wind;
        private float windStart, windArea;
        private Bounds openBounds;
        private bool haveOpenBounds;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            var slot = FindAnyObjectByType<VantageKeySlot>();
            this.slot = slot != null ? slot.GetComponent<VantageInteract>() : null;
            foreach (var t in FindObjectsByType<VantageTrigger>(FindObjectsSortMode.None))
                if (t.name == OpenAreaTrigger) openArea = t;
            var area = openArea != null ? openArea.GetComponent<Collider>() : null;
            if (area != null) { openBounds = area.bounds; openBounds.Expand(WindAreaMargin * 2f); haveOpenBounds = true; }
        }

        private void Update()
        {
            if (Time.time >= nextPoll)
            {
                nextPoll = Time.time + PollInterval;
                poll();
            }
            if (source != null)
            {
                // The step's Sound Board volume, live (2026-11-25: a change while it played was pulled back).
                if (sourceEvent != null) baseVolume = VantageAudio.EventVolume(sourceEvent);
                var target = Audible ? baseVolume : 0f;
                source.volume = Mathf.MoveTowards(source.volume, target, baseVolume * Time.deltaTime / Mathf.Max(0.01f, FloorFade));
            }
            updateWind();
        }

        /// <summary>
        /// The level 3 wind: silent until the player steps into the open area, then a blast (WindBlastIn up to
        /// WindBlastGain × its volume, WindBlastHold), settling to WindSettle over WindSettleTime. 2D, so it is all
        /// around the player outside; back inside on level 3 it drops to WindInside; off the floor, in a cutscene or
        /// dead it is silent; it ends when level 3 is behind the player.
        /// </summary>
        private void updateWind()
        {
            var levels = VantageTowerLevels.Instance;
            if (wind == null)
            {
                if (!OpenAreaEntered || levels == null || levels.Current != 2) return;
                wind = VantageAudio.PlayLoop(VantageSounds.GuideWind, null);
                if (wind == null) return;
                wind.volume = 0f;
                windStart = Time.time;
                windArea = 1f;
                Debug.Log("[Vantage] Wind: the open area entered, blast.");
                return;
            }
            if (levels == null || levels.Current > 2 || levels.Completed) { VantageAudio.Stop(wind, 2f); wind = null; return; }
            var player = VantageEvents.ActivePlayer();
            var hearable = player != null && floor == 2 && !VantageCinematic.Active && !VantageMainMenu.GamePaused;
            var outside = player != null && (!haveOpenBounds || openBounds.Contains(player.transform.position));
            windArea = Mathf.MoveTowards(windArea, outside ? 1f : WindInside, Time.deltaTime / 1.5f);
            var vol = VantageAudio.EventVolume(VantageSounds.GuideWind);
            var peak = Mathf.Min(1f, vol * WindBlastGain);
            var t = Time.time - windStart;
            float level;
            if (t < WindBlastIn) level = peak * (t / Mathf.Max(0.01f, WindBlastIn));
            else if (t < WindBlastIn + WindBlastHold) level = peak;
            else level = Mathf.Lerp(peak, vol * WindSettle, Mathf.SmoothStep(0f, 1f, (t - WindBlastIn - WindBlastHold) / Mathf.Max(0.01f, WindSettleTime)));
            var target = hearable ? level * windArea : 0f;
            wind.volume = t < WindBlastIn + WindBlastHold ? target : Mathf.MoveTowards(wind.volume, target, Time.deltaTime / Mathf.Max(0.01f, FloorFade));
        }

        private void poll()
        {
            var player = VantageEvents.ActivePlayer();
            var levels = VantageTowerLevels.Instance;
            if (arsenal == null && player != null) arsenal = player.GetComponent<VantageArsenal>();
            if (robotDoor == null) robotDoor = VantageDoor.Find(RobotRoomDoor);

            // The player's floor, debounced: a new floor counts once it has held FloorDelay (the first reading at once).
            var raw = player != null && levels != null ? levels.LevelAt(player.transform.position) : -1;
            if (raw != rawFloor) { rawFloor = raw; floorSince = Time.time; }
            if (this.floor == int.MinValue || Time.time - floorSince >= FloorDelay) this.floor = raw;
            var floor = this.floor;
            var step = levels != null ? evaluate(levels, floor) : -1;
            if (step != Current) change(step);

            var menu = VantageMainMenu.Instance != null && VantageMainMenu.Instance.Showing;
            Audible = Current >= 0 && player != null && !VantageCinematic.Active && !menu && floor == Steps[Current].Floor;
        }

        /// <summary>The spec's goal ladder: the first step whose condition holds, or −1.</summary>
        private int evaluate(VantageTowerLevels levels, int floor)
        {
            if (VantageAlarm.Instance != null && VantageAlarm.Instance.Active) return L1Lockdown;
            var current = levels.Current;
            var finale = levels.Levels.Count - 1;
            if (current == 1)
            {
                if (floor <= 0) return L1Cleared;   // still below level 2 (also just outside the footprint): go up
                if (arsenal != null && !arsenal.IsUnlocked(Rifle)) return FindRifle;
                var used = slot != null && slot.Used;
                if (!used && !VantageInventory.Has(Key)) return FindKey;
                if (!used) return UseKey;
                return -1;   // key in: clear the floor
            }
            if (current == 2)
            {
                if (floor == 1) return L2GateOpen;
                var open = robotDoor != null && !robotDoor.IsLocked;
                return open && (openArea == null || !openArea.Fired) ? RobotRoomOpen : -1;
            }
            if (current == finale)
            {
                if (floor >= 0 && floor < finale) return L3Cleared;
                return !levels.BossSpawned ? ReachPad : -1;
            }
            return -1;
        }

        private void change(int step)
        {
            if (source != null) VantageAudio.Stop(source, StepFade);
            source = null;
            Current = step;
            Changes++;
            if (step < 0 || Steps[step].Anchor == null) return;
            if (step == RobotRoomOpen) return;   // silent step (2026-12-09): the wind blasts in the open area instead (updateWind); the arrow still uses its anchor
            // An empty step plays the user's radio (GUIDE_Radio) from its anchor until its own sound exists (2026-11-16:
            // the synthesised two-tone pulse in its place sounded like a heart monitor, all through level 1); with no
            // radio either, it is silent.
            var radio = VantageAudio.Clips(VantageSounds.GuideRadio);
            source = VantageAudio.PlayLoop(Steps[step].Event, Steps[step].Anchor, radio != null && radio.Length > 0 ? radio[0] : null);
            if (source == null) return;
            baseVolume = source.volume;
            sourceEvent = Steps[step].Event;
            source.volume = 0f;   // fades in (Update), also when it starts off-floor
        }
    }
}
