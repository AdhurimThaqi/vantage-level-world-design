using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vantage.EditorTools
{
    /// <summary>
    /// Repairs of the tower model in the scene (2026-12-01, the user's playtest): pieces that float, and the way over the
    /// destroyed floor. Part of Vantage > After Moving Things, before the NavMesh bake. Works on copies of the model's
    /// meshes (Assets/Vantage/World/Tower/Repair_*.asset), always made from the model, so it can run again and again;
    /// what was moved, added or deleted by hand stays as it is.
    ///  - LVL3_Structure: the loose rebar (TX_MetalGreen) around the broken walls floats and goes.
    ///  - L3_PROP_Rubble: a floating stone, and the three that shut the way to the outer slab, go; a pile and
    ///    three slabs that hung above the floor lie on it.
    ///  - Rubble lying on the floor and lower than a step, and the lip across the breach, are no longer solid (the
    ///    character can't step up).
    ///  - Two alarm lamps and the maintenance sign hung in front of their walls: moved onto them.
    /// </summary>
    public static class VantageTowerRepairs
    {
        /// <summary>Part of the baked layout's stamp (VantageBakeCheck): a new version asks for the bake again.</summary>
        public const string Version = "r1";

        private const string Folder = "Assets/Vantage/World/Tower";
        private const float StoneHeight = 0.3f, BreachHeight = 0.36f, Weld = 0.008f;

        // Pieces by their middle in the Blender file's export (x, height, depth).
        private static readonly Vector3[] Stones =
        {
            new Vector3(-10.83f, 9.21f, 7.81f), new Vector3(-11.08f, 8.85f, 7.11f), new Vector3(-10.95f, 8.99f, 7.42f),   // the way to the outer slab
            new Vector3(-3.84f, 8.90f, 10.08f),   // floats
        };
        private static readonly (Vector3 at, Vector3 move)[] Lamps =
        {
            (new Vector3(12.4f, 12.1f, 5f), new Vector3(0.19f, 0f, 0f)),
            (new Vector3(-6f, 12.1f, -10.4f), new Vector3(0f, 0f, -0.18f)),
        };

        // A pile and three slabs hung 9 to 33 cm above the floor: down onto it, 3 cm in.
        private static readonly (Vector3 at, Vector3 move)[] Settle =
        {
            (new Vector3(1.90f, 9.29f, 9.87f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(2.25f, 9.06f, 10.08f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(1.63f, 9.18f, 10.03f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(2.10f, 9.01f, 10.18f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(1.93f, 9.19f, 9.64f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(1.33f, 9.01f, 10.36f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(2.04f, 9.20f, 9.97f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(1.11f, 8.99f, 9.96f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(2.05f, 8.94f, 10.55f), new Vector3(0f, -0.15f, 0f)),
            (new Vector3(-4.40f, 9.35f, 5.60f), new Vector3(0f, -0.34f, 0f)),
            (new Vector3(0.40f, 9.05f, 7.00f), new Vector3(0f, -0.20f, 0f)),
            (new Vector3(-5.60f, 9.50f, 8.60f), new Vector3(0f, -0.12f, 0f)),
        };

        public static void Apply()
        {
            var tower = VantageTower.FindTower();
            if (tower == null) return;
            var slab = VantageTower.Find(tower.transform, "LVL3_BrokenSlab_South");
            if (slab == null || !VantageTower.WorldBounds(slab, out var floorBounds)) { Debug.LogWarning("[Vantage] Tower repairs: no LVL3_BrokenSlab_South, nothing done."); return; }
            var floor = floorBounds.max.y;

            repair(tower, "LVL3_Structure", floor, 0f, dropMaterial: "TX_MetalGreen");
            repair(tower, "L3_PROP_Rubble", floor, StoneHeight, drop: Stones, moves: Settle);
            repair(tower, "L3_PROP_BreachRubble", floor, BreachHeight);
            repair(tower, "LVL3_BreachEdges", floor, BreachHeight, lip: true);
            repair(tower, "LVL3_AlarmBeacons", floor, 0f, moves: Lamps);
            toWall(tower, "SIGN_MAINTENANCE", "LVL1_Structure");
            AssetDatabase.SaveAssets();
        }

        private static void repair(GameObject tower, string name, float floor, float low, Vector3[] drop = null, string dropMaterial = null, bool lip = false, (Vector3 at, Vector3 move)[] moves = null)
        {
            var t = VantageTower.Find(tower.transform, name);
            var filter = t != null ? t.GetComponent<MeshFilter>() : null;
            var source = filter != null ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(filter) : null;
            if (source == null || source.sharedMesh == null) { Debug.LogWarning($"[Vantage] Tower repairs: {name} not found."); return; }
            var original = source.sharedMesh;
            var vertices = original.vertices;
            var piece = pieces(original, vertices, out var members);
            var toModel = source.transform.root.worldToLocalMatrix * source.transform.localToWorldMatrix;
            var toWorld = filter.transform.localToWorldMatrix;
            // The import mirrors x.
            var model = vertices.Select(v => { var p = toModel.MultiplyPoint3x4(v); p.x = -p.x; return p; }).ToArray();

            var dropped = new HashSet<int>();
            foreach (var at in drop ?? new Vector3[0])
            {
                var found = find(members, model, at);
                if (found < 0) Debug.LogWarning($"[Vantage] Tower repairs: {name}: no piece at {at}.");
                else dropped.Add(found);
            }

            var visible = Object.Instantiate(original);
            visible.name = "Repair_" + name;
            var materials = filter.GetComponent<Renderer>().sharedMaterials;
            var gone = 0;
            for (int s = 0; s < original.subMeshCount; s++)
            {
                var bad = dropMaterial != null && s < materials.Length && materials[s] != null && materials[s].name.StartsWith(dropMaterial);
                var keep = keepTriangles(original.GetTriangles(s), i => !bad && !dropped.Contains(piece[i]));
                gone += (int)original.GetIndexCount(s) / 3 - keep.Count / 3;
                visible.SetTriangles(keep, s, false);
            }
            var moved = 0;
            if (moves != null)
            {
                var shifted = visible.vertices;
                foreach (var (at, move) in moves)
                {
                    var found = find(members, model, at);
                    if (found < 0) { Debug.LogWarning($"[Vantage] Tower repairs: {name}: no piece at {at}."); continue; }
                    var local = toModel.inverse.MultiplyVector(new Vector3(-move.x, move.y, move.z));
                    foreach (var i in members[found]) shifted[i] += local;
                    moved++;
                }
                visible.vertices = shifted;
                visible.RecalculateBounds();
            }
            var shown = save(visible);
            filter.sharedMesh = shown;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

            var collider = t.GetComponent<MeshCollider>();
            var passable = 0;
            if (collider != null)
            {
                var height = vertices.Select(v => toWorld.MultiplyPoint3x4(v).y - floor).ToArray();
                var soft = new HashSet<int>();
                if (low > 0f && !lip)
                    foreach (var (root, list) in members.Select(m => (m.Key, m.Value)))
                        if (list.Min(i => height[i]) < 0.1f && list.Max(i => height[i]) <= low) soft.Add(root);
                passable = soft.Count;
                var solid = new List<int>();
                for (int s = 0; s < shown.subMeshCount; s++)
                {
                    var tris = shown.GetTriangles(s);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        if (soft.Contains(piece[tris[i]])) continue;
                        if (lip && height[tris[i]] <= low && height[tris[i + 1]] <= low && height[tris[i + 2]] <= low) { passable++; continue; }
                        solid.Add(tris[i]); solid.Add(tris[i + 1]); solid.Add(tris[i + 2]);
                    }
                }
                collider.enabled = solid.Count > 0;
                if (solid.Count > 0)
                {
                    var mesh = shown;
                    if (passable > 0)
                    {
                        mesh = new Mesh { name = "Repair_" + name + "_Collision", indexFormat = shown.indexFormat, vertices = shown.vertices };
                        mesh.SetTriangles(solid, 0);
                        mesh = save(mesh);
                    }
                    collider.sharedMesh = mesh;
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            Debug.Log($"[Vantage] Tower repairs: {name}: {gone} triangles gone, {passable} {(lip ? "triangles" : "pieces")} no longer solid, {moved} pieces moved.");
        }

        private static List<int> keepTriangles(int[] triangles, System.Func<int, bool> keep)
        {
            var kept = new List<int>(triangles.Length);
            for (int i = 0; i < triangles.Length; i += 3)
                if (keep(triangles[i]))
                    for (int k = 0; k < 3; k++) kept.Add(triangles[i + k]);
            return kept;
        }

        /// <summary>The piece every vertex belongs to: joined by triangles, and by places at most Weld apart (the import moves doubled faces 5 mm).</summary>
        private static int[] pieces(Mesh mesh, Vector3[] vertices, out Dictionary<int, List<int>> members)
        {
            var parent = Enumerable.Range(0, vertices.Length).ToArray();
            int root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            var cells = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var cell = Vector3Int.FloorToInt(vertices[i] / Weld);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (cells.TryGetValue(cell + new Vector3Int(x, y, z), out var near))
                                foreach (var j in near)
                                    if ((vertices[i] - vertices[j]).sqrMagnitude <= Weld * Weld) parent[root(i)] = root(j);
                if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = new List<int>();
                list.Add(i);
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    parent[root(tris[i + 1])] = root(tris[i]);
                    parent[root(tris[i + 2])] = root(tris[i]);
                }
            }
            members = new Dictionary<int, List<int>>();
            var result = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                result[i] = root(i);
                if (!members.TryGetValue(result[i], out var list)) members[result[i]] = list = new List<int>();
                list.Add(i);
            }
            return result;
        }

        /// <summary>The piece whose bounds' middle is nearest to this point of the model (at most 10 cm away), or -1.</summary>
        private static int find(Dictionary<int, List<int>> members, Vector3[] model, Vector3 at)
        {
            var best = -1;
            var bestDistance = 0.1f;
            foreach (var m in members)
            {
                var b = new Bounds(model[m.Value[0]], Vector3.zero);
                foreach (var i in m.Value) b.Encapsulate(model[i]);
                var d = Vector3.Distance(b.center, at);
                if (d < bestDistance) { bestDistance = d; best = m.Key; }
            }
            return best;
        }

        private static Mesh save(Mesh mesh)
        {
            var path = $"{Folder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>Moves a sign that hangs in front of its wall (and its text) onto it, along its thin axis.</summary>
        private static void toWall(GameObject tower, string name, string wall)
        {
            var sign = VantageTower.Find(tower.transform, name);
            if (sign == null || !VantageTower.WorldBounds(sign, out var b)) return;
            var axis = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            var half = Mathf.Min(b.extents.x, b.extents.z);
            Physics.SyncTransforms();
            var gap = 0.6f;
            var way = Vector3.zero;
            foreach (var dir in new[] { axis, -axis })
                foreach (var hit in Physics.RaycastAll(b.center, dir, 1f))
                    if (hit.collider.name == wall && hit.distance - half < gap) { gap = hit.distance - half; way = dir; }
            if (way == Vector3.zero || gap < 0.02f) return;
            foreach (var t in tower.GetComponentsInChildren<Transform>(true))
            {
                if (t != sign && t.name != name.Replace("SIGN_", "TXT_")) continue;
                if (t != sign && t.IsChildOf(sign)) continue;
                t.position += way * (gap - 0.005f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            Debug.Log($"[Vantage] Tower repairs: {name} moved {gap:0.00} m onto its wall.");
        }
    }
}
