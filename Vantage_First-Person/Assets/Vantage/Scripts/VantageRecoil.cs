using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The player's recoil (2026-12-07, the user: the aim's kick was plain). The template kicked every gun the same
    /// 1.5° up and 0.25° always to the right, then slid back at a fixed speed. Here each shot kicks up by a random amount
    /// and to a random side; the rifle's kicks build up while it is held (and climb a little) and the pistol kicks
    /// harder but singly; aiming (zoom) steadies it. The aim snaps up at once, holds a moment, then eases back
    /// (fast at first, then gently), so the sight settles where it was. Only the player's own guns: their template
    /// recoil and recovery are switched off and this drives CharacterMotor.InputRecoil instead. Added by
    /// VantageThirdPersonPlayer.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor))]
    public class VantageRecoil : MonoBehaviour
    {
        [System.Serializable]
        public struct Kick
        {
            [Tooltip("Degrees up per shot (random between).")]
            public Vector2 Up;
            [Tooltip("Degrees sideways per shot, left or right at random (random between).")]
            public Vector2 Side;
            [Tooltip("Each shot fired in quick succession kicks this much more (fraction), up to Build.")]
            public float BuildPerShot;
            public float Build;
            [Tooltip("Camera shake per shot (the template's shake).")]
            public float Shake;
            public float ShakeTime;
        }

        public Kick Pistol = new Kick { Up = new Vector2(1.6f, 2.3f), Side = new Vector2(0.1f, 0.5f), BuildPerShot = 0.05f, Build = 1.2f, Shake = 0.6f, ShakeTime = 0.18f };
        public Kick Rifle = new Kick { Up = new Vector2(0.55f, 0.9f), Side = new Vector2(0.05f, 0.35f), BuildPerShot = 0.07f, Build = 1.6f, Shake = 0.35f, ShakeTime = 0.12f };
        [Tooltip("Kicks while aiming (zoomed) are this much of the full kick.")]
        [Range(0f, 1f)] public float AimedKick = 0.7f;
        [Tooltip("Shots closer together than this count as one burst (the kick builds up).")]
        public float BurstGap = 0.25f;
        [Tooltip("The aim holds after a kick this long before it settles.")]
        public float Hold = 0.06f;
        [Tooltip("How fast the aim settles back (higher: quicker). 12 is about 0.25 s.")]
        public float Settle = 12f;
        [Tooltip("How much of a burst's climb stays (the rest settles back); 0 = always back to where it was.")]
        [Range(0f, 0.5f)] public float Keep = 0f;

        private CharacterMotor motor;
        private float lastShot = -10f, build = 1f, drift;

        private void Start()
        {
            motor = GetComponent<CharacterMotor>();
            foreach (var gun in GetComponentsInChildren<BaseGun>(true))
            {
                var recoil = gun.Recoil;
                recoil.Vertical = 0f;
                recoil.Horizontal = 0f;
                recoil.RecoveryRate = 0f;   // the motor's own linear recovery off: ours eases back
                recoil.ShakeIntensity = 0f;
                gun.Recoil = recoil;
                var g = gun;
                gun.Fired += () => onFired(g);
            }
        }

        private void onFired(BaseGun gun)
        {
            if (motor == null || !motor.IsAlive) return;
            var kick = gun.name.StartsWith("Pistol") ? Pistol : Rifle;
            var now = Time.time;
            build = now - lastShot < BurstGap ? Mathf.Min(kick.Build, build + kick.BuildPerShot) : 1f;
            if (now - lastShot >= BurstGap) drift = Random.value < 0.5f ? -1f : 1f;   // a burst leans to one side, a little
            lastShot = now;

            var aimed = motor.IsZooming ? AimedKick : 1f;
            var up = Random.Range(kick.Up.x, kick.Up.y) * build * aimed;
            var side = Random.Range(kick.Side.x, kick.Side.y) * (Random.value < 0.7f ? drift : -drift) * aimed;
            motor.InputRecoil(up, side);
            if (kick.Shake > 0f) ThirdPersonCamera.Shake(motor, kick.Shake * aimed, kick.ShakeTime);
        }

        private void Update()
        {
            if (motor == null || Time.deltaTime <= 0f) return;
            if (Time.time - lastShot < Hold) return;
            var v = motor.VerticalRecoil;
            var h = motor.HorizontalRecoil;
            if (Mathf.Abs(v) < 0.001f && Mathf.Abs(h) < 0.001f) return;
            var firing = Time.time - lastShot < BurstGap;
            var k = 1f - Mathf.Exp(-Settle * Time.deltaTime);
            // While a burst goes on, part of the climb stays (Keep); once it stops, all of it settles.
            var floor = firing ? Keep : 0f;
            motor.InputRecoil(-(v - v * floor) * k, -(h - h * floor) * k);
        }
    }
}
