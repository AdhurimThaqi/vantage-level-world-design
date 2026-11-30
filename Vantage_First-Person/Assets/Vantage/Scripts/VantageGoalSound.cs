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
