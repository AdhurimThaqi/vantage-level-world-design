using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// The cutscene swooshes, made in code (2026-12-07, the user's request: the clips felt plain and their timing was
    /// a guess). Each swoosh is built for its moment: it builds up over exactly the time left until its peak (the
    /// camera cut, or the middle of a camera move), so the peak always lands on the picture. Two band-passed noises
    /// sweep up in pitch toward the peak and fall after it like something passing the camera, a low layer gives it
    /// weight, and it travels from one side of the stereo field to the other through the peak. A hard cut gets a
    /// short, bright tail; a move a longer, softer one. All numbers are in SoundTuning (the Sound Board's Tuning tab).
    /// </summary>
    public static class VantageWhoosh
    {
        /// <summary>A swoosh clip: 'rise' seconds to its peak, then 'fall' seconds out, from 'side' (-1 left, 1 right) to the other.</summary>
        public static AudioClip Make(float rise, float fall, bool cut, float side, int seed)
        {
            var tuning = VantageAudio.Tuning;
            var rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            rise = Mathf.Max(0.02f, rise);
            fall = Mathf.Max(0.05f, fall);
            var count = Mathf.CeilToInt((rise + fall) * rate) + 64;
            var data = new float[count * 2];
            var random = new System.Random(seed);

            // Every swoosh its own character (2026-12-08, the user: don't repeat the same swoosh): pitch range,
            // sharpness, how it speeds up and trails, its weight and a flutter, all drawn from its seed within
            // Tuning.WhooshVariety.
            float vary(float amount) => 1f + ((float)random.NextDouble() * 2f - 1f) * amount * tuning.WhooshVariety;
            var low = Mathf.Max(40f, tuning.WhooshLow * vary(0.35f));
            var high = Mathf.Max(low * 1.5f, tuning.WhooshHigh * (cut ? 1.2f : 1f) * vary(0.4f));
            var end = low * 1.4f * vary(0.3f);
            var sharp = vary(0.35f);
            var speedUp = 2.2f * vary(0.3f);
            var trail = (cut ? 3f : 2f) * vary(0.3f);
            var bodyGain = tuning.WhooshBody * vary(0.6f);
            var flutterRate = 6f + (float)random.NextDouble() * 14f;
            var flutterDepth = random.NextDouble() < 0.5 ? 0f : (float)random.NextDouble() * 0.35f * tuning.WhooshVariety;
            var width = tuning.SwooshPan;
            var left = new Band(); var right = new Band(); var left2 = new Band(); var right2 = new Band(); var body = new Band();
            var softL = new Band(); var softR = new Band(); var softL2 = new Band(); var softR2 = new Band();
            var peak = 0f; var smooth = 0f;
            // Softer (2026-12-09, the user: the swooshes were a bit hard): the envelope's corners rounded, a gentle
            // compression on the peaks and a low-pass over the top, all in SoundTuning (WhooshSmooth, WhooshCompress, WhooshSoften).
            var smoothK = 1f - Mathf.Exp(-1f / (Mathf.Max(0.001f, tuning.WhooshSmooth) * rate));
            var soften = Mathf.Max(500f, tuning.WhooshSoften);
            var squeeze = tuning.WhooshCompress * 3f;

            for (int i = 0; i < count; i++)
            {
                var t = (float)i / rate;
                float envelope, freq, x;
                if (t < rise)
                {
                    var u = t / rise;
                    envelope = Mathf.Pow(u, speedUp);                                   // speeding up toward the camera
                    freq = low * Mathf.Pow(high / low, Mathf.Pow(u, 1.6f));
                    x = u - 1f;
                }
                else
                {
                    var u = Mathf.Clamp01((t - rise) / fall);
                    envelope = Mathf.Pow(1f - u, trail);                     // a cut is gone at once, a move trails
                    freq = high * Mathf.Pow(end / high, Mathf.Pow(u, 0.6f));         // and falls in pitch as it passes
                    x = u;
                }

                // Two noises that share a part: wide, but still one object in the middle.
                var shared = noise(random);
                var a = 0.55f * shared + 0.8f * noise(random);
                var b = 0.55f * shared + 0.8f * noise(random);
                var q = (cut ? 1.6f : 1.1f) * sharp;
                envelope *= 1f - flutterDepth * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * flutterRate * t));
                smooth += (envelope - smooth) * smoothK;
                envelope = smooth;
                var l = left2.BandPass(left.BandPass(a, freq, q, rate), freq, q, rate);
                var r = right2.BandPass(right.BandPass(b, freq * 1.03f, q, rate), freq * 1.03f, q, rate);
                var weight = body.LowPass(shared, Mathf.Min(freq * 0.25f, 260f), rate) * bodyGain;

                // Equal-power pan from one side through the middle (at the peak) to the other.
                var pan = Mathf.Clamp(x, -1f, 1f) * width * side;
                var angle = (pan + 1f) * Mathf.PI * 0.25f;
                var outL = (l + weight) * envelope * Mathf.Cos(angle) * 1.414f;
                var outR = (r + weight) * envelope * Mathf.Sin(angle) * 1.414f;
                outL = softL2.LowPass(softL.LowPass(outL, soften, rate), soften, rate);
                outR = softR2.LowPass(softR.LowPass(outR, soften, rate), soften, rate);
                data[i * 2] = outL;
                data[i * 2 + 1] = outR;
                peak = Mathf.Max(peak, Mathf.Abs(outL), Mathf.Abs(outR));
            }

            // Soft compression: normalised to 1, then x / (1 + c|x|) pulls the loudest moments down more than the rest.
            var norm = peak > 0f ? 1f / peak : 0f;
            for (int i = 0; i < data.Length; i++) { var v = data[i] * norm; data[i] = v / (1f + squeeze * Mathf.Abs(v)); }
            var gain = 0.6f * (1f + squeeze);   // every swoosh peaks at the same level (0.6, was 0.7); the volume is the event's
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            var clip = AudioClip.Create("Swoosh", count, 2, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

        /// <summary>A state-variable filter (topology-preserving transform): band-pass or low-pass, with a moving frequency.</summary>
        public class Band
        {
            private float ic1, ic2;

            public float BandPass(float input, float freq, float q, int rate)
            {
                step(input, freq, q, rate, out var band, out _);
                return band;
            }

            public float LowPass(float input, float freq, int rate)
            {
                step(input, freq, 0.7f, rate, out _, out var lowPass);
                return lowPass;
            }

            private void step(float input, float freq, float q, int rate, out float band, out float lowPass)
            {
                var g = Mathf.Tan(Mathf.PI * Mathf.Min(freq, rate * 0.45f) / rate);
                var k = 1f / q;
                var a1 = 1f / (1f + g * (g + k));
                var a2 = g * a1;
                var a3 = g * a2;
                var v3 = input - ic2;
                var v1 = a1 * ic1 + a2 * v3;
                var v2 = ic2 + a2 * ic1 + a3 * v3;
                ic1 = 2f * v1 - ic1;
                ic2 = 2f * v2 - ic2;
                band = v1;
                lowPass = v2;
            }
        }
    }
}
