using System;

namespace Clube.Core
{
    /// <summary>
    /// A wooden flute's voice (GL933): plays a <see cref="FluteTune"/> once through as samples that loop without a seam
    /// (each note fades in and out, and the tune ends on a rest). A note is a soft sine with a little second and third
    /// harmonic, a breathy hiss on its start and a vibrato that comes in as it's held. Mono at
    /// <see cref="SoundSynth.SampleRate"/>, peaks at most 0.6. Plain math, made when first played.
    /// </summary>
    public static class FluteSynth
    {
        private const float TwoPi = (float)(Math.PI * 2d);
        private const float Attack = 0.045f;
        private const float Release = 0.07f;

        /// <summary>The tune once through, its notes multiplied by <paramref name="pitch"/>.</summary>
        public static float[] Play(FluteTune tune, float pitch, int seed)
        {
            var random = new Random(seed);
            int rate = SoundSynth.SampleRate;
            int length = Math.Max(1, (int)(tune.Seconds * rate));
            var samples = new float[length];
            float breath = 0f;
            int start = 0;
            foreach (FluteNote note in tune.Notes)
            {
                int count = (int)(note.Beats * tune.BeatSeconds * rate);
                if (!note.IsRest)
                {
                    float hz = tune.RootHz * pitch * (float)Math.Pow(2d, note.Semitone / 12d);
                    float seconds = (float)count / rate;
                    float phase = 0f;
                    for (int i = 0; i < count && start + i < length; i++)
                    {
                        float t = (float)i / rate;
                        float envelope = Math.Min(1f, t / Attack) * Math.Min(1f, Math.Max(0f, seconds - t) / Release);
                        // Vibrato grows in after a quarter second, five times a second, a third of a semitone deep.
                        float vibrato = 1f + 0.01f * Math.Min(1f, Math.Max(0f, t - 0.25f) * 2f) * (float)Math.Sin(TwoPi * 5.2f * t);
                        phase += TwoPi * hz * vibrato / rate;
                        float tone = (float)Math.Sin(phase) + 0.28f * (float)Math.Sin(phase * 2f) + 0.08f * (float)Math.Sin(phase * 3f);
                        // Breath: noise smoothed into a hiss, strongest as the note starts.
                        breath = breath * 0.7f + (float)(random.NextDouble() * 2d - 1d) * 0.3f;
                        float chiff = 0.06f + 0.25f * (float)Math.Exp(-t * 18f);
                        samples[start + i] = envelope * (tone * 0.75f + breath * chiff);
                    }
                }
                start += count;
            }
            return SoundSynth.Normalize(samples, 0.6f);
        }
    }
}
