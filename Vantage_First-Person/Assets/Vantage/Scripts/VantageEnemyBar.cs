using System.Collections.Generic;
using CoverShooter;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// Health bars over the enemies the player fights (2026-12-07, the user: the old bar under the crosshair was not
    /// clear, and after a kill it sometimes stayed). A small bar floats over the head of the enemy aimed at and of every
    /// enemy hit in the last few seconds, so it is clear whose health it is: a dark plate, the health in red, the chunk
    /// just lost in white sliding after it, a white flash on each hit, smaller further away. A kill is shown on the
    /// enemy itself: the bar empties, flashes, collapses and a red X pops where it was, gone within half a second.
    /// Never for the robots (VantageBossBar shows them). Added and built by VantagePlayerHUD under its HUD root, so it
    /// hides with the HUD.
    /// </summary>
    public class VantageEnemyBar : MonoBehaviour
    {
        [Tooltip("Width of a bar in canvas pixels (at close range).")]
        public float Width = 86f;
        [Tooltip("Seconds a bar stays over an enemy after it was last hit or aimed at.")]
        public float Linger = 3f;
        [Tooltip("Seconds the kill takes on screen (flash, collapse, X).")]
        public float DeathTime = 0.5f;
        [Tooltip("Height of the bar over the enemy's eyes (metres).")]
        public float OverHead = 0.55f;
        [Tooltip("Bars shrink to this size by FarDistance.")]
        [Range(0.3f, 1f)] public float FarScale = 0.65f;
        public float FarDistance = 35f;

        private const int Count = 5;

        private class Bar
        {
            public RectTransform Root, X;
            public CanvasGroup Group;
            public Image Fill, Trail, Plate;
            public GameObject Enemy;
            public CharacterHealth Health;
            public CharacterMotor Motor;
            public float Last, Shown = 1f, TrailValue = 1f, FlashAt = -10f, DeadAt = -1f;
        }

        private readonly Bar[] bars = new Bar[Count];
        private readonly Dictionary<GameObject, bool> checkedEnemy = new Dictionary<GameObject, bool>();
        private RectTransform hud;
        private CharacterMotor motor;
        private BaseActor player;

        public static VantageEnemyBar Instance { get; private set; }

        /// <summary>Bars on screen now (for checks).</summary>
        public int Showing { get; private set; }

        private void Awake()
        {
            Instance = this;
            motor = GetComponent<CharacterMotor>();
            player = GetComponent<BaseActor>();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Builds the bars under the HUD root.</summary>
        public void Build(RectTransform hud)
        {
            this.hud = hud;
            var c = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < Count; i++)
            {
                var b = new Bar();
                b.Root = VantageUI.Rect("Enemy Health " + i, hud, c, Vector2.zero, new Vector2(Width + 4, 12));
                b.Root.pivot = c;
                b.Group = b.Root.gameObject.AddComponent<CanvasGroup>();
                b.Group.blocksRaycasts = false;
                b.Group.alpha = 0f;
                VantageUI.Image(VantageUI.Stretch("Edge", b.Root), new Color(1f, 1f, 1f, 0.22f), VantageUI.Pixel);
                var inner = VantageUI.Rect("Plate", b.Root, c, Vector2.zero, new Vector2(Width + 2, 10));
                inner.pivot = c;
                b.Plate = VantageUI.Image(inner, new Color(0.04f, 0.04f, 0.05f, 0.85f), VantageUI.Pixel);
                b.Fill = VantageUI.Bar(inner, "Health", c, Vector2.zero, new Vector2(Width, 6), VantageUI.Danger, out b.Trail);
                b.Fill.transform.parent.GetComponent<RectTransform>().pivot = c;
                b.Trail.color = new Color(1f, 1f, 1f, 0.85f);
                b.X = VantageUI.Rect("Down", b.Root, c, Vector2.zero, new Vector2(26, 26));
                b.X.pivot = c;
                foreach (var angle in new[] { 45f, -45f })
                {
                    var stroke = VantageUI.Rect("Stroke", b.X, c, Vector2.zero, new Vector2(4, 26));
                    stroke.pivot = c;
                    stroke.localEulerAngles = new Vector3(0, 0, angle);
                    VantageUI.Image(stroke, VantageUI.Danger, VantageUI.Pixel);
                }
                b.X.gameObject.SetActive(false);
                b.Root.gameObject.SetActive(false);
                bars[i] = b;
            }
        }

        private void LateUpdate()
        {
            if (hud == null) return;
            var cam = Camera.main;
            track(motor != null ? motor.AskForTarget() : null);
            var showing = 0;
            for (int i = 0; i < Count; i++)
            {
                var b = bars[i];
                if (b.Enemy == null && b.DeadAt < 0f) { if (b.Root.gameObject.activeSelf) b.Root.gameObject.SetActive(false); continue; }
                if (!draw(b, cam)) release(b);
                else showing++;
            }
            Showing = showing;
        }

        /// <summary>The enemy aimed at gets a bar; a bar notices hits (health going down) and keeps its enemy a while.</summary>
        private void track(GameObject target)
        {
            if (target == null || !isEnemy(target)) return;
            var bar = find(target);
            if (bar == null)
            {
                var health = CharacterHealth.Get(target);
                if (health == null || health.Health <= 0f) return;
                bar = take();
                bar.Enemy = target;
                bar.Health = health;
                bar.Motor = target.GetComponent<CharacterMotor>();
                bar.Shown = bar.TrailValue = Mathf.Clamp01(health.Health / Mathf.Max(1f, health.MaxHealth));
                bar.DeadAt = -1f;
                bar.FlashAt = -10f;
                bar.X.gameObject.SetActive(false);
            }
            bar.Last = Time.time;
        }

        /// <summary>Updates one bar; false when it is done.</summary>
        private bool draw(Bar b, Camera cam)
        {
            var now = Time.time;
            var dead = b.DeadAt >= 0f || b.Enemy == null || b.Health == null || b.Health.Health <= 0f || (b.Motor != null && !b.Motor.IsAlive);
            if (dead && b.DeadAt < 0f)
            {
                b.DeadAt = now;
                b.Shown = 0f;
                b.X.gameObject.SetActive(true);
            }
            if (!dead)
            {
                var fraction = Mathf.Clamp01(b.Health.Health / Mathf.Max(1f, b.Health.MaxHealth));
                if (fraction < b.Shown - 0.001f) { b.FlashAt = now; b.Last = now; }   // hit: flash, and keep the bar up
                b.Shown = fraction;
                if (now - b.Last > Linger) return false;
            }
            if (dead && now - b.DeadAt > DeathTime) return false;

            // Where: over the enemy's head (the last place seen once it is gone).
            if (cam == null) return false;
            if (b.Enemy != null)
            {
                var head = VantagePhysics.Eye(b.Enemy.transform) + Vector3.up * OverHead;
                var screen = cam.WorldToScreenPoint(head);
                if (screen.z <= 0f) { b.Root.gameObject.SetActive(false); return true; }
                var local = VantageUI.Project(cam, hud, head, 0f, out var edge, out _);
                if (edge) { b.Root.gameObject.SetActive(false); return true; }
                b.Root.anchoredPosition = local;
                var distance = Vector3.Distance(cam.transform.position, head);
                var scale = Mathf.Lerp(1f, FarScale, Mathf.InverseLerp(6f, FarDistance, distance));
                b.Root.localScale = new Vector3(scale, scale, 1f);
            }
            if (!b.Root.gameObject.activeSelf) b.Root.gameObject.SetActive(true);

            // Health, and the chunk just lost sliding after it.
            b.Fill.fillAmount = b.Shown;
            b.TrailValue = b.Shown > b.TrailValue ? b.Shown : Mathf.MoveTowards(b.TrailValue, b.Shown, Time.deltaTime * (now - b.FlashAt > 0.35f ? 1.4f : 0f));
            b.Trail.fillAmount = b.TrailValue;
            var flash = Mathf.Clamp01(1f - (now - b.FlashAt) / 0.1f);
            b.Fill.color = Color.Lerp(VantageUI.Danger, Color.white, flash);

            if (dead)
            {
                // The kill: the plate flashes, the bar collapses to the middle, a red X pops where it was.
                var k = (now - b.DeadAt) / DeathTime;
                b.Plate.color = Color.Lerp(new Color(1f, 1f, 1f, 0.9f), new Color(0.04f, 0.04f, 0.05f, 0.85f), Mathf.Clamp01(k * 4f));
                var squeeze = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.15f) / 0.5f));
                b.Plate.rectTransform.localScale = new Vector3(squeeze, 1f, 1f);
                b.X.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(k * 4f));
                b.Group.alpha = Mathf.Clamp01((1f - k) / 0.35f);
            }
            else
            {
                b.Plate.color = new Color(0.04f, 0.04f, 0.05f, 0.85f);
                b.Plate.rectTransform.localScale = Vector3.one;
                var fadeOut = Mathf.Clamp01((Linger - (now - b.Last)) / 0.4f);
                b.Group.alpha = Mathf.MoveTowards(b.Group.alpha, fadeOut, Time.deltaTime * 8f);
            }
            return true;
        }

        private void release(Bar b)
        {
            b.Enemy = null;
            b.Health = null;
            b.Motor = null;
            b.DeadAt = -1f;
            b.Group.alpha = 0f;
            b.X.gameObject.SetActive(false);
            b.Plate.rectTransform.localScale = Vector3.one;
            b.Root.gameObject.SetActive(false);
        }

        private Bar find(GameObject enemy)
        {
            for (int i = 0; i < Count; i++) if (bars[i].Enemy == enemy && bars[i].DeadAt < 0f) return bars[i];
            return null;
        }

        /// <summary>A free bar, else the one that was looked at longest ago.</summary>
        private Bar take()
        {
            Bar oldest = null;
            for (int i = 0; i < Count; i++)
            {
                var b = bars[i];
                if (b.Enemy == null && b.DeadAt < 0f) return b;
                if (b.DeadAt < 0f && (oldest == null || b.Last < oldest.Last)) oldest = b;
            }
            if (oldest == null) oldest = bars[0];
            release(oldest);
            return oldest;
        }

        /// <summary>Another side's character with health that is not a robot (cached per object).</summary>
        private bool isEnemy(GameObject target)
        {
            if (checkedEnemy.TryGetValue(target, out var yes)) return yes;
            var actor = target.GetComponent<BaseActor>();
            yes = actor != null && player != null && actor.Side != player.Side
                  && target.GetComponentInParent<VantageHeavyRobot>() == null
                  && CharacterHealth.Get(target) != null;
            checkedEnemy[target] = yes;
            return yes;
        }
    }
}
