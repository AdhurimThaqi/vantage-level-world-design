using CoverShooter;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vantage
{
    /// <summary>
    /// Player-side rules for the Cover Shooter character: AI team, damage flash, death and level restart.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor))]
    public class VantageThirdPersonPlayer : MonoBehaviour
    {
        [Tooltip("AI team. Enemies use side 0.")]
        public int Side = 1;
        public float RestartDelay = 3f;
        public float DamageFlashTime = 0.35f;

        [Header("Health")]
        [Tooltip("The template character has 400 HP and regenerates 5 HP per second, more than a drone deals, so he could never die. This replaces it.")]
        public float MaxHealth = 100f;
        [Tooltip("Health regenerated per second, but only after a few seconds without taking damage: staying in cover pays off, standing in fire does not.")]
        public float RegenPerSecond = 4f;
        public float RegenDelay = 6f;
        [Tooltip("Regeneration stops at this fraction of max health, so damage taken still matters later.")]
        [Range(0, 1)] public float RegenCap = 0.6f;

        private CharacterMotor motor;
        private CharacterHealth health;
        private float previousHealth;
        private float lastDamage = -100f, protectedUntil = -1f;
        private bool dead;

        /// <summary>
        /// Time the player last lost health, for the HUD.
        /// </summary>
        public float LastDamageTime => lastDamage;

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            health = GetComponent<CharacterHealth>();
            var actor = GetComponent<BaseActor>();
            if (actor != null)
                actor.Side = Side;
            if (health != null)
            {
                health.MaxHealth = MaxHealth;
                health.Health = MaxHealth;
                health.Regeneration = 0f;
                health.IsTakingDamage = true;
                previousHealth = health.Health;
            }

            if (GetComponent<VantageFireGuard>() == null)
                gameObject.AddComponent<VantageFireGuard>();
            if (GetComponent<VantagePlayerHUD>() == null)
                gameObject.AddComponent<VantagePlayerHUD>();
            if (GetComponent<VantageGrenades>() == null)
                gameObject.AddComponent<VantageGrenades>();
            if (GetComponent<VantageRecoil>() == null)
                gameObject.AddComponent<VantageRecoil>();

            // The avatar's hair and clothes are separate skinned meshes with their own (bind-pose) bounds: depending on
            // the camera's angle, occlusion culling hid them behind the stairs and walls next to the player, and stale
            // bounds left the frustum (2026-11-25: hair and shirt vanished while the body stayed). The player is
            // always in view, so never cull it: exact bounds every frame, no dynamic occlusion.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.allowOcclusionWhenDynamic = false;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
        }

        /// <summary>No damage for a few seconds (restart at a checkpoint), so the player can look around first.</summary>
        public void Protect(float seconds)
        {
            if (health == null || seconds <= 0f) return;
            protectedUntil = Time.time + seconds;
            health.IsTakingDamage = false;
        }

        /// <summary>Alive and below full health (a health kit only takes itself when it helps).</summary>
        public bool Hurt => !dead && health != null && motor != null && motor.IsAlive && health.Health < MaxHealth - 0.5f;

        /// <summary>Back to full health (VantageHealthKit).</summary>
        public void Heal()
        {
            if (health == null || dead) return;
            health.Health = MaxHealth;
            previousHealth = MaxHealth;
        }

        /// <summary>True while the restart protection lasts.</summary>
        public bool Protected => protectedUntil > 0f;

        /// <summary>Ends the protection now (also used by the autoplay bot, which switches this component off).</summary>
        public void EndProtection()
        {
            if (protectedUntil <= 0f) return;
            protectedUntil = -1f;
            // A camera takeover switches damage off itself and gives it back when it ends.
            if (health != null && !VantageCinematic.Active) health.IsTakingDamage = true;
        }

        private void Update()
        {
            if (protectedUntil > 0f && Time.time >= protectedUntil)
                EndProtection();

            if (health != null)
            {
                if (health.Health < previousHealth)
                    lastDamage = Time.time;

                if (!dead && motor.IsAlive && Time.time - lastDamage > RegenDelay && health.Health < MaxHealth * RegenCap)
                    health.Health = Mathf.Min(MaxHealth * RegenCap, health.Health + RegenPerSecond * Time.deltaTime);

                previousHealth = health.Health;
            }

            if (!dead && !motor.IsAlive)
            {
                dead = true;
                VantageEvents.RaisePlayerDied("health reached zero", transform.position);
                VantageAudio.PlayDelayed(VantageSounds.BodyFall, transform.position, VantageKillReporter.BodyFallDelay);
                Invoke(nameof(restart), RestartDelay);
            }
        }

        private void restart() => VantageRun.ReloadLevel();

        /// <summary>
        /// True once the player has died and the restart is pending. The damage flash and death screen are drawn by VantagePlayerHUD.
        /// </summary>
        public bool IsDead => dead;
    }
}
