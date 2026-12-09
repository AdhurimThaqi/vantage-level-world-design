using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Vantage.EditorTools
{
    /// <summary>
    /// Vantage → Audio → Sound Board: every sound of the game in one place (2026-11-16).
    ///   Events: each event of the sound bank by category, where it plays in the game, its WAV files (click to find
    ///           them), volume, pitch, 2D/3D, distances, loop, mixer group, a play button; empty events marked.
    ///   Mix:    the mixer (open it in the Audio Mixer window), the zones' reverb rows, the music states, the guide
    ///           steps: the VANTAGE Audio components' own settings, drawn here.
    ///   Tuning: the bank's audio numbers that belong to no single event (fades, pitches, distances).
    /// Changes are saved to the bank asset / the scene like any Inspector edit (with undo).
    /// </summary>
    public class VantageSoundBoard : EditorWindow
    {
        private enum Tab { Events, Mix, Tuning }

        /// <summary>Where each event plays (the player-facing moment), by event name.</summary>
        private static readonly Dictionary<string, string> Where = new Dictionary<string, string>
        {
            { VantageSounds.MusMenu, "Title screen, until Play (fades out)" },
            { VantageSounds.MusIntro, "The intro flyover after Play, rings out into the first minute" },
            { VantageSounds.MusExplore, "Level music while nothing fights (layer 1)" },
            { VantageSounds.MusCombat, "Level music in a fight (layer 2, fades in over the explore layer)" },
            { VantageSounds.MusBossFight, "The boss fight, from the end of the boss reveal until it dies" },
            { VantageSounds.MusEnd, "From the boss's death through the extraction and end screen" },
            { VantageSounds.StgLockdown, "Stinger: the L1 alarm springs" },
            { VantageSounds.StgCleared, "Stinger: a level is cleared" },
            { VantageSounds.StgBossFight, "Stinger: the boss fight starts (end of the reveal)" },
            { VantageSounds.StgExtraction, "Stinger: the boss dies, the helicopter comes" },
            { VantageSounds.UiMove, "Menus: moving the selection (hover, W/S)" },
            { VantageSounds.UiSelect, "Menus: choosing a row (click, Enter)" },
            { VantageSounds.AmbExterior, "Ambience bed outside the tower" },
            { VantageSounds.AmbL1, "Ambience bed on the ground floor" },
            { VantageSounds.AmbL2, "Ambience bed in the armory (level 2)" },
            { VantageSounds.AmbL3, "Ambience bed on the destroyed floor (level 3)" },
            { VantageSounds.AmbHelipad, "Ambience bed on the helipad" },
            { VantageSounds.AmbDebris, "Level 3: crumbling debris every 6–14 s" },
            { VantageSounds.FsConcrete, "Footsteps on concrete (inside, stairs): player and soldiers" },
            { VantageSounds.FsMetal, "Footsteps on metal (grates, rails); concrete plays while empty" },
            { VantageSounds.FsDirt, "Footsteps on the terrain outside" },
            { VantageSounds.GunPistol, "The player's pistol shot" },
            { VantageSounds.GunRifle, "The player's drum rifle, one clip per shot" },
            { VantageSounds.GunEmpty, "Firing an empty gun (player)" },
            { VantageSounds.PlayerJump, "The player's jump" },
            { VantageSounds.BodyFall, "A body hitting the ground after a death" },
            { VantageSounds.VoContact, "A soldier spotting the player (bark)" },
            { VantageSounds.AlarmSiren, "L1 alarm siren loop" },
            { VantageSounds.ShutterSlam, "The maintenance shutter slamming down (alarm)" },
            { VantageSounds.ShutterRoll, "The maintenance shutter rolling up (level 1 cleared)" },
            { VantageSounds.DoorOpen, "A locked door swinging open: L1 left corridor, L2 Office, L3 robot room, SE room, exit" },
            { VantageSounds.GateOpen, "The L2 stairwell gate rolling up (key in, floor clear); the gate rises as long as the sound lasts" },
            { VantageSounds.KeyPickup, "Picking up the key (L2)" },
            { VantageSounds.KeySlotTurn, "The key turning in the slot (L2)" },
            { VantageSounds.SentryGlint, "A sentry's scope glinting before a shot" },
            { VantageSounds.SentryCrack, "A sentry's rifle shot (warning ring, intro)" },
            { VantageSounds.SentryWarningCall, "A sentry warning a player in the warning band" },
            { VantageSounds.DroneHum, "Drone hover loop (drones only)" },
            { VantageSounds.DroneFire, "A drone's shot (empty: ROBOT_Fire pitched up)" },
            { VantageSounds.TurretFire, "A turret's shot (empty: ROBOT_Fire pitched down)" },
            { VantageSounds.HeliGun, "The helicopter's cannon firing at the boss (empty: ROBOT_Fire pitched down)" },
            { VantageSounds.CamSwoosh, "Cutscene camera cuts, only the big ones: the intro (Play, the cut over the sentry's shoulder, the start of the climb, the hand-back), the boss reveal (in and back to the player), the extraction's start; each one different; made in code by default (Tuning: Procedural Swoosh, Whoosh *), its peak exactly on the cut; these clips play only with Procedural Swoosh off" },
            { VantageSounds.RobotFire, "The L3 robot's and the boss's shot" },
            { VantageSounds.RobotHit, "A rifle round hitting the robot or boss" },
            { VantageSounds.RobotDeflect, "A pistol round bouncing off the robot" },
            { VantageSounds.RobotServo, "The robot walking (loop)" },
            { VantageSounds.RobotTelegraph, "The robot winding up a burst" },
            { VantageSounds.RobotWake, "The level 3 robot powering up the first time it sees or is hit by the player (cut from your Reaktor render)" },
            { VantageSounds.GrenadeExplosion, "A grenade going off, at the blast; close by with a low CAM_Impact thump, debris after it and the music and ambience pressed down for a moment (your take)" },
            { VantageSounds.CamImpact, "A cinematic hit on the big cutscene cuts: the intro's cut to the deserter's body, the boss reveal's cut to the arc before the roar (cut from your Reaktor render)" },
            { VantageSounds.BossReveal, "Under the boss reveal cutscene" },
            { VantageSounds.BossRoar, "The boss roaring in its reveal" },
            { VantageSounds.HeliRotor, "Helicopter rotor loop (title screen, extraction)" },
            { VantageSounds.CoinCollect, "Collecting a coin" },
            { VantageSounds.PickupWeapon, "Picking up a gun" },
            { VantageSounds.GuidePa, "Guide: PA at the turret hallway during the L1 lockdown" },
            { VantageSounds.GuideStairs, "Guide: from the stairs up after a level is cleared" },
            { VantageSounds.GuideRadio, "Guide: radio by the rifle (L2); also stands in for empty guide steps" },
            { VantageSounds.GuidePhone, "Guide: phone by the key (L2)" },
            { VantageSounds.KeySlotBeep, "Guide: the key slot beeping once you have the key (L2)" },
            { VantageSounds.GuideWind, "Guide: wind at the breach to the open area (L3)" },
            { VantageSounds.GuideHeliRadio, "Guide: helicopter radio over the pad (finale)" },
            { VantageSounds.VoStart, "The character's voice: the opening, when the player takes control" },
            { VantageSounds.VoLevel2, "The character's voice: L1 cleared (first half) and arriving on level 2 (second half)" },
            { VantageSounds.VoRifle, "The character's voice: the rifle picked up, and the second wave" },
            { VantageSounds.VoKey, "The character's voice: L2 cleared, near the key, and the coin on level 2" },
            { VantageSounds.VoLevel3, "The character's voice: the L2 gate open, and arriving on level 3" },
            { VantageSounds.VoGrenades, "The character's voice: near the grenade bucket, and seeing the robot" },
            { VantageSounds.VoHelipad, "The character's voice: L3 cleared, and arriving on the roof" },
            { VantageSounds.VoMech, "The character's voice: the boss reveal" },
            { VantageSounds.VoEnd, "The character's voice: the commander and the answer, in the extraction" },
        };

        private static readonly (string title, Func<string, bool> match)[] Categories =
        {
            ("Music", n => n.StartsWith("MUS_") || n.StartsWith("STG_")),
            ("Interface and cutscenes", n => n.StartsWith("UI_") || n.StartsWith("CAM_")),
            ("Ambience", n => n.StartsWith("AMB_")),
            ("Guide (wayfinding)", n => n.StartsWith("GUIDE_") || n == VantageSounds.KeySlotBeep),
            ("The character's voice", n => n.StartsWith("VO_Guide_")),
            ("Player and soldiers", n => n.StartsWith("FS_") || n.StartsWith("GUN_") || n.StartsWith("PLAYER_") || n.StartsWith("BODY_") || n.StartsWith("VO_")),
            ("Machines and boss", n => n.StartsWith("ROBOT_") || n.StartsWith("BOSS_") || n.StartsWith("DRONE_") || n.StartsWith("TURRET_") || n.StartsWith("HELI_")),
            ("Level", n => true),
        };

        private Tab tab;
        private string filter = "";
        private bool emptyOnly;
        private Vector2 scroll;
        private readonly HashSet<string> open = new HashSet<string>();
        private VantageSoundBank bank;
        private SerializedObject bankObject;
        private readonly Dictionary<UnityEngine.Object, Editor> editors = new Dictionary<UnityEngine.Object, Editor>();

        [MenuItem("Vantage/Audio/Sound Board", priority = 59)]
        public static void Open() => GetWindow<VantageSoundBoard>("Sound Board").minSize = new Vector2(520, 400);

        private void OnDisable()
        {
            stopPreview();
            if (previewSource != null) DestroyImmediate(previewSource.gameObject);
            previewSource = null;
            foreach (var e in editors.Values) if (e != null) DestroyImmediate(e);
            editors.Clear();
        }

        private void OnGUI()
        {
            if (bank == null) bank = AssetDatabase.LoadAssetAtPath<VantageSoundBank>(VantageAudioSetup.BankPath);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                tab = (Tab)GUILayout.Toolbar((int)tab, new[] { "Events", "Mix", "Tuning" }, EditorStyles.toolbarButton, GUILayout.Width(240));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Audio folder", EditorStyles.toolbarButton)) ping(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(VantageAudioSetup.AudioFolder));
                if (GUILayout.Button("Refresh Sound Bank", EditorStyles.toolbarButton)) { VantageAudioSetup.Refresh(); bank = null; GUIUtility.ExitGUI(); }
            }
            if (bank == null)
            {
                EditorGUILayout.HelpBox("No sound bank yet: press Refresh Sound Bank.", MessageType.Info);
                return;
            }
            if (bankObject == null || bankObject.targetObject != bank) bankObject = new SerializedObject(bank);
            bankObject.Update();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case Tab.Events: events(); break;
                case Tab.Mix: mix(); break;
                case Tab.Tuning: EditorGUILayout.PropertyField(bankObject.FindProperty("Tuning"), true); break;
            }
            EditorGUILayout.EndScrollView();
            bankObject.ApplyModifiedProperties();
            followPreview();
        }

        #region Events

        private void events()
        {
            var filled = bank.Events.Count(e => e.Filled);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{filled} / {bank.Events.Count} events have sound. Files: Assets/Audio/<folder>/EVENT.wav or EVENT_01.wav …, then Refresh Sound Bank.", EditorStyles.miniLabel);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                filter = EditorGUILayout.TextField(filter, EditorStyles.toolbarSearchField);
                emptyOnly = GUILayout.Toggle(emptyOnly, "Empty only", GUILayout.Width(90));
                if (GUILayout.Button("Stop", GUILayout.Width(50))) stopPreview();
            }
            var events = bankObject.FindProperty("Events");
            var shown = new HashSet<int>();
            foreach (var (title, match) in Categories)
            {
                var rows = new List<int>();
                for (int i = 0; i < bank.Events.Count; i++)
                {
                    var e = bank.Events[i];
                    if (shown.Contains(i) || !match(e.Name)) continue;
                    shown.Add(i);
                    if (emptyOnly && e.Filled) continue;
                    if (filter.Length > 0 && e.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                        && describe(e.Name).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    rows.Add(i);
                }
                if (rows.Count == 0) continue;
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                foreach (var i in rows) row(bank.Events[i], events.GetArrayElementAtIndex(i));
            }
        }

        private void row(SoundEvent e, SerializedProperty p)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var open = this.open.Contains(e.Name);
                var color = GUI.color;
                if (!e.Filled) GUI.color = new Color(1f, 0.6f, 0.5f);
                if (GUILayout.Button(open ? "▼" : "▶", EditorStyles.label, GUILayout.Width(14))) { if (open) this.open.Remove(e.Name); else this.open.Add(e.Name); }
                EditorGUILayout.LabelField(new GUIContent(e.Name, describe(e.Name)), EditorStyles.boldLabel, GUILayout.Width(170));
                GUI.color = color;
                EditorGUILayout.LabelField(e.Filled ? describe(e.Name) : "EMPTY (silent) · " + describe(e.Name), EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(!e.Filled))
                    if (GUILayout.Button("▶ Play", GUILayout.Width(56))) preview(e.Pick(), e);
            }
            if (!this.open.Contains(e.Name)) return;
            EditorGUI.indentLevel++;
            for (int i = 0; i < e.Clips.Count; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.ObjectField($"File {i + 1}", e.Clips[i], typeof(AudioClip), false);
                    if (GUILayout.Button("Show", GUILayout.Width(50))) ping(e.Clips[i]);
                    if (GUILayout.Button("▶", GUILayout.Width(26))) preview(e.Clips[i], e);
                }
            if (e.Clips.Count == 0)
                EditorGUILayout.LabelField($"No file. Add Assets/Audio/…/{e.Name}.wav (or {e.Name}_01.wav, _02 … for variations), then Refresh Sound Bank.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.PropertyField(p.FindPropertyRelative("Volume"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("Pitch"), new GUIContent("Pitch (random min–max)"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("Spatial"), new GUIContent("2D (0) … 3D (1)"));
            if (e.Spatial > 0f)
            {
                EditorGUILayout.PropertyField(p.FindPropertyRelative("MinDistance"));
                EditorGUILayout.PropertyField(p.FindPropertyRelative("MaxDistance"));
            }
            EditorGUILayout.PropertyField(p.FindPropertyRelative("Loop"));
            var group = p.FindPropertyRelative("Group");
            var groups = new[] { "Music", "Ambience", "SFX", "Voice", "UI" };
            var index = Mathf.Max(0, Array.IndexOf(groups, group.stringValue));
            group.stringValue = groups[EditorGUILayout.Popup("Mixer group", index, groups)];
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        private static string describe(string name) => Where.TryGetValue(name, out var d) ? d : "";

        #endregion

        #region Mix

        private void mix()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(VantageMixerBuilder.Path);
            EditorGUILayout.LabelField("Mixer", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(mixer, typeof(AudioMixer), false);
                if (mixer == null && GUILayout.Button("Build mixer", GUILayout.Width(110))) VantageMixerBuilder.BuildMenu();
                if (mixer != null && GUILayout.Button("Open Audio Mixer", GUILayout.Width(130)))
                {
                    Selection.activeObject = mixer;
                    EditorApplication.ExecuteMenuItem("Window/Audio/Audio Mixer");
                }
            }
            EditorGUILayout.LabelField("Groups: Music, Ambience, SFX, Voice under their \"… Volume\" buses (the menu sliders), UI, Reverb. " +
                                       "Snapshots Explore / Combat / Cinematic move the group faders; the sliders move the buses.", EditorStyles.wordWrappedMiniLabel);

            var audio = FindAnyObjectByType<VantageAudio>();
            if (audio == null)
            {
                EditorGUILayout.HelpBox("Open SampleScene to edit the zones, music and guide (they live on its VANTAGE Audio object).", MessageType.Info);
                return;
            }
            foreach (var component in new MonoBehaviour[] { audio, audio.GetComponent<VantageAudioZones>(), audio.GetComponent<VantageMusic>(), audio.GetComponent<VantageGoalSound>() })
            {
                if (component == null) continue;
                EditorGUILayout.Space(8);
                EditorGUILayout.InspectorTitlebar(true, component);
                if (!editors.TryGetValue(component, out var editor) || editor == null) editors[component] = editor = Editor.CreateEditor(component);
                editor.OnInspectorGUI();
            }
        }

        #endregion

        #region Preview (the editor's own clip preview, by reflection)

        // Preview through a hidden source at the event's own volume, pitch (middle of its range) and mixer group
        // (2026-11-25: the editor's clip preview played every file at full volume, so a Volume change was never heard).
        private static AudioSource previewSource;
        private static SoundEvent previewing;

        private static void preview(AudioClip clip, SoundEvent e)
        {
            if (clip == null) return;
            stopPreview();
            if (previewSource == null)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags("Sound Board Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
                previewSource = go.GetComponent<AudioSource>();
                previewSource.playOnAwake = false;
                previewSource.spatialBlend = 0f;
            }
            previewing = e;
            previewSource.clip = clip;
            previewSource.loop = e.Loop;
            previewSource.volume = e.Volume;
            previewSource.pitch = (e.Pitch.x + e.Pitch.y) * 0.5f;
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(VantageMixerBuilder.Path);
            var groups = mixer != null ? mixer.FindMatchingGroups(e.Group) : null;
            previewSource.outputAudioMixerGroup = groups != null && groups.Length > 0 ? groups[0] : null;
            previewSource.Play();
        }

        private static void stopPreview()
        {
            if (previewSource != null) previewSource.Stop();
            previewing = null;
        }

        /// <summary>A Volume moved while its preview plays: heard at once.</summary>
        private static void followPreview()
        {
            if (previewSource != null && previewing != null && previewSource.isPlaying) previewSource.volume = previewing.Volume;
        }

        private static void ping(UnityEngine.Object o)
        {
            if (o == null) return;
            Selection.activeObject = o;
            EditorGUIUtility.PingObject(o);
        }

        #endregion
    }
}
