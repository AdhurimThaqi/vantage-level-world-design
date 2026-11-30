using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Every camera takeover (the intro, the extraction) goes through here. Begin switches off the player's input
    /// and damage and the camera's follow and wall fade; End puts back exactly what Begin switched off, so a part
    /// that was already off (the autoplay bot drives the player without input) stays off.
    /// </summary>
    public static class VantageCinematic
    {
        public static bool Active { get; private set; }

        private static ThirdPersonInput input;
        private static CharacterHealth health;
        private static Behaviour follow, fader, crosshair;

        public static void Begin()
        {
            if (Active) return;
            Active = true;
            var player = VantageEvents.ActivePlayer();
            if (player != null)
            {
                input = switchOff(player.GetComponent<ThirdPersonInput>());
                // Buttons held at that moment would stay held (2026-11-30: the player kept aiming through the ending).
                var controller = player.GetComponent<ThirdPersonController>();
                if (controller != null) controller.FireInput = controller.ZoomInput = controller.ScopeInput = false;
                var health = player.GetComponent<CharacterHealth>();
                if (health != null && health.IsTakingDamage) { health.IsTakingDamage = false; VantageCinematic.health = health; }
            }
            var cam = Camera.main;
            if (cam != null)
            {
                follow = switchOff(cam.GetComponent<ThirdPersonCamera>());
                fader = switchOff(cam.GetComponent<VantageCameraFader>());
                crosshair = switchOff(cam.GetComponent<Crosshair>());   // its fade stops with the camera: it stayed on screen
            }
            VantageEvents.RaiseCinematicStarted();
        }

        public static void End()
        {
            if (!Active) return;
            Active = false;
            if (input != null) input.enabled = true;
            if (health != null) health.IsTakingDamage = true;
            if (follow != null) follow.enabled = true;
            if (fader != null) fader.enabled = true;
            if (crosshair != null) crosshair.enabled = true;
            forget();
            VantageEvents.RaiseCinematicEnded();
        }

        private static T switchOff<T>(T part) where T : Behaviour
        {
            if (part == null || !part.enabled) return null;
            part.enabled = false;
            return part;
        }

        private static void forget()
        {
            input = null;
            health = null;
            follow = null;
            fader = null;
            crosshair = null;
        }

        // Play mode can be entered without a domain reload: start every play session without a takeover. A scene
        // reload (death, play again after the extraction) brings a fresh player and camera, so it ends any takeover.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void clearOnPlay()
        {
            Active = false;
            forget();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= onSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += onSceneLoaded;
        }

        private static void onSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            Active = false;
            forget();
        }
    }
}
