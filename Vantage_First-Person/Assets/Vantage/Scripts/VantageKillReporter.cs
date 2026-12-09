using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Reports a Cover Shooter character's death (e.g. a soldier) to VantageEvents for the playtest log.
    /// </summary>
    [RequireComponent(typeof(CharacterHealth))]
    public class VantageKillReporter : MonoBehaviour
    {
        public string EnemyName = "Soldier";
        /// <summary>Seconds from the death to the body hitting the ground (BODY_Fall).</summary>
        public static float BodyFallDelay => VantageAudio.Tuning.BodyFallDelay;

        private CharacterHealth health;
        private bool reported;

        private void Awake()
        {
            health = GetComponent<CharacterHealth>();
        }

        private void Update()
        {
            if (reported || health.Health > 0)
                return;

            reported = true;
            VantageEvents.RaiseEnemyKilled(EnemyName, transform.position);
            VantageAudio.PlayDelayed(VantageSounds.BodyFall, transform.position, BodyFallDelay);
            dropImpact();
        }

        private static float lastImpact = -100f;

        /// <summary>A CAM_Impact hit as a soldier goes down (2026-12-09, the user: "wow, I just dropped this dude"): 2D, at
        /// Tuning.KillImpactVolume, at most once per KillImpactGap (several at once are one hit), never in a cutscene.</summary>
        private static void dropImpact()
        {
            var tuning = VantageAudio.Tuning;
            if (VantageCinematic.Active || Time.unscaledTime - lastImpact < tuning.KillImpactGap) return;
            lastImpact = Time.unscaledTime;
            var hit = VantageAudio.Play2D(VantageSounds.CamImpact);
            if (hit != null) hit.volume *= tuning.KillImpactVolume;
        }
    }
}
