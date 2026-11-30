using TMPro;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// HUD markers for what helps the player now, beside the goal arrow (2026-11-30, tester feedback: "a guide for the
    /// medkit and for everything necessary"): the medkit on this floor while the player is hurt (below half health also
    /// at the screen edge), and the grenade bucket when it is near and the player can take some. The key, the rifle and
    /// the way on are the goal arrow's. Built by VantagePlayerHUD inside its HUD root.
    /// </summary>
    public class VantageItemMarkers : MonoBehaviour
    {
        [Tooltip("The medkit marker also points from the screen edge below this fraction of full health.")]
        [Range(0, 1)] public float EdgeBelow = 0.5f;
        public float KitRange = 60f;
        public float GrenadeRange = 14f;
        [Tooltip("Once the player has thrown one and has none left, the bucket is marked from this far.")]
        public float EmptyGrenadeRange = 40f;
        [Tooltip("Only things on the player's floor: at most this much higher or lower (metres).")]
        public float SameFloor = 2.5f;
        public float HideWithin = 1.8f;
        public float EdgeMargin = 130f;
        public Color KitColor = new Color(0.45f, 1f, 0.55f);

        private sealed class Marker
        {
            public RectTransform Root, Arrow;
            public TMP_Text Label;
            public string Name;
            public int Metres = -1;
        }

        private RectTransform hud;
        private Marker kit, grenades;
        private Camera cam;
        private VantageThirdPersonPlayer player;
        private CoverShooter.CharacterHealth health;

        public void Build(RectTransform hud)
        {
            this.hud = hud;
            kit = make("Medkit", KitColor);
            grenades = make("Grenades", VantageUI.Accent);
        }

        private Marker make(string name, Color color)
        {
            var c = new Vector2(0.5f, 0.5f);
            var m = new Marker { Name = name };
            m.Root = VantageUI.Rect(name + " Marker", hud, c, Vector2.zero, new Vector2(40, 40));
            m.Arrow = VantageUI.Rect("Arrow", m.Root, c, Vector2.zero, new Vector2(30, 30));
            VantageUI.Image(m.Arrow, color, VantageUI.Arrow);
            m.Label = VantageUI.Text(m.Root, "Label", 22, TextAlignmentOptions.Center, c, new Vector2(0, 30), new Vector2(260, 26));
            m.Label.color = color;
            m.Root.gameObject.SetActive(false);
            return m;
        }

        private void Start()
        {
            player = GetComponent<VantageThirdPersonPlayer>();
            health = GetComponent<CoverShooter.CharacterHealth>();
        }

        private void LateUpdate()
        {
            if (hud == null || !hud.gameObject.activeInHierarchy) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;

            var kit = player != null && player.Hurt ? VantageHealthKit.Nearest(transform.position, SameFloor) : null;
            var low = health != null && health.Health < health.MaxHealth * EdgeBelow;
            update(this.kit, kit != null ? kit.transform : null, KitRange, low);

            var crate = VantageGrenadeCrate.Nearest(transform.position, SameFloor);
            update(grenades, crate != null && VantageRun.Grenades < crate.Count ? crate.transform : null,
                VantageRun.Grenades == 0 && VantageRun.GrenadeTaught ? EmptyGrenadeRange : GrenadeRange, false);
        }

        private void update(Marker m, Transform target, float range, bool atEdge)
        {
            var show = false;
            if (target != null)
            {
                var distance = Vector3.Distance(transform.position, target.position);
                if (distance > HideWithin && distance < range)
                {
                    var local = VantageUI.Project(cam, hud, target.position + Vector3.up * 1.2f, EdgeMargin, out var edge, out var angle);
                    show = !edge || atEdge;
                    if (show)
                    {
                        m.Root.anchoredPosition = local;
                        m.Arrow.localEulerAngles = new Vector3(0, 0, angle);
                        var metres = Mathf.RoundToInt(distance);
                        if (metres != m.Metres)
                        {
                            m.Metres = metres;
                            m.Label.text = VantageUI.Caps($"{m.Name} {metres} m");
                        }
                    }
                }
            }
            if (m.Root.gameObject.activeSelf != show) m.Root.gameObject.SetActive(show);
        }
    }
}
