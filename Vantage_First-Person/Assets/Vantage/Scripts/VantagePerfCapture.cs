using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Vantage
{
    /// <summary>
    /// Before/after performance evidence for the documentation (concept doc: performance optimization).
    /// F9 records 10 seconds of frame time, batches, set-pass calls and triangles plus a screenshot.
    /// F10 toggles occlusion culling on the active camera, so the same view can be captured with and without it.
    /// Results go to [project]/Playtests/Performance/ (editor) or persistentDataPath (build).
    /// </summary>
    public class VantagePerfCapture : MonoBehaviour
    {
        public float Duration = 10f;

        private ProfilerRecorder batches, setPass, triangles, drawCalls;
        private readonly List<float> frames = new List<float>();
        private readonly List<long> batchSamples = new List<long>(), setPassSamples = new List<long>(), triSamples = new List<long>();
        private float until = -1f;
        private string label;
        private string status;
        private float statusUntil;

        private void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        }

        private void OnDisable()
        {
            batches.Dispose();
            setPass.Dispose();
            triangles.Dispose();
            drawCalls.Dispose();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var cam = Camera.main;

            if (keyboard != null && keyboard.f10Key.wasPressedThisFrame && cam != null)
            {
                cam.useOcclusionCulling = !cam.useOcclusionCulling;
                say("Occlusion culling " + (cam.useOcclusionCulling ? "ON" : "OFF"));
            }

            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame && until < 0)
            {
                frames.Clear();
                batchSamples.Clear();
                setPassSamples.Clear();
                triSamples.Clear();
                label = cam != null && cam.useOcclusionCulling ? "occlusion-on" : "occlusion-off";
                until = Time.unscaledTime + Duration;
                say($"Recording {Duration:F0}s ({label})...");
            }

            if (until < 0)
                return;

            frames.Add(Time.unscaledDeltaTime * 1000f);
            batchSamples.Add(batches.LastValue);
            setPassSamples.Add(setPass.LastValue);
            triSamples.Add(triangles.LastValue);

            if (Time.unscaledTime >= until)
            {
                until = -1f;
                save();
            }
        }

        private void save()
        {
            var folder = Application.isEditor
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "Playtests", "Performance")
                : Path.Combine(Application.persistentDataPath, "Playtests", "Performance");
            Directory.CreateDirectory(folder);

            var stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            var sorted = new List<float>(frames);
            sorted.Sort();
            var avg = 0f;
            foreach (var f in frames)
                avg += f;
            avg /= Mathf.Max(1, frames.Count);
            var p99 = sorted.Count > 0 ? sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.99f))] : 0f;
            var worst = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;

            var cam = Camera.main;
            var report = new StringBuilder();
            report.Append($"VANTAGE performance capture {stamp} ({label})\n");
            report.Append($"Camera at {(cam != null ? cam.transform.position.ToString("F1") : "?")}\n");
            report.Append($"Frames: {frames.Count} over {Duration:F0}s\n");
            report.Append($"Frame time  avg {avg:F2} ms ({1000f / Mathf.Max(0.01f, avg):F0} fps)   99th pct {p99:F2} ms   worst {worst:F2} ms\n");
            report.Append($"Batches     avg {average(batchSamples):F0}\n");
            report.Append($"SetPass     avg {average(setPassSamples):F0}\n");
            report.Append($"Triangles   avg {average(triSamples):F0}\n");
            report.Append("(Batches/SetPass/Triangles are only reported in the editor and development builds.)\n");

            var file = Path.Combine(folder, $"perf_{stamp}_{label}");
            File.WriteAllText(file + ".txt", report.ToString());
            ScreenCapture.CaptureScreenshot(file + ".png");
            say($"Saved perf_{stamp}_{label}  ({avg:F1} ms avg)");
            Debug.Log("[Vantage] " + report);
        }

        private static float average(List<long> values)
        {
            if (values.Count == 0)
                return 0;
            double sum = 0;
            foreach (var v in values)
                sum += v;
            return (float)(sum / values.Count);
        }

        private void say(string text)
        {
            status = text;
            statusUntil = Time.unscaledTime + 4f;
        }

        private void OnGUI()
        {
            if (Time.unscaledTime > statusUntil && until < 0)
                return;

            var style = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(0.6f, 1f, 0.7f);
            var text = until >= 0 ? $"REC {(until - Time.unscaledTime):F1}s  ({label})" : status;
            GUI.Label(new Rect(10, 26, 600, 22), text, style);
        }
    }
}
