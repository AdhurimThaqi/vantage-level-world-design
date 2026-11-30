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
        }
    }
}
