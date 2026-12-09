using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The ground floor trap. The first alarm (the trigger inside the entrance, or the security camera spotting the
    /// player) slams the maintenance shutter, starts the siren, flashes the beacons and red lights, and sends every
    /// level 1 enemy after the player. It stops when level 1 is cleared (the shutter's kill list reopens it).
    /// Later alarms are ignored, and so is any alarm once level 1 is behind the player.
    /// </summary>
    public class VantageAlarm : MonoBehaviour
    {
        public static VantageAlarm Instance { get; private set; }

        [Tooltip("Door closed by the alarm.")]
        public string Shutter = "SHUTTER_Maintenance";
        [Tooltip("The beacon meshes (emissive while the alarm runs).")]
        public Renderer[] Beacons;
        [Tooltip("Red point lights at the beacons (no shadows).")]
        public Light[] Lights;
        [Tooltip("The siren (a VantageProceduralAudio with Sound = Siren), inactive until the alarm.")]
        public GameObject Siren;
        public Color Colour = new Color(1f, 0.08f, 0.04f);
        public float FlashRate = 1.5f;
        public float LightIntensity = 4f;

        public bool Active { get; private set; }
        /// <summary>How many times an alarm was raised (the bot checks that the trap fires once).</summary>
        public int Raised { get; private set; }

        private MaterialPropertyBlock block;
        private AudioSource siren;

        /// <summary>
        /// The siren's room (2026-12-09, the user: a bit of echo, so it tells the room something): an echo
        /// (Tuning.SirenEcho*) and a reverb tail (SirenReverbDecay) on its own source, as if it rang down the corridors.
        /// </summary>
        private static void addRoom(AudioSource source)
        {
            if (source == null) return;
            var tuning = VantageAudio.Tuning;
            var echo = source.gameObject.AddComponent<AudioEchoFilter>();
            echo.delay = tuning.SirenEchoDelay;
            echo.decayRatio = tuning.SirenEchoDecay;
            echo.wetMix = tuning.SirenEchoWet;
            echo.dryMix = 1f;
            if (tuning.SirenReverbDecay <= 0f) return;
            var reverb = source.gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.dryLevel = 0f;
            reverb.room = -900f;
            reverb.roomHF = -600f;
            reverb.decayTime = tuning.SirenReverbDecay;
            reverb.decayHFRatio = 0.6f;
            reverb.reflectionsLevel = -400f;
            reverb.reverbLevel = -300f;
        }
        private float raisedAt;

        private void Awake()
        {
            Instance = this;
            setLights(0f);
            if (Siren != null) Siren.SetActive(false);
        }

        private void OnEnable()
        {
            VantageEvents.AlarmRaised += raise;
            VantageEvents.AlarmStopped += stop;
        }

        private void OnDisable()
        {
            VantageEvents.AlarmRaised -= raise;
            VantageEvents.AlarmStopped -= stop;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void raise(string source)
        {
            var levels = VantageTowerLevels.Instance;
            if (Active || (levels != null && levels.Current > 0)) return;
            Active = true;
            Raised++;
            var door = VantageDoor.Find(Shutter);
            if (door != null) { door.CloseShutter(); VantageAudio.Play(VantageSounds.ShutterSlam, door.transform.position); }
            var anchor = Siren != null ? Siren.transform : Beacons != null && Beacons.Length > 0 && Beacons[0] != null ? Beacons[0].transform : transform;
            siren = VantageAudio.PlayLoop(VantageSounds.AlarmSiren, anchor);
            addRoom(siren);
            raisedAt = Time.time;
            if (siren == null && Siren != null) Siren.SetActive(true);
            if (levels != null) levels.StartHunt();
            VantageEvents.RaiseMessage(source == "camera" ? "Spotted! Lockdown" : "Lockdown");
            Debug.Log($"[Vantage] Alarm raised by the {source}.");
        }

        private void stop()
        {
            if (!Active) return;
            Active = false;
            VantageAudio.Stop(siren, VantageAudio.Tuning.SirenFade);
            siren = null;
            if (Siren != null) Siren.SetActive(false);
            setLights(0f);
        }

        private void Update()
        {
            if (!Active) return;
            if (siren != null)
            {
                // Loud as it springs, then it settles under the fight (2026-12-02, the professor).
                var tuning = VantageAudio.Tuning;
                var k = Mathf.Clamp01((Time.time - raisedAt - tuning.SirenSettleAfter) / Mathf.Max(0.01f, tuning.SirenSettleTime));
                siren.volume = VantageAudio.EventVolume(VantageSounds.AlarmSiren) * Mathf.Lerp(1f, tuning.SirenSettleVolume, k * k * (3f - 2f * k));
            }
            // Hard on/off flash with a short fade, like a rotating beacon passing.
            var phase = Mathf.Repeat(Time.time * FlashRate, 1f);
            setLights(Mathf.Clamp01(1f - Mathf.Abs(phase - 0.25f) * 4f));
        }

        private void setLights(float k)
        {
            if (Lights != null)
                foreach (var l in Lights)
                    if (l != null)
                    {
                        l.enabled = k > 0.01f;
                        l.intensity = LightIntensity * k;
                    }
            if (Beacons == null) return;
            block ??= new MaterialPropertyBlock();
            foreach (var r in Beacons)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", Colour * (0.2f + 3f * k));
                r.SetPropertyBlock(block);
            }
        }
    }
}
