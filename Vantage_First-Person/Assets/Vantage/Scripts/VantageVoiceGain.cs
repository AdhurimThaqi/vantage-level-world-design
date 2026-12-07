using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Raises a voice recording to the game's speech loudness (an AudioSource's volume can only lower it). The gain is
    /// held so the recording's peak stays under full scale (VantageVoice), so nothing is shaped: until 2026-12-02 a soft
    /// limiter bent the louder words, which the professor heard as an effect on the voice. Set by VantageVoice per line.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VantageVoiceGain : MonoBehaviour
    {
        /// <summary>Linear gain; written on the main thread, read on the audio thread.</summary>
        public volatile float Gain = 1f;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var gain = Gain;
            if (gain == 1f) return;
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
        }
    }
}
