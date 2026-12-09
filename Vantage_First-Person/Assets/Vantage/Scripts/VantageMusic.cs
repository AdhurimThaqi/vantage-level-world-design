using System.Collections;
using System.Collections.Generic;
using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The adaptive music. MUS_Explore (the drone) and MUS_Combat (percussion) start on the same DSP time and loop
    /// together forever (so they need the same tempo, key and length); the combat layer fades in while anything
    /// fights the player (a soldier with the player as its threat, a drone, turret or robot engaging, the alarm, the
    /// boss alive) and out CombatHold seconds after the last of it. Stingers mark the pacing curve: STG_Lockdown when
    /// the alarm springs, STG_Cleared after the silence that follows a level clear, STG_Extraction when the boss dies; the layers dip under them.
    /// After the extraction stinger the drone fades out for good: the end screen is silent. Cutscenes (title screen,
    /// intro, extraction) use the Cinematic snapshot with the combat layer down.
    /// The intro has its own track (MUS_Intro): it starts with the flyover (crossfading with the title's MUS_Menu)
    /// and plays to its own end after the hand-back, so it rings out into the level's ambience; MUS_Explore waits
    /// under it and fades in once it is over. A fight cuts it short (IntroFightFade) and the layers take over; a
    /// long track is faded IntroTail seconds after the hand-back.
    /// The boss has its own track (MUS_BossFight, looped) from the end of its reveal until it dies; the layers are
    /// silent under it. Its death fades it and starts MUS_End, which plays through the extraction and the end screen.
    /// </summary>
    public class VantageMusic : MonoBehaviour
    {
        public float CombatFade = 2.5f;
        [Tooltip("Seconds without any fighting before the combat layer goes.")]
        public float CombatHold = 6f;
        [Tooltip("dB the layers dip under a stinger.")]
        public float StingerDip = -8f;
        public float SnapshotBlend = 1.5f;
        public float EndingFade = 4f;
        [Tooltip("Fade-out of the intro track (MUS_Intro) when a fight starts before it has ended, in seconds.")]
        public float IntroFightFade = 3f;
        [Tooltip("Fade-in of MUS_Explore after the intro track, in seconds.")]
        public float ExploreFadeIn = 4f;
        [Tooltip("Seconds of the intro track kept after the player has control, then it fades over IntroTailFade.")]
        public float IntroTail = 0f;
        public float IntroTailFade = 2f;
        [Tooltip("Fade-out of the boss track (MUS_BossFight) when the boss dies, in seconds.")]
        public float BossMusicFade = 2f;

        public bool Combat => Time.time - lastFight < CombatHold && !Ended;
        public bool Ended { get; private set; }
        /// <summary>The intro track is playing (or paused with the game).</summary>
        public bool IntroMusicPlaying => intro != null;
        /// <summary>The boss track is playing.</summary>
        public bool BossMusicPlaying => boss != null;

        private AudioSource explore, combat, intro, boss;
        private bool introStarted, bossStarted;
        private float introHandback = -1f;
        private float exploreIn = 1f;
        private float combatMix, dipUntil, lastFight = -100f, nextCheck, endedAt;
        private bool cinematic;
        private readonly Dictionary<GameObject, (CharacterMotor motor, FighterBrain brain, IVantageEnemy machine)> parts =
            new Dictionary<GameObject, (CharacterMotor, FighterBrain, IVantageEnemy)>();

        private void OnEnable()
        {
            VantageEvents.AlarmRaised += onAlarm;
            VantageEvents.CinematicStarted += onCinematicStarted;
            VantageEvents.CinematicEnded += onCinematicEnded;
        }

        private void OnDisable()
        {
            VantageEvents.AlarmRaised -= onAlarm;
            VantageEvents.CinematicStarted -= onCinematicStarted;
            VantageEvents.CinematicEnded -= onCinematicEnded;
            var levels = VantageTowerLevels.Instance;
            if (levels != null) { levels.LevelCleared -= onCleared; levels.BossDefeated -= onBoss; }
        }

        private IEnumerator Start()
        {
            var levels = VantageTowerLevels.Instance;
            if (levels != null) { levels.LevelCleared += onCleared; levels.BossDefeated += onBoss; }
            // The title screen has its own music (MUS_Menu): the layers start after Play. The menu shows a frame after
            // the load; if it hasn't within 30 frames, don't wait for it (frames: the first one after a load is long).
            var menu = VantageMainMenu.Instance;
            for (int frame = 0; menu != null && (menu.Showing || (menu.Holding && frame < 30)); frame++) yield return null;
            explore = VantageAudio.PlayLoop(VantageSounds.MusExplore, null);
            combat = VantageAudio.PlayLoop(VantageSounds.MusCombat, null);
            // Restart both on one DSP time, so the layers stay sample-locked for the whole game.
            var at = AudioSettings.dspTime + 0.2;
            if (explore != null) { explore.Stop(); explore.PlayScheduled(at); }
            if (combat != null) { combat.Stop(); combat.PlayScheduled(at); combat.volume = 0f; }
            cinematic = VantageCinematic.Active;
            VantageAudio.SetSnapshot(cinematic ? "Cinematic" : "Explore", 0f);
        }

        private void Update()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.25f;
                if (!cinematic && !Ended && fighting()) lastFight = Time.time;
            }
            introMusic();
            bossMusic();
            exploreIn = Mathf.MoveTowards(exploreIn, intro != null || boss != null ? 0f : 1f, Time.deltaTime / Mathf.Max(0.01f, ExploreFadeIn));
            var target = Combat && !cinematic && boss == null ? 1f : 0f;
            combatMix = Mathf.MoveTowards(combatMix, target, Time.deltaTime / Mathf.Max(0.01f, CombatFade));
            var dip = Time.time < dipUntil ? Mathf.Pow(10f, StingerDip / 20f) : 1f;
            // Each layer at its own Sound Board volume, read live (2026-11-25: they were copied once at the start, so a
            // change while playing never reached them).
            if (combat != null) combat.volume = VantageAudio.EventVolume(VantageSounds.MusCombat) * combatMix * dip;
            if (explore != null)
            {
                var ending = Ended ? Mathf.Clamp01(1f - (Time.time - endedAt) / Mathf.Max(0.01f, EndingFade)) : 1f;
                explore.volume = VantageAudio.EventVolume(VantageSounds.MusExplore) * dip * ending * exploreIn;
            }
        }

        /// <summary>
        /// Starts MUS_Intro when the intro starts (once per load), and lets it go when it has played out (not while
        /// the game is paused: a paused source isn't playing either) or fades it when a fight starts.
        /// </summary>
        private void introMusic()
        {
            var intro = VantageIntro.Instance;
            if (!introStarted && intro != null && intro.Playing)
            {
                introStarted = true;
                this.intro = VantageAudio.PlayLoop(VantageSounds.MusIntro, null);
                if (this.intro != null) { this.intro.loop = false; exploreIn = 0f; }
            }
            if (this.intro == null) return;
            if (introHandback < 0f && intro != null && !intro.Playing) introHandback = Time.time;
            if (Combat || Ended) { VantageAudio.Stop(this.intro, IntroFightFade); this.intro = null; }
            else if (introHandback >= 0f && Time.time - introHandback >= IntroTail) { VantageAudio.Stop(this.intro, IntroTailFade); this.intro = null; }
            else if (!this.intro.isPlaying && !AudioListener.pause) { VantageAudio.Stop(this.intro); this.intro = null; }
        }

        /// <summary>MUS_BossFight once the boss is there and no cutscene has the camera (after its reveal).</summary>
        private void bossMusic()
        {
            if (bossStarted || cinematic || Ended) return;
            var levels = VantageTowerLevels.Instance;
            if (levels == null || !levels.BossSpawned || levels.BossDead) return;
            bossStarted = true;
            if (intro != null) { VantageAudio.Stop(intro, IntroFightFade); intro = null; }
            boss = VantageAudio.PlayLoop(VantageSounds.MusBossFight, null);
        }

        /// <summary>Anything fighting the player right now (cached components; four times a second).</summary>
        private bool fighting()
        {
            var levels = VantageTowerLevels.Instance;
            if (levels == null) return false;
            if (VantageAlarm.Instance != null && VantageAlarm.Instance.Active) return true;
            if (levels.BossSpawned && !levels.BossDead) return true;
            var player = VantageEvents.ActivePlayer();
            if (player == null) return false;
            var enemies = levels.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                if (!parts.TryGetValue(e, out var p))
                    parts[e] = p = (e.GetComponent<CharacterMotor>(), e.GetComponent<FighterBrain>(), e.GetComponent<IVantageEnemy>());
                if (p.brain != null && p.motor != null && p.motor.IsAlive && p.brain.Threat == player) return true;
                if (p.machine != null && p.machine.Engaging) return true;
            }
            return false;
        }

        /// <summary>A stinger from outside (the boss reveal's fight start): plays it and dips the layers under it.</summary>
        public void Stinger(string name) => stinger(name);

        private void stinger(string name)
        {
            var source = VantageAudio.Play2D(name);
            if (source != null && source.clip != null) dipUntil = Time.time + source.clip.length / Mathf.Max(0.01f, source.pitch);
        }

        private void onAlarm(string source) => stinger(VantageSounds.StgLockdown);
        private void onCleared(int level) => StartCoroutine(cleared(level));

        /// <summary>
        /// A cleared level (2026-12-02, the professor: a moment of silence so the mood changes; 2026-12-07, the user: the
        /// music returns with the player moving on). Music and ambience fade out, Tuning.ClearSilence of silence, the
        /// ambience comes back; the music stays away (the character's line is heard over the room) until the player
        /// is on the second flight up to the next floor (2026-12-09, the user: the music between levels 1 and 2 came
        /// at a random moment; it waited for "near the stairs" or 30 s): ClearClimbFraction of the way from the cleared
        /// floor to the next one. Then the stinger, and the music comes back. Effects and the voice stay.
        /// </summary>
        private IEnumerator cleared(int level)
        {
            var tuning = VantageAudio.Tuning;
            var climbTo = climbHeight(level);
            for (float t = 0f; t < tuning.ClearSilenceFade; t += Time.deltaTime)
            {
                var k = t / tuning.ClearSilenceFade;
                VantageAudio.SetHush(k, k);
                yield return null;
            }
            VantageAudio.SetHush(1f, 1f);
            yield return new WaitForSeconds(tuning.ClearSilence);
            for (float t = 0f; t < tuning.ClearReturn; t += Time.deltaTime)
            {
                var k = 1f - t / tuning.ClearReturn;
                VantageAudio.SetHush(1f, k * k);
                yield return null;
            }
            VantageAudio.SetHush(1f, 0f);
            while (!Ended && !climbed(climbTo)) yield return null;
            if (!Ended) stinger(VantageSounds.StgCleared);
            for (float t = 0f; t < tuning.ClearReturn; t += Time.deltaTime)
            {
                var k = 1f - t / tuning.ClearReturn;
                VantageAudio.SetHush(k * k, 0f);
                yield return null;
            }
            VantageAudio.SetHush(0f, 0f);
        }

        /// <summary>The height the player passes on the second flight up from a cleared level (the floors' FloorY).</summary>
        private static float climbHeight(int level)
        {
            var levels = VantageTowerLevels.Instance;
            var player = VantageEvents.ActivePlayer();
            var from = player != null ? player.transform.position.y : 0f;
            if (levels == null || level < 0 || level + 1 >= levels.Levels.Count) return from + 2.5f;
            var a = levels.Levels[level].FloorY; var b = levels.Levels[level + 1].FloorY;
            return a + (b - a) * VantageAudio.Tuning.ClearClimbFraction;
        }

        private static bool climbed(float height)
        {
            var player = VantageEvents.ActivePlayer();
            return player != null && player.transform.position.y > height;
        }

        private void onBoss()
        {
            VantageAudio.Stop(boss, BossMusicFade);
            boss = null;
            var end = VantageAudio.PlayLoop(VantageSounds.MusEnd, null);
            if (end != null) end.loop = false;
            stinger(VantageSounds.StgExtraction);
            Ended = true;
            endedAt = Time.time;
        }

        private void onCinematicStarted()
        {
            cinematic = true;
            VantageAudio.SetSnapshot("Cinematic", SnapshotBlend);
        }

        private void onCinematicEnded()
        {
            cinematic = false;
            VantageAudio.SetSnapshot(Combat ? "Combat" : "Explore", SnapshotBlend);
        }

        private void LateUpdate()
        {
            // The Combat snapshot follows the combat state (ambience ducked while fighting).
            var combatSnapshot = Combat && !cinematic;
            if (combatSnapshot == this.combatSnapshot) return;
            this.combatSnapshot = combatSnapshot;
            if (!cinematic) VantageAudio.SetSnapshot(combatSnapshot ? "Combat" : "Explore", SnapshotBlend);
        }

        private bool combatSnapshot;
    }
}
