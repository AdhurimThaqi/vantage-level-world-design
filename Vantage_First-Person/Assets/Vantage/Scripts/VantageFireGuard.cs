using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Keeps the player's gun answering the trigger (2026-11-30, tester feedback: "when I aim it sometimes doesn't
    /// shoot"). The lost clicks are fixed in ThirdPersonInput and the wall distance in CharacterMotor; this catches
    /// what is left and says why in the log: in cover, when the trigger is held and no shot comes (the template waits
    /// for a corner that may not be there), the player steps out and stays out until the buttons are released; a reload
    /// whose animation was lost is finished. Added to the player by VantageThirdPersonPlayer.
    /// </summary>
    public class VantageFireGuard : MonoBehaviour
    {
        [Tooltip("The trigger held this long with a loaded gun and no shot counts as stuck (seconds, or 1.4 shots' time if longer).")]
        public float StuckAfter = 0.7f;
        [Tooltip("A reload that runs longer than this has lost its animation.")]
        public float ReloadLimit = 5f;

        /// <summary>The gun is held up by a wall right in front (the HUD says so).</summary>
        public bool TooClose => motor != null && controller != null && motor.IsWeaponBlocked && (controller.FireInput || controller.ZoomInput);

        private CharacterMotor motor;
        private ThirdPersonController controller;
        private BaseGun gun;
        private int loaded;
        private float stuck, reloading, released;
        private bool logged, outOfCover, held, heldLoaded, heldFired;

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            controller = GetComponent<ThirdPersonController>();
        }

        private string state(BaseGun gun)
        {
            var aim = motor.AimTarget - transform.position;
            return $"{(gun != null ? gun.Name : "no gun")}, allowed {gun != null && gun.IsAllowed}, aim point {aim.magnitude:0.0} m at {Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(aim, Vector3.up)):0} deg, " +
                   $"cover {motor.IsInCover} (tall {motor.IsInTallCover}), wall {motor.IsWeaponBlocked}, hit {motor.IsGettingHit}, changing {motor.IsChangingWeaponOrHasJustChanged}, ready {motor.IsGunReady}, " +
                   $"grounded {motor.IsGrounded}, rolling {motor.IsRolling}, climbing {motor.IsClimbingOrVaulting}, sprint {motor.IsSprinting}, grenade {motor.HasGrenadeInHand}, " +
                   $"aiming {motor.IsAimingGun} (before {motor.WasAimingGun}), zoom {motor.IsZooming}, input {controller.FireInput}/{controller.ZoomInput}, at {transform.position}.";
        }

        private void LateUpdate()
        {
            if (motor == null || controller == null || !motor.IsAlive || VantageCinematic.Active || Time.deltaTime <= 0f) return;

            reloading = motor.IsLoadingMagazine ? reloading + Time.deltaTime : 0f;
            if (reloading > ReloadLimit)
            {
                reloading = 0f;
                motor.InputEndMagazineLoad();
                Debug.Log("[Vantage] Fire guard: a reload had lost its animation and was finished.");
            }

            var gun = motor.IsEquipped ? motor.Weapon.Gun : null;
            var loaded = gun != null ? gun.LoadedBulletsLeft : 0;
            var fired = gun == null || gun != this.gun || loaded != this.loaded;
            this.gun = gun;
            this.loaded = loaded;

            var wants = controller.FireInput && gun != null && loaded > 0 && !motor.IsReloading;
            stuck = wants && !fired ? stuck + Time.deltaTime : 0f;

            // A click that ended without a shot (kept alive by ThirdPersonInput for its FireBuffer): logged with the reason.
            if (controller.FireInput && !held) { heldLoaded = wants; heldFired = false; }
            if (controller.FireInput) { heldLoaded &= wants || fired; heldFired |= fired; }
            else if (held && heldLoaded && !heldFired && !fired && !logged) Debug.Log($"[Vantage] Fire guard: click lost: {state(gun)}");
            held = controller.FireInput;
            if (stuck <= 0f) logged = false;
            if (gun != null && stuck > Mathf.Max(StuckAfter, 1.4f / Mathf.Max(0.1f, gun.Rate)))
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log($"[Vantage] Fire guard: trigger held, no shot: {state(gun)}");
                }
                if (motor.IsInCover && controller.AutoTakeCover)
                {
                    controller.AutoTakeCover = false;
                    outOfCover = true;
                    motor.InputLeaveCover();
                }
            }

            released = controller.FireInput || controller.ZoomInput ? 0f : released + Time.deltaTime;
            if (outOfCover && released > 0.5f)
            {
                outOfCover = false;
                controller.AutoTakeCover = true;
            }
        }
    }
}
