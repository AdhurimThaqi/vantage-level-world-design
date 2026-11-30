using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Vantage
{
    /// <summary>
    /// Plays sound events by name (VantageSounds) from the bank: a random clip, pitch and volume from the event's
    /// settings, 2D or 3D, routed to the event's mixer group by name. One-shots share a pool of sources; loops get
    /// their own. An empty event plays the caller's fallback (the old synthesised sound) or nothing; without a mixer
    /// everything goes straight to the output. Every request is counted (Plays), filled or not, for the bot.
    /// One object in the scene ("VANTAGE Audio", made by Vantage → Audio → Refresh Sound Bank).
    /// </summary>
    public class VantageAudio : MonoBehaviour
    {
        public VantageSoundBank Bank;
        [Tooltip("Assets/Audio/VantageMixer.mixer (built by Vantage → Audio → Refresh Sound Bank when missing; tune it in Window → Audio → Audio Mixer). Empty: no routing, no snapshots.")]
        public AudioMixer Mixer;
        /// <summary>One-shot sources (the template's gunshots and hits share them).</summary>
        /// <summary>The bank's tuning values (defaults without a bank), edited in the Sound Board.</summary>
        public static SoundTuning Tuning => Instance != null && Instance.Bank != null ? Instance.Bank.Tuning : DefaultTuning;
        private static readonly SoundTuning DefaultTuning = new SoundTuning();
        /// <summary>One-shot sources in the pool (Tuning.PoolSize).</summary>
        public static int PoolSize => Tuning.PoolSize;

        /// <summary>PlayerPrefs keys of the volume settings (0–1).</summary>
        public const string MasterKey = "vantage.master", MusicKey = "vantage.music", EffectsKey = "vantage.effects";
        private const string OldVolumeKey = "vantage.volume";

        public static VantageAudio Instance { get; private set; }

        private readonly List<AudioSource> pool = new List<AudioSource>();
        /// <summary>A loop from PlayLoop: what it follows, and its bank event and the volume last applied (live volume).</summary>
        private class Loop
        {
            public AudioSource Source;
            public Transform Follow;
            public bool Follows;
            public SoundEvent Event;
            public float Applied;
        }
        private readonly List<Loop> loops = new List<Loop>();
        private readonly Dictionary<string, AudioMixerGroup> groups = new Dictionary<string, AudioMixerGroup>();
        private static readonly Dictionary<string, int> plays = new Dictionary<string, int>();
        private int next;

        private void Awake()
        {
            Instance = this;
            plays.Clear();
            var size = Bank != null ? Bank.Tuning.PoolSize : DefaultTuning.PoolSize;
            for (int i = 0; i < size; i++)
            {
                var go = new GameObject("One-shot " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                pool.Add(s);
            }
        }

        private void Start()
        {
            ApplyVolumes();   // a mixer takes SetFloat from Start on, not in Awake
            if (Bank == null) { Debug.Log("[Vantage] Sound bank: none assigned."); return; }
            var missing = new List<string>();
            foreach (var name in VantageSounds.All)
            {
                var e = Bank.Find(name);
                if (e == null || !e.Filled) missing.Add(name);
            }
            Debug.Log($"[Vantage] Sound bank: {VantageSounds.All.Length - missing.Count} / {VantageSounds.All.Length} events filled" +
                      (missing.Count > 0 ? $" (missing: {string.Join(", ", missing)})." : "."));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            for (int i = loops.Count - 1; i >= 0; i--)
            {
                var l = loops[i];
                if (l.Source == null) { loops.RemoveAt(i); continue; }
                // A loop on something that was destroyed ends with it.
                if (l.Follows && l.Follow == null) { Destroy(l.Source.gameObject); loops.RemoveAt(i); continue; }
                if (l.Follow != null) l.Source.transform.position = l.Follow.position;
                // Live volume (2026-11-25): an event's Volume changed in the Sound Board reaches its playing loop at
                // once, by the ratio, so a fade or mix the owner applied on top is kept. Owners that set the volume
                // every frame read EventVolume themselves.
                if (l.Event != null && l.Event.Volume != l.Applied)
                {
                    if (l.Applied > 0.0001f) l.Source.volume *= l.Event.Volume / l.Applied;
                    l.Applied = l.Event.Volume;
                }
            }
        }

        #region Static API

        /// <summary>A one-shot at a point in the world (2D events ignore the point). Null when nothing plays.</summary>
        public static AudioSource Play(string name, Vector3 position, AudioClip fallback = null)
        {
            count(name);
            return Instance != null ? Instance.oneShot(name, position, fallback) : null;
        }

        /// <summary>A one-shot with no position (UI, stingers).</summary>
        public static AudioSource Play2D(string name, AudioClip fallback = null)
        {
            count(name);
            return Instance != null ? Instance.oneShot(name, Instance.transform.position, fallback, true) : null;
        }

        /// <summary>A looping source of its own, following 'follow' when given (and ending when it is destroyed). Stop it with Stop. Null when nothing plays.</summary>
        public static AudioSource PlayLoop(string name, Transform follow, AudioClip fallback = null)
        {
            count(name);
            return Instance != null ? Instance.loop(name, follow, fallback) : null;
        }

        /// <summary>An event's current Volume from the bank (1 without a bank or event): the Sound Board's value, live.</summary>
        public static float EventVolume(string name)
        {
            var e = Instance != null && Instance.Bank != null ? Instance.Bank.Find(name) : null;
            return e != null ? e.Volume : 1f;
        }

        /// <summary>Stops (and removes) a loop from PlayLoop, optionally fading out.</summary>
        public static void Stop(AudioSource loop, float fade = 0f)
        {
            if (loop == null) return;
            if (fade <= 0f || Instance == null) { Destroy(loop.gameObject); return; }
            Instance.StartCoroutine(fadeOut(loop, fade));
        }

        public static void SetSnapshot(string name, float seconds)
        {
            if (Instance == null || Instance.Mixer == null) return;
            var snapshot = Instance.Mixer.FindSnapshot(name);
            if (snapshot != null) snapshot.TransitionTo(seconds);
        }

        /// <summary>Sets an exposed mixer parameter (no-op without a mixer or when it isn't exposed).</summary>
        public static void SetParameter(string name, float value)
        {
            if (Instance != null && Instance.Mixer != null) Instance.Mixer.SetFloat(name, value);
        }

        public static AudioMixerGroup Group(string name) => Instance != null ? Instance.group(name) : null;

        /// <summary>A volume setting (0–1); Master starts at the old single volume setting if there was one.</summary>
        public static float Setting(string key) =>
            PlayerPrefs.GetFloat(key, key == MasterKey ? PlayerPrefs.GetFloat(OldVolumeKey, 1f) : 1f);

        /// <summary>
        /// The volume settings into the mixer's exposed parameters (dB): MasterVolume, MusicVolume, and Effects into
        /// SfxVolume, VoiceVolume and AmbienceVolume. Without a mixer only Master works, as AudioListener.volume.
        /// </summary>
        public static void ApplyVolumes()
        {
            var mixer = Instance != null ? Instance.Mixer : null;
            AudioListener.volume = mixer != null ? 1f : Setting(MasterKey);
            if (mixer == null) return;
            mixer.SetFloat("MasterVolume", decibels(Setting(MasterKey)));
            musicSetting = decibels(Setting(MusicKey));
            effectsSetting = decibels(Setting(EffectsKey));
            dip();
        }

        private static float musicSetting, effectsSetting, voiceDip;

        /// <summary>
        /// Music, effects, soldiers' voices and ambience go down under the player character's voice (0 = not, 1 = by
        /// Tuning.VoiceDip*), on the volume buses; the mixer asset is untouched. VantageVoice.
        /// </summary>
        public static void DipForVoice(float amount)
        {
            if (voiceDip == amount) return;
            voiceDip = amount;
            if (Instance != null && Instance.Mixer != null) dip();
        }

        private static void dip()
        {
            var mixer = Instance.Mixer;
            var tuning = Tuning;
            mixer.SetFloat("MusicVolume", musicSetting + tuning.VoiceDipMusic * voiceDip);
            mixer.SetFloat("SfxVolume", effectsSetting + tuning.VoiceDipEffects * voiceDip);
            mixer.SetFloat("VoiceVolume", effectsSetting + tuning.VoiceDipEffects * voiceDip);
            mixer.SetFloat("AmbienceVolume", effectsSetting + tuning.VoiceDipAmbience * voiceDip);
        }

        private static float decibels(float volume) => 20f * Mathf.Log10(Mathf.Max(volume, 0.0001f));

        /// <summary>
        /// A template sound (gunshot, hit, grunt) through the pool and a mixer group, so the volume settings reach it;
        /// it keeps PlayClipAtPoint's 3D distances (1–500 m). Without the audio object it is PlayClipAtPoint.
        /// </summary>
        public static void PlayClip(AudioClip clip, Vector3 position, string group)
        {
            if (clip == null) return;
            if (Instance == null) { AudioSource.PlayClipAtPoint(clip, position); return; }
            var source = Instance.free();
            Instance.setup(source, null, false);
            source.minDistance = Tuning.TemplateSoundDistance.x;
            source.maxDistance = Tuning.TemplateSoundDistance.y;
            source.outputAudioMixerGroup = Instance.group(group);
            source.transform.position = position;
            source.clip = clip;
            source.loop = false;
            source.Play();
        }

        /// <summary>A one-shot that starts after 'delay' seconds (a body hitting the ground after the death). Null when nothing plays.</summary>
        public static AudioSource PlayDelayed(string name, Vector3 position, float delay)
        {
            var source = Play(name, position);
            if (source != null) { source.Stop(); source.PlayDelayed(delay); }
            return source;
        }

        /// <summary>
        /// A cutscene swoosh (CAM_Swoosh) whose peak lands 'toPeak' seconds from now: started early when the peak is
        /// ahead, or from inside the clip when it is now (Tuning.SwooshPeak says where the clips peak; a pitch other
        /// than 1 moves the peak, and is allowed for).
        /// </summary>
        public static AudioSource Swoosh(float toPeak = 0f, float volume = 1f)
        {
            var source = Play2D(VantageSounds.CamSwoosh);
            if (source == null || source.clip == null) return source;
            source.volume *= volume;
            var pitch = Mathf.Max(0.01f, source.pitch);
            var lead = Tuning.SwooshPeak / pitch - toPeak;   // real seconds of the clip already past now
            if (lead > 0f) source.time = Mathf.Min(lead * pitch, source.clip.length - 0.05f);
            else { source.Stop(); source.PlayDelayed(-lead); }
            return source;
        }

        /// <summary>The swoosh for a hard cut 'toCut' seconds from now (peak on the cut, plus Tuning.SwooshCutOffset).</summary>
        public static AudioSource SwooshCut(float toCut, float volume = 1f) => Swoosh(Mathf.Max(0f, toCut + Tuning.SwooshCutOffset), volume);

        /// <summary>The swoosh for a camera move starting 'toStart' seconds from now (peak Tuning.SwooshMovePeakAt into it).</summary>
        public static AudioSource SwooshMove(float toStart, float volume = 1f) => Swoosh(Mathf.Max(0f, toStart + Tuning.SwooshMovePeakAt), volume);

        /// <summary>
        /// In a cutscene, a sound from a character the camera watches (the intro's deserter walking, running, falling)
        /// carries Tuning.CinematicReach times further, so the shot is heard from where the camera stands. No-op in play.
        /// </summary>
        public static AudioSource Carry(AudioSource source)
        {
            if (source == null || !VantageCinematic.Active) return source;
            var reach = Mathf.Max(1f, Tuning.CinematicReach);
            source.minDistance *= reach;
            source.maxDistance *= reach;
            return source;
        }

        /// <summary>The event's clips (to hand to a template component), or null when it has none.</summary>
        public static AudioClip[] Clips(string name)
        {
            var e = Instance != null && Instance.Bank != null ? Instance.Bank.Find(name) : null;
            return e != null && e.Filled ? e.Clips.ToArray() : null;
        }

        /// <summary>The event exists and has clips.</summary>
        public static bool Has(string name)
        {
            var e = Instance != null && Instance.Bank != null ? Instance.Bank.Find(name) : null;
            return e != null && e.Filled;
        }

        /// <summary>How often the event was requested since the scene loaded (filled or not).</summary>
        public static int Plays(string name) => name != null && plays.TryGetValue(name, out var n) ? n : 0;

        private static void count(string name)
        {
            if (name == null) return;
            plays.TryGetValue(name, out var n);
            plays[name] = n + 1;
        }

        #endregion

        private AudioSource oneShot(string name, Vector3 position, AudioClip fallback, bool flat = false)
        {
            var e = Bank != null ? Bank.Find(name) : null;
            var clip = e != null && e.Filled ? e.Pick() : fallback;
            if (clip == null) return null;
            var source = free();
            setup(source, e, flat);
            source.transform.position = position;
            source.clip = clip;
            source.loop = false;
            source.Play();
            return source;
        }

        /// <summary>
        /// The next free pool source; if all are busy, the oldest 3D one is taken over (gunfire), so 2D sounds
        /// (stingers, UI) always play out.
        /// </summary>
        private AudioSource free()
        {
            AudioSource source = null;
            for (int i = 0; i < pool.Count && source == null; i++)
            {
                var s = pool[(next + i) % pool.Count];
                if (!s.isPlaying) source = s;
            }
            for (int i = 0; i < pool.Count && source == null; i++)
            {
                var s = pool[(next + i) % pool.Count];
                if (s.spatialBlend > 0f) source = s;
            }
            if (source == null) source = pool[next % pool.Count];
            next = (pool.IndexOf(source) + 1) % pool.Count;
            return source;
        }

        private AudioSource loop(string name, Transform follow, AudioClip fallback)
        {
            var e = Bank != null ? Bank.Find(name) : null;
            var clip = e != null && e.Filled ? e.Pick() : fallback;
            if (clip == null) return null;
            var go = new GameObject("Loop " + name);
            go.transform.SetParent(transform, false);
            if (follow != null) go.transform.position = follow.position;
            var source = go.AddComponent<AudioSource>();
            // A loop with nothing to follow (music, beds, the reveal) has no place in the world: always 2D, whatever
            // the event's Spatial says (2026-11-25: 3D music sat at this object and swelled as the player passed it).
            setup(source, e, follow == null);
            source.clip = clip;
            source.loop = true;
            source.Play();
            loops.Add(new Loop { Source = source, Follow = follow, Follows = follow != null, Event = e, Applied = e != null ? e.Volume : 0f });
            return source;
        }

        private void setup(AudioSource source, SoundEvent e, bool flat)
        {
            source.playOnAwake = false;
            source.ignoreListenerPause = false;   // the pause menu sets it on its own clicks; pool sources are reused
            source.volume = e != null ? e.Volume : 1f;
            source.pitch = e != null ? Random.Range(e.Pitch.x, e.Pitch.y) : 1f;
            source.spatialBlend = flat ? 0f : e != null ? e.Spatial : 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = e != null ? e.MinDistance : 2f;
            source.maxDistance = e != null ? e.MaxDistance : 40f;
            source.dopplerLevel = 0.5f;
            source.outputAudioMixerGroup = group(e != null ? e.Group : "SFX");
        }

        private AudioMixerGroup group(string name)
        {
            if (Mixer == null || string.IsNullOrEmpty(name)) return null;
            if (groups.TryGetValue(name, out var g)) return g;
            g = null;
            foreach (var match in Mixer.FindMatchingGroups(name))
                if (match.name == name) { g = match; break; }
            groups[name] = g;
            return g;
        }

        private static IEnumerator fadeOut(AudioSource source, float seconds)
        {
            var from = source.volume;
            for (float t = 0; t < seconds && source != null; t += Time.deltaTime)
            {
                source.volume = from * (1f - t / seconds);
                yield return null;
            }
            if (source != null) Destroy(source.gameObject);
        }
    }
}
