using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vantage
{
    /// <summary>One sound event: its clip variations and how they play.</summary>
    [Serializable]
    public class SoundEvent
    {
        public string Name;
        public List<AudioClip> Clips = new List<AudioClip>();
        [Range(0f, 1f)] public float Volume = 1f;
        [Tooltip("Random pitch between x and y each time it plays.")]
        public Vector2 Pitch = new Vector2(0.95f, 1.05f);
        [Tooltip("0 = 2D (beds, music, UI), 1 = 3D in the world.")]
        [Range(0f, 1f)] public float Spatial = 1f;
        public float MinDistance = 2f;
        public float MaxDistance = 40f;
        public bool Loop;
        [Tooltip("Mixer group: Music, Ambience, SFX, Voice or UI.")]
        public string Group = "SFX";

        public bool Filled => Clips.Count > 0;

        public AudioClip Pick() => Clips.Count == 0 ? null : Clips[UnityEngine.Random.Range(0, Clips.Count)];
    }

    /// <summary>
    /// The audio numbers that belong to no single event (2026-11-16: they were written into the scripts). Read through
    /// VantageAudio.Tuning; edited in the Sound Board (Vantage → Audio → Sound Board) or on the bank asset.
    /// </summary>
    [Serializable]
    public class SoundTuning
    {
        [Header("Playback")]
        [Tooltip("One-shot sources shared by every sound; when all are busy the oldest 3D one is taken over.")]
        [Min(4)] public int PoolSize = 24;
        [Tooltip("Min and max distance of the template's own sounds (gunshots, hits) played through the pool.")]
        public Vector2 TemplateSoundDistance = new Vector2(1f, 500f);

        [Header("Machines")]
        [Tooltip("Pitch range of a drone's shot while DRONE_Fire is empty (it then borrows ROBOT_Fire).")]
        public Vector2 DroneFirePitch = new Vector2(1.35f, 1.5f);
        [Tooltip("Pitch range of a turret's shot while TURRET_Fire is empty (it then borrows ROBOT_Fire).")]
        public Vector2 TurretFirePitch = new Vector2(0.72f, 0.8f);
        [Tooltip("Pitch range of the helicopter's cannon while HELI_Gun is empty (it then borrows ROBOT_Fire).")]
        public Vector2 HeliGunPitch = new Vector2(0.55f, 0.62f);
        [Tooltip("The boss's shot and servo against the robot's (same events, pitched down).")]
        [Range(0.3f, 1.5f)] public float BossShotPitch = 0.75f;
        [Range(0.3f, 1.5f)] public float BossServoPitch = 0.7f;
        [Tooltip("Seconds the robot's servo loop fades when it stops walking or dies.")]
        public float ServoFade = 0.3f;
        [Tooltip("At most one ROBOT_Hit clank this often (the rifle fires fast).")]
        public float RobotHitGap = 0.25f;

        [Header("People")]
        [Tooltip("BODY_Fall plays this long after a death (the body reaching the ground).")]
        public float BodyFallDelay = 0.5f;
        [Tooltip("At most one VO_Contact bark this often across all soldiers.")]
        public float BarkGap = 3f;
        [Tooltip("The sentries' own voice source (the warning call, the shot crack without a SENTRY_Crack): min / max distance.")]
        public Vector2 SentryVoiceDistance = new Vector2(8f, 120f);
        [Range(0f, 1f)] public float WarningCallVolume = 0.9f;
        [Tooltip("A sentry's radio loop (its RadioLoop clip, if set): min / max distance and volume.")]
        public Vector2 SentryRadioDistance = new Vector2(2f, 25f);
        [Range(0f, 1f)] public float SentryRadioVolume = 0.25f;

        [Header("The player character's voice (VO_Guide)")]
        [Tooltip("Loudness every line is brought to (LUFS): higher is louder. Guns are about -18.")]
        [Range(-30f, -10f)] public float VoiceLoudness = -23.5f;   // 2026-12-09: 2.5 dB down (the user)
        [Tooltip("How far music, effects (with the soldiers' shouts) and ambience go down under a line (dB).")]
        [Range(-30f, 0f)] public float VoiceDipMusic = -6f;
        [Range(-30f, 0f)] public float VoiceDipEffects = -4f;
        [Range(-30f, 0f)] public float VoiceDipAmbience = -5f;

        [Header("Cutscenes")]
        [Tooltip("Seconds into each CAM_Swoosh clip where its peak sits: a swoosh starts this long before its camera cut.")]
        public float SwooshPeak = 0.6f;
        [Tooltip("Hard cuts: where the swoosh peaks, in seconds after the cut (negative: before it). 0 = on the cut.")]
        public float SwooshCutOffset = 0f;
        [Tooltip("Camera moves: where the swoosh peaks, in seconds after the move starts. Smaller: the swoosh comes earlier.")]
        [Min(0f)] public float SwooshMovePeakAt = 0.6f;
        [Tooltip("Volume of the swooshes on the intro's climb moves (the hard cuts play at full volume).")]
        [Range(0f, 1f)] public float SwooshSoftVolume = 0.55f;
        [Tooltip("A swoosh flies through the stereo field like a fly-by (2026-12-02, the professor: the swooshes were plain): how far left and right it goes (0 = centre, 1 = full).")]
        [Range(0f, 1f)] public float SwooshPan = 0.8f;
        [Tooltip("Pitch glide through a swoosh, like something passing the camera: up before the peak, down after it.")]
        [Range(0f, 0.2f)] public float SwooshDoppler = 0.06f;
        [Tooltip("Seconds before and after the peak over which the swoosh travels.")]
        [Min(0.05f)] public float SwooshSweep = 0.5f;
        [Tooltip("Swooshes made in code (VantageWhoosh, 2026-12-07): each one is built for its moment, its peak exactly on the cut or the move. Off: the CAM_Swoosh clips play as before.")]
        public bool ProceduralSwoosh = true;
        [Tooltip("Volume of the swooshes made in code, on top of CAM_Swoosh's Volume.")]
        [Range(0f, 2f)] public float WhooshVolume = 0.8f;
        [Tooltip("Longest build-up before a swoosh's peak (seconds); when the peak is nearer, the build-up is shorter.")]
        [Min(0.05f)] public float WhooshRise = 0.5f;
        [Tooltip("Tail after the peak: a hard cut (short and bright) ...")]
        [Min(0.05f)] public float WhooshFallCut = 0.3f;
        [Tooltip("... and a camera move (longer, it trails off).")]
        [Min(0.05f)] public float WhooshFallMove = 0.7f;
        [Tooltip("Pitch of a swoosh where it starts and ends (Hz) ...")]
        [Min(40f)] public float WhooshLow = 250f;
        [Tooltip("... and at its peak (Hz). Higher: airier, sharper.")]
        [Min(100f)] public float WhooshHigh = 2200f;
        [Tooltip("The low layer that gives a swoosh weight (0 = none).")]
        [Range(0f, 1f)] public float WhooshBody = 0.5f;
        [Tooltip("How different each swoosh is from the last (pitch range, sharpness, weight, flutter); 0 = all alike.")]
        [Range(0f, 1f)] public float WhooshVariety = 0.7f;
        [Tooltip("Softer swooshes (2026-12-09, the user: a bit hard): the top is cut above this frequency (Hz); lower is softer.")]
        [Min(500f)] public float WhooshSoften = 3200f;
        [Tooltip("... the build-up and the peak are rounded over this many seconds (no hard corner on the cut) ...")]
        [Range(0.001f, 0.2f)] public float WhooshSmooth = 0.04f;
        [Tooltip("... and the loudest moments are pressed down (0 = no compression, 1 = a lot).")]
        [Range(0f, 1f)] public float WhooshCompress = 0.5f;
        [Tooltip("The alarm siren's room (2026-12-09, the user: it should tell the room something): echo delay (ms), ...")]
        [Range(10f, 1000f)] public float SirenEchoDelay = 190f;
        [Tooltip("... how much of each echo comes back, ...")]
        [Range(0f, 0.9f)] public float SirenEchoDecay = 0.35f;
        [Tooltip("... how loud the echoes are against the siren itself, ...")]
        [Range(0f, 1f)] public float SirenEchoWet = 0.3f;
        [Tooltip("... and the reverb tail on it (s; 0 = none).")]
        [Range(0f, 6f)] public float SirenReverbDecay = 2.2f;
        [Tooltip("A soldier going down: a CAM_Impact hit (2026-12-09, the user: \"wow, I just dropped this dude\"), relative to its event volume ...")]
        [Range(0f, 1f)] public float KillImpactVolume = 0.7f;
        [Tooltip("... at most once this often (s), so a grenade that drops three is one hit.")]
        public float KillImpactGap = 0.35f;
        [Tooltip("A grenade (GRENADE_Explosion): within this distance (m) a low CAM_Impact thump is added under the blast, ...")]
        public float GrenadeThumpReach = 18f;
        [Range(0f, 1f)] public float GrenadeThumpVolume = 0.8f;
        [Tooltip("... and debris falls after it (AMB_Debris, this many seconds later).")]
        public float GrenadeDebrisDelay = 0.45f;
        [Tooltip("Close blasts press the music and ambience down for a moment (dB at the blast, back over GrenadeDuckTime s).")]
        [Range(-24f, 0f)] public float GrenadeDuck = -9f;
        public float GrenadeDuckTime = 1.6f;
        [Tooltip("The CAM_Impact boom on the intro's camera moves that have no swoosh (the swing to the deserter, the climb "
                 + "stops, the move up to the helipad), relative to its event volume (2026-12-08, the user).")]
        [Range(0f, 1f)] public float MoveBoomVolume = 0.6f;
        [Tooltip("In a cutscene, footsteps and a body falling carry this many times further (the intro's deserter is heard from the camera).")]
        [Min(1f)] public float CinematicReach = 5f;

        [Header("Fades (seconds)")]
        public float SirenFade = 1.5f;
        [Tooltip("The siren settles under the fight (2026-12-02, the professor: the player must focus on the fight): seconds at full volume, ...")]
        public float SirenSettleAfter = 6f;
        [Tooltip("... seconds it takes to go down, ...")]
        public float SirenSettleTime = 15f;
        [Tooltip("... and the volume it stays at (fraction of its Sound Board volume).")]
        [Range(0f, 1f)] public float SirenSettleVolume = 0.35f;
        [Tooltip("A cleared level: music and ambience fade out in this many seconds, ...")]
        public float ClearSilenceFade = 0.4f;
        [Tooltip("... stay silent this long (2026-12-02, the professor: a moment of silence before the mood changes); then the ambience comes back, ...")]
        public float ClearSilence = 2.5f;
        [Tooltip("... over this many seconds (the music too, when it returns).")]
        public float ClearReturn = 2f;
        [Tooltip("The music stays away until the player is on the second flight up (2026-12-09, the user): this far of the way from the cleared floor to the next (0.5 = the landing between the flights); then the stinger plays and the music comes back.")]
        [Range(0.1f, 1f)] public float ClearClimbFraction = 0.6f;
        [Tooltip("BOSS_Reveal fading out as the fight starts.")]
        public float RevealFade = 2.5f;
        [Tooltip("The title screen helicopter's rotor after Play.")]
        public float MenuRotorFade = 1f;
    }

    /// <summary>
    /// Every sound event of the game (Assets/Audio/VantageSoundBank.asset). Built and filled from the WAVs in
    /// Assets/Audio by Vantage → Audio → Refresh Sound Bank; the settings per event and the Tuning are edited here or
    /// in the Sound Board (Vantage → Audio → Sound Board).
    /// </summary>
    [CreateAssetMenu(menuName = "Vantage/Sound Bank")]
    public class VantageSoundBank : ScriptableObject
    {
        public List<SoundEvent> Events = new List<SoundEvent>();
        public SoundTuning Tuning = new SoundTuning();

        private Dictionary<string, SoundEvent> byName;

        public SoundEvent Find(string name)
        {
            if (byName == null || byName.Count != Events.Count)
            {
                byName = new Dictionary<string, SoundEvent>(Events.Count);
                foreach (var e in Events)
                    if (e != null && !string.IsNullOrEmpty(e.Name)) byName[e.Name] = e;
            }
            return name != null && byName.TryGetValue(name, out var found) ? found : null;
        }

        private void OnValidate() => byName = null;
    }
}
