using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The player character's voice (2026-11-30, the user's ElevenLabs recordings VO_Guide_*): he says what he sees, each
    /// line once per run, on the moment it is about. Several recordings speak of two moments ("the area is clear …
    /// more soldiers"), so a line is a part of a recording (From, To) and each part has its own moment; the recordings
    /// are not cut. One voice of its own, dry (no reverb) and in front: brought to the speech loudness (Tuning.VoiceLoudness, raised at most to 1 dB under its peak)
    /// while music, effects and ambience dip under it (Tuning.VoiceDip*). Subtitles follow the words.
    /// Added to the player by VantagePlayerHUD.
    /// </summary>
    public class VantageVoice : MonoBehaviour
    {
        /// <summary>A part of a recording and its subtitles (seconds into the recording, text).</summary>
        public sealed class Line
        {
            public readonly string Id, Event;
            public readonly float From, To;
            public readonly (float at, string text)[] Captions;

            /// <summary>'to' 0 = to the recording's end.</summary>
            public Line(string id, string sound, float from, float to, params (float, string)[] captions)
            {
                Id = id;
                Event = sound;
                From = from;
                To = to;
                Captions = captions;
            }
        }

        public static readonly Line
            Start1 = new Line("start", VantageSounds.VoStart, 0f, 0f,
                (0f, "Hmmm, so how do I walk?"), (2.7f, "Maybe I should try W A S D to walk around and hold SHIFT to sprint."), (7.3f, "What about jumping? I will try SPACE."),
                (10f, "The gun? Maybe I need to kill these soldiers and clear the level area."), (14f, "I need to make sure everything is cleared successfully in order to go to the next floor!")),
            FirstClear = new Line("first clear", VantageSounds.VoLevel2, 0f, 8.3f,
                (0.9f, "Ok, the area is clear now."), (3.3f, "The door on my left should be open, and I should probably go to the next floor and see what's there...")),
            SecondFloor = new Line("second floor", VantageSounds.VoLevel2, 8.3f, 0f,
                (8.9f, "Ok, more soldiers and... I guess, drones?")),
            Rifle = new Line("rifle", VantageSounds.VoRifle, 0f, 5.28f,
                (0f, "Ohh, a rifle. I probably need to use this because it should be a more powerful gun.")),
            SecondWave = new Line("second wave", VantageSounds.VoRifle, 5.28f, 0f,
                (5.5f, "Oh my God, more soldiers and drones. I need to kill them.")),
            SecondClear = new Line("second clear", VantageSounds.VoKey, 0f, 3.85f,
                (0f, "What a relief! Finally killed everyone.")),
            KeyRoom = new Line("key room", VantageSounds.VoKey, 3.85f, 8.5f,
                (4.2f, "Ok, this is a new room... I probably need this key to open the gate.")),
            Coin = new Line("coin", VantageSounds.VoKey, 8.5f, 0f,
                (8.8f, "And wow, a coin! Don't mind if I do!")),
            GoUp = new Line("go up", VantageSounds.VoLevel3, 0f, 3.15f,
                (0f, "Ok, now I guess I need to go upstairs...")),
            ThirdFloor = new Line("third floor", VantageSounds.VoLevel3, 3.15f, 0f,
                (3.6f, "...and of course, more soldiers around."), (6f, "I should clear this area too... we are almost there!")),
            Grenades = new Line("grenades", VantageSounds.VoGrenades, 0f, 4.02f,
                (0f, "Is that grenades? Ohh boy, time to get louder!")),
            Robot = new Line("robot", VantageSounds.VoGrenades, 4.02f, 0f,
                (4.4f, "And I can see more soldiers around... and WHAT THE HELL IS THAT? A ROBOT?!"), (9.3f, "How am I supposed to kill that? With what?"),
                (13f, "Maybe the rifle will do more damage. I can try some grenades too?")),
            ThirdClear = new Line("third clear", VantageSounds.VoHelipad, 0f, 8.09f,
                (0.8f, "Ok, everything cleared out... I'm insane."), (5.8f, "The last thing left now: the helipad.")),
            Pad = new Line("pad", VantageSounds.VoHelipad, 8.09f, 0f,
                (8.4f, "I can see more soldiers, and probably this is where the helicopter will come and rescue me?")),
            Mech = new Line("mech", VantageSounds.VoMech, 0f, 0f,
                (0f, "WHA... WHA... WHA... WHAT IS GOING ON?!"), (3.3f, "NO! NO! NO! THIS IS A MECH! OMG! HOW?! WHAT?!"),
                (8.8f, "Helicopter, please distract this monster! I will try to end this creature!")),
            End = new Line("end", VantageSounds.VoEnd, 0f, 0f,
                (0f, "Commander: Hello soldier, good work on cleaning the entire building!"), (4.4f, "Commander: It's time to move on. Hop on!"),
                (6.7f, "Thank you, commander. Glad I could help."));

        /// <summary>The recordings' measured loudness (LUFS, ffmpeg ebur128; the new recordings of 2026-12-07); measure again when one is replaced.</summary>
        private static readonly Dictionary<string, float> Loudness = new Dictionary<string, float>
        {
            { VantageSounds.VoStart, -20.1f }, { VantageSounds.VoLevel2, -21.7f }, { VantageSounds.VoRifle, -19.5f },
            { VantageSounds.VoKey, -19.4f }, { VantageSounds.VoLevel3, -19.8f }, { VantageSounds.VoGrenades, -18.8f },
            { VantageSounds.VoHelipad, -21.6f }, { VantageSounds.VoMech, -16.8f }, { VantageSounds.VoEnd, -18.5f },
        };

        /// <summary>The recordings' true peaks (dBFS, ffmpeg ebur128, 2026-12-07): a line is raised at most to 1 dB under full scale.</summary>
        private static readonly Dictionary<string, float> Peak = new Dictionary<string, float>
        {
            { VantageSounds.VoStart, -2.1f }, { VantageSounds.VoLevel2, -2.5f }, { VantageSounds.VoRifle, -2.1f },
            { VantageSounds.VoKey, -1.8f }, { VantageSounds.VoLevel3, -1.1f }, { VantageSounds.VoGrenades, -1.8f },
            { VantageSounds.VoHelipad, -2.1f }, { VantageSounds.VoMech, -0.8f }, { VantageSounds.VoEnd, -1.9f },
        };
        private const float Headroom = -1f;

        [Tooltip("The lines of a cleared level wait this long: through the silence after a clear (Tuning.ClearSilence), with the stinger.")]
        public float AfterClear = 3f;
        [Tooltip("The commander's radio call starts this long after the boss's death (he says 'hop on' as the helicopter lands).")]
        public float EndDelay = 1f;
        [Tooltip("A line that couldn't start within this time (another one was playing) is left out.")]
        public float Patience = 9f;
        public float GrenadesWithin = 5f, KeyWithin = 5f, RobotWithin = 40f;
        public float PollInterval = 0.2f;
        public string RifleName = "Rifle", KeyName = "Key";

        public static VantageVoice Instance { get; private set; }
        /// <summary>A line is being said (or is about to be).</summary>
        public bool Speaking => current != null || queue.Count > 0;

        private struct Waiting
        {
            public Line Line;
            public float At, Until;
            public bool OverCutscene;
        }

        private readonly List<Waiting> queue = new List<Waiting>();
        private Line current;
        private float startedAt, lineLength, duck, nextPoll, effects = 1f;
        private int caption;
        private AudioSource source;
        private VantageVoiceGain gain;
        private RectTransform canvas;
        private TMP_Text subtitle;
        private CoverShooter.CharacterHealth health;
        private VantageTowerLevels levels;
        private VantageKeyItem key;
        private bool wavePending;

        #region Life cycle

        private void Awake()
        {
            Instance = this;
            var go = new GameObject("VANTAGE Voice");
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            gain = go.AddComponent<VantageVoiceGain>();
            // Its own canvas: the HUD is hidden in the boss reveal and the extraction, the lines there have subtitles too.
            canvas = VantageUI.Canvas("VANTAGE Subtitles", 61);
            subtitle = VantageUI.Text(canvas, "Subtitle", 30, TextAlignmentOptions.Center, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(1100, 84));
            subtitle.textWrappingMode = TextWrappingModes.Normal;
            subtitle.text = "";
        }

        private void Start()
        {
            health = GetComponent<CoverShooter.CharacterHealth>();
            key = FindAnyObjectByType<VantageKeyItem>();
            // The voice sits outside the reverb and the dipped groups (the UI group); the Effects setting still lowers it.
            source.outputAudioMixerGroup = VantageAudio.Group("UI");
        }

        private void OnEnable()
        {
            VantageEvents.WeaponPickedUp += onWeapon;
            VantageEvents.ItemPickedUp += onItem;
            VantageEvents.CoinCollected += onCoin;
            VantageEvents.BossSpawned += onBoss;
        }

        private void OnDisable()
        {
            VantageEvents.WeaponPickedUp -= onWeapon;
            VantageEvents.ItemPickedUp -= onItem;
            VantageEvents.CoinCollected -= onCoin;
            VantageEvents.BossSpawned -= onBoss;
            if (levels != null)
            {
                levels.LevelCleared -= onCleared;
                levels.BossDefeated -= onBossDead;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            VantageAudio.DipForVoice(0f);
            if (source != null) Destroy(source.gameObject);
            if (canvas != null) Destroy(canvas.gameObject);
        }

        #endregion

        #region Moments

        private void onWeapon(string weapon)
        {
            if (weapon == RifleName) Say(Rifle);
        }

        private void onItem(string item)
        {
            if (item == KeyName) Say(KeyRoom);   // taken in the middle of the fight: he still says what it is for
        }

        private void onCoin(int collected, int total)
        {
            if (levels != null && levels.LevelAt(transform.position) == 1) Say(Coin);
        }

        private void onBoss() => Say(Mech, 0f, true);
        private void onBossDead() => Say(End, EndDelay, true);

        private void onCleared(int level)
        {
            if (level == 0) Say(FirstClear, AfterClear);
            else if (level == 1)
            {
                Say(SecondClear, AfterClear);
                Say(GoUp, AfterClear);
            }
            else if (level == 2) Say(ThirdClear, AfterClear);
        }

        /// <summary>The moments without an event: where the player is and what he sees.</summary>
        private void poll()
        {
            if (levels == null)
            {
                levels = VantageTowerLevels.Instance;
                if (levels == null) return;
                levels.LevelCleared += onCleared;
                levels.BossDefeated += onBossDead;
                wavePending = levels.SecondWavePending;
            }
            var intro = VantageIntro.Instance;
            if (levels.Current < 0 || VantageCinematic.Active || menuShowing || (intro != null && intro.Playing)) return;

            var position = transform.position;
            var floor = levels.LevelAt(position);
            if (levels.Current == 0 && VantageRun.IntroPlayed && floor < 0) Say(Start1);

            var pending = levels.SecondWavePending;
            if (wavePending && !pending && levels.Current == 1) Say(SecondWave);
            wavePending = pending;

            if (levels.Current == 1 && floor == 1)
            {
                Say(SecondFloor);
                var clear = !pending && levels.Remaining == 0;
                if (clear) Say(SecondClear, AfterClear);
                if (clear && key != null && key.gameObject.activeInHierarchy && !VantageInventory.Has(KeyName) && near(key.transform.position, KeyWithin)) Say(KeyRoom);
            }
            else if (levels.Current == 2 && floor == 2)
            {
                Say(ThirdFloor);
                if (!VantageRun.Voiced.Contains(Grenades.Id))
                {
                    var crate = VantageGrenadeCrate.Nearest(position);
                    if (crate != null && near(crate.transform.position, GrenadesWithin) && sees(crate.transform.position + Vector3.up * 0.4f)) Say(Grenades);
                }
                if (!VantageRun.Voiced.Contains(Robot.Id))
                    foreach (var robot in VantageHeavyRobot.All)
                        if (robot != null && !robot.IsBoss && !robot.IsDead && near(robot.transform.position, RobotWithin) && sees(robot.transform.position + Vector3.up * 1.6f, robot.transform)) Say(Robot);
            }
            else if (levels.Current == 3 && floor == 3 && !levels.BossSpawned) Say(Pad);
        }

        private bool near(Vector3 point, float within) => (point - transform.position).sqrMagnitude < within * within;

        /// <summary>Nothing solid between the player's eyes and the point (the target itself doesn't count).</summary>
        private bool sees(Vector3 point, Transform target = null)
        {
            var eye = transform.position + Vector3.up * levels.SoldierEyeHeight;
            return !Physics.Linecast(eye, point, out var hit, VantagePhysics.Sight, QueryTriggerInteraction.Ignore)
                   || (target != null && hit.transform.IsChildOf(target));
        }

        private static bool menuShowing => VantageMainMenu.Instance != null && (VantageMainMenu.Instance.Showing || VantageMainMenu.Instance.Holding);

        #endregion

        #region Speaking

        /// <summary>Says a line (once per run) after 'delay', when the line before it is over; never over a cutscene unless it belongs to it.</summary>
        public void Say(Line line, float delay = 0f, bool overCutscene = false)
        {
            if (!VantageRun.Voiced.Add(line.Id)) return;
            // A cutscene's line doesn't wait for the one being said.
            if (overCutscene)
            {
                queue.Clear();
                if (current != null) stop();
            }
            queue.Add(new Waiting { Line = line, At = Time.time + delay, Until = Time.time + delay + Patience, OverCutscene = overCutscene });
        }

        /// <summary>Whether a line has been said up to this time (seconds into the recording), or isn't playing (the tutorial follows the voice).</summary>
        public bool Past(Line line, float time) => current != line || source.time >= time;

        private void Update()
        {
            if (health != null && health.Health <= 0f)
            {
                // Dead: what he hadn't said (or barely begun) may come again after the restart.
                foreach (var w in queue) VantageRun.Voiced.Remove(w.Line.Id);
                queue.Clear();
                if (current != null && Time.time - startedAt < lineLength * 0.5f) VantageRun.Voiced.Remove(current.Id);
                if (current != null) stop();
            }
            else
            {
                if (Time.time >= nextPoll)
                {
                    nextPoll = Time.time + PollInterval;
                    poll();
                }
                if (current != null) speak();
                if (current == null) next();
            }

            // The rest of the mix goes down quickly and comes back slowly.
            var target = current != null ? 1f : 0f;
            if (duck != target)
            {
                duck = Mathf.MoveTowards(duck, target, Time.deltaTime / (target > duck ? 0.25f : 0.8f));
                VantageAudio.DipForVoice(duck);
            }
            var visible = !VantageMainMenu.GamePaused;
            if (canvas.gameObject.activeSelf != visible) canvas.gameObject.SetActive(visible);
        }

        private void next()
        {
            if (menuShowing) return;
            for (int i = 0; i < queue.Count; i++)
            {
                var w = queue[i];
                if (VantageCinematic.Active && !w.OverCutscene) continue;
                // Too late, or overtaken: the key line once the key has done its work.
                if (Time.time > w.Until || w.Line == KeyRoom && VantageTowerLevels.Instance != null && VantageTowerLevels.Instance.Current > 1) { queue.RemoveAt(i--); continue; }
                if (Time.time < w.At) continue;
                queue.RemoveAt(i);
                begin(w.Line);
                return;
            }
        }

        private void begin(Line line)
        {
            var clips = VantageAudio.Clips(line.Event);
            if (clips == null || clips.Length == 0) return;
            current = line;
            source.clip = clips[0];
            var end = line.To > 0f ? Mathf.Min(line.To, source.clip.length) : source.clip.length;
            lineLength = end - line.From;
            startedAt = Time.time;
            caption = -1;
            var measured = Loudness.TryGetValue(line.Event, out var l) ? l : VantageAudio.Tuning.VoiceLoudness;
            var raise = VantageAudio.Tuning.VoiceLoudness - measured;
            if (Peak.TryGetValue(line.Event, out var peak)) raise = Mathf.Min(raise, Headroom - peak);
            gain.Gain = Mathf.Pow(10f, raise / 20f);
            effects = VantageAudio.Setting(VantageAudio.EffectsKey);
            source.volume = VantageAudio.EventVolume(line.Event) * effects;
            source.Play();
            source.time = line.From;
        }

        private void speak()
        {
            var t = Time.time - startedAt;
            if (t >= lineLength) { stop(); return; }
            // The last moment fades, so a part that ends inside a recording doesn't click.
            source.volume = VantageAudio.EventVolume(current.Event) * effects * Mathf.Clamp01((lineLength - t) / 0.06f);
            var at = current.From + t;
            var show = caption;
            while (show + 1 < current.Captions.Length && at >= current.Captions[show + 1].at) show++;
            if (show == caption) return;
            caption = show;
            subtitle.text = current.Captions[show].text;
        }

        private void stop()
        {
            source.Stop();
            current = null;
            subtitle.text = "";
        }

        #endregion
    }
}
