using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The ending. When the boss dies, the extraction helicopter flies in over the valley and lands on the helipad;
    /// the player's controls are switched off and the camera pulls back to watch it come down, then the end screen
    /// shows (VantagePlayerHUD). Enter starts a new run.
    /// The helicopter is a prefab with a "Model" child (placeholder until the user's Blender model replaces it) and
    /// "Main Rotor" / "Tail Rotor" parts that spin.
    /// Since 2026-11-16 the helicopter is already there, fighting the boss (VantageHelicopterSupport): the extraction
    /// takes that one over and lands it from where it is; it only flies one in when there is none.
    /// </summary>
    public class VantageExtraction : MonoBehaviour
    {
        public GameObject HelicopterPrefab;
        [Tooltip("Where it lands (the helipad).")]
        public Transform Pad;
        [Tooltip("Horizontal direction it comes from (away from the tower).")]
        public Vector3 ApproachFrom = Vector3.right;
        public float StartDistance = 120f;
        public float StartHeight = 45f;
        public float FlyTime = 7f;
        public float CameraPullTime = 4f;
        public float WinDelay = 1.2f;
        public float LastWordsWait = 6f;

        /// <summary>Seconds the helicopter's rotor and the helipad's wind take to fade: only the end music is left (2026-11-30).</summary>
        public const float SoundFade = 2.5f;

        public bool Running { get; private set; }
        public bool Landed { get; private set; }

        private Transform heli, mainRotor, tailRotor;
        private Vector3 start, control, land;
        private float startTime = -1f, landedAt = -1f, wonAt;
        private bool won;
        private Camera cam;
        private Vector3 camFrom, camTo;
        private Quaternion camFromRot;

        private void Awake()
        {
            // Scenes set up before 2026-11-16 lack it (Set Up Tower adds it with its tunables).
            if (GetComponent<VantageHelicopterSupport>() == null) gameObject.AddComponent<VantageHelicopterSupport>();
        }

        /// <summary>The helicopter that lands (for the bot).</summary>
        public Transform Helicopter => heli;

        private void OnEnable()
        {
            if (VantageTowerLevels.Instance != null) VantageTowerLevels.Instance.BossDefeated += Begin;
        }

        private void Start()
        {
            // The level brain may wake after this; subscribe again once both exist.
            if (VantageTowerLevels.Instance != null)
            {
                VantageTowerLevels.Instance.BossDefeated -= Begin;
                VantageTowerLevels.Instance.BossDefeated += Begin;
            }
        }

        private void OnDisable()
        {
            if (VantageTowerLevels.Instance != null) VantageTowerLevels.Instance.BossDefeated -= Begin;
        }

        /// <summary>Starts the extraction (boss dead).</summary>
        public void Begin()
        {
            if (Running || Pad == null) return;
            Running = true;
            var away = ApproachFrom; away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
            land = Pad.position;
            start = land + away * StartDistance + Vector3.up * StartHeight;
            control = land + away * 30f + Vector3.up * 25f;
            var support = GetComponent<VantageHelicopterSupport>();
            var fighting = support != null ? support.HandOver() : null;
            if (fighting != null)
            {
                // The one already over the pad: from where it is, through a point above the pad's valley side.
                heli = fighting;
                start = heli.position;
                control = Vector3.Lerp(start, land, 0.5f) + Vector3.up * 8f;
                mainRotor = findChild(heli, "Main Rotor");
                tailRotor = findChild(heli, "Tail Rotor");
            }
            else if (HelicopterPrefab != null)
            {
                heli = Instantiate(HelicopterPrefab, start, Quaternion.LookRotation(-away)).transform;
                mainRotor = findChild(heli, "Main Rotor");
                tailRotor = findChild(heli, "Tail Rotor");
            }
            startTime = Time.time;
            freezePlayer();
            var zones = FindAnyObjectByType<VantageAudioZones>();
            if (zones != null) zones.Silence(SoundFade);
            VantageEvents.RaiseMessage("Extraction inbound");
            Debug.Log("[Vantage] Extraction started.");
        }

        private static Transform findChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>Controls off, can't be hurt; the camera stops following and will pull back. Never ended: the end screen follows.</summary>
        private void freezePlayer()
        {
            VantageCinematic.Begin();
            VantageAudio.SwooshMove(0f, VantageAudio.Tuning.SwooshSoftVolume);   // the pull-back starts now
            cam = Camera.main;
            if (cam == null) return;
            camFrom = cam.transform.position;
            camFromRot = cam.transform.rotation;
            var side = Vector3.Cross(Vector3.up, (start - land).normalized);
            camTo = land + side * 18f + Vector3.up * 9f - (start - land).normalized * 6f;
        }

        private void Update()
        {
            if (Running && !won && startTime >= 0) fly();
            if (won) drift();
            if (won && confirmPressed()) PlayAgain();
            else if (won && Input.GetKeyDown(KeyCode.Escape)) ToMainMenu();
        }

        /// <summary>The end screen is up (Enter plays again, Esc goes to the title screen).</summary>
        public bool Won => won;

        /// <summary>Esc on the end screen: back to the title screen.</summary>
        public void ToMainMenu() => VantageRun.ToTitle();

        /// <summary>Enter on the end screen: a new run from the start.</summary>
        public void PlayAgain()
        {
            VantageRun.Reset();
            VantageRun.ReloadLevel();
        }

        private void fly()
        {
            var t = Mathf.Clamp01((Time.time - startTime) / FlyTime);
            var eased = 1f - (1f - t) * (1f - t);   // slows down for the landing
            if (heli != null)
            {
                var a = Vector3.Lerp(start, control, eased);
                var b = Vector3.Lerp(control, land, eased);
                var p = Vector3.Lerp(a, b, eased);
                var ahead = p - heli.position; ahead.y = 0;
                heli.position = p;
                if (ahead.sqrMagnitude > 0.0001f)
                    heli.rotation = Quaternion.Slerp(heli.rotation, Quaternion.LookRotation(ahead) * Quaternion.Euler(8f * (1f - t), 0, 0), Time.deltaTime * 2f);
                var spin = Mathf.Lerp(1500f, 900f, t) * Time.deltaTime;
                if (mainRotor != null) mainRotor.Rotate(0, spin, 0, Space.Self);
                if (tailRotor != null) tailRotor.Rotate(spin, 0, 0, Space.Self);
            }
            if (cam != null)
            {
                var c = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.time - startTime) / CameraPullTime));
                cam.transform.position = Vector3.Lerp(camFrom, camTo, c);
                var look = (heli != null ? heli.position : land) - cam.transform.position;
                if (look.sqrMagnitude > 0.01f)
                    cam.transform.rotation = Quaternion.Slerp(camFromRot, Quaternion.LookRotation(look), c);
            }
            if (t >= 1f && landedAt < 0) { landedAt = Time.time; Landed = true; }
            // The end screen waits for the last words (VantageVoice), at most LastWordsWait.
            var speaking = VantageVoice.Instance != null && VantageVoice.Instance.Speaking;
            if (landedAt >= 0 && Time.time - landedAt >= WinDelay && (!speaking || Time.time - landedAt >= LastWordsWait))
            {
                won = true;
                wonAt = Time.time;
                VantageEvents.RaiseGameWon();
                VantageEvents.RaiseLevelCompleted();
                Debug.Log("[Vantage] Extraction complete: the tower is silent.");
            }
        }

        /// <summary>Behind the end credits: the rotors idle and the camera sways a few degrees around the pad.</summary>
        private void drift()
        {
            if (mainRotor != null) mainRotor.Rotate(0, 700f * Time.deltaTime, 0, Space.Self);
            if (tailRotor != null) tailRotor.Rotate(700f * Time.deltaTime, 0, 0, Space.Self);
            if (cam == null) return;
            // A sway, not a circle: a full circle ends up behind the tower.
            cam.transform.RotateAround(land, Vector3.up, 0.9f * Mathf.Cos((Time.time - wonAt) * 0.12f) * Time.deltaTime);
        }

        private static bool confirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return);
#endif
        }
    }
}
