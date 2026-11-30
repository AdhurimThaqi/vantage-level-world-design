using System.Collections.Generic;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// One play-through, kept across the scene reload that follows a death: the level to restart at (checkpoint),
    /// the weapons and coins already collected, deaths and the start time (for the end screen).
    /// </summary>
    public static class VantageRun
    {
        public static bool Started { get; private set; }
        /// <summary>Index of the level the player restarts at after dying (VantageTowerLevels.Levels).</summary>
        public static int Checkpoint;
        public static readonly HashSet<string> Weapons = new HashSet<string>();
        public static readonly HashSet<string> Coins = new HashSet<string>();
        /// <summary>Sentries killed this run (VantageSentries doesn't spawn them again after a death).</summary>
        public static readonly HashSet<string> DeadSentries = new HashSet<string>();
        /// <summary>The character's lines already spoken and tutorial lessons already shown this run (VantageVoice, VantageTutorial).</summary>
        public static readonly HashSet<string> Voiced = new HashSet<string>(), Taught = new HashSet<string>();
        public static int Deaths;
        /// <summary>The title screen has been shown this play session (only once: not after a death or a new run).</summary>
        public static bool MenuShown;
        /// <summary>The intro has played this run (it doesn't replay after a death).</summary>
        public static bool IntroPlayed;
        public static float StartTime;
        /// <summary>Grenades the player carries (VantageGrenades); found in the level, kept after a death.</summary>
        public static int Grenades;
        /// <summary>The grenade hint has done its job (the first grenade was thrown this run).</summary>
        public static bool GrenadeTaught;

        public static float Elapsed => Time.realtimeSinceStartup - StartTime;

        /// <summary>Starts a run on the first load; does nothing on the reloads after a death.</summary>
        public static void Begin()
        {
            if (Started) return;
            Started = true;
            Checkpoint = 0;
            Weapons.Clear();
            Coins.Clear();
            DeadSentries.Clear();
            Voiced.Clear();
            Taught.Clear();
            IntroPlayed = false;
            Deaths = 0;
            Grenades = 0;
            GrenadeTaught = false;
            StartTime = Time.realtimeSinceStartup;
        }

        /// <summary>Forgets the run (new game from the end screen, or the autoplay bot).</summary>
        public static void Reset()
        {
            Started = false;
            Begin();
        }

        /// <summary>
        /// Ends the run and reloads into the title screen (the pause menu's and the end screen's Main menu): the
        /// next load starts a new run and shows the menu again.
        /// </summary>
        public static void ToTitle()
        {
            Started = false;
            MenuShown = false;
            ReloadLevel();
        }

        /// <summary>
        /// Reloads the level scene: after a death (the checkpoint takes it from there) and for a new run. In the
        /// editor through EditorSceneManager (works whether or not the scene is in Build Settings).
        /// </summary>
        public static void ReloadLevel()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        // Play mode can be entered without a domain reload: start every play session fresh.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void clearOnPlay()
        {
            Started = false;
            MenuShown = false;
            VantageEvents.ResetPrompt();
        }
    }
}
