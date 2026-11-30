using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// The robots' health bar on the HUD, bottom-centre (2026-11-23, the user's request: "so the player knows how much
    /// he needs to fight"). One bar for the robot the player is fighting: the L3 heavy robot once it fights, is hit or
    /// stands within its engage range on the player's floor; the boss from the end of its reveal until it dies. Its
    /// name, "Rifle only" when the pistol bounces off, a trailing chunk for the damage just dealt, and on the boss a tick
    /// at the helicopter's floor (its cannon never takes the boss below it: the rest is the player's). After a death the
    /// bar drains and fades out. Built by VantagePlayerHUD under its HUD root, so it hides with the HUD (cutscenes,
    /// pause, death, end screen).
    /// </summary>
    public class VantageBossBar : MonoBehaviour
    {
        public string RobotName = "Heavy robot";
        public string BossName = "Assault mech";
        [Tooltip("Width of the bar in canvas pixels.")]
        public float Width = 640f;
        [Tooltip("Seconds the bar stays after the robot dies (drained, then faded).")]
        public float AfterDeath = 1.6f;

        public static VantageBossBar Instance { get; private set; }
        /// <summary>The robot shown, or null.</summary>
        public VantageHeavyRobot Shown { get; private set; }
        public bool Visible => group != null && group.alpha > 0f;

        private RectTransform root, floorTick;
        private CanvasGroup group;
        private Image fill, trail;
        private TMP_Text nameText, note;
        private float trailValue = 1f, deadAt = -1f, nextPick;
        private VantageHeavyRobot robot;
        private bool wasBoss;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Builds the bar under the HUD root.</summary>
        public void Build(RectTransform hud)
        {
            var bc = new Vector2(0.5f, 0f);
            root = VantageUI.Rect("Robot Health", hud, bc, new Vector2(0, 118), new Vector2(Width, 64));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            VantageUI.Image(VantageUI.Rect("Shade", root, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(Width + 360, 260)), new Color(0, 0, 0, 0.35f), VantageUI.Shade);
            nameText = VantageUI.Text(root, "Name", 30, TextAlignmentOptions.BottomLeft, new Vector2(0, 0.5f), new Vector2(0, 16), new Vector2(Width * 0.6f, 34));
            note = VantageUI.Text(root, "Note", 20, TextAlignmentOptions.BottomRight, new Vector2(1, 0.5f), new Vector2(0, 18), new Vector2(Width * 0.5f, 26));
            note.color = VantageUI.Accent;
            fill = VantageUI.Bar(root, "Bar", new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(Width, 12), VantageUI.Danger, out trail);
            floorTick = VantageUI.Rect("Helicopter Floor", fill.transform.parent, new Vector2(0.3f, 0.5f), Vector2.zero, new Vector2(3, 22));
            floorTick.pivot = new Vector2(0.5f, 0.5f);
            VantageUI.Image(floorTick, VantageUI.Muted);
            floorTick.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (root == null) return;
            if (Time.time >= nextPick) { nextPick = Time.time + 0.25f; pick(); }
            var robot = this.robot;
            var target = 0f;
            if (robot != null)
            {
                var max = Mathf.Max(1f, robot.MaxHealth);
                var fraction = robot.IsDead ? 0f : Mathf.Clamp01(robot.Health / max);
                if (robot.IsDead && deadAt < 0f) deadAt = Time.time;
                fill.fillAmount = fraction;
                // The chunk just lost lingers, then slides down to the bar.
                trailValue = fraction > trailValue ? fraction : Mathf.MoveTowards(trailValue, fraction, Time.deltaTime * 0.6f);
                trail.fillAmount = trailValue;
                target = deadAt < 0f ? 1f : Mathf.Clamp01(1f - (Time.time - deadAt - AfterDeath * 0.5f) / (AfterDeath * 0.5f));
                if (deadAt >= 0f && Time.time - deadAt > AfterDeath) { this.robot = null; Shown = null; }
            }
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.deltaTime * 4f);
        }

        /// <summary>The robot to show: the boss once its reveal is over, else the L3 robot when it matters.</summary>
        private void pick()
        {
            if (robot != null && deadAt >= 0f) return;   // let a dead robot's bar drain first
            VantageHeavyRobot best = null;
            var levels = VantageTowerLevels.Instance;
            var player = VantageEvents.ActivePlayer();
            var robots = VantageHeavyRobot.All;
            for (int i = 0; i < robots.Count; i++)
            {
                var r = robots[i];
                if (r == null || r.IsDead) continue;
                if (r.IsBoss)
                {
                    if (!VantageBossReveal.Playing) { best = r; break; }
                    continue;
                }
                if (r.Engaging || r.Health < r.MaxHealth - 0.5f) { best = r; continue; }
                if (player == null || levels == null) continue;
                var near = (player.transform.position - r.transform.position).sqrMagnitude < r.EngageRange * r.EngageRange;
                if (near && levels.LevelAt(player.transform.position) == levels.LevelAt(r.transform.position)) best = r;
            }
            if (best == robot) return;
            if (best == null)
            {
                // Out of the fight (walked away, another floor): fade it, keep nothing.
                robot = null; Shown = null; return;
            }
            robot = best;
            Shown = best;
            deadAt = -1f;
            trailValue = Mathf.Clamp01(best.Health / Mathf.Max(1f, best.MaxHealth));
            if (wasBoss != best.IsBoss || string.IsNullOrEmpty(nameText.text))
            {
                wasBoss = best.IsBoss;
                nameText.text = VantageUI.Caps(best.IsBoss ? BossName : RobotName);
                note.text = best.RifleOnly ? VantageUI.Caps("Armoured: rifle only") : "";
            }
            var heli = VantageHelicopterSupport.Instance;
            var floor = best.IsBoss && heli != null ? heli.BossFloor : -1f;
            floorTick.gameObject.SetActive(floor > 0f);
            if (floor > 0f) { floorTick.anchorMin = floorTick.anchorMax = new Vector2(floor, 0.5f); }
        }
    }
}
