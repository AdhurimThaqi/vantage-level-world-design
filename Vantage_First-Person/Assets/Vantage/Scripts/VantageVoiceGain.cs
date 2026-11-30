using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Raises a voice recording to the game's speech loudness (an AudioSource's volume can only lower it), with a soft
    /// limit so the louder words don't clip. The recordings stay as they are. Set by VantageVoice for each line.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VantageVoiceGain : MonoBehaviour
    {
        /// <summary>Linear gain; written on the main thread, read on the audio thread.</summary>
        public volatile float Gain = 1f;

        private const float Knee = 0.7f;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var gain = Gain;
            for (int i = 0; i < data.Length; i++)
            {
                var x = data[i] * gain;
                var size = x < 0f ? -x : x;
                if (size > Knee)
                {
                    // Above the knee the curve bends towards 1 and never reaches it.
                    var over = (size - Knee) / (1f - Knee);
                    size = Knee + (1f - Knee) * (over / (1f + over));
                    x = x < 0f ? -size : size;
                }
                data[i] = x;
            }
        }
    }
}
