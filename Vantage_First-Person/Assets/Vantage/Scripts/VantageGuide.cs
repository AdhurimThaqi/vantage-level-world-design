using TMPro;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The objective, always in words (2026-11-30, tester feedback: "a guide for the key … for everything necessary").
    /// Top-right of the HUD: what to do now and how; it follows the same ladder as the goal arrow and the guide sound.
    /// Built by VantagePlayerHUD inside its HUD root, so it hides with it. The spoken lines are VantageVoice's.
    /// </summary>
    public class VantageGuide : MonoBehaviour
    {
        /// <summary>One objective: title and how-to on the HUD.</summary>
        public sealed class Objective
        {
            public readonly string Title, Detail;
            public Objective(string title, string detail)
            {
                Title = title;
                Detail = detail;
            }
        }

        public static readonly Objective
            GetPistol = new Objective("Get the pistol", "It lies in front of the tower entrance"),
            EnterTower = new Objective("Enter the tower", "Go in through the front entrance"),
            ClearGround = new Objective("Search the ground floor", "Find the way up"),
            Lockdown = new Objective("Survive the lockdown", "Kill every soldier and the turret"),
            StairsToArmory = new Objective("Go up to level 2", "The red stair shutter is open"),
            TakeRifle = new Objective("Take the rifle", "Follow the radio"),
            ClearArmory = new Objective("Clear the armory", "Kill the soldiers to open the office"),
            FindKey = new Objective("Find the key", "On the office desk: follow the ringing phone"),
            UseKey = new Objective("Use the key", "At the key slot: press E"),
            ClearSecond = new Objective("Clear the floor", "Kill the last enemies to open the gate"),
            StairsToThird = new Objective("Go up to level 3", "The stairwell gate is open"),
            ClearThird = new Objective("Clear the rooms", "Kill the soldiers inside to open the next room"),
            Breach = new Objective("Go out through the breach", "Take the grenades in the next room first"),
            OpenArea = new Objective("Clear the open area", "The robot is armoured: rifle or grenades"),
            StairsToRoof = new Objective("Go up to the helipad", "Take the outside stairs"),
            ReachPad = new Objective("Reach the helipad", "Step onto the landing pad"),
            Boss = new Objective("Destroy the machine", "Rifle or grenades. Flank it while the helicopter draws its fire");

        public float PollInterval = 0.25f;
        [Tooltip("Seconds the title lights up when the objective changes.")]
        public float Highlight = 2.5f;
        public string PistolName = "Pistol";

        public static VantageGuide Instance { get; private set; }
        public Objective Current { get; private set; }

        private TMP_Text head, title, detail;
        private VantageArsenal arsenal;
        private CoverShooter.CharacterHealth health;
        private float nextPoll, changedAt = -100f;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void Build(RectTransform hud)
        {
            var tr = new Vector2(1, 1);
            VantageUI.Image(VantageUI.Rect("Objective Shade", hud, tr, new Vector2(180, 130), new Vector2(900, 420)), new Color(0, 0, 0, 0.4f), VantageUI.Shade);
            head = VantageUI.Text(hud, "Objective Head", 20, TextAlignmentOptions.TopRight, tr, new Vector2(-56, -40), new Vector2(600, 26));
            head.color = VantageUI.Muted;
            title = VantageUI.Text(hud, "Objective", 36, TextAlignmentOptions.TopRight, tr, new Vector2(-56, -62), new Vector2(600, 42));
            detail = VantageUI.Text(hud, "Objective Detail", 24, TextAlignmentOptions.TopRight, tr, new Vector2(-56, -104), new Vector2(420, 60));
            detail.textWrappingMode = TextWrappingModes.Normal;
            head.text = title.text = detail.text = "";
        }

        private void Start()
        {
            arsenal = GetComponent<VantageArsenal>();
            health = GetComponent<CoverShooter.CharacterHealth>();
        }

        private void Update()
        {
            if (title == null) return;
            if (Time.time >= nextPoll)
            {
                nextPoll = Time.time + PollInterval;
                poll();
            }
            var glow = Mathf.Clamp01(1f - (Time.time - changedAt) / Mathf.Max(0.1f, Highlight));
            title.color = Color.Lerp(Color.white, VantageUI.Accent, glow);
        }

        private void poll()
        {
            var alive = health == null || health.Health > 0f;
            if (!alive) return;
            var next = evaluate();
            if (next != Current)
            {
                Current = next;
                changedAt = Time.time;
                head.text = next == null || next.Title.Length == 0 ? "" : "OBJECTIVE";
                title.text = next == null ? "" : VantageUI.Caps(next.Title);
                detail.text = next == null ? "" : VantageUI.Caps(next.Detail);
            }
        }

        /// <summary>The objective of the moment; null before the levels run.</summary>
        private Objective evaluate()
        {
            var levels = VantageTowerLevels.Instance;
            if (levels == null || levels.Current < 0) return null;
            if (levels.Completed || levels.BossDead) return null;
            if (arsenal != null && !arsenal.IsUnlocked(PistolName)) return GetPistol;
            var alarm = VantageAlarm.Instance;
            if (alarm != null && alarm.Active) return Lockdown;
            if (levels.Current == 0) return levels.LevelAt(transform.position) < 0 ? EnterTower : ClearGround;
            if (levels.BossSpawned) return Boss;

            var guide = VantageGoalSound.Instance;
            switch (guide != null ? guide.Current : -1)
            {
                case VantageGoalSound.L1Cleared: return StairsToArmory;
                case VantageGoalSound.FindRifle: return TakeRifle;
                case VantageGoalSound.FindKey: return levels.SecondWavePending ? ClearArmory : FindKey;
                case VantageGoalSound.UseKey: return UseKey;
                case VantageGoalSound.L2GateOpen: return StairsToThird;
                case VantageGoalSound.RobotRoomOpen: return Breach;
                case VantageGoalSound.L3Cleared: return StairsToRoof;
                case VantageGoalSound.ReachPad: return ReachPad;
            }
            // No place to go: the level's enemies are the goal. (Between two levels, or just cleared: the last objective.)
            if (guide == null || !levels.PlayerOnCurrentLevel || levels.Remaining == 0) return Current;
            if (levels.Current == 1) return ClearSecond;
            if (levels.Current == 2) return guide.OpenAreaEntered ? OpenArea : ClearThird;
            return Current;
        }
    }
}
