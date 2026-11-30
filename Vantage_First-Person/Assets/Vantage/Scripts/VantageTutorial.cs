using System;
using CoverShooter;
using TMPro;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The how-to-play card on the HUD's right side (2026-11-30, tester feedback): one lesson at a time, shown when it
    /// matters (moving at the start, aiming once there is a gun, cover when one is near, grenades once found …), with
    /// the key drawn as a key cap. It goes when the player has done it, or after its time, and doesn't come back in
    /// this run. Holding H shows every control instead. Built by VantagePlayerHUD inside its HUD root.
    /// </summary>
    public class VantageTutorial : MonoBehaviour
    {
        private const int MaxRows = 3;
        private const float RowHeight = 50f, Width = 440f;
        private const KeyCode HelpKey = KeyCode.H;

        /// <summary>One lesson: rows of (key, text), when it applies, when it is learnt, and how long it stays at most.</summary>
        private sealed class Lesson
        {
            public string Id;
            public string[] Rows;   // key, text, key, text …
            public Func<bool> When, Done;
            public float Seconds = 14f;
        }

        private Lesson[] lessons;
        private Lesson shown;
        private float shownFor, doneFor;
        private RectTransform card, help;
        private CanvasGroup group;
        private readonly RectTransform[] rows = new RectTransform[MaxRows];
        private readonly TMP_Text[] keys = new TMP_Text[MaxRows], texts = new TMP_Text[MaxRows];

        private CharacterMotor motor;
        private ThirdPersonController controller;
        private VantageThirdPersonPlayer player;
        private CharacterHealth health;
        private Vector3 last;
        private float walked, ran, aimed;
        private BaseGun gun;
        private int loaded;
        private bool shot, reloaded, switched, jumped;

        public void Build(RectTransform hud)
        {
            var right = new Vector2(1, 0.5f);
            card = VantageUI.Rect("Tutorial", hud, right, new Vector2(-56, 60), new Vector2(Width, RowHeight));
            group = card.gameObject.AddComponent<CanvasGroup>();
            VantageUI.Image(VantageUI.Stretch("Back", card), new Color(0, 0, 0, 0.5f));
            var edge = VantageUI.Rect("Edge", card, new Vector2(0, 0.5f), Vector2.zero, new Vector2(4, 0));
            edge.anchorMin = new Vector2(0, 0);
            edge.anchorMax = new Vector2(0, 1);
            VantageUI.Image(edge, VantageUI.Accent);
            for (int i = 0; i < MaxRows; i++)
            {
                rows[i] = VantageUI.Rect("Row", card, new Vector2(0.5f, 1), new Vector2(0, -10 - i * RowHeight), new Vector2(Width - 32, RowHeight));
                var cap = VantageUI.Rect("Key", rows[i], new Vector2(0, 0.5f), Vector2.zero, new Vector2(150, 38));
                VantageUI.Image(cap, new Color(1, 1, 1, 0.92f));
                keys[i] = VantageUI.Text(cap, "Key Text", 24, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(146, 34));
                if (VantageUI.Font != null) keys[i].fontSharedMaterial = VantageUI.Font.material;   // no shadow on the white cap
                keys[i].color = new Color(0.08f, 0.08f, 0.08f);
                texts[i] = VantageUI.Text(rows[i], "Text", 26, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(166, 0), new Vector2(Width - 210, 38));
            }
            var more = VantageUI.Text(card, "More", 18, TextAlignmentOptions.TopRight, new Vector2(1, 0), new Vector2(0, -26), new Vector2(Width, 22));
            more.text = "HOLD H: ALL CONTROLS";
            more.color = VantageUI.Muted;
            card.gameObject.SetActive(false);

            help = VantageUI.Rect("All Controls", hud, right, new Vector2(-56, 0), new Vector2(700, 640));
            VantageUI.Image(VantageUI.Stretch("Back", help), new Color(0, 0, 0, 0.8f));
            var list = VantageUI.Text(help, "Text", 26, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 590));
            list.text = VantageMainMenu.ControlsText;
            help.gameObject.SetActive(false);
        }

        private void Start()
        {
            motor = GetComponent<CharacterMotor>();
            controller = GetComponent<ThirdPersonController>();
            player = GetComponent<VantageThirdPersonPlayer>();
            health = GetComponent<CharacterHealth>();
            last = transform.position;
            bool armed() => motor.IsEquipped && motor.Weapon.Gun != null;
            lessons = new[]
            {
                // Urgent ones first: the first that applies is shown.
                new Lesson { Id = "grenade", Rows = new[] { "G", "Take out a grenade", "Left mouse", "Throw it", "Right mouse", "Put it away" },
                    When = () => VantageGrenades.Hint != null, Done = () => VantageRun.GrenadeTaught, Seconds = 45f },
                new Lesson { Id = "medkit", Rows = new[] { "Medkit", "White case, green light", "Walk in", "Full health" },
                    When = () => hurt() && VantageHealthKit.Nearest(transform.position) != null, Done = () => !hurt(), Seconds = 12f },
                new Lesson { Id = "move", Rows = new[] { "W A S D", "Move", "Mouse", "Look around" },
                    When = () => true, Done = () => walked > 6f },
                // These two follow the character's opening line ("... hold SHIFT to sprint. What about jumping?").
                new Lesson { Id = "run", Rows = new[] { "Left shift", "Run" }, When = () => said(6.3f), Done = () => ran > 1f, Seconds = 8f },
                new Lesson { Id = "jump", Rows = new[] { "Space", "Jump" }, When = () => said(8.7f), Done = () => jumped, Seconds = 8f },
                new Lesson { Id = "shoot", Rows = new[] { "Right mouse", "Hold to aim", "Left mouse", "Shoot" },
                    When = armed, Done = () => aimed > 0.5f && shot },
                new Lesson { Id = "reload", Rows = new[] { "R", "Reload" },
                    When = () => armed() && motor.Weapon.Gun.LoadedBulletsLeft <= 4, Done = () => reloaded, Seconds = 8f },
                new Lesson { Id = "cover", Rows = new[] { "Space", "Take cover", "Left ctrl", "Crouch" },
                    When = () => armed() && motor.PotentialCover != null, Done = () => motor.IsInCover, Seconds = 8f },
                new Lesson { Id = "switch", Rows = new[] { "2", "Pistol", "3", "Rifle" },
                    When = () => armed() && VantageRun.Weapons.Count > 1, Done = () => switched, Seconds = 10f },
                new Lesson { Id = "roll", Rows = new[] { "2 x W A S D", "Double tap: roll" },
                    When = () => armed() && VantageAlarm.Instance != null && VantageAlarm.Instance.Active, Done = () => motor.IsRolling, Seconds = 8f },
            };
        }

        private static bool said(float time) => VantageVoice.Instance == null || VantageVoice.Instance.Past(VantageVoice.Start1, time);

        private bool hurt() => player != null && player.Hurt && health != null && health.Health < health.MaxHealth * 0.5f;

        private void Update()
        {
            if (card == null || lessons == null || Time.deltaTime <= 0f) return;
            var playing = !VantageCinematic.Active && (VantageMainMenu.Instance == null || !VantageMainMenu.Instance.Showing) && motor.IsAlive;
            var help = playing && Input.GetKey(HelpKey);
            if (this.help.gameObject.activeSelf != help) this.help.gameObject.SetActive(help);
            if (!playing) { last = transform.position; return; }
            watch();

            var next = shown;
            if (next != null)
            {
                shownFor += Time.deltaTime;
                // Learnt: it stays a moment, so the player sees it was that.
                doneFor = next.Done() ? doneFor + Time.deltaTime : 0f;
                if (doneFor > 0.6f || shownFor > next.Seconds) { VantageRun.Taught.Add(next.Id); next = null; }
            }
            // An urgent lesson (earlier in the list) takes over.
            foreach (var l in lessons)
            {
                if (l == next) break;
                if (VantageRun.Taught.Contains(l.Id) || !l.When()) continue;
                if (l.Id != "medkit" && l.Done()) { VantageRun.Taught.Add(l.Id); continue; }
                next = l;
                break;
            }
            if (next != shown) show(next);
            group.alpha = help ? 0f : Mathf.MoveTowards(group.alpha, 1f, Time.deltaTime * 5f);
        }

        /// <summary>What the player has done, for the lessons' Done.</summary>
        private void watch()
        {
            var step = transform.position - last;
            last = transform.position;
            step.y = 0f;
            var moved = step.magnitude;
            if (moved < 2f) walked += moved;
            if (moved > 0.001f && Input.GetButton("Run")) ran += Time.deltaTime;
            if (controller != null && controller.IsZooming) aimed += Time.deltaTime;
            if (motor.IsReloading) reloaded = true;
            if (Input.GetButtonDown("Jump")) jumped = true;
            var gun = motor.IsEquipped ? motor.Weapon.Gun : null;
            var loaded = gun != null ? gun.LoadedBulletsLeft : 0;
            if (gun != null && gun == this.gun && loaded < this.loaded) shot = true;
            if (gun != null && this.gun != null && gun != this.gun) switched = true;
            if (gun != null) this.gun = gun;
            this.loaded = loaded;
        }

        private void show(Lesson lesson)
        {
            shown = lesson;
            shownFor = doneFor = 0f;
            card.gameObject.SetActive(lesson != null);
            if (lesson == null) return;
            group.alpha = 0f;
            var rows = Mathf.Min(MaxRows, lesson.Rows.Length / 2);
            card.sizeDelta = new Vector2(Width, rows * RowHeight + 20f);
            for (int i = 0; i < MaxRows; i++)
            {
                this.rows[i].gameObject.SetActive(i < rows);
                if (i >= rows) continue;
                keys[i].text = VantageUI.Caps(lesson.Rows[i * 2]);
                texts[i].text = VantageUI.Caps(lesson.Rows[i * 2 + 1]);
            }
        }
    }
}
