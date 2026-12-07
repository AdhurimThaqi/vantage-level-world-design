using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Air moving past the camera in a cutscene (2026-12-07, the user's request: the camera's moves should be heard).
    /// Made in code from the camera's real motion every frame: silent while it holds, rising and brightening as it
    /// moves or turns faster, leaning to the side it moves toward. Cuts (a jump in one frame) are ignored; the
    /// swooshes (VantageWhoosh) mark those. Only during VantageCinematic, never in play. On its own child of the
    /// audio object (VantageAudio adds it), in CAM_Swoosh's mixer group. Tuning: CameraAir*.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VantageCameraAir : MonoBehaviour
    {
        private AudioSource source;
        private Transform cam;
        private Vector3 lastPosition;
        private Quaternion lastRotation;
        private bool hasLast;
        private float energy;
        private int rate;
        private readonly System.Random random = new System.Random(7);
        private readonly VantageWhoosh.Band left = new VantageWhoosh.Band(), right = new VantageWhoosh.Band();

        // Written on the main thread, read on the audio thread.
        private volatile float targetGain, targetFreq, targetPan;
        private float gain, freq = 300f, pan;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.clip = AudioClip.Create("Camera Air", rate, 1, rate, false);   // silence: the filter writes the sound
        }

        private void Start()
        {
            var bank = VantageAudio.Instance != null ? VantageAudio.Instance.Bank : null;
            var e = bank != null ? bank.Find(VantageSounds.CamSwoosh) : null;
            source.outputAudioMixerGroup = VantageAudio.Group(e != null ? e.Group : "SFX");
            source.Play();
        }

        private void Update()
        {
            var tuning = VantageAudio.Tuning;
            var dt = Time.deltaTime;
            if (!VantageCinematic.Active || tuning.CameraAirVolume <= 0f || dt <= 0f)
            {
                hasLast = false;
                energy = Mathf.MoveTowards(energy, 0f, dt * 4f);
                targetGain = 0f;
                return;
            }
            if (cam == null || !cam.gameObject.activeInHierarchy) { var c = Camera.main; cam = c != null ? c.transform : null; hasLast = false; }
            if (cam == null) { targetGain = 0f; return; }

            var moved = cam.position - lastPosition;
            var turned = Quaternion.Angle(lastRotation, cam.rotation);
            var cutNow = hasLast && (moved.magnitude > tuning.CameraAirCutDistance || turned > 45f);
            var wanted = 0f;
            var side = 0f;
            if (hasLast && !cutNow)
            {
                var speed = moved.magnitude / dt;
                var spin = turned / dt;
                wanted = Mathf.Clamp01(Mathf.Max(speed / Mathf.Max(0.1f, tuning.CameraAirFullSpeed), spin / Mathf.Max(1f, tuning.CameraAirFullTurn)));
                // Lean toward where the picture goes: sideways motion and yaw, in the camera's own frame.
                var local = cam.InverseTransformDirection(moved / dt);
                var yaw = Mathf.DeltaAngle(lastRotation.eulerAngles.y, cam.rotation.eulerAngles.y) / dt;
                side = Mathf.Clamp(local.x / Mathf.Max(0.1f, tuning.CameraAirFullSpeed) + yaw / Mathf.Max(1f, tuning.CameraAirFullTurn), -1f, 1f);
            }
            lastPosition = cam.position;
            lastRotation = cam.rotation;
            hasLast = true;

            // Quick to rise, slower to settle, so a move's end trails off.
            energy = Mathf.MoveTowards(energy, wanted, dt * (wanted > energy ? 3f : 1.5f));
            targetGain = Mathf.Pow(energy, 1.5f) * tuning.CameraAirVolume * VantageAudio.EventVolume(VantageSounds.CamSwoosh);
            targetFreq = Mathf.Lerp(tuning.WhooshLow, tuning.WhooshHigh * 0.6f, energy);
            targetPan = side * tuning.SwooshPan * 0.6f;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var g = targetGain; var f = targetFreq; var p = targetPan;
            if (g <= 0f && gain < 0.0001f) { System.Array.Clear(data, 0, data.Length); gain = 0f; return; }
            var frames = data.Length / channels;
            var smooth = 1f - Mathf.Exp(-1f / (rate * 0.05f));   // 50 ms glides: no zipper noise
            for (int i = 0; i < frames; i++)
            {
                gain += (g - gain) * smooth;
                freq += (f - freq) * smooth;
                pan += (p - pan) * smooth;
                var shared = (float)(random.NextDouble() * 2.0 - 1.0);
                var a = 0.6f * shared + 0.8f * (float)(random.NextDouble() * 2.0 - 1.0);
                var b = 0.6f * shared + 0.8f * (float)(random.NextDouble() * 2.0 - 1.0);
                var l = left.BandPass(a, Mathf.Max(60f, freq), 0.8f, rate);
                var r = right.BandPass(b, Mathf.Max(60f, freq * 1.04f), 0.8f, rate);
                var angle = (Mathf.Clamp(pan, -1f, 1f) + 1f) * Mathf.PI * 0.25f;
                var outL = l * gain * Mathf.Cos(angle) * 1.414f;
                var outR = r * gain * Mathf.Sin(angle) * 1.414f;
                if (channels == 1) data[i] = (outL + outR) * 0.5f;
                else
                {
                    data[i * channels] = outL;
                    data[i * channels + 1] = outR;
                    for (int c = 2; c < channels; c++) data[i * channels + c] = 0f;
                }
            }
        }
    }
}
