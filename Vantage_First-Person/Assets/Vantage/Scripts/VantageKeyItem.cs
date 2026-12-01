using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The level 2 key (L2_PICKUP_Key): floats and turns on the desk with a small light so it reads from the door;
    /// when the player takes it (VantagePickup) it flies into the player's hands, shrinking, and is gone.
    /// </summary>
    public class VantageKeyItem : MonoBehaviour
    {
        public float FloatHeight = 0.08f;
        public float FloatSpeed = 1f;
        public float SpinSpeed = 90f;
        public float FlyTime = 0.35f;

        private Vector3 home, scale, flyFrom;
        private float flyStart = -1f;
        private Light lamp;
        private VantagePickup pickup;

        /// <summary>How far above where it lies it stays at its lowest.</summary>
        public float Clearance = 0.04f;

        private void Awake()
        {
            pickup = GetComponent<VantagePickup>();
            home = transform.position;
            scale = transform.localScale;
            lamp = GetComponentInChildren<Light>();
        }

        private void OnEnable() => VantageEvents.ItemPickedUp += onPicked;
        private void OnDisable() => VantageEvents.ItemPickedUp -= onPicked;

        private void onPicked(string item)
        {
            if (flyStart >= 0 || pickup == null || item != pickup.item) return;
            flyStart = Time.time;
            flyFrom = transform.position;
            VantageAudio.Play(VantageSounds.KeyPickup, transform.position);
            if (lamp != null) lamp.enabled = false;
            VantageEvents.RaiseMessage(item + " acquired");
        }

        private void Update()
        {
            if (flyStart < 0)
            {
                transform.position = home + Vector3.up * (Clearance + (1f + Mathf.Sin(Time.time * FloatSpeed * Mathf.PI * 2f)) * FloatHeight);   // only up: below is the desk
                transform.Rotate(Vector3.up, SpinSpeed * Time.deltaTime, Space.World);
                return;
            }
            var t = Mathf.Clamp01((Time.time - flyStart) / FlyTime);
            var player = VantageEvents.ActivePlayer();
            var to = player != null ? VantagePhysics.AimPoint(player) : flyFrom;
            // Up in an arc, then into the hands.
            transform.position = Vector3.Lerp(flyFrom, to, t * t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f;
            transform.localScale = scale * (1f - t * 0.8f);
            transform.Rotate(Vector3.up, SpinSpeed * 4f * Time.deltaTime, Space.World);
            if (t >= 1f) gameObject.SetActive(false);
        }
    }
}
