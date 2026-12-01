using System.Collections;
using System.Collections.Generic;
using CoverShooter;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// The title screen, once per session before the intro, in the level itself: from low on the ground the camera
    /// sways slowly in front of the tower's sunlit side (the entrance side, turned a little so the broken top floor
    /// and the slab show), with the golden horizon behind the menu, while the extraction helicopter circles the base
    /// with a searchlight. Left: the title and Play / Settings /
    /// Credits / Quit (mouse, or W/S and Enter; Esc goes back). Play hands the camera, where it is, to VantageIntro.
    /// Settings (master, music and effects volume, mouse sensitivity, graphics quality, fullscreen) are kept in
    /// PlayerPrefs and applied on every scene load (the volumes by VantageAudio, through the mixer).
    /// The same pages are the pause menu: Esc (or P) in play, or the window losing focus in a build, stops time and
    /// sound and shows Resume / Restart from checkpoint / Settings / Controls / Main menu / Quit; Esc again resumes.
    /// </summary>
    public class VantageMainMenu : MonoBehaviour
    {
        [Tooltip("Shown along the bottom.")]
        public string Tagline = "Get in. Fight up. Get out.";
        [Tooltip("The credits page: a line starting with # is a heading (amber), an empty line a gap. One entry per line: "
                 + "lines don't wrap, so keep them short.")]
        [TextArea(6, 24)]
        public string CreditsText =
            "# Design, level, code and 3D models\nAdhurim Thaqi\n\n" +
            "# Course\nHSLU Level and World Design HS26\nTemplate: Third Person Cover Shooter, Pistol Animset Pro\n\n" +
            "# Asset Store\nLow Poly Soldiers (demo), ISO Mech, Sci-fi turrets\nVoodooPlay Sci-fi Drone, Raptor3D MSH N2 helicopter\n" +
            "Robot Hero (Sci-Fi Warrior), Stylized Coin Pack\n\n" +
            "# Textures and character\nPoly Haven (CC0), Avaturn";

        public static VantageMainMenu Instance { get; private set; }
        /// <summary>The menu is up (the intro waits for Play).</summary>
        public bool Showing { get; private set; }
        /// <summary>Showing, or about to show on this load (the level music waits for it: VantageMusic).</summary>
        public bool Holding => Showing || pending;
        /// <summary>The pause menu is up (time stopped, sound paused).</summary>
        public bool Paused { get; private set; }
        /// <summary>The game is paused (the HUD and the minimap hide under the pause menu).</summary>
        public static bool GamePaused => Instance != null && Instance.Paused;
        /// <summary>The pause menu may open now: in play, not on the title screen, in a cutscene or dead.</summary>
        public bool CanPause => !Showing && !pending && !Paused && !VantageCinematic.Active && VantageEvents.ActivePlayer() != null;
        [Tooltip("Fade-out of the title-screen music (MUS_Menu) after Play, in seconds.")]
        public float MusicFade = 1.5f;

        private const string SensitivityKey = "vantage.sensitivity", QualityKey = "vantage.quality";
        // Layout (reference pixels, 1920×1080): every text starts on one left edge; a row's highlight hangs out to its
        // left by LabelInset. Every page's list starts at ListTop, under the subtitle, and ends above the tagline.
        private const float Left = 110f, LabelInset = 24f, ListTop = 440f, RowPitch = 68f, RowHeight = 56f, PanelWidth = 600f;
        private const float ValueWidth = 170f, ArrowGap = 22f;
        private const float SwayDegrees = 8f, SwaySpeed = 0.11f, Distance = 38f, Height = 1.8f, Turn = 20f;

        private enum Page { Main, Pause, Settings, Controls, Credits }
        private Page page;
        private int selected;
        private bool play, title;
        private float shownAt, pausedAt;
        private int confirming = -1;   // a pause row waiting for its second press (Main menu, Quit)
        private Behaviour input;    // the player's input, switched off while paused

        private Camera cam;
        private Vector3 centre, toCamera, lookAt;
        private RectTransform canvas;
        private Image cover;
        private readonly List<Row> main = new List<Row>(), pause = new List<Row>(), settings = new List<Row>();
        private RectTransform mainPanel, pausePanel, settingsPanel, controlsPanel, creditsPanel;
        private readonly List<Behaviour> mouseLocks = new List<Behaviour>();
        private GameObject helicopter;
        private AudioSource rotor;
        private AudioSource music;
        private bool pending;
        private Transform mainRotor, tailRotor;
        private float heliAngle;

        private class Row
        {
            public RectTransform Rect;
            public Image Frame, Fill, Bar;
            public TMP_Text Label, Value, Left, Right;
            public string Name;
            public System.Action<int> Act;   // 0 choose, -1 / +1 change a setting
        }

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;   // a pause never outlives its scene
            AudioListener.pause = false;
            ApplySettings();
            if (!VantageRun.MenuShown) build(true);   // black from the first frame, until the intro hands over the camera
            // The intro runs the menu on a session's first run (VantageIntro.Start: checkpoint 0, intro not played).
            pending = !VantageRun.MenuShown && (!VantageRun.Started || (VantageRun.Checkpoint == 0 && !VantageRun.IntroPlayed));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Paused) { Time.timeScale = 1f; AudioListener.pause = false; }
            if (canvas != null) Destroy(canvas.gameObject);
            if (helicopter != null) Destroy(helicopter);
        }

        /// <summary>Volumes, mouse sensitivity and quality from PlayerPrefs (every scene load; the menu or not).</summary>
        public static void ApplySettings()
        {
            VantageAudio.ApplyVolumes();
            if (PlayerPrefs.HasKey(QualityKey))
                QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1), true);
            var sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
            foreach (var input in FindObjectsByType<ThirdPersonInput>(FindObjectsSortMode.None))
            {
                input.HorizontalRotateSpeed *= sensitivity;   // the prefab's speeds are fresh on every load
                input.VerticalRotateSpeed *= sensitivity;
            }
        }

        /// <summary>Shows the menu with the camera VantageIntro has taken over; ends when Play is chosen.</summary>
        public IEnumerator Run(Camera camera, Vector3 towerCentre, Bounds towerArea, Vector3 entranceFacing)
        {
            cam = camera;
            centre = new Vector3(towerCentre.x, towerArea.min.y, towerCentre.z);
            lookAt = centre + Vector3.up * towerArea.size.y * 0.8f;   // looking up at it from the ground
            entranceFacing.y = 0;
            toCamera = Quaternion.Euler(0, Turn, 0) * (entranceFacing.sqrMagnitude > 0.01f ? entranceFacing.normalized : Vector3.back);
            foreach (var m in FindObjectsByType<MouseLock>(FindObjectsSortMode.None))
                if (m.enabled) { m.enabled = false; mouseLocks.Add(m); }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (canvas == null) build(true);
            spawnHelicopter();
            Showing = true;
            pending = false;
            shownAt = Time.time;
            music = VantageAudio.PlayLoop(VantageSounds.MusMenu, null);
            while (!play) yield return null;

            Showing = false;
            VantageAudio.Stop(music, MusicFade);
            Destroy(canvas.gameObject);
            if (helicopter != null) Destroy(helicopter);
            VantageAudio.Stop(rotor, VantageAudio.Tuning.MenuRotorFade);
            foreach (var m in mouseLocks) if (m != null) m.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Starts the game (also used by the playtest bot).</summary>
        public void Play()
        {
            ui(VantageSounds.UiSelect);
            play = true;
        }

        public void OpenSettings() => show(Page.Settings);
        public void OpenControls() => show(Page.Controls);
        public void OpenCredits() => show(Page.Credits);
        /// <summary>To the first page: the title's main page, or the pause page.</summary>
        public void Back() => show(home);

        private Page home => title ? Page.Main : Page.Pause;
        private List<Row> rowsOf(Page page) => page == Page.Main ? main : page == Page.Pause ? pause : page == Page.Settings ? settings : null;

        #region Pause

        /// <summary>Stops the game and shows the pause menu (Esc or P; also the bot). Does nothing when it can't pause.</summary>
        public void Pause()
        {
            if (!CanPause) return;
            Paused = true;
            pausedAt = Time.realtimeSinceStartup;
            Time.timeScale = 0f;
            AudioListener.pause = true;   // the menu's own clicks ignore it (ui())
            var player = VantageEvents.ActivePlayer();
            var input = player != null ? player.GetComponent<ThirdPersonInput>() : null;
            this.input = input != null && input.enabled ? input : null;   // the bot drives the player with it off
            if (this.input != null) this.input.enabled = false;
            lockMouse(false);
            build(false);
            ui(VantageSounds.UiSelect);
        }

        /// <summary>Back to the game; the controls return once the mouse button that chose Resume is let go.</summary>
        public void Resume()
        {
            if (!Paused) return;
            ui(VantageSounds.UiSelect);
            unpause();
            StartCoroutine(giveControlBack());
        }

        /// <summary>Restarts the current level at its checkpoint (like a death, without counting one).</summary>
        public void RestartLevel()
        {
            unpause();
            VantageRun.ReloadLevel();
        }

        /// <summary>Ends the run and goes back to the title screen.</summary>
        public void ToMainMenu()
        {
            unpause();
            VantageRun.ToTitle();
        }

        private void unpause()
        {
            if (!Paused) return;
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            VantageRun.StartTime += Time.realtimeSinceStartup - pausedAt;   // paused time is not run time
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
        }

        private IEnumerator giveControlBack()
        {
            while (Input.GetMouseButton(0)) yield return null;   // the click on Resume must not fire a shot
            yield return null;
            if (Paused) yield break;
            if (input != null) input.enabled = true;
            input = null;
            lockMouse(true);
        }

        /// <summary>The template's MouseLock unlocks on Esc and locks on a click: off while a menu shows.</summary>
        private void lockMouse(bool locked)
        {
            if (!locked)
            {
                mouseLocks.Clear();
                foreach (var m in FindObjectsByType<MouseLock>(FindObjectsSortMode.None))
                    if (m.enabled) { m.enabled = false; mouseLocks.Add(m); }
            }
            else
                foreach (var m in mouseLocks) if (m != null) m.enabled = true;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // Alt-tab in a build pauses the game (not in the editor: clicking the Inspector would pause it).
        private void OnApplicationFocus(bool focus)
        {
            if (!focus && !Application.isEditor) Pause();
        }

        /// <summary>A menu sound that plays while the pause has every other sound stopped.</summary>
        private static void ui(string sound)
        {
            var source = VantageAudio.Play2D(sound);
            if (source != null) source.ignoreListenerPause = true;
        }

        #endregion

        private void Update()
        {
            if (!Showing && !Paused)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Pause();
                return;
            }
            if (Showing)
            {
                var t = Time.time - shownAt;
                if (cover != null) cover.color = new Color(0, 0, 0, 1f - Mathf.Clamp01(t / 1.5f));
                flyHelicopter();
            }

            var rows = rowsOf(page);
            if (Input.GetKeyDown(KeyCode.Escape) || (Paused && page == Page.Pause && Input.GetKeyDown(KeyCode.P)))
            {
                if (page != home) Back();
                else if (Paused) Resume();
                return;
            }
            if (rows == null)
            {
                if (Input.anyKeyDown) Back();
                return;
            }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) MoveSelection(-1);
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) MoveSelection(+1);
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) rows[selected].Act(-1);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) rows[selected].Act(+1);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) rows[selected].Act(0);

            // Mouse: hover selects, a click chooses (on a setting: left of the value's middle lowers, right of it raises).
            if (Input.mousePosition == lastMouse && !Input.GetMouseButtonDown(0)) return;
            lastMouse = Input.mousePosition;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i].Rect, Input.mousePosition, null)) continue;
                if (i != selected) select(i);
                if (Input.GetMouseButtonDown(0))
                {
                    if (rows[i].Value == null) rows[i].Act(0);
                    else
                    {
                        // Both arrows stand in the row's right half: split between them, not in the row's middle.
                        var value = rows[i].Value.rectTransform;
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(value, Input.mousePosition, null, out var local);
                        rows[i].Act(local.x < value.rect.center.x ? -1 : +1);
                    }
                }
            }
        }

        private Vector3 lastMouse;

        private void LateUpdate()
        {
            if (!Showing || cam == null) return;
            var t = Time.time - shownAt;
            var dir = Quaternion.Euler(0, Mathf.Sin(t * SwaySpeed) * SwayDegrees, 0) * toCamera;
            var push = Mathf.Lerp(1.1f, 1f, Mathf.SmoothStep(0, 1, t / 8f));   // a slow push-in as it opens
            var position = centre + dir * Distance * push + Vector3.up * (Height + Mathf.Sin(t * 0.23f) * 0.4f);
            // Turned a little to the left, so the tower stands right of centre, clear of the menu.
            var look = Quaternion.LookRotation(lookAt - position) * Quaternion.Euler(0, -15f, 0);
            cam.transform.SetPositionAndRotation(position, look);
        }

        #region Helicopter

        private void spawnHelicopter()
        {
            var extraction = FindAnyObjectByType<VantageExtraction>();
            if (extraction == null || extraction.HelicopterPrefab == null) return;
            helicopter = Instantiate(extraction.HelicopterPrefab);
            helicopter.name = "Menu Helicopter";
            rotor = VantageAudio.PlayLoop(VantageSounds.HeliRotor, helicopter.transform);
            foreach (var c in helicopter.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var t in helicopter.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Main Rotor") mainRotor = t;
                if (t.name == "Tail Rotor") tailRotor = t;
            }
            var spot = new GameObject("Searchlight").AddComponent<Light>();
            spot.transform.SetParent(helicopter.transform, false);
            spot.transform.localPosition = new Vector3(0, -0.6f, 2f);
            spot.transform.localRotation = Quaternion.Euler(62f, 0, 0);
            spot.type = LightType.Spot;
            spot.color = new Color(0.9f, 0.94f, 1f);
            spot.range = 110f;
            spot.spotAngle = 16f;
            spot.innerSpotAngle = 8f;
            spot.intensity = 1800f;
            spot.shadows = LightShadows.None;
            heliAngle = Mathf.Atan2(toCamera.x, toCamera.z) + Mathf.PI - 0.7f;   // starts beyond the tower, crossing the view
        }

        private void flyHelicopter()
        {
            if (helicopter == null) return;
            const float radius = 80f, speed = 0.09f;
            heliAngle += speed * Time.deltaTime;
            var offset = new Vector3(Mathf.Sin(heliAngle), 0, Mathf.Cos(heliAngle)) * radius;
            var tangent = new Vector3(Mathf.Cos(heliAngle), 0, -Mathf.Sin(heliAngle));
            helicopter.transform.position = centre + offset + Vector3.up * (34f + Mathf.Sin(Time.time * 0.4f) * 1.5f);
            helicopter.transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(4f, 0, -9f);
            if (mainRotor != null) mainRotor.Rotate(0, 900f * Time.deltaTime, 0, Space.Self);
            if (tailRotor != null) tailRotor.Rotate(1400f * Time.deltaTime, 0, 0, Space.Self);
        }

        #endregion

        #region Pages

        private void build(bool title)
        {
            this.title = title;
            main.Clear();
            pause.Clear();
            settings.Clear();
            confirming = -1;
            canvas = VantageUI.Canvas(title ? "VANTAGE Main Menu" : "VANTAGE Pause Menu", title ? 80 : 90);
            if (!title) VantageUI.Image(VantageUI.Stretch("Dim", canvas), new Color(0, 0, 0, 0.45f));
            // A dark falloff behind the menu side, like a vignette from the left.
            var shade = VantageUI.Rect("Shade", canvas, new Vector2(0, 0.5f), Vector2.zero, new Vector2(1300, 1400));
            VantageUI.Image(shade, new Color(0, 0, 0, 0.72f), VantageUI.Shade).rectTransform.anchoredPosition = new Vector2(-520, 0);
            VantageUI.Image(VantageUI.Stretch("Vignette", canvas), new Color(0, 0, 0, 0.55f), VantageUI.Vignette);

            var heading = VantageUI.Text(canvas, "Title", 168, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(Left, -150), new Vector2(900, 170));
            heading.text = title ? "VANTAGE" : "PAUSED";
            heading.characterSpacing = 6;
            // The red rule spans the title's letters (measured: its spacing and the font decide the width).
            var ruleWidth = Mathf.Clamp(heading.GetPreferredValues(heading.text).x - 8f, 300f, 900f);
            VantageUI.Image(VantageUI.Rect("Line", canvas, new Vector2(0, 1), new Vector2(Left, -330), new Vector2(ruleWidth, 3)), VantageUI.Danger, VantageUI.Pixel);
            var subtitle = VantageUI.Text(canvas, "Subtitle", 34, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(Left, -350), new Vector2(1200, 40));
            subtitle.text = title ? "THE TOWER IS SILENT" : runSummary();
            subtitle.characterSpacing = 18;
            subtitle.color = new Color(0.85f, 0.85f, 0.85f);
            var tag = VantageUI.Text(canvas, "Tagline", 24, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(Left, 60), new Vector2(1400, 30));
            tag.text = title ? VantageUI.Caps(Tagline) : "ESC RESUME   W S CHOOSE   ENTER SELECT";
            tag.characterSpacing = 14;
            tag.color = VantageUI.Muted;

            mainPanel = listPanel("Main", 5);
            pausePanel = listPanel("Pause", 6);
            if (title)
            {
                main.Add(row(mainPanel, main.Count, "Play game", null, _ => Play()));
                main.Add(row(mainPanel, main.Count, "Settings", null, _ => OpenSettings()));
                main.Add(row(mainPanel, main.Count, "Controls", null, _ => OpenControls()));
                main.Add(row(mainPanel, main.Count, "Credits", null, _ => OpenCredits()));
                main.Add(row(mainPanel, main.Count, "Quit", null, _ => quit()));
            }
            else
            {
                pause.Add(row(pausePanel, pause.Count, "Resume", null, _ => Resume()));
                pause.Add(row(pausePanel, pause.Count, "Restart from checkpoint", null, _ => RestartLevel()));
                pause.Add(row(pausePanel, pause.Count, "Settings", null, _ => OpenSettings()));
                pause.Add(row(pausePanel, pause.Count, "Controls", null, _ => OpenControls()));
                pause.Add(row(pausePanel, pause.Count, "Main menu", null, _ => confirm(4, ToMainMenu)));
                pause.Add(row(pausePanel, pause.Count, "Quit game", null, _ => confirm(5, quit)));
            }

            settingsPanel = listPanel("Settings", 7);
            settings.Add(row(settingsPanel, 0, "Master", "", d => volume(VantageAudio.MasterKey, d)));
            settings.Add(row(settingsPanel, 1, "Music", "", d => volume(VantageAudio.MusicKey, d)));
            settings.Add(row(settingsPanel, 2, "Effects", "", d => volume(VantageAudio.EffectsKey, d)));
            settings.Add(row(settingsPanel, 3, "Mouse sensitivity", "", d => change(SensitivityKey, d, 0.4f, 2f, 0.1f, 1f)));
            settings.Add(row(settingsPanel, 4, "Graphics", "", d => quality(d)));
            settings.Add(row(settingsPanel, 5, "Fullscreen", "", _ => { Screen.fullScreen = !Screen.fullScreen; refresh(); }));
            settings.Add(row(settingsPanel, 6, "Back", null, _ => Back()));

            // Text pages start where the lists do, on the text edge, and end above the tagline.
            var textHeight = 1080f - ListTop - 120f;
            controlsPanel = VantageUI.Rect("Controls", canvas, new Vector2(0, 1), new Vector2(Left, -ListTop), new Vector2(760, textHeight));
            var controls = VantageUI.Text(controlsPanel, "Text", 24, TextAlignmentOptions.TopLeft, new Vector2(0, 1), Vector2.zero, new Vector2(760, textHeight));
            controls.lineSpacing = -8f;
            controls.text = ControlsText + "\n<color=#ffffff88>ANY KEY: BACK</color>";

            creditsPanel = VantageUI.Rect("Credits", canvas, new Vector2(0, 1), new Vector2(Left, -ListTop), new Vector2(760, textHeight));
            var credits = VantageUI.Text(creditsPanel, "Text", 24, TextAlignmentOptions.TopLeft, new Vector2(0, 1), Vector2.zero, new Vector2(760, textHeight));
            credits.lineSpacing = -6f;
            credits.text = creditsMarkup(CreditsText) + "\n\n<color=#ffffff88>ANY KEY: BACK</color>";

            if (title) cover = VantageUI.Image(VantageUI.Stretch("Fade", canvas), Color.black);
            show(home);
        }

        /// <summary>The keys (Input Manager and the template's ThirdPersonInput): action, then key, one per line.</summary>
        public const string ControlsText =
            "MOVE<pos=46%><color=#FFBD4D>W A S D</color>\n" +
            "LOOK<pos=46%><color=#FFBD4D>MOUSE</color>\n" +
            "RUN<pos=46%><color=#FFBD4D>LEFT SHIFT</color>\n" +
            "JUMP<pos=46%><color=#FFBD4D>SPACE</color>\n" +
            "CROUCH<pos=46%><color=#FFBD4D>LEFT CTRL (HOLD)</color>\n" +
            "AIM / SHOOT<pos=46%><color=#FFBD4D>RIGHT / LEFT MOUSE</color>\n" +
            "RELOAD<pos=46%><color=#FFBD4D>R</color>\n" +
            "HOLSTER / PISTOL / RIFLE<pos=46%><color=#FFBD4D>1 / 2 / 3</color>\n" +
            "TAKE COVER<pos=46%><color=#FFBD4D>SPACE (NEAR A WALL)</color>\n" +
            "CLIMB / VAULT<pos=46%><color=#FFBD4D>SPACE (FACING IT)</color>\n" +
            "ROLL<pos=46%><color=#FFBD4D>DOUBLE TAP A DIRECTION</color>\n" +
            "USE<pos=46%><color=#FFBD4D>E</color>\n" +
            "GRENADE<pos=46%><color=#FFBD4D>G, THEN LEFT MOUSE</color>\n" +
            "PUT GRENADE AWAY<pos=46%><color=#FFBD4D>RIGHT MOUSE</color>\n" +
            "SHOW CONTROLS IN PLAY<pos=46%><color=#FFBD4D>H (HOLD)</color>\n" +
            "MELEE<pos=46%><color=#FFBD4D>F</color>\n" +
            "PAUSE<pos=46%><color=#FFBD4D>ESC</color>\n";

        /// <summary>The pause page's line under the heading: where the run stands.</summary>
        private static string runSummary()
        {
            var levels = VantageTowerLevels.Instance;
            var where = levels == null || levels.Current < 0 ? "OUTSIDE"
                : levels.Current < levels.Levels.Count - 1 ? $"LEVEL {levels.Current + 1} / {levels.Levels.Count - 1}" : "FINALE";
            var time = VantageRun.Elapsed;
            return $"{where}   {(int)(time / 60)}:{(int)(time % 60):00}   COINS {VantageRun.Coins.Count} / {VantageCoin.Total}";
        }

        /// <summary>Main menu and Quit lose the run: the first press asks, the second does it.</summary>
        private void confirm(int index, System.Action act)
        {
            if (confirming == index) { act(); return; }
            confirming = index;
            pause[index].Label.text = VantageUI.Caps(pause[index].Name + "? Press again");
            pause[index].Label.color = VantageUI.Accent;
        }

        /// <summary>A page's list: top-left at ListTop, its rows' labels on the text edge (the highlight hangs out left).</summary>
        private RectTransform listPanel(string name, int rows) =>
            VantageUI.Rect(name, canvas, new Vector2(0, 1), new Vector2(Left - LabelInset, -ListTop), new Vector2(PanelWidth, rows * RowPitch - (RowPitch - RowHeight)));

        /// <summary>The credits text: lines starting with # become amber headings with letter spacing.</summary>
        private static string creditsMarkup(string text)
        {
            var lines = (text ?? "").Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (lines[i].StartsWith("#"))
                    lines[i] = $"<color=#FFBD4D><size=20><cspace=4>{VantageUI.Caps(lines[i].TrimStart('#', ' '))}</cspace></size></color>";
                else
                    lines[i] = VantageUI.Caps(lines[i]);
            return string.Join("\n", lines);
        }

        private Row row(RectTransform panel, int index, string label, string value, System.Action<int> act)
        {
            var r = new Row { Name = label, Act = act };
            r.Rect = VantageUI.Rect(label, panel, new Vector2(0, 1), new Vector2(0, -index * RowPitch), new Vector2(panel.sizeDelta.x, RowHeight));
            r.Fill = VantageUI.Image(VantageUI.Stretch("Fill", r.Rect), new Color(VantageUI.Danger.r, VantageUI.Danger.g, VantageUI.Danger.b, 0.16f), VantageUI.Pixel);
            r.Frame = VantageUI.Image(VantageUI.Stretch("Frame", r.Rect), VantageUI.Danger, frameSprite());
            r.Frame.type = Image.Type.Sliced;
            r.Bar = VantageUI.Image(VantageUI.Rect("Bar", r.Rect, new Vector2(0, 0.5f), Vector2.zero, new Vector2(6, RowHeight)), VantageUI.Danger, VantageUI.Pixel);
            r.Label = VantageUI.Text(r.Rect, "Label", 32, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(LabelInset, 0), new Vector2(PanelWidth - LabelInset, RowHeight));
            r.Label.text = VantageUI.Caps(label);
            if (value != null)
            {
                // A fixed column: the value centred between its arrows, so every row's arrows line up.
                var right = -LabelInset;
                r.Right = VantageUI.Text(r.Rect, "More", 28, TextAlignmentOptions.Right, new Vector2(1, 0.5f), new Vector2(right, 0), new Vector2(ArrowGap, RowHeight));
                r.Value = VantageUI.Text(r.Rect, "Value", 28, TextAlignmentOptions.Center, new Vector2(1, 0.5f), new Vector2(right - ArrowGap, 0), new Vector2(ValueWidth, RowHeight));
                r.Left = VantageUI.Text(r.Rect, "Less", 28, TextAlignmentOptions.Left, new Vector2(1, 0.5f), new Vector2(right - ArrowGap - ValueWidth, 0), new Vector2(ArrowGap, RowHeight));
                r.Left.text = "<";
                r.Right.text = ">";
                r.Value.color = VantageUI.Accent;
                r.Left.color = r.Right.color = new Color(VantageUI.Accent.r, VantageUI.Accent.g, VantageUI.Accent.b, 0.6f);
            }
            return r;
        }

        private static Sprite frame;

        /// <summary>A 2-pixel outline, sliced so it stays thin at any size.</summary>
        private static Sprite frameSprite()
        {
            if (frame != null) return frame;
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, x < 2 || y < 2 || x >= n - 2 || y >= n - 2 ? Color.white : Color.clear);
            tex.Apply();
            return frame = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }

        private void show(Page page)
        {
            if (mainPanel != null && page != this.page) ui(VantageSounds.UiSelect);
            this.page = page;
            mainPanel.gameObject.SetActive(page == Page.Main);
            pausePanel.gameObject.SetActive(page == Page.Pause);
            settingsPanel.gameObject.SetActive(page == Page.Settings);
            controlsPanel.gameObject.SetActive(page == Page.Controls);
            creditsPanel.gameObject.SetActive(page == Page.Credits);
            select(0);
            refresh();
        }

        /// <summary>The settings page's row names, top to bottom.</summary>
        public IEnumerable<string> SettingNames
        {
            get { foreach (var r in settings) yield return r.Name; }
        }

        /// <summary>Acts on a settings row: -1 / +1 change it, 0 chooses it (A/D, Enter, the mouse; also the bot).</summary>
        public void ChangeSetting(int index, int step)
        {
            if (index >= 0 && index < settings.Count) settings[index].Act(step);
        }

        /// <summary>A volume row: 0–1 in tenths, applied at once (the old single volume seeds Master).</summary>
        private void volume(string key, int step)
        {
            if (!PlayerPrefs.HasKey(key)) PlayerPrefs.SetFloat(key, VantageAudio.Setting(key));
            change(key, step, 0f, 1f, 0.1f, 1f);
            VantageAudio.ApplyVolumes();
        }

        /// <summary>Moves the highlight up (-1) or down (+1) the current page, wrapping (W/S; also the bot).</summary>
        public void MoveSelection(int step)
        {
            var rows = rowsOf(page);
            var count = rows != null ? rows.Count : 0;
            if (count > 0) select(((selected + step) % count + count) % count);
        }

        private void select(int index)
        {
            if (index != selected && (Showing || Paused)) ui(VantageSounds.UiMove);
            selected = index;
            if (confirming >= 0 && confirming < pause.Count) pause[confirming].Label.text = VantageUI.Caps(pause[confirming].Name);
            confirming = -1;
            var rows = rowsOf(page);
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                var on = i == index;
                rows[i].Frame.enabled = rows[i].Fill.enabled = rows[i].Bar.enabled = on;
                rows[i].Label.color = on ? Color.white : new Color(1, 1, 1, 0.72f);
            }
        }

        private void refresh()
        {
            if (settings.Count < 6) return;
            settings[0].Value.text = $"{Mathf.RoundToInt(VantageAudio.Setting(VantageAudio.MasterKey) * 100)} %";
            settings[1].Value.text = $"{Mathf.RoundToInt(VantageAudio.Setting(VantageAudio.MusicKey) * 100)} %";
            settings[2].Value.text = $"{Mathf.RoundToInt(VantageAudio.Setting(VantageAudio.EffectsKey) * 100)} %";
            settings[3].Value.text = $"{PlayerPrefs.GetFloat(SensitivityKey, 1f):0.0} X";
            settings[4].Value.text = VantageUI.Caps(QualitySettings.names[QualitySettings.GetQualityLevel()]);
            settings[5].Value.text = Screen.fullScreen ? "ON" : "OFF";
        }

        private void change(string key, int step, float min, float max, float by, float fallback)
        {
            var before = PlayerPrefs.GetFloat(key, fallback);
            var value = Mathf.Clamp(Mathf.Round((before + (step == 0 ? by : step * by)) * 10f) / 10f, min, max);
            if (step == 0 && Mathf.Approximately(before, max)) value = min;   // Enter cycles round
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            if (key == SensitivityKey)
                foreach (var input in FindObjectsByType<ThirdPersonInput>(FindObjectsSortMode.None))
                {
                    input.HorizontalRotateSpeed *= value / before;
                    input.VerticalRotateSpeed *= value / before;
                }
            refresh();
        }

        private void quality(int step)
        {
            var count = QualitySettings.names.Length;
            var level = (QualitySettings.GetQualityLevel() + (step < 0 ? count - 1 : 1)) % count;
            QualitySettings.SetQualityLevel(level, true);
            PlayerPrefs.SetInt(QualityKey, level);
            PlayerPrefs.Save();
            refresh();
        }

        private static void quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        #endregion
    }
}
