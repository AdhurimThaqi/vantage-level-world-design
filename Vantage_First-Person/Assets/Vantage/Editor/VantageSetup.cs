using System.Linq;
using CoverShooter;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vantage.EditorTools
{
    /// <summary>
    /// Makes sure the layers Cover Shooter hard-codes (8-11, see CoverShooter.Layers) exist in this project.
    /// </summary>
    [InitializeOnLoad]
    public static class VantageLayers
    {
        public const int Character = 10;

        private static readonly (int index, string name)[] Required =
        {
            (8, "Cover"), (9, "Scope"), (10, "Character"), (11, "Zones")
        };

        static VantageLayers()
        {
            EditorApplication.delayCall += Ensure;
        }

        public static void Ensure()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
                return;

            var tagManager = new SerializedObject(assets[0]);
            var layers = tagManager.FindProperty("layers");
            var changed = false;

            foreach (var (index, name) in Required)
            {
                var layer = layers.GetArrayElementAtIndex(index);

                if (string.IsNullOrEmpty(layer.stringValue))
                {
                    layer.stringValue = name;
                    changed = true;
                }
                else if (layer.stringValue != name)
                    Debug.LogWarning($"[Vantage] Layer {index} is '{layer.stringValue}', but Cover Shooter uses it as '{name}'. Objects on it will be treated as {name}.");
            }

            if (changed)
            {
                tagManager.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                Debug.Log("[Vantage] Added Cover Shooter layers: 8 Cover, 9 Scope, 10 Character, 11 Zones.");
            }
        }
    }

    public static class VantageSetup
    {
        private const string Root = "Assets/ThirdPersonCoverShooter/";
        private const string Prefabs = Root + "Assets/Prefabs/";
        private const string Sounds = Root + "Sounds/";

        private const string PistolPrefab = Prefabs + "Pistol.prefab";
        private const string RiflePrefab = Prefabs + "Rifle.prefab";

        #region Level content

        /// <summary>After moving or adding props by hand: the NavMesh and the occlusion culling follow, nothing else changes.</summary>
        [MenuItem("Vantage/After Moving Things (NavMesh and Occlusion)", priority = 2)]
        public static void AfterMovingThings()
        {
            VantageTowerRepairs.Apply();
            BakeNavMesh();
            VantageEditorUtil.BakeOcclusion();
            VantageBakeCheck.Remember();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Vantage] NavMesh and occlusion culling baked for the layout as it is; scene saved.");
        }

        [MenuItem("Vantage/Bake NavMesh For Enemies", priority = 3)]
        public static void BakeNavMesh()
        {
            var surface = Object.FindFirstObjectByType<NavMeshSurface>();

            if (surface == null)
            {
                var go = new GameObject("NavMesh");
                Undo.RegisterCreatedObjectUndo(go, "Create NavMesh");
                surface = go.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.All;

                // Characters and trigger zones should not shape the walkable area.
                surface.layerMask = ~(Layers.Character | Layers.Zones | (1 << VantagePhysics.IgnoreRaycastLayer) | (1 << LayerMask.NameToLayer("UI")));
            }

            matchAgentRadius(surface.agentTypeID);

            // Carving obstacles (locked doors, the shutter, the stair gate and blocks) are baked in as unwalkable when
            // they are on, and stay holes after they switch off at runtime: a door unlocked in play had no NavMesh in
            // its opening, so level 3's rooms were separate islands. Bake without them; they carve at runtime.
            var obstacles = Object.FindObjectsByType<UnityEngine.AI.NavMeshObstacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                                  .Where(o => o.enabled).ToList();
            foreach (var o in obstacles) o.enabled = false;
            try { surface.BuildNavMesh(); }
            finally { foreach (var o in obstacles) o.enabled = true; }
            saveNavMeshAsset(surface);
            EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
            Debug.Log("[Vantage] NavMesh baked. Re-run this after changing the level layout.");
        }

        /// <summary>
        /// The NavMesh is baked for the characters' real width (the soldier's body capsule; the player's is the same),
        /// not Unity's default 0.5 m agent: with 0.5 a gap the characters walk through (the ~0.6 m between the L2 Office
        /// desks) was closed for the AI, so the Office's soldiers could never come out and hunters never get in.
        /// </summary>
        private static void matchAgentRadius(int agentTypeID)
        {
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>(VantageTower.SoldierPrefabPath);
            var capsule = soldier != null ? soldier.GetComponent<CapsuleCollider>() : null;
            if (capsule == null) return;
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").FirstOrDefault();
            if (settings == null) return;
            var so = new SerializedObject(settings);
            var list = so.FindProperty("m_Settings");
            for (int i = 0; i < list.arraySize; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("agentTypeID").intValue != agentTypeID) continue;
                var radius = entry.FindPropertyRelative("agentRadius");
                if (Mathf.Abs(radius.floatValue - capsule.radius) < 0.01f) return;
                Debug.Log($"[Vantage] NavMesh agent radius {radius.floatValue:F2} m -> {capsule.radius:F2} m (the soldier's body).");
                radius.floatValue = capsule.radius;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                return;
            }
        }

        /// <summary>
        /// Stores the baked NavMesh as an asset in a folder named after the scene, like the Bake button does.
        /// Left inside the scene, the binary-only NavMesh data forces the whole scene file to binary.
        /// </summary>
        private static void saveNavMeshAsset(NavMeshSurface surface)
        {
            var data = surface.navMeshData;
            var scenePath = surface.gameObject.scene.path;
            if (data == null || AssetDatabase.Contains(data) || string.IsNullOrEmpty(scenePath))
                return;

            var parent = System.IO.Path.GetDirectoryName(scenePath).Replace('\\', '/');
            var sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            var folder = parent + "/" + sceneName;
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(parent, sceneName);

            var assetPath = folder + "/NavMesh-" + surface.name + ".asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(data, assetPath);
            EditorUtility.SetDirty(surface);
        }

        [MenuItem("Vantage/Add Pistol Pickup At Scene View", priority = 20)]
        public static void AddPistolPickup() => AddPickupAt("Pistol", dropPoint() + Vector3.up);

        [MenuItem("Vantage/Add Rifle Pickup At Scene View", priority = 21)]
        public static void AddRiflePickup() => AddPickupAt("Rifle", dropPoint() + Vector3.up);

        public static GameObject AddPickupAt(string weaponName, Vector3 position, Transform parent = null, float spinSpeed = 45f)
        {
            var prefabPath = weaponName == "Pistol" ? PistolPrefab : RiflePrefab;
            var ammo = weaponName == "Pistol" ? 24 : 60;

            var pickup = new GameObject(weaponName + " Pickup");
            Undo.RegisterCreatedObjectUndo(pickup, "Add " + weaponName + " Pickup");
            if (parent != null)
                pickup.transform.SetParent(parent, false);
            pickup.transform.position = position;

            var component = pickup.AddComponent<WeaponPickup>();
            component.WeaponName = weaponName;
            component.ExtraAmmo = ammo;
            component.SpinSpeed = spinSpeed;
            component.PickupSound = load<AudioClip>(Sounds + "RELOAD_Rechamber_Leaver_Action_stereo.wav");

            var model = createViewmodel(prefabPath, weaponName + " Model", pickup.transform, Vector3.zero);
            if (model != null)
                model.SetActive(true);

            Selection.activeGameObject = pickup;
            return pickup;
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Instantiates a Cover Shooter gun prefab and strips everything but its meshes,
        /// so it can be used as a pickup visual.
        /// </summary>
        private static GameObject createViewmodel(string prefabPath, string name, Transform parent, Vector3 localPosition)
        {
            var prefab = load<GameObject>(prefabPath);
            if (prefab == null)
                return null;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = name;

            foreach (var particles in model.GetComponentsInChildren<ParticleSystem>(true))
                if (particles != null && particles.gameObject != model)
                    Object.DestroyImmediate(particles.gameObject);

            // Several passes because some components depend on others.
            for (int pass = 0; pass < 4; pass++)
                foreach (var component in model.GetComponentsInChildren<Component>(true))
                    if (component != null && !(component is Transform) && !(component is MeshFilter) && !(component is MeshRenderer) && !(component is SkinnedMeshRenderer))
                        Object.DestroyImmediate(component);

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = 0;

            model.transform.SetParent(parent, false);
            model.transform.localPosition = localPosition;
            model.transform.localRotation = Quaternion.identity;
            model.SetActive(false);

            Undo.RegisterCreatedObjectUndo(model, "Create " + name);
            return model;
        }

        private static Vector3 dropPoint()
        {
            var view = SceneView.lastActiveSceneView;
            var point = view != null ? view.pivot : Vector3.zero;

            if (Physics.Raycast(point + Vector3.up * 50f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;

            return point;
        }

        private static T load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                Debug.LogWarning("[Vantage] Missing asset: " + path);
            return asset;
        }

        #endregion
    }
}
