using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vantage.EditorTools
{
    /// <summary>
    /// Notices that the tower's static objects were moved, added or removed since the NavMesh and the occlusion culling
    /// were baked (2026-12-01: after hand edits moved crates vanished at some camera angles and soldiers walked into them)
    /// and offers the bake, when Play is pressed and when a build starts. Remember() stores the baked layout.
    /// </summary>
    [InitializeOnLoad]
    public class VantageBakeCheck : IPreprocessBuildWithReport
    {
        private const string Path = "Assets/Vantage/World/BakedLayout.txt";
        private const string Question = "Things in the tower were moved since the last bake: objects can vanish at some angles and enemies walk into them.";

        public int callbackOrder => 0;

        static VantageBakeCheck()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode || Application.isBatchMode || !stale()) return;
                if (!EditorUtility.DisplayDialog("Bake needed", Question + " Bake now (a minute or two, then press Play again)?", "Bake", "Play anyway")) return;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += VantageSetup.AfterMovingThings;
            };
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (Application.isBatchMode || !stale()) return;
            if (!EditorUtility.DisplayDialog("Bake needed", Question + " Stop this build and bake (then build again)?", "Stop and bake", "Build anyway")) return;
            EditorApplication.delayCall += VantageSetup.AfterMovingThings;
            throw new BuildFailedException("Baking NavMesh and occlusion culling first. Build again when it is done.");
        }

        public static void Remember()
        {
            File.WriteAllText(Path, layout());
            AssetDatabase.ImportAsset(Path);
        }

        private static bool stale()
        {
            var now = layout();
            return now.Length > 0 && (!File.Exists(Path) || File.ReadAllText(Path).Trim() != now);
        }

        /// <summary>A hash of where the tower's static renderers are; empty without a tower in the open scene.</summary>
        private static string layout()
        {
            var tower = GameObject.Find("VANTAGE_Tower");
            if (tower == null) return "";
            var lines = tower.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => GameObjectUtility.GetStaticEditorFlags(r.gameObject) != 0)
                .Select(r =>
                {
                    var t = r.transform;
                    return $"{r.name} {r.gameObject.activeInHierarchy} {t.position:F2} {t.eulerAngles:F1} {t.lossyScale:F2}";
                })
                .OrderBy(s => s, System.StringComparer.Ordinal);
            var hash = 14695981039346656037UL;
            foreach (var b in Encoding.UTF8.GetBytes(string.Join("\n", lines)))
                hash = (hash ^ b) * 1099511628211UL;
            return VantageTowerRepairs.Version + " " + hash.ToString("x16");
        }
    }
}
