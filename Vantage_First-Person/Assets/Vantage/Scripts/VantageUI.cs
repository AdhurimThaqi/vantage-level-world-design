using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// Shared building blocks for the code-built UI (HUD and minimap): one font, one palette, canvases,
    /// rects, images, texts and a few generated sprites.
    /// </summary>
    public static class VantageUI
    {
        public static readonly Color Accent = new Color(1f, 0.74f, 0.3f);
        public static readonly Color Danger = new Color(0.94f, 0.24f, 0.16f);
        public static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);
        public static readonly Color Faint = new Color(1f, 1f, 1f, 0.16f);

        /// <summary>Extra space between words, in em/100: Bebas' own space is so narrow that words run together.</summary>
        private const float WordSpacing = 28f;

        private static TMP_FontAsset font;
        private static Material shadowed;

        /// <summary>
        /// Bebas (copied from the template's fonts to Resources/VantageFont) as a dynamic TextMeshPro font, built once
        /// at runtime; glyphs Bebas lacks (∞) come from TMP's default font. Falls back to that font entirely.
        /// </summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (font != null) return font;
                var source = Resources.Load<Font>("VantageFont");
                font = source != null ? TMP_FontAsset.CreateFontAsset(source) : null;
                var fallback = TMP_Settings.defaultFontAsset;
                if (font == null) font = fallback;
                else if (fallback != null) font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
                return font;
            }
        }

        /// <summary>The font's material with a soft drop shadow (underlay), shared by every HUD text.</summary>
        private static Material Shadowed
        {
            get
            {
                if (shadowed != null || Font == null) return shadowed;
                shadowed = new Material(Font.material) { name = "Vantage UI Text (shadow)" };
                shadowed.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                shadowed.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, 0.55f));
                shadowed.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
                shadowed.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
                shadowed.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.3f);
                return shadowed;
            }
        }

        public static string Caps(string s) => string.IsNullOrEmpty(s) ? "" : s.ToUpperInvariant();

        public static RectTransform Canvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)go.transform;
        }

        /// <summary>A rect anchored (and pivoted) at 'anchor' of its parent, e.g. (0,0) bottom-left, (0.5,1) top-centre.</summary>
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = position;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var r = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            return r;
        }

        public static Image Image(RectTransform r, Color color, Sprite sprite = null)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = sprite;
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        public static TMP_Text Text(Transform parent, string name, float size, TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 box)
        {
            var r = Rect(name, parent, anchor, position, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font;
            if (Shadowed != null) t.fontSharedMaterial = Shadowed;
            t.fontSize = size;
            t.alignment = alignment;
            t.color = Color.white;
            t.wordSpacing = WordSpacing;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A horizontal bar: background, an optional trailing layer and the fill (Image.fillAmount).</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color fill, out Image trail)
        {
            var back = Rect(name, parent, anchor, position, size);
            Image(back, new Color(0, 0, 0, 0.45f));
            trail = filled(Image(Stretch("Trail", back), new Color(1, 1, 1, 0.5f), Pixel));
            return filled(Image(Stretch("Fill", back), fill, Pixel));
        }

        private static Image filled(Image i)
        {
            i.type = UnityEngine.UI.Image.Type.Filled;
            i.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            return i;
        }

        /// <summary>
        /// Where a world point sits in a HUD rect (from its centre). Off screen it is moved onto the margin rectangle
        /// along the line from the centre ('edge'); 'angle' turns an up-pointing arrow: down at a point on screen,
        /// towards it from the edge.
        /// </summary>
        public static Vector2 Project(Camera camera, RectTransform hud, Vector3 world, float margin, out bool edge, out float angle)
        {
            var screen = camera.WorldToScreenPoint(world);
            var behind = screen.z < 0f;
            if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);   // mirrored: the side it is on
            var size = hud.rect.size;
            var scale = size.x / Mathf.Max(1f, Screen.width);
            var local = new Vector2((screen.x - Screen.width * 0.5f) * scale, (screen.y - Screen.height * 0.5f) * scale);
            var half = size * 0.5f - new Vector2(margin, margin);
            edge = behind || Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y;
            angle = 180f;
            if (!edge) return local;
            if (behind && local.sqrMagnitude < 1f) local = Vector2.down;
            local *= Mathf.Min(half.x / Mathf.Max(0.01f, Mathf.Abs(local.x)), half.y / Mathf.Max(0.01f, Mathf.Abs(local.y)));
            angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg - 90f;
            return local;
        }

        private static Sprite pixel, circle, shade, vignette, arrow;

        /// <summary>An arrowhead pointing up (+v), with a notch at the back (the goal arrow).</summary>
        public static Sprite Arrow => arrow != null ? arrow : arrow = make(64, (u, v) =>
        {
            // Distance inside the shape: the two outer edges from the tip, and the notch's two edges.
            var outer = Mathf.Min(0.85f - v - 2.1f * Mathf.Abs(u), v + 0.7f);
            var notch = v + 0.25f + 0.6f * Mathf.Abs(u);
            return Mathf.Clamp01(Mathf.Min(outer, notch) * 24f);
        });

        /// <summary>Plain white sprite (needed for filled images).</summary>
        public static Sprite Pixel => pixel != null ? pixel : pixel = make(4, (u, v) => 1f);

        public static Sprite Circle => circle != null ? circle : circle = make(32, (u, v) => Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) * 6f));

        /// <summary>Soft dark blob behind HUD clusters, so text reads on bright scenes without hard panels.</summary>
        public static Sprite Shade => shade != null ? shade : shade = make(64, (u, v) => Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(Mathf.Sqrt(u * u + v * v))));

        /// <summary>Transparent in the middle, opaque at the edges.</summary>
        public static Sprite Vignette => vignette != null ? vignette : vignette = make(128, (u, v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, Mathf.Sqrt(u * u + v * v) / Mathf.Sqrt(2f))));

        #region Achievement icons (VantageEndCredits)

        private static Sprite iconTower, iconCoin, iconShield, iconClock, iconTarget;
        private static float edge(float inside) => Mathf.Clamp01(inside * 28f);
        private static float box(float u, float v, float x, float y, float w, float h) => Mathf.Min(w - Mathf.Abs(u - x), h - Mathf.Abs(v - y));
        private static float ring(float u, float v, float radius, float half) => half - Mathf.Abs(Mathf.Sqrt(u * u + v * v) - radius);

        public static Sprite IconTower => iconTower != null ? iconTower : iconTower = make(128, (u, v) =>
        {
            var body = Mathf.Max(box(u, v, 0, -0.25f, 0.38f, 0.6f), box(u, v, 0, 0.42f, 0.56f, 0.16f));
            for (int i = -1; i <= 1; i++) body = Mathf.Max(body, box(u, v, i * 0.42f, 0.66f, 0.14f, 0.16f));
            return edge(Mathf.Min(body, -box(u, v, 0, -0.68f, 0.14f, 0.24f)));
        });

        public static Sprite IconCoin => iconCoin != null ? iconCoin : iconCoin = make(128, (u, v) =>
        {
            // A ring with a five-pointed star.
            var angle = Mathf.Repeat(Mathf.Atan2(u, v), Mathf.PI * 0.4f) - Mathf.PI * 0.2f;
            var r = Mathf.Sqrt(u * u + v * v);
            // Each fifth: the edge from the tip (radius 0.56 at its border) to the notch (radius 0.24 in its middle).
            var k = Mathf.Abs(angle) / (Mathf.PI * 0.2f);
            var star = Mathf.Lerp(0.24f, 0.56f, k * k * 0.55f + k * 0.45f) - r;
            return edge(Mathf.Max(ring(u, v, 0.8f, 0.09f), star));
        });

        public static Sprite IconShield => iconShield != null ? iconShield : iconShield = make(128, (u, v) =>
        {
            var width = v > -0.1f ? 0.68f : 0.68f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((-0.1f - v) / 0.78f, 2f)));
            var shield = Mathf.Min(width - Mathf.Abs(u), Mathf.Min(0.8f - v, v + 0.88f));
            var tick = Mathf.Max(0.09f - segment(u, v, -0.3f, 0f, -0.08f, -0.26f), 0.09f - segment(u, v, -0.08f, -0.26f, 0.34f, 0.3f));
            return edge(Mathf.Min(shield, -tick));
        });

        public static Sprite IconClock => iconClock != null ? iconClock : iconClock = make(128, (u, v) =>
        {
            var y = v + 0.12f;
            var d = Mathf.Max(ring(u, y, 0.62f, 0.09f), Mathf.Max(box(u, v, 0, 0.78f, 0.2f, 0.08f), box(u, v, 0, 0.66f, 0.07f, 0.1f)));
            return edge(Mathf.Max(d, Mathf.Max(0.07f - segment(u, y, 0, 0, 0, 0.38f), 0.07f - segment(u, y, 0, 0, 0.26f, 0.12f))));
        });

        public static Sprite IconTarget => iconTarget != null ? iconTarget : iconTarget = make(128, (u, v) =>
        {
            var d = Mathf.Max(ring(u, v, 0.58f, 0.08f), 0.13f - Mathf.Sqrt(u * u + v * v));
            d = Mathf.Max(d, Mathf.Max(box(Mathf.Abs(u), v, 0.68f, 0, 0.24f, 0.07f), box(u, Mathf.Abs(v), 0, 0.68f, 0.07f, 0.24f)));
            return edge(d);
        });

        private static float segment(float u, float v, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(u - ax, v - ay);
            var d = new Vector2(bx - ax, by - ay);
            return (p - d * Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude)).magnitude;
        }

        #endregion

        /// <summary>Generated white sprite whose alpha is alpha(u, v), u and v in -1..1.</summary>
        private static Sprite make(int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color(1, 1, 1, alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
