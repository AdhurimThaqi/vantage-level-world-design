using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The grenade explosion's sound (2026-12-09, the user's Grenade_Explosion take; the template's explosion prefab had
    /// an empty AudioSource, so grenades went off silently). Called by the template's Grenade.explode (VANTAGE change).
    /// Layers, all numbers in SoundTuning (Grenade*):
    /// - the blast itself, GRENADE_Explosion, 3D at the grenade (random pitch from the bank, far distance, SFX reverb send);
    /// - close by (GrenadeThumpReach), a low CAM_Impact thump in 2D under it, louder the closer it is: the body hit;
    /// - debris falling after it (AMB_Debris, GrenadeDebrisDelay) at the blast;
    /// - close by, the music and ambience pressed down for a moment (VantageAudio.Duck), so the blast stands out.
    /// </summary>
    public static class VantageGrenadeBlast
    {
        public static void Play(Vector3 at)
        {
            var tuning = VantageAudio.Tuning;
            VantageAudio.Play(VantageSounds.GrenadeExplosion, at);
            var listener = VantageEvents.ActivePlayer();
            var distance = listener != null ? Vector3.Distance(listener.transform.position, at) : float.MaxValue;
            var near = tuning.GrenadeThumpReach > 0f ? Mathf.Clamp01(1f - distance / tuning.GrenadeThumpReach) : 0f;
            if (near > 0f)
            {
                var thump = VantageAudio.Play2D(VantageSounds.CamImpact);
                if (thump != null) { thump.volume *= tuning.GrenadeThumpVolume * near; thump.pitch *= 0.8f; }
                VantageAudio.Duck(tuning.GrenadeDuck * near, tuning.GrenadeDuckTime);
            }
            if (VantageAudio.Has(VantageSounds.AmbDebris))
                VantageAudio.PlayDelayed(VantageSounds.AmbDebris, at + Vector3.up, tuning.GrenadeDebrisDelay);
        }
    }
}
