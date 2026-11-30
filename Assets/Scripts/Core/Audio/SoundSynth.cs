using System;

namespace Clube.Core
{
    /// <summary>The ground a footstep lands on (GL271).</summary>
    public enum StepSurface
    {
        Grass,
        Dirt,
        Stone,
        Clay,
    }

    /// <summary>What a tool hit sounds like (GL271).</summary>
    public enum HitSound
    {
        /// <summary>A metal head on stone: a ringing clink.</summary>
        Clink,

        /// <summary>A stone head on stone: a dull knock.</summary>
        Knock,

        /// <summary>An axe into wood: a hollow thunk.</summary>
        Chop,

        /// <summary>A shovel into soil: a gritty scrape.</summary>
        Scrape,

        /// <summary>A chisel: a short bright tap.</summary>
        Tap,

        /// <summary>A bare hand: a soft slap.</summary>
        Slap,

        /// <summary>A pick into rock or ore: a sharp crack, then grit crushing and gravel falling (GL280).</summary>
        Crunch,
    }

    /// <summary>
    /// Sound effects made from scratch (GL271): footsteps, tool hits, ground breaking and gathering, birdsong, and
    /// looping wind and rustling leaves, built from noise, filters, enveloped tones and sweeps, each varied by a seed.
    /// Mono samples at <see cref="SampleRate"/>, peaks at most 1; <see cref="ToWav"/> writes them as a WAV file.
    /// </summary>
    /// <remarks>Plain math; *Clube → Audio → Generate sound effects* writes the game's clips with it.</remarks>
    public static class SoundSynth
    {
        public const int SampleRate = 44100;
        private const float TwoPi = (float)(Math.PI * 2d);

        /// <summary>One footstep: a heel, then the rest of the foot.</summary>
        public static float[] Footstep(StepSurface surface, int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.26f)];
            float heel = 0f, roll = Range(random, 0.035f, 0.06f);
            switch (surface)
            {
                case StepSurface.Grass:
                    // A crunchy rustle: bright noise, a few crackles, a little weight underneath.
                    AddNoise(samples, random, heel, 0.002f, 0.05f, 0.5f, Band(2600f, 0.8f));
                    AddNoise(samples, random, roll, 0.004f, 0.07f, 0.35f, Band(3800f, 0.9f));
                    AddCrackles(samples, random, heel, 0.12f, 14, 0.25f, 4000f);
                    AddNoise(samples, random, heel, 0.002f, 0.04f, 0.3f, Low(500f));
                    break;
                case StepSurface.Dirt:
                    AddNoise(samples, random, heel, 0.002f, 0.06f, 0.6f, Low(700f));
                    AddTone(samples, heel, 75f, 60f, 0.002f, 0.05f, 0.45f);
                    AddNoise(samples, random, roll, 0.003f, 0.06f, 0.3f, Band(1500f, 0.7f));
                    break;
                case StepSurface.Stone:
                    AddNoise(samples, random, heel, 0.0008f, 0.02f, 0.55f, Band(2200f, 1.4f));
                    AddTone(samples, heel, 140f, 110f, 0.001f, 0.03f, 0.3f);
                    AddNoise(samples, random, roll, 0.004f, 0.05f, 0.35f, Band(3500f, 0.8f));
                    AddCrackles(samples, random, roll, 0.06f, 5, 0.2f, 5000f);
                    break;
                default:
                    // Clay: a soft squelch, its pitch rising as the foot lifts.
                    AddNoise(samples, random, heel, 0.003f, 0.07f, 0.55f, Low(450f));
                    AddSweptNoise(samples, random, roll, 0.12f, 350f, 1100f, 0.35f);
                    break;
            }
            return Normalize(samples, 0.9f);
        }

        /// <summary>One tool hit.</summary>
        public static float[] Hit(HitSound kind, int seed)
        {
            var random = new Random(seed);
            float[] samples;
            switch (kind)
            {
                case HitSound.Clink:
                {
                    samples = new float[Samples(0.55f)];
                    float f0 = Range(random, 950f, 1300f);
                    // Inharmonic partials, as a struck bar rings.
                    float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
                    float[] decays = { 0.28f, 0.16f, 0.08f, 0.05f };
                    float[] levels = { 0.5f, 0.35f, 0.22f, 0.12f };
                    for (int i = 0; i < ratios.Length; i++)
                    {
                        AddTone(samples, 0f, f0 * ratios[i], f0 * ratios[i], 0.0005f, decays[i], levels[i]);
                    }
                    AddNoise(samples, random, 0f, 0.0004f, 0.006f, 0.6f, Band(3200f, 1.2f));
                    AddTone(samples, 0f, 160f, 120f, 0.001f, 0.04f, 0.3f);
                    AddCrackles(samples, random, 0.01f, 0.15f, 8, 0.12f, 5000f);
                    break;
                }
                case HitSound.Knock:
                    samples = new float[Samples(0.4f)];
                    AddNoise(samples, random, 0f, 0.0006f, 0.04f, 0.6f, Band(Range(random, 700f, 1000f), 2f));
                    AddTone(samples, 0f, Range(random, 200f, 260f), 170f, 0.001f, 0.06f, 0.45f);
                    AddCrackles(samples, random, 0.01f, 0.2f, 12, 0.2f, 4000f);
                    break;
                case HitSound.Chop:
                    // An axe biting wood (GL303): a sharp, dry crack as the edge goes in, the splintering of fibres
                    // right after, and only a short, dull knock of the trunk under it, so it doesn't boom like a drum.
                    samples = new float[Samples(0.35f)];
                    AddNoise(samples, random, 0f, 0.0002f, 0.006f, 0.8f, Band(Range(random, 2200f, 3000f), 1.3f));
                    AddNoise(samples, random, 0f, 0.0004f, 0.018f, 0.5f, Band(Range(random, 900f, 1300f), 1.6f));
                    AddCrackles(samples, random, 0.004f, 0.07f, 26, 0.3f, 2600f);
                    AddCrackles(samples, random, 0.02f, 0.12f, 10, 0.16f, 4200f);
                    AddTone(samples, 0f, Range(random, 210f, 260f), 170f, 0.0008f, 0.018f, 0.28f);
                    break;
                case HitSound.Scrape:
                    samples = new float[Samples(0.4f)];
                    AddNoise(samples, random, 0f, 0.015f, 0.12f, 0.5f, Band(Range(random, 1000f, 1400f), 0.9f));
                    AddCrackles(samples, random, 0.01f, 0.2f, 20, 0.18f, 3000f);
                    AddNoise(samples, random, 0f, 0.002f, 0.05f, 0.4f, Low(400f));
                    break;
                case HitSound.Tap:
                    samples = new float[Samples(0.3f)];
                    float tap = Range(random, 1900f, 2400f);
                    AddTone(samples, 0f, tap, tap, 0.0003f, 0.07f, 0.45f);
                    AddTone(samples, 0f, tap * 2.76f, tap * 2.76f, 0.0003f, 0.03f, 0.25f);
                    AddNoise(samples, random, 0f, 0.0003f, 0.005f, 0.5f, Band(4500f, 1f));
                    AddCrackles(samples, random, 0.005f, 0.08f, 5, 0.12f, 6000f);
                    break;
                case HitSound.Crunch:
                {
                    samples = new float[Samples(0.6f)];
                    // The point going in: a hard crack with a little weight under it.
                    AddNoise(samples, random, 0f, 0.0003f, 0.012f, 0.75f, Band(Range(random, 1500f, 2100f), 1.1f));
                    AddTone(samples, 0f, Range(random, 150f, 190f), 95f, 0.0008f, 0.045f, 0.4f);
                    AddNoise(samples, random, 0f, 0.001f, 0.05f, 0.35f, Low(420f));
                    // The rock giving way: dense grit, coarse then finer, and a few chips skittering after.
                    AddCrackles(samples, random, 0.004f, 0.12f, 70, 0.32f, 1800f);
                    AddCrackles(samples, random, 0.02f, 0.25f, 50, 0.22f, 3600f);
                    AddNoise(samples, random, 0.01f, 0.008f, 0.09f, 0.25f, Band(Range(random, 900f, 1300f), 0.7f));
                    AddCrackles(samples, random, 0.12f, 0.35f, 14, 0.16f, 5000f);
                    break;
                }
                default:
                    samples = new float[Samples(0.25f)];
                    AddNoise(samples, random, 0f, 0.002f, 0.04f, 0.6f, Low(900f));
                    AddNoise(samples, random, 0.01f, 0.003f, 0.05f, 0.25f, Band(2500f, 0.8f));
                    break;
            }
            return Normalize(samples, 0.9f);
        }

        /// <summary>
        /// A bow loosing an arrow (GL905): the string's low twang, a plucked tone that drops a little as it settles, over the
        /// dull thump of the limbs and a breath of the string's snap.
        /// </summary>
        public static float[] BowRelease(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.5f)];
            float f0 = Range(random, 105f, 135f);
            AddTone(samples, 0f, f0 * 1.15f, f0, 0.002f, 0.07f, 0.55f);
            AddTone(samples, 0f, f0 * 2.3f, f0 * 2f, 0.002f, 0.04f, 0.25f);
            AddTone(samples, 0f, f0 * 3.1f, f0 * 3f, 0.001f, 0.025f, 0.12f);
            AddNoise(samples, random, 0f, 0.001f, 0.012f, 0.45f, Band(Range(random, 1800f, 2400f), 1.1f));
            AddNoise(samples, random, 0f, 0.002f, 0.03f, 0.35f, Low(220f));
            return Normalize(samples, 0.75f);
        }

        /// <summary>An arrow flying past (GL905): a thin, quick hiss of air that swells and falls, higher than a swing's whoosh.</summary>
        public static float[] ArrowFlight(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.7f)];
            AddSweptNoise(samples, random, 0f, 0.65f, Range(random, 1500f, 1900f), Range(random, 700f, 900f), 0.45f);
            AddNoise(samples, random, 0.05f, 0.15f, 0.08f, 0.15f, Band(Range(random, 3500f, 4200f), 1.4f));
            return Normalize(samples, 0.6f);
        }

        /// <summary>The hit marker (GL905): a short, crisp double tick that says an arrow struck an animal.</summary>
        public static float[] HitMarker(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.16f)];
            float pitch = Range(random, 1900f, 2200f);
            AddTone(samples, 0f, pitch, pitch * 0.95f, 0.0005f, 0.012f, 0.6f);
            AddTone(samples, 0.045f, pitch * 1.25f, pitch * 1.2f, 0.0005f, 0.012f, 0.45f);
            AddNoise(samples, random, 0f, 0.0003f, 0.003f, 0.35f, Band(5000f, 1.5f));
            return Normalize(samples, 0.7f);
        }

        /// <summary>A swing through the air (GL302): a soft rush of wind rising and falling.</summary>
        public static float[] Whoosh(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.32f)];
            AddSweptNoise(samples, random, 0f, 0.3f, Range(random, 350f, 500f), Range(random, 1400f, 1900f), 0.5f);
            AddNoise(samples, random, 0.05f, 0.08f, 0.06f, 0.25f, Low(600f));
            return Normalize(samples, 0.7f);
        }

        /// <summary>A tool that can't work what it hit (GL302): a short, low "err" buzz, falling.</summary>
        public static float[] Err(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.26f)];
            float pitch = Range(random, 120f, 140f);
            for (int harmonic = 1; harmonic <= 5; harmonic++)
            {
                AddTone(samples, 0f, pitch * harmonic, pitch * 0.85f * harmonic, 0.01f, 0.07f, 0.5f / harmonic);
            }
            AddNoise(samples, random, 0f, 0.005f, 0.05f, 0.12f, Band(pitch * 3f, 2f));
            return Normalize(samples, 0.75f);
        }

        /// <summary>Touching the campfire (GL356): a short hiss of steam with crackles, dying away.</summary>
        public static float[] Sizzle(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.5f)];
            AddNoise(samples, random, 0f, 0.008f, 0.1f, 0.35f, Band(Range(random, 4800f, 6500f), 1.2f));
            AddCrackles(samples, random, 0f, 0.35f, 50, 0.3f, 4200f);
            return Normalize(samples, 0.7f);
        }

        /// <summary>Rock coming away: a crumble of grit falling.</summary>
        public static float[] Crumble(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.6f)];
            // Chunks cracking off, then gravel pouring and settling: crunchier than grit alone (GL280).
            AddNoise(samples, random, 0f, 0.0004f, 0.015f, 0.5f, Band(Range(random, 1200f, 1700f), 1f));
            AddCrackles(samples, random, 0f, 0.2f, 80, 0.38f, 2000f);
            AddCrackles(samples, random, 0.03f, 0.45f, 70, 0.28f, 3800f);
            AddNoise(samples, random, 0f, 0.01f, 0.18f, 0.3f, Low(350f));
            return Normalize(samples, 0.85f);
        }

        /// <summary>
        /// Ore crushed on a boulder (GL459): a heavy stone-on-stone thump with a crack on top, then grit crunching and a few
        /// fragments skittering off.
        /// </summary>
        public static float[] Crush(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.55f)];
            AddTone(samples, 0.005f, Range(random, 140f, 180f), Range(random, 70f, 90f), 0.001f, 0.09f, 0.7f);
            AddNoise(samples, random, 0.005f, 0.0003f, 0.012f, 0.8f, Band(Range(random, 1800f, 2600f), 1.6f));
            AddNoise(samples, random, 0.01f, 0.004f, 0.16f, 0.45f, Band(Range(random, 900f, 1300f), 1f));
            AddCrackles(samples, random, 0.02f, 0.3f, 60, 0.32f, 3200f);
            return Normalize(samples, 0.9f);
        }

        /// <summary>A menu button (GL491): a short, soft, woody tick.</summary>
        public static float[] Click(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.08f)];
            AddTone(samples, 0f, 1500f, 900f, 0.0005f, 0.012f, 0.6f);
            AddNoise(samples, random, 0f, 0.0003f, 0.006f, 0.3f, Band(3000f, 1.2f));
            return Normalize(samples, 0.7f);
        }

        /// <summary>Ore licked (GL492): a wet smack and a slurp, a tongue dragged over stone.</summary>
        public static float[] Lick(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.6f)];
            AddNoise(samples, random, 0.02f, 0.05f, 0.12f, 0.35f, Band(Range(random, 1200f, 1700f), 0.8f));
            AddTone(samples, 0.22f, Range(random, 260f, 320f), Range(random, 700f, 900f), 0.01f, 0.05f, 0.45f);
            AddNoise(samples, random, 0.24f, 0.003f, 0.05f, 0.4f, Band(Range(random, 2200f, 2800f), 1.4f));
            AddTone(samples, 0.42f, Range(random, 500f, 600f), Range(random, 250f, 320f), 0.004f, 0.03f, 0.35f);
            return Normalize(samples, 0.7f);
        }

        /// <summary>Crushed ore picked over (GL493): a few small, light fingertip taps and grit shifting.</summary>
        public static float[] Pick(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.5f)];
            AddNoise(samples, random, 0f, 0.01f, 0.12f, 0.2f, Band(Range(random, 1500f, 2200f), 0.7f));
            AddCrackles(samples, random, 0f, 0.4f, 28, 0.35f, 4200f);
            for (int i = 0; i < 3; i++)
            {
                AddTone(samples, 0.05f + i * 0.13f + (float)random.NextDouble() * 0.04f, Range(random, 1800f, 2600f), Range(random, 1000f, 1400f), 0.0005f, 0.012f, 0.3f);
            }
            return Normalize(samples, 0.65f);
        }

        /// <summary>
        /// Stone knapped on stone (GL381): three or four sharp strikes a moment apart, each a bright crack with a short stony
        /// tock under it and a few flakes skittering off.
        /// </summary>
        public static float[] Chip(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.9f)];
            int strikes = random.Next(3, 5);
            float at = 0.01f;
            for (int i = 0; i < strikes; i++)
            {
                float level = Range(random, 0.7f, 1f);
                AddNoise(samples, random, at, 0.0003f, 0.008f, 0.9f * level, Band(Range(random, 2600f, 3800f), 2.2f));
                AddTone(samples, at, Range(random, 900f, 1250f), Range(random, 650f, 850f), 0.0005f, 0.025f, 0.35f * level);
                AddCrackles(samples, random, at + 0.01f, 0.08f, 12, 0.18f * level, 4500f);
                at += Range(random, 0.17f, 0.24f);
            }
            return Normalize(samples, 0.85f);
        }


        /// <summary>
        /// Jumping or wading into water (GL397): a low plunge, a burst of white water, then droplets pattering back down.
        /// </summary>
        public static float[] Splash(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.9f)];
            AddNoise(samples, random, 0f, 0.003f, 0.06f, 0.45f, Low(380f));
            AddTone(samples, 0f, Range(random, 110f, 140f), Range(random, 60f, 75f), 0.004f, 0.07f, 0.35f);
            AddNoise(samples, random, 0.005f, 0.004f, 0.12f, 0.5f, Band(Range(random, 1600f, 2200f), 0.6f));
            AddNoise(samples, random, 0.01f, 0.01f, 0.2f, 0.25f, Band(Range(random, 4500f, 6000f), 0.8f));
            AddDrops(samples, random, 0.12f, 0.6f, 22, 0.3f);
            return Normalize(samples, 0.8f);
        }

        /// <summary>
        /// A stride through water (GL397): a slosh rushing past the legs, the water parting and closing, with a few drips.
        /// </summary>
        public static float[] Wade(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.6f)];
            AddSweptNoise(samples, random, 0f, 0.4f, Range(random, 250f, 350f), Range(random, 900f, 1300f), 0.4f);
            AddNoise(samples, random, 0.05f, 0.06f, 0.12f, 0.2f, Band(Range(random, 2500f, 3200f), 0.7f));
            AddNoise(samples, random, 0.02f, 0.08f, 0.15f, 0.25f, Low(260f));
            AddDrops(samples, random, 0.2f, 0.35f, 5, 0.18f);
            return Normalize(samples, 0.65f);
        }

        /// <summary>
        /// Climbing out of water (GL397): a sucking pull as the legs break free, then water streaming and dripping off.
        /// </summary>
        public static float[] Emerge(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(1f)];
            AddSweptNoise(samples, random, 0f, 0.25f, Range(random, 1400f, 1800f), Range(random, 350f, 450f), 0.4f);
            AddTone(samples, 0.03f, Range(random, 240f, 300f), Range(random, 520f, 640f), 0.01f, 0.06f, 0.2f);
            AddNoise(samples, random, 0.15f, 0.05f, 0.25f, 0.18f, Band(Range(random, 3000f, 4000f), 0.6f));
            AddDrops(samples, random, 0.2f, 0.75f, 16, 0.22f);
            return Normalize(samples, 0.7f);
        }

        /// <summary>
        /// Bubbles rising from a clam (GL808): a quick run of round "blup"s, each a soft tone whose pitch rises as the bubble
        /// shrinks free, bigger and lower first, then smaller and higher, over a faint gurgle.
        /// </summary>
        public static float[] Bubbles(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(1.1f)];
            AddNoise(samples, random, 0f, 0.02f, 0.25f, 0.08f, Low(500f));
            const int count = 14;
            for (int b = 0; b < count; b++)
            {
                float share = (float)b / count;
                float when = 0.75f * share * Range(random, 0.85f, 1.15f);
                float pitch = Range(random, 280f, 420f) * (1f + 1.6f * share);
                AddTone(samples, when, pitch, pitch * Range(random, 1.4f, 1.9f), 0.002f, Range(random, 0.014f, 0.026f),
                    (1f - 0.5f * share) * Range(random, 0.55f, 1f));
            }
            return Normalize(samples, 0.7f);
        }

        // Water droplets: tiny bright "plips", each a short rising tone, scattered over a span and thinning out.
        private static void AddDrops(float[] samples, Random random, float at, float span, int count, float level)
        {
            for (int d = 0; d < count; d++)
            {
                float when = at + span * (float)Math.Pow(random.NextDouble(), 1.4);
                float fade = 1f - (when - at) / Math.Max(span, 1e-4f) * 0.6f;
                float pitch = Range(random, 900f, 2200f);
                AddTone(samples, when, pitch, pitch * Range(random, 1.5f, 2.2f), 0.001f, Range(random, 0.008f, 0.018f), level * fade * Range(random, 0.4f, 1f));
            }
        }
        /// <summary>Soft ground coming away: a thud of earth.</summary>
        public static float[] Thud(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.4f)];
            AddNoise(samples, random, 0f, 0.004f, 0.1f, 0.6f, Low(320f));
            AddTone(samples, 0f, 65f, 50f, 0.003f, 0.09f, 0.5f);
            AddCrackles(samples, random, 0.02f, 0.2f, 10, 0.12f, 2000f);
            return Normalize(samples, 0.85f);
        }

        /// <summary>The pitch, in hertz, of a dying groan from an animal of this length in metres (GL692): lower the bigger it is.</summary>
        public static float GroanPitch(float lengthMetres)
        {
            return Math.Max(55f, Math.Min(400f, 150f * (float)Math.Pow(Math.Max(0.1f, lengthMetres), -0.7)));
        }

        /// <summary>
        /// A dying groan (GL692): a breathy, buzzing voice that sags in pitch and fades, lower and longer the bigger the animal
        /// (<see cref="GroanPitch"/>), with a little wobble that the seed varies.
        /// </summary>
        public static float[] Groan(float lengthMetres, int seed)
        {
            var random = new Random(seed);
            float pitch = GroanPitch(lengthMetres) * Range(random, 0.95f, 1.05f);
            float seconds = Math.Min(1.8f, 0.5f + 0.35f * lengthMetres);
            float[] samples = new float[Samples(seconds)];
            float wobble = Range(random, 5f, 8f), phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                // Starts a little above its pitch and sags well below it as the breath runs out.
                float frequency = pitch * (1.12f - 0.4f * t * t) * (1f + 0.025f * (float)Math.Sin(TwoPi * wobble * t * seconds));
                phase += TwoPi * frequency / SampleRate;
                float voice = 0f;
                for (int h = 1; h <= 6; h++)
                {
                    voice += (float)Math.Sin(phase * h) / h;
                }
                float breath = (float)(random.NextDouble() * 2d - 1d) * 0.25f;
                float envelope = Math.Min(1f, t / 0.06f) * (1f - t) * (1f - t);
                samples[i] = (voice + breath) * envelope;
            }
            return Normalize(samples, 0.8f);
        }

        /// <summary>Leaves and twigs: a dry rustle.</summary>
        public static float[] Rustle(int seed, float seconds = 0.45f)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(seconds)];
            float[] noise = Noise(random, samples.Length);
            Filter(noise, Band(4200f, 0.7f));
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                float envelope = (float)Math.Sin(Math.PI * Math.Min(1f, t * 1.4f)) * (1f - t * 0.3f);
                samples[i] = noise[i] * envelope;
            }
            Flutter(samples, random, 28f);
            AddCrackles(samples, random, 0f, seconds * 0.8f, 18, 0.2f, 5000f);
            return Normalize(samples, 0.8f);
        }

        /// <summary>Something going into the pack: a soft rising pop.</summary>
        public static float[] Pickup(int seed)
        {
            var random = new Random(seed);
            float[] samples = new float[Samples(0.16f)];
            float start = Range(random, 380f, 460f);
            AddTone(samples, 0f, start, start * 2.1f, 0.004f, 0.05f, 0.5f);
            AddNoise(samples, random, 0f, 0.001f, 0.02f, 0.15f, Band(2000f, 1f));
            return Normalize(samples, 0.6f);
        }

        /// <summary>A bird's call: a few quick chirps, a trill or a whistled phrase, by the seed.</summary>
        public static float[] Chirp(int seed)
        {
            var random = new Random(seed);
            int style = random.Next(3);
            float[] samples = new float[Samples(1.4f)];
            float at = 0.02f;
            int notes = style == 1 ? random.Next(6, 11) : random.Next(2, 6);
            float baseFrequency = Range(random, 2600f, 4200f);
            for (int n = 0; n < notes && at < 1.2f; n++)
            {
                float length = style == 1 ? Range(random, 0.025f, 0.04f) : style == 2 ? Range(random, 0.12f, 0.25f) : Range(random, 0.04f, 0.09f);
                float from = baseFrequency * Range(random, 0.85f, 1.1f);
                float to = style == 2 ? from * Range(random, 0.7f, 1.4f) : from * Range(random, 1.15f, 1.6f);
                AddSweep(samples, at, length, from, to, Range(random, 0.5f, 0.8f));
                at += length + (style == 1 ? Range(random, 0.012f, 0.025f) : Range(random, 0.04f, 0.12f));
            }
            return Normalize(samples, 0.7f);
        }


        /// <summary>
        /// Other birds' calls (GL376), by the seed: a two-note whistle falling like a cuckoo's or a dove's, a warble (quick
        /// notes rocking up and down), or a rising run of three or four notes.
        /// </summary>
        public static float[] Call(int seed)
        {
            var random = new Random(seed);
            int style = random.Next(3);
            float[] samples = new float[Samples(1.6f)];
            float at = 0.03f;
            if (style == 0)
            {
                float high = Range(random, 1500f, 2300f);
                float fall = Range(random, 0.72f, 0.84f);
                int phrases = random.Next(1, 3);
                for (int p = 0; p < phrases; p++)
                {
                    AddSweep(samples, at, 0.22f, high * 1.03f, high, 0.8f);
                    AddSweep(samples, at + 0.32f, 0.3f, high * fall * 1.02f, high * fall * 0.97f, 0.75f);
                    at += 0.8f;
                }
            }
            else if (style == 1)
            {
                float centre = Range(random, 2400f, 3600f);
                float swing = centre * Range(random, 0.12f, 0.25f);
                int notes = random.Next(10, 17);
                for (int n = 0; n < notes; n++)
                {
                    float length = Range(random, 0.045f, 0.07f);
                    bool up = n % 2 == 0;
                    AddSweep(samples, at, length, up ? centre - swing : centre + swing, up ? centre + swing : centre - swing, Range(random, 0.55f, 0.8f));
                    at += length * 0.85f;
                }
            }
            else
            {
                float note = Range(random, 1800f, 2600f);
                float step = Range(random, 1.12f, 1.25f);
                int notes = random.Next(3, 5);
                for (int n = 0; n < notes; n++)
                {
                    float length = Range(random, 0.1f, 0.16f);
                    AddSweep(samples, at, length, note * 0.95f, note * 1.08f, 0.7f);
                    at += length + Range(random, 0.06f, 0.1f);
                    note *= step;
                }
            }
            return Normalize(samples, 0.7f);
        }
        /// <summary>A breeze that loops without a seam: low rushing noise in slow gusts, with a faint whistle on top.</summary>
        public static float[] WindLoop(float seconds, int seed)
        {
            var random = new Random(seed);
            int length = Samples(seconds);
            int fade = Samples(1.5f);
            float[] samples = new float[length + fade];
            float brown = 0f;
            float[] whistle = Noise(random, samples.Length);
            Filter(whistle, Band(Range(random, 700f, 1000f), 6f));
            float phaseA = Range(random, 0f, 6f), phaseB = Range(random, 0f, 6f);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / SampleRate;
                brown = brown * 0.996f + Noise(random) * 0.06f;
                float gust = 0.55f + 0.3f * (float)Math.Sin(TwoPi * 0.11f * t + phaseA) + 0.15f * (float)Math.Sin(TwoPi * 0.27f * t + phaseB);
                samples[i] = brown * gust + whistle[i] * 0.25f * gust * gust;
            }
            Filter(samples, Low(650f));
            return Normalize(Loop(samples, length, fade), 0.7f);
        }

        /// <summary>Leaves rustling in the wind, looping without a seam: dry flutter swelling with the gusts.</summary>
        public static float[] LeavesLoop(float seconds, int seed)
        {
            var random = new Random(seed);
            int length = Samples(seconds);
            int fade = Samples(1f);
            float[] samples = Noise(random, length + fade);
            Filter(samples, Band(4500f, 0.6f));
            float phaseA = Range(random, 0f, 6f), phaseB = Range(random, 0f, 6f);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / SampleRate;
                float gust = 0.5f + 0.35f * (float)Math.Sin(TwoPi * 0.17f * t + phaseA) + 0.15f * (float)Math.Sin(TwoPi * 0.41f * t + phaseB);
                samples[i] *= gust;
            }
            Flutter(samples, random, 22f);
            return Normalize(Loop(samples, length, fade), 0.6f);
        }

        /// <summary>The samples as a 16-bit mono WAV file.</summary>
        public static byte[] ToWav(float[] samples)
        {
            int dataBytes = samples.Length * 2;
            var bytes = new byte[44 + dataBytes];
            void Text(int at, string s)
            {
                for (int i = 0; i < 4; i++)
                {
                    bytes[at + i] = (byte)s[i];
                }
            }
            void Int(int at, int value) => BitConverter.GetBytes(value).CopyTo(bytes, at);
            void Short(int at, short value) => BitConverter.GetBytes(value).CopyTo(bytes, at);
            Text(0, "RIFF");
            Int(4, 36 + dataBytes);
            Text(8, "WAVE");
            Text(12, "fmt ");
            Int(16, 16);
            Short(20, 1);
            Short(22, 1);
            Int(24, SampleRate);
            Int(28, SampleRate * 2);
            Short(32, 2);
            Short(34, 16);
            Text(36, "data");
            Int(40, dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                float clamped = Math.Max(-1f, Math.Min(1f, samples[i]));
                Short(44 + i * 2, (short)Math.Round(clamped * 32767f));
            }
            return bytes;
        }

        /// <summary>Scales the samples so their loudest is <paramref name="peak"/>.</summary>
        public static float[] Normalize(float[] samples, float peak)
        {
            float loudest = 0f;
            foreach (float s in samples)
            {
                loudest = Math.Max(loudest, Math.Abs(s));
            }
            if (loudest > 1e-6f)
            {
                float scale = peak / loudest;
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] *= scale;
                }
            }
            return samples;
        }

        // ---- Building blocks.

        private struct Biquad
        {
            public float B0, B1, B2, A1, A2;
        }

        private static int Samples(float seconds)
        {
            return Math.Max(1, (int)(seconds * SampleRate));
        }

        private static float Range(Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        private static float Noise(Random random)
        {
            return (float)random.NextDouble() * 2f - 1f;
        }

        private static float[] Noise(Random random, int length)
        {
            var noise = new float[length];
            for (int i = 0; i < length; i++)
            {
                noise[i] = Noise(random);
            }
            return noise;
        }

        // A band-pass filter round a centre frequency (RBJ's cookbook).
        private static Biquad Band(float centre, float q)
        {
            float w = TwoPi * centre / SampleRate;
            float alpha = (float)Math.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            return new Biquad { B0 = alpha / a0, B1 = 0f, B2 = -alpha / a0, A1 = -2f * (float)Math.Cos(w) / a0, A2 = (1f - alpha) / a0 };
        }

        // A low-pass filter.
        private static Biquad Low(float cutoff)
        {
            float w = TwoPi * cutoff / SampleRate;
            float alpha = (float)Math.Sin(w) / (2f * 0.707f);
            float cos = (float)Math.Cos(w);
            float a0 = 1f + alpha;
            return new Biquad { B0 = (1f - cos) * 0.5f / a0, B1 = (1f - cos) / a0, B2 = (1f - cos) * 0.5f / a0, A1 = -2f * cos / a0, A2 = (1f - alpha) / a0 };
        }

        private static void Filter(float[] samples, Biquad f)
        {
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float x = samples[i];
                float y = f.B0 * x + f.B1 * x1 + f.B2 * x2 - f.A1 * y1 - f.A2 * y2;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                samples[i] = y;
            }
        }

        // Rises over attack seconds and dies away over decay seconds.
        private static float Envelope(float t, float attack, float decay)
        {
            return t < 0f ? 0f : (1f - (float)Math.Exp(-t / Math.Max(attack, 1e-5f))) * (float)Math.Exp(-t / Math.Max(decay, 1e-5f));
        }

        // Filtered noise, shaped by an envelope, added from <paramref name="at"/> seconds.
        private static void AddNoise(float[] samples, Random random, float at, float attack, float decay, float level, Biquad filter)
        {
            int start = Samples(at);
            int length = Math.Min(samples.Length - start, Samples(attack + decay * 6f));
            if (length <= 0)
            {
                return;
            }
            float[] noise = Noise(random, length);
            Filter(noise, filter);
            float gain = level * 4f;
            for (int i = 0; i < length; i++)
            {
                samples[start + i] += noise[i] * gain * Envelope((float)i / SampleRate, attack, decay);
            }
        }

        // A tone gliding from one pitch to another under an envelope.
        private static void AddTone(float[] samples, float at, float from, float to, float attack, float decay, float level)
        {
            int start = Samples(at);
            int length = Math.Min(samples.Length - start, Samples(attack + decay * 6f));
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float frequency = to + (from - to) * (float)Math.Exp(-t / Math.Max(decay, 1e-4f));
                phase += TwoPi * frequency / SampleRate;
                samples[start + i] += (float)Math.Sin(phase) * level * Envelope(t, attack, decay);
            }
        }

        // A whistled note sweeping from one pitch to another, with a little second harmonic.
        private static void AddSweep(float[] samples, float at, float length, float from, float to, float level)
        {
            int start = Samples(at);
            int count = Math.Min(samples.Length - start, Samples(length));
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float frequency = from + (to - from) * t * t * (3f - 2f * t);
                phase += TwoPi * frequency / SampleRate;
                float envelope = (float)Math.Sin(Math.PI * t);
                samples[start + i] += ((float)Math.Sin(phase) + 0.2f * (float)Math.Sin(phase * 2f)) * level * envelope * envelope;
            }
        }

        // Noise through a band that sweeps up: a squelch.
        private static void AddSweptNoise(float[] samples, Random random, float at, float length, float from, float to, float level)
        {
            int start = Samples(at);
            int count = Math.Min(samples.Length - start, Samples(length));
            int pieces = 8;
            for (int p = 0; p < pieces; p++)
            {
                float centre = from + (to - from) * p / (pieces - 1f);
                AddNoise(samples, random, at + length * p / pieces, 0.002f, length / pieces, level * (1f - p / (float)pieces), Band(centre, 1.5f));
            }
        }

        // Tiny clicks scattered over a time span, fading: grit, crackling leaves.
        private static void AddCrackles(float[] samples, Random random, float at, float span, int count, float level, float brightness)
        {
            for (int c = 0; c < count; c++)
            {
                float when = at + span * (float)Math.Pow(random.NextDouble(), 1.6);
                float fade = 1f - (when - at) / Math.Max(span, 1e-4f) * 0.7f;
                AddNoise(samples, random, when, 0.0002f, Range(random, 0.0008f, 0.003f), level * fade * Range(random, 0.4f, 1f),
                    Band(brightness * Range(random, 0.6f, 1.4f), 1.2f));
            }
        }

        // Quick random swells in loudness: leaves fluttering.
        private static void Flutter(float[] samples, Random random, float rate)
        {
            float level = 1f, target = 1f;
            int step = Math.Max(1, (int)(SampleRate / rate));
            for (int i = 0; i < samples.Length; i++)
            {
                if (i % step == 0)
                {
                    target = Range(random, 0.25f, 1f);
                }
                level += (target - level) * 0.002f;
                samples[i] *= level;
            }
        }

        // The first <paramref name="length"/> samples, with the last <paramref name="fade"/> crossfaded over the start.
        private static float[] Loop(float[] samples, int length, int fade)
        {
            var loop = new float[length];
            Array.Copy(samples, loop, length);
            for (int i = 0; i < fade && i < length; i++)
            {
                float t = (float)i / fade;
                loop[i] = samples[i] * (float)Math.Sqrt(t) + samples[length + i] * (float)Math.Sqrt(1f - t);
            }
            return loop;
        }
    }
}
