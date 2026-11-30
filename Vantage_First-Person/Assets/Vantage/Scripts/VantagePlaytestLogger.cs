using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Vantage
{
    /// <summary>
    /// Writes one report per play session for the documented playtests (concept doc: testing and feedback loops).
    /// Logs the enemy placement seed, time per space, deaths, kills, pickups, waves, back-tracking
    /// ("nothing is sealed behind the player" is a testable claim) and a position trail for heatmaps.
    /// F1 = show the playtest overlay. F8 = mark a moment (e.g. when the tester says something worth noting).
    /// Files: [project]/Playtests/ in the editor, persistentDataPath/Playtests in a build.
    /// </summary>
    public class VantagePlaytestLogger : MonoBehaviour
    {
        [Tooltip("Command tower root (the levels come from VantageTowerLevels).")]
        public Transform Tower;
        public float TrailInterval = 1f;
        [Tooltip("The one-line playtest overlay (seed, space, keys). Hidden by default; F1 toggles it.")]
        public bool ShowOverlay;

        private static readonly string[] Spaces = { "Military Base", "Level 1 (ground floor)", "Level 2 (armory)", "Level 3 (destroyed floor)", "Finale (helipad)" };
        private static readonly float[] Progress = { 0f, 1f, 2f, 3f, 4f };

        /// <summary>Name of the space the player is in, or null before the first update (shown by the minimap).</summary>

        private readonly StringBuilder events = new StringBuilder();
        private readonly StringBuilder trail = new StringBuilder("time,x,y,z,space\n");
        private readonly float[] timeIn = new float[Spaces.Length];
        private readonly int[] deathsIn = new int[Spaces.Length];
        private readonly Dictionary<string, int> kills = new Dictionary<string, int>();

        private int space = -1;
        private float bestProgress;
        private int backtracks;
        private int seed = -1;
        private bool completed;
        private float nextTrail;
        private string folder;
        private string stamp;
        private bool written;
        // Times are measured from this session's start (Time.time keeps running across the reload after a death).
        private float startTime;

        private void OnEnable()
        {
            VantageEvents.PlayerDied += onDied;
            VantageEvents.EnemyKilled += onKill;
            VantageEvents.WeaponPickedUp += onPickup;
            VantageEvents.LayoutGenerated += onSeed;
            VantageEvents.LevelCompleted += onComplete;
            VantageEvents.CoinCollected += onCoin;
            VantageEvents.AlarmRaised += onAlarm;
            VantageIntro.Finished += onIntro;
        }

        private void onIntro(bool skipped, float at) => log(skipped ? $"Intro skipped at {at:F1} s" : "Intro watched");

        private void onCoin(int collected, int total) => log($"Coin {collected}/{total}");
        private void onAlarm(string source) => log($"Alarm raised by the {source}");

        private void OnDisable()
        {
            VantageEvents.PlayerDied -= onDied;
            VantageEvents.EnemyKilled -= onKill;
            VantageEvents.WeaponPickedUp -= onPickup;
            VantageEvents.LayoutGenerated -= onSeed;
            VantageEvents.LevelCompleted -= onComplete;
            VantageEvents.CoinCollected -= onCoin;
            VantageEvents.AlarmRaised -= onAlarm;
            VantageIntro.Finished -= onIntro;
            write();
        }

        private void Start()
        {
            startTime = Time.time;
            stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            folder = Application.isEditor
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "Playtests")
                : Path.Combine(Application.persistentDataPath, "Playtests");
            log("Session started");
        }

        private void Update()
        {
            var player = VantageEvents.ActivePlayer();
            if (player != null)
            {
                var position = player.transform.position;
                var space = spaceOf(position);

                if (space != this.space)
                {
                    if (this.space >= 0)
                        log($"{Spaces[this.space]} -> {Spaces[space]}");

                    if (Progress[space] + 0.01f < bestProgress)
                    {
                        backtracks++;
                        log($"BACKTRACK to {Spaces[space]} (furthest so far: {furthest()})");
                    }

                    bestProgress = Mathf.Max(bestProgress, Progress[space]);
                    this.space = space;
                }

                timeIn[space] += Time.deltaTime;

                if (Time.time >= nextTrail)
                {
                    nextTrail = Time.time + TrailInterval;
                    trail.Append($"{Time.time - startTime:F1},{position.x:F2},{position.y:F2},{position.z:F2},{Spaces[space]}\n");
                }
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
                ShowOverlay = !ShowOverlay;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
                log($"MARK at {(player != null ? player.transform.position.ToString("F1") : "?")} in {(this.space >= 0 ? Spaces[this.space] : "?")}");
        }

        /// <summary>0 outside the tower, 1–4 for the tower's levels.</summary>
        private int spaceOf(Vector3 world)
        {
            var levels = VantageTowerLevels.Instance;
            var level = levels != null ? levels.LevelAt(world) : -1;
            return level >= 0 ? Mathf.Min(level + 1, Spaces.Length - 1) : 0;
        }

        private string furthest()
        {
            for (int i = Progress.Length - 1; i >= 0; i--)
                if (Progress[i] <= bestProgress)
                    return Spaces[i];
            return Spaces[0];
        }

        private void onDied(string cause, Vector3 position)
        {
            var space = spaceOf(position);
            deathsIn[space]++;
            log($"DEATH in {Spaces[space]} at {position:F1} ({cause})");
            write();
        }

        private void onKill(string enemy, Vector3 position)
        {
            kills[enemy] = kills.TryGetValue(enemy, out var n) ? n + 1 : 1;
            log($"Killed {enemy} in {Spaces[spaceOf(position)]}");
        }

        private void onPickup(string weapon) => log("Picked up " + weapon);
        private void onSeed(int seed) { this.seed = seed; log("Enemy placement seed " + seed); }

        private void onComplete()
        {
            completed = true;
            log("LEVEL COMPLETE");
            write();
        }

        private void log(string message)
        {
            events.Append($"[{Time.time - startTime,7:F1}s] {message}\n");
        }

        private void write()
        {
            if (string.IsNullOrEmpty(folder) || (written && !completed && events.Length == 0))
                return;

            try
            {
                Directory.CreateDirectory(folder);
                var report = new StringBuilder();
                report.Append("VANTAGE playtest  ").Append(stamp).Append('\n');
                report.Append("Enemy placement seed: ").Append(seed >= 0 ? seed.ToString() : "n/a").Append('\n');
                report.Append($"Session length: {Time.time - startTime:F0}s (run {VantageRun.Elapsed:F0}s, deaths {VantageRun.Deaths})  Completed: {(completed ? "yes" : "no")}   Furthest: {furthest()}   Backtracks: {backtracks}\n\n");

                report.Append("Time per space\n");
                for (int i = 0; i < Spaces.Length; i++)
                    report.Append($"  {Spaces[i],-14} {timeIn[i],6:F0}s   deaths {deathsIn[i]}\n");

                report.Append("\nKills\n");
                foreach (var kill in kills)
                    report.Append($"  {kill.Key,-14} {kill.Value}\n");

                report.Append("\nTester notes (fill in after the session)\n  Tester: \n  What they said: \n  What changes as a result: \n");
                report.Append("\nEvents\n").Append(events);

                File.WriteAllText(Path.Combine(folder, $"playtest_{stamp}.txt"), report.ToString());
                File.WriteAllText(Path.Combine(folder, $"playtest_{stamp}_trail.csv"), trail.ToString());
                written = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Vantage] Could not write playtest log: " + e.Message);
            }
        }

        private void OnGUI()
        {
            if (!ShowOverlay)
                return;

            var style = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            style.normal.textColor = new Color(1f, 1f, 1f, 0.75f);
            var space = this.space >= 0 ? Spaces[this.space] : "-";
            GUI.Label(new Rect(10, 6, 700, 20), $"PLAYTEST  seed {(seed >= 0 ? seed.ToString() : "-")}  |  {space}  |  F8 mark   F9 perf capture   F10 occlusion", style);
        }
    }
}
