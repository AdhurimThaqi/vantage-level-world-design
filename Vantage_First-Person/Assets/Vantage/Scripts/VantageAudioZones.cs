using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The sound of the space the player is in: outside, level 1, level 2, level 3 or the helipad (the level brain's
    /// own areas, so a re-export keeps working). A new zone counts once it has held for Settle seconds (no flapping at
    /// the top of a stair flight); then its ambience bed fades in over the old one and the mixer's reverb eases to the
    /// zone's preset (exposed parameters ReverbRoom, ReverbDecay, ReverbWet). On level 3 the debris one-shots crumble
    /// around the player now and then. The presets are the user's to tune.
    /// </summary>
    public class VantageAudioZones : MonoBehaviour
    {
        [Serializable]
        public class Zone
        {
            public string Name;
            public string Bed;
            [Tooltip("SFX Reverb room level (mB, -10000 to 0).")]
            public float Room;
            [Tooltip("SFX Reverb decay time (s).")]
            public float Decay;
            [Tooltip("Send level from SFX/Voice to the Reverb group (dB).")]
            public float Wet;
        }

        public List<Zone> Zones = new List<Zone>
        {
            new Zone { Name = "Outside", Bed = VantageSounds.AmbExterior, Room = -3000f, Decay = 0.6f, Wet = -20f },
            new Zone { Name = "Level 1", Bed = VantageSounds.AmbL1, Room = -1200f, Decay = 0.8f, Wet = -10f },
            new Zone { Name = "Level 2", Bed = VantageSounds.AmbL2, Room = -800f, Decay = 1.8f, Wet = -6f },
            new Zone { Name = "Level 3", Bed = VantageSounds.AmbL3, Room = -1500f, Decay = 1.1f, Wet = -12f },
            new Zone { Name = "Helipad", Bed = VantageSounds.AmbHelipad, Room = -6000f, Decay = 0.3f, Wet = -30f },
        };
        [Tooltip("Seconds for the bed crossfade and the reverb change.")]
        public float Fade = 2f;
        public float Poll = 0.25f;
        [Tooltip("A new zone must hold this long before it counts.")]
        public float Settle = 0.75f;
        [Tooltip("Seconds between debris crumbles on level 3 (random in this range).")]
        public Vector2 DebrisEvery = new Vector2(6f, 14f);
        [Header("Level 3 (2026-12-09, the user: its wind started early, on the stairs; it should hit as the player arrives)")]
        [Tooltip("Level 3 counts only once the player stands on its floor (not on the flight below it), ...")]
        public bool Level3OnFloor = true;
        [Tooltip("... after this long (s), ...")]
        public float Level3Settle = 0.2f;
        [Tooltip("... and its bed comes in this fast (s): a blast instead of a slow fade.")]
        public float Level3Fade = 0.5f;

        public int Current { get; private set; } = -1;
        public string ActiveBed => Current >= 0 && Current < Zones.Count ? Zones[Current].Bed : null;
        /// <summary>How many zone changes since the scene loaded.</summary>
        public int Changes { get; private set; }

        private const int Level3 = 3;
        private AudioSource bed, fading;
        private float nextPoll, candidateSince, fadeStart = -100f, nextDebris, bedTarget, fadingFrom;
        private bool blending;
        private float changeFade = 2f;
        private int candidate = -1;
        private Zone from, to;

        private bool silenced;

        /// <summary>The bed fades out for good (the ending: only the end music is left).</summary>
        public void Silence(float fade)
        {
            silenced = true;
            VantageAudio.Stop(bed, fade);
            VantageAudio.Stop(fading, fade);
            bed = fading = null;
        }

        private void Update()
        {
            if (silenced) return;
            if (Time.time >= nextPoll)
            {
                nextPoll = Time.time + Poll;
                var zone = zoneNow();
                if (zone != candidate) { candidate = zone; candidateSince = Time.time; }
                var settle = Current < 0 ? 0f : zone == Level3 && Level3OnFloor ? Level3Settle : Settle;
                if (zone >= 0 && zone != Current && Time.time - candidateSince >= settle) enter(zone);
            }
            blend();
            debris();
        }

        private int zoneNow()
        {
            var player = VantageEvents.ActivePlayer();
            var levels = VantageTowerLevels.Instance;
            if (player == null || levels == null) return -1;
            var zone = levels.LevelAt(player.transform.position) + 1;   // -1 outside → 0
            if (zone == Level3 && Level3OnFloor && levels.LevelOnFloor(player.transform.position) + 1 != Level3) zone = Level3 - 1;   // still on the flight up
            return Mathf.Clamp(zone, 0, Zones.Count - 1);
        }

        private void enter(int zone)
        {
            from = Current >= 0 ? Zones[Current] : Zones[zone];
            to = Zones[zone];
            Current = zone;
            Changes++;
            if (fading != null) VantageAudio.Stop(fading);
            fading = bed;
            fadingFrom = fading != null ? fading.volume : 0f;
            // No synthesised stand-in (2026-11-16): the filtered-noise wind outside sounded like a broken speaker.
            bed = VantageAudio.PlayLoop(to.Bed, null);
            bedTarget = VantageAudio.Has(to.Bed) ? VantageAudio.Instance.Bank.Find(to.Bed).Volume : 0.5f;
            if (bed != null) bed.volume = 0f;
            fadeStart = Time.time;
            changeFade = zone == Level3 && Level3OnFloor && from != null && Zones.IndexOf(from) < Level3 ? Level3Fade : Fade;
            blending = true;
            Debug.Log($"[Vantage] Audio zone: {to.Name} at {Time.timeSinceLevelLoad:F1} s (bed {(bed != null ? to.Bed : "none")}, reverb room {to.Room} decay {to.Decay} wet {to.Wet}, {changeFade} s blend).");
        }

        /// <summary>The bed crossfade and the reverb ease, while a change is under way.</summary>
        private void blend()
        {
            if (!blending) return;
            var k = Mathf.Clamp01((Time.time - fadeStart) / Mathf.Max(0.01f, changeFade));
            if (bed != null) bed.volume = (VantageAudio.Has(to.Bed) ? VantageAudio.EventVolume(to.Bed) : bedTarget) * k;   // live Sound Board volume
            if (fading != null) fading.volume = fadingFrom * (1f - k);
            var s = Mathf.SmoothStep(0f, 1f, k);
            VantageAudio.SetParameter("ReverbRoom", Mathf.Lerp(from.Room, to.Room, s));
            VantageAudio.SetParameter("ReverbDecay", Mathf.Lerp(from.Decay, to.Decay, s));
            VantageAudio.SetParameter("ReverbWet", Mathf.Lerp(from.Wet, to.Wet, s));
            if (k < 1f) return;
            if (fading != null) { VantageAudio.Stop(fading); fading = null; }
            blending = false;
        }

        private void debris()
        {
            if (Current != Level3 || Time.time < nextDebris) return;
            nextDebris = Time.time + UnityEngine.Random.Range(DebrisEvery.x, DebrisEvery.y);
            if (!VantageAudio.Has(VantageSounds.AmbDebris)) return;
            var player = VantageEvents.ActivePlayer();
            if (player == null) return;
            var dir = Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0) * Vector3.forward;
            VantageAudio.Play(VantageSounds.AmbDebris, player.transform.position + dir * UnityEngine.Random.Range(6f, 15f) + Vector3.up * 2f);
        }
    }
}
