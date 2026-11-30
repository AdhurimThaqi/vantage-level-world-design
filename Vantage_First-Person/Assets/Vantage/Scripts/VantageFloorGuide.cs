using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Vantage
{
    /// <summary>
    /// Scratches in the floor along the way on (2026-11-30, the professor's feedback: guide the player in the world, not
    /// on the HUD): drag marks with scratched arrowheads, built at scene start along NavMesh paths between objects of the
    /// tower (by their Blender names), so they follow the layout when a prop moves. On level 2 they go from the stairs to
    /// the left, from crate to crate on the side away from the enemies, to the rifle; the way to the key shows once the
    /// second wave starts. Added by VantageTowerLevels. Opaque thin strips a few millimetres above the floor.
    /// </summary>
    public class VantageFloorGuide : MonoBehaviour
    {
        private sealed class Route
        {
            public int Level;
            public bool AfterSecondWave;
            public string[] Points;
            public GameObject Marks;
        }

        private readonly List<Route> routes = new List<Route>
        {
            new Route { Level = 0, Points = new[] { "TRIGGER_Alarm_ShutterClose", "DOOR_Corridor_East_RoomA", "DOOR_RoomA_RoomB", "DOOR_RoomB_RoomC", "DOOR_SecurityOffice_WestWing_LOCKED", "MK_Enemy_Hallway_0" } },
            new Route { Level = 1, Points = new[] { "MK_Exit_Stairs_To_Level2", "L2_PROP_Crate_H4", "L2_PROP_Crate_H2", "L2_PROP_Crate_H1", "L2_DOOR_Armory", "L2_PICKUP_Gun" } },
            new Route { Level = 1, AfterSecondWave = true, Points = new[] { "L2_DOOR_Armory", "L2_DOOR_Office", "L2_PICKUP_Key" } },
            new Route { Level = 2, Points = new[] { "L2_MK_Exit_Stairs_To_Level3", "L3_DOOR_Barracks_To_Comms", "L3_DOOR_Comms_To_Hall", "L3_DOOR_RobotRoom_LOCKED" } },
        };

        private const float Lift = 0.006f, Step = 0.2f, MarkLength = 1.7f, Gap = 1.1f, StopShort = 1.4f, HideBeside = 0.7f;
        private static readonly float[] Strokes = { -0.17f, -0.06f, 0.05f, 0.16f };

        [Tooltip("Colour of the scratches (lit like the floor).")]
        public Color Color = new Color(0.78f, 0.75f, 0.67f);

        private Material material;
        private VantageTowerLevels levels;

        private void Start()
        {
            levels = VantageTowerLevels.Instance;
            if (levels == null || levels.Tower == null) { enabled = false; return; }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { enabled = false; return; }
            material = new Material(shader) { color = Color };
            material.SetFloat("_Smoothness", 0.1f);
            var names = new Dictionary<string, Transform>();
            foreach (var t in levels.Tower.GetComponentsInChildren<Transform>(true))
                if (!names.ContainsKey(t.name)) names[t.name] = t;
            for (int i = 0; i < routes.Count; i++) build(routes[i], i, names);
            refresh();
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        private float next;
        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + 0.5f;
            refresh();
        }

        private void refresh()
        {
            foreach (var r in routes)
            {
                if (r.Marks == null) continue;
                var show = levels.Current >= r.Level && (!r.AfterSecondWave || levels.Current > r.Level || !levels.SecondWavePending);
                if (r.Marks.activeSelf != show) r.Marks.SetActive(show);
            }
        }

        private void build(Route route, int index, Dictionary<string, Transform> names)
        {
            var missing = route.Points.Where(p => !names.ContainsKey(p)).ToList();
            var line = new List<Vector3>();
            foreach (var name in route.Points)
            {
                if (!names.TryGetValue(name, out var t)) continue;
                if (!NavMesh.SamplePosition(at(t, line.Count > 0 ? line[line.Count - 1] : t.position), out var hit, 2f, NavMesh.AllAreas)) { missing.Add(name); continue; }
                if (line.Count > 0)
                {
                    var path = new NavMeshPath();
                    var found = NavMesh.CalculatePath(line[line.Count - 1], hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    if (found) line.AddRange(path.corners.Skip(1));
                    else line.Add(hit.position);   // a locked door carves the NavMesh: straight through it
                }
                else line.Add(hit.position);
            }
            if (missing.Count > 0) Debug.LogWarning($"[Vantage] Floor marks {index}: not found or off the NavMesh: {string.Join(", ", missing)}.");
            if (line.Count < 2) return;

            var samples = resample(line);
            var mesh = new Mesh { name = $"Floor Marks {index}" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var random = new System.Random(1000 + index);   // always the same marks
            var total = (samples.Count - 1) * Step - StopShort;
            for (float s = 0.6f; s + MarkLength < total; s += MarkLength + Gap)
            {
                foreach (var side in Strokes)
                {
                    var from = s + (float)random.NextDouble() * 0.35f;
                    var to = s + MarkLength - (float)random.NextDouble() * 0.35f;
                    var width = 0.012f + (float)random.NextDouble() * 0.018f;
                    var offset = side + ((float)random.NextDouble() - 0.5f) * 0.05f;
                    stroke(samples, from, to, offset, width, random, vertices, triangles);
                }
                head(samples, s + MarkLength + 0.1f, vertices, triangles);
            }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            route.Marks = new GameObject($"Floor Marks {levels.Levels[route.Level].Name}{(route.AfterSecondWave ? " (second wave)" : "")}");
            route.Marks.transform.SetParent(transform, true);
            route.Marks.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            route.Marks.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = route.Marks.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.allowOcclusionWhenDynamic = false;
            Debug.Log($"[Vantage] Floor marks: {levels.Levels[route.Level].Name}, {total:F0} m.");
        }

        /// <summary>Where the way passes an object: a doorway's middle, a crate on the side one comes from, else the object.</summary>
        private static Vector3 at(Transform t, Vector3 from)
        {
            var door = t.GetComponent<VantageDoor>();
            if (door != null) return door.DoorwayCentre;
            var r = t.GetComponentInChildren<Renderer>(true);
            if (r == null || !t.name.Contains("PROP_")) return t.position;
            var b = r.bounds;
            var away = from - b.center; away.y = 0;
            var reach = new Vector2(b.extents.x, b.extents.z).magnitude * 0.8f + HideBeside;
            return new Vector3(b.center.x, b.min.y, b.center.z) + away.normalized * reach;
        }

        private static List<Vector3> resample(List<Vector3> line)
        {
            var result = new List<Vector3> { line[0] };
            var rest = Step;
            for (int i = 1; i < line.Count; i++)
            {
                var a = line[i - 1];
                var length = Vector3.Distance(a, line[i]);
                var d = rest;
                for (; d <= length; d += Step) result.Add(Vector3.Lerp(a, line[i], d / length));
                rest = d - length;
            }
            return result;
        }

        private static Vector3 pointAt(List<Vector3> samples, float s, out Vector3 forward)
        {
            var f = Mathf.Clamp(s / Step, 0, samples.Count - 1.001f);
            var i = (int)f;
            // Over a few samples, so a corner bends instead of kinking.
            forward = samples[Mathf.Min(i + 2, samples.Count - 1)] - samples[Mathf.Max(i - 1, 0)];
            forward.y = 0;
            forward.Normalize();
            return Vector3.Lerp(samples[i], samples[i + 1], f - i);
        }

        /// <summary>On the visible floor under (or just over) the NavMesh, which floats a few centimetres off it; false on a step or prop.</summary>
        private static bool onFloor(Vector3 p, out Vector3 floor)
        {
            floor = p;
            if (!Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out var hit, 1.4f, VantagePhysics.Solid, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.97f || Mathf.Abs(hit.point.y - p.y) > 0.3f) return false;
            floor = hit.point + Vector3.up * Lift;
            return true;
        }

        private static void stroke(List<Vector3> samples, float from, float to, float offset, float width, System.Random random, List<Vector3> vertices, List<int> triangles)
        {
            var count = Mathf.Max(2, Mathf.RoundToInt((to - from) / Step));
            var last = -1;
            for (int i = 0; i <= count; i++)
            {
                var k = i / (float)count;
                var p = pointAt(samples, Mathf.Lerp(from, to, k), out var forward);
                var right = new Vector3(forward.z, 0, -forward.x);
                p += right * (offset + ((float)random.NextDouble() - 0.5f) * 0.012f);
                if (!onFloor(p, out var f)) { last = -1; continue; }
                var half = right * (width * 0.5f * Mathf.Sin(Mathf.Lerp(0.15f, Mathf.PI - 0.15f, k)));   // thin ends
                var n = vertices.Count;
                vertices.Add(f - half);
                vertices.Add(f + half);
                if (last >= 0) quad(triangles, last, n);
                last = n;
            }
        }

        /// <summary>Two strokes meeting in a point: which way it goes.</summary>
        private static void head(List<Vector3> samples, float s, List<Vector3> vertices, List<int> triangles)
        {
            var tip = pointAt(samples, s, out var forward);
            foreach (var side in new[] { -1f, 1f })
            {
                var back = Quaternion.Euler(0, side * 145f, 0) * forward;
                if (!onFloor(tip, out var a) || !onFloor(tip + back * 0.38f, out var b)) continue;
                var across = new Vector3(back.z, 0, -back.x);
                var n = vertices.Count;
                vertices.Add(a - across * 0.018f);
                vertices.Add(a + across * 0.018f);
                vertices.Add(b - across * 0.008f);
                vertices.Add(b + across * 0.008f);
                quad(triangles, n, n + 2);
            }
        }

        /// <summary>Both windings would double the marks; the strip runs forward with its left vertex first: faces up.</summary>
        private static void quad(List<int> t, int a, int b)
        {
            t.Add(a); t.Add(b); t.Add(a + 1);
            t.Add(a + 1); t.Add(b); t.Add(b + 1);
        }
    }
}
