using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// The ending as a film's end credits (2026-11-30), started by VantagePlayerHUD when the run is won: letterbox bars
    /// and a dark veil over the landed helicopter, the title, the run's numbers counting up, the achievements popping in
    /// one after another with a rank, then everything rolls up into the credits and stops at the last line. Hold Space to
    /// roll faster; Enter and Esc are VantageExtraction's. Silent on purpose: only the end music plays.
    /// </summary>
    public class VantageEndCredits : MonoBehaviour
    {
        [Tooltip("Seconds the results stand before the credits start to roll.")]
        public float HoldSeconds = 11f;
        [Tooltip("Credits speed (reference pixels per second, 1920 x 1080) and the factor while Space is held.")]
        public float RollSpeed = 75f, FastFactor = 5f;
        [Tooltip("Seconds after the start when the first achievement pops in, and between two of them.")]
        public float FirstBadgeAt = 3.2f, BadgeEvery = 0.55f;
        [Tooltip("A line starting with # is a heading. One entry per line, an empty line is a gap.")]
        [TextArea(6, 40)]
        public string CreditsText =
            "# A game by\nAdhurim Thaqi\n\n" +
            "# Level and world design\nAdhurim Thaqi\n\n" +
            "# Tower and military base (Blender)\nAdhurim Thaqi\n\n" +
            "# Game and tools programming\nAdhurim Thaqi\nwith the help of Claude (Anthropic)\n\n" +
            "# Sound design and music editing (REAPER)\nAdhurim Thaqi\nsome source sounds made with AI tools and Claude\n\n" +
            "# Voice of the player\nElevenLabs\n\n" +
            "# Character\nAvaturn\n\n" +
            "# Character, cover and weapon systems\nThird Person Cover Shooter\nPistol Animset Pro\n\n" +
            "# Soldiers and machines\nLow Poly Soldiers\nISO Mech\nRobot Hero: Sci-Fi Warrior\nSci-fi Turrets\nVoodooPlay Sci-fi Drone\nRaptor3D MSH N2 Helicopter\n\n" +
            "# Coins and textures\nPolyKebap Stylized Coin Pack\nPoly Haven\n\n" +
            "# Made for\nLevel and World Design and SOUNDCREA\nHochschule Luzern, HS26\n\n" +
            "# Thanks to\nMy lecturers for every round of feedback\nEveryone who tested the tower";
        public string LastLine = "Thank you for playing";

        private sealed class Badge
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public bool Earned;
        }

        private sealed class Ember
        {
            public RectTransform Rect;
            public Image Image;
            public float Speed, Sway, Phase;
        }

        private static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

        private readonly List<Badge> badges = new List<Badge>();
        private readonly List<Ember> embers = new List<Ember>();
        private VantageLetterbox letterbox;
        private Image veil;
        private RectTransform canvas, content;
        private CanvasGroup heading, numbers, rankGroup;
        private RectTransform rule;
        private TMP_Text timeText, deathsText, coinsText, hint;
        private float startedAt, rolled, rollEnd;
        private float runTime;
        private int deaths, coins, coinTotal;

        /// <summary>Builds and starts the ending (once).</summary>
        public static VantageEndCredits Show()
        {
            var old = FindAnyObjectByType<VantageEndCredits>();
            return old != null ? old : new GameObject("VANTAGE End Credits").AddComponent<VantageEndCredits>();
        }

        private void Awake()
        {
            startedAt = Time.time;
            runTime = VantageRun.Elapsed;
            deaths = VantageRun.Deaths;
            coins = VantageRun.Coins.Count;
            coinTotal = VantageCoin.Total;
            build();
        }

        private void OnDestroy()
        {
            letterbox?.Destroy();
            if (canvas != null) Destroy(canvas.gameObject);
        }

        #region Build

        private void build()
        {
            canvas = VantageUI.Canvas("VANTAGE End Credits Canvas", 80);
            veil = VantageUI.Image(VantageUI.Stretch("Veil", canvas), Color.clear);
            VantageUI.Image(VantageUI.Stretch("Vignette", canvas), new Color(0, 0, 0, 0.85f), VantageUI.Vignette);
            for (int i = 0; i < 36; i++) embers.Add(ember(i));

            content = VantageUI.Rect("Content", canvas, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1700, 100));
            var top = new Vector2(0.5f, 1f);

            heading = group("Heading", -190, 220);
            var title = VantageUI.Text(heading.transform, "Title", 124, TextAlignmentOptions.Center, top, Vector2.zero, new Vector2(1700, 130));
            title.text = VantageUI.Caps("The tower is silent");
            title.characterSpacing = 8f;
            rule = VantageUI.Rect("Rule", heading.transform, top, new Vector2(0, -146), new Vector2(0, 4));
            VantageUI.Image(rule, VantageUI.Danger, VantageUI.Pixel);
            var sub = VantageUI.Text(heading.transform, "Sub", 30, TextAlignmentOptions.Center, top, new Vector2(0, -166), new Vector2(1700, 36));
            sub.text = VantageUI.Caps("Mission complete");
            sub.color = VantageUI.Accent;
            sub.characterSpacing = 14f;

            numbers = group("Numbers", -430, 130);
            timeText = number(-380, "Time");
            deathsText = number(0, "Deaths");
            coinsText = number(380, "Coins");

            var all = new (string name, string how, Sprite icon, bool earned)[]
            {
                ("Tower taken", "Reach the helicopter", VantageUI.IconTower, true),
                ("Treasure hunter", "Find every coin", VantageUI.IconCoin, coinTotal > 0 && coins >= coinTotal),
                ("Untouchable", "Finish without dying", VantageUI.IconShield, deaths == 0),
                ("Lightning", "Finish in 15 minutes", VantageUI.IconClock, runTime < 900f),
                ("Sentry hunter", "Take out both sentries", VantageUI.IconTarget, VantageRun.DeadSentries.Count >= 2)
            };
            var earned = 0;
            for (int i = 0; i < all.Length; i++)
            {
                badges.Add(badge((i - (all.Length - 1) * 0.5f) * 310f, all[i].name, all[i].how, all[i].icon, all[i].earned));
                if (all[i].earned) earned++;
            }

            rankGroup = group("Rank", -860, 60);
            var rank = VantageUI.Text(rankGroup.transform, "Text", 40, TextAlignmentOptions.Center, top, Vector2.zero, new Vector2(1700, 50));
            var names = new[] { "Recruit", "Survivor", "Veteran", "Elite", "Legend" };
            rank.text = VantageUI.Caps($"<color=#FFFFFF88>Rank</color>   {names[Mathf.Clamp(earned - 1, 0, names.Length - 1)]}   <color=#FFFFFF88>{earned} / {all.Length}</color>");
            rank.color = Gold;

            rollEnd = credits(-1180f);

            letterbox = new VantageLetterbox("VANTAGE End Bars", 81);
            hint = VantageUI.Text(VantageUI.Canvas("VANTAGE End Hint", 82, transform), "Hint", 24, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(1600, 30));
            hint.text = VantageUI.Caps("Enter: play again     Esc: main menu     Hold Space: faster");
            hint.color = Color.clear;
        }

        private CanvasGroup group(string name, float y, float height)
        {
            var r = VantageUI.Rect(name, content, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1700, height));
            var g = r.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            return g;
        }

        private TMP_Text number(float x, string label)
        {
            var top = new Vector2(0.5f, 1f);
            var value = VantageUI.Text(numbers.transform, label, 76, TextAlignmentOptions.Center, top, new Vector2(x, 0), new Vector2(360, 80));
            var name = VantageUI.Text(numbers.transform, label + " Label", 24, TextAlignmentOptions.Center, top, new Vector2(x, -84), new Vector2(360, 30));
            name.text = VantageUI.Caps(label);
            name.color = VantageUI.Muted;
            name.characterSpacing = 8f;
            return value;
        }

        private Badge badge(float x, string name, string how, Sprite icon, bool earned)
        {
            var top = new Vector2(0.5f, 1f);
            var root = VantageUI.Rect(name, content, top, new Vector2(x, -610), new Vector2(300, 220));
            var b = new Badge { Root = root, Earned = earned, Group = root.gameObject.AddComponent<CanvasGroup>() };
            b.Group.alpha = 0f;
            if (earned) VantageUI.Image(VantageUI.Rect("Glow", root, top, new Vector2(0, 46), new Vector2(220, 220)), new Color(1f, 0.74f, 0.3f, 0.35f), VantageUI.Shade);
            var disc = VantageUI.Rect("Disc", root, top, Vector2.zero, new Vector2(128, 128));
            VantageUI.Image(disc, earned ? Gold : new Color(1, 1, 1, 0.1f), VantageUI.Circle);
            var face = VantageUI.Rect("Face", disc, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114, 114));
            VantageUI.Image(face, earned ? new Color(0.16f, 0.12f, 0.05f) : new Color(0, 0, 0, 0.55f), VantageUI.Circle);
            VantageUI.Image(VantageUI.Rect("Icon", disc, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70)), earned ? Gold : new Color(1, 1, 1, 0.25f), icon);
            var title = VantageUI.Text(root, "Name", 30, TextAlignmentOptions.Center, top, new Vector2(0, -142), new Vector2(300, 34));
            title.text = VantageUI.Caps(name);
            title.color = earned ? Color.white : VantageUI.Muted;
            var detail = VantageUI.Text(root, "How", 21, TextAlignmentOptions.Center, top, new Vector2(0, -178), new Vector2(300, 26));
            detail.text = VantageUI.Caps(earned ? "Unlocked" : how);
            detail.color = earned ? Gold : new Color(1, 1, 1, 0.4f);
            return b;
        }

        /// <summary>The credit lines from 'y' down; returns how far to roll until the last line stands in the middle.</summary>
        private float credits(float y)
        {
            var top = new Vector2(0.5f, 1f);
            foreach (var line in CreditsText.Split('\n'))
            {
                if (line.Trim().Length == 0) { y -= 58f; continue; }
                var head = line.StartsWith("#");
                var t = VantageUI.Text(content, "Credit", head ? 25 : 44, TextAlignmentOptions.Center, top, new Vector2(0, y), new Vector2(1700, head ? 32 : 52));
                t.text = VantageUI.Caps(head ? line.Substring(1).Trim() : line.Trim());
                t.color = head ? VantageUI.Accent : Color.white;
                if (head) t.characterSpacing = 8f;
                y -= head ? 44f : 56f;
            }
            y -= 420f;
            var last = VantageUI.Text(content, "Last Line", 96, TextAlignmentOptions.Center, top, new Vector2(0, y), new Vector2(1700, 110));
            last.text = VantageUI.Caps(LastLine);
            var name = VantageUI.Text(content, "Game", 34, TextAlignmentOptions.Center, top, new Vector2(0, y - 124), new Vector2(1700, 40));
            name.text = "VANTAGE";
            name.color = VantageUI.Accent;
            name.characterSpacing = 30f;
            return -y - 460f;   // its line a little above the screen's middle
        }

        private Ember ember(int i)
        {
            var size = Random.Range(3f, 8f);
            var r = VantageUI.Rect("Ember", canvas, Vector2.zero, new Vector2(Random.Range(0f, 1920f), Random.Range(0f, 1080f)), new Vector2(size, size));
            var image = VantageUI.Image(r, Color.clear, VantageUI.Circle);
            return new Ember { Rect = r, Image = image, Speed = Random.Range(14f, 46f), Sway = Random.Range(6f, 26f), Phase = i * 1.7f };
        }

        #endregion

        private void Update()
        {
            var t = Time.time - startedAt;
            veil.color = new Color(0.01f, 0.012f, 0.02f, Mathf.Lerp(0f, 0.74f, Mathf.SmoothStep(0, 1, t / 2.5f)) + 0.2f * Mathf.Clamp01(rolled / 800f));
            letterbox.Bars = Mathf.SmoothStep(0, 1, t / 1.5f);

            heading.alpha = Mathf.Clamp01((t - 0.8f) / 1.2f);
            rule.sizeDelta = new Vector2(760f * Mathf.SmoothStep(0, 1, (t - 1.2f) / 1f), 4);
            numbers.alpha = Mathf.Clamp01((t - 2f) / 0.6f);
            count(Mathf.SmoothStep(0, 1, (t - 2f) / 1.2f));

            for (int i = 0; i < badges.Count; i++)
            {
                var k = Mathf.Clamp01((t - FirstBadgeAt - i * BadgeEvery) / 0.45f);
                badges[i].Group.alpha = k;
                // Earned ones overshoot a little as they land.
                var scale = badges[i].Earned ? Mathf.Lerp(1.7f, 1f, 1f - (1f - k) * (1f - k)) - 0.12f * Mathf.Sin(k * Mathf.PI) : Mathf.Lerp(0.9f, 1f, k);
                badges[i].Root.localScale = new Vector3(scale, scale, 1f);
            }
            rankGroup.alpha = Mathf.Clamp01((t - FirstBadgeAt - badges.Count * BadgeEvery - 0.3f) / 0.6f);
            hint.color = new Color(1, 1, 1, 0.55f * Mathf.Clamp01((t - 4f) / 1f));

            if (t > HoldSeconds && rolled < rollEnd)
            {
                var ease = Mathf.Clamp01((t - HoldSeconds) / 1.5f) * Mathf.Clamp01((rollEnd - rolled) / 120f + 0.15f);
                rolled = Mathf.Min(rollEnd, rolled + RollSpeed * ease * (Input.GetKey(KeyCode.Space) ? FastFactor : 1f) * Time.deltaTime);
                content.anchoredPosition = new Vector2(0, rolled);
            }
            moveEmbers(t);
        }

        private int shownStep = -1;

        /// <summary>The numbers count up to the run's values (texts rebuilt only when a value changes).</summary>
        private void count(float k)
        {
            var step = Mathf.RoundToInt(k * 60f);
            if (step == shownStep) return;
            shownStep = step;
            var seconds = runTime * k;
            timeText.text = $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";
            deathsText.text = Mathf.RoundToInt(deaths * k).ToString();
            coinsText.text = $"{Mathf.RoundToInt(coins * k)} / {coinTotal}";
        }

        private void moveEmbers(float t)
        {
            var fade = Mathf.Clamp01((t - 1f) / 3f);
            foreach (var e in embers)
            {
                var p = e.Rect.anchoredPosition;
                p.y += e.Speed * Time.deltaTime;
                p.x += Mathf.Sin(t * 0.7f + e.Phase) * e.Sway * Time.deltaTime;
                if (p.y > 1100f) p = new Vector2(Random.Range(0f, 1920f), -20f);
                e.Rect.anchoredPosition = p;
                e.Image.color = new Color(1f, 0.6f, 0.22f, fade * (0.25f + 0.25f * Mathf.Sin(t * 1.9f + e.Phase)));
            }
        }
    }
}
