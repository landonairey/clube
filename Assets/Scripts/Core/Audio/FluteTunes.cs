using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>One note of a flute tune: semitones above the tune's root (or a rest) and how many beats it lasts.</summary>
    public readonly struct FluteNote
    {
        /// <summary>The semitone value that means silence.</summary>
        public const int Rest = int.MinValue;

        public FluteNote(int semitone, float beats)
        {
            Semitone = semitone;
            Beats = beats;
        }

        /// <summary>Semitones above the root, or <see cref="Rest"/>.</summary>
        public int Semitone { get; }

        public float Beats { get; }

        public bool IsRest => Semitone == Rest;
    }

    /// <summary>A melody a flute plays in one biome (GL933): its root note, its pace and its notes, played round and round.</summary>
    public sealed class FluteTune
    {
        public FluteTune(string biome, float rootHz, float beatSeconds, params FluteNote[] notes)
        {
            Biome = biome;
            RootHz = rootHz;
            BeatSeconds = beatSeconds;
            Notes = notes;
        }

        /// <summary>The biome it belongs to (<see cref="BiomeDefinition"/>'s names).</summary>
        public string Biome { get; }

        public float RootHz { get; }

        public float BeatSeconds { get; }

        public IReadOnlyList<FluteNote> Notes { get; }

        /// <summary>How long one time through lasts, in seconds.</summary>
        public float Seconds
        {
            get
            {
                float beats = 0f;
                foreach (FluteNote note in Notes)
                {
                    beats += note.Beats;
                }
                return beats * BeatSeconds;
            }
        }
    }

    /// <summary>
    /// The flute's tunes (GL933), one per biome, each in its own mode and pace: a bright pentatonic air on the grassland, a
    /// flowing dorian line in the forest, a highland jig, wide slow calls in the mountains, a desert air on its flattened
    /// second, a droning minor steppe song, a lilting waltz on the beach and a slow swell at sea. Rows, not code paths:
    /// a new biome's tune is a new row. <see cref="FluteSynth"/> turns one into sound.
    /// </summary>
    public static class FluteTunes
    {
        private const int R = FluteNote.Rest;

        private static readonly FluteTune[] Tunes =
        {
            // Major pentatonic, an easy walking air.
            Tune(BiomeDefinition.GrasslandName, 523.25f, 0.3f,
                0, 1, 2, 1, 4, 1, 7, 2, 9, 1, 7, 1, 4, 2, 2, 1, 4, 1, 7, 1, 9, 1, 12, 2, 9, 1, 7, 1, 4, 1, 2, 1, 0, 3, R, 1),
            // Dorian, slow and flowing, a leaning sixth.
            Tune(BiomeDefinition.ForestName, 440f, 0.36f,
                0, 2, 3, 1, 5, 1, 7, 2, 9, 1, 7, 1, 5, 2, 3, 1, 2, 1, 0, 2, 3, 1, 5, 1, 10, 2, 9, 1, 7, 1, 5, 3, R, 1),
            // Mixolydian jig in threes.
            Tune(BiomeDefinition.HighlandName, 587.33f, 0.18f,
                0, 1, 4, 1, 7, 1, 12, 2, 10, 1, 7, 1, 5, 1, 4, 1, 2, 2, 4, 1, 0, 1, 2, 1, 4, 1, 7, 1, 10, 1, 7, 1, 5, 1, 4, 1, 2, 1, 0, 3, R, 1),
            // Wide slow calls, fifths and octaves, each left to ring.
            Tune(BiomeDefinition.AlpineName, 392f, 0.42f,
                0, 2, 7, 2, 12, 3, R, 1, 7, 1, 12, 1, 14, 2, 12, 3, R, 1, 7, 2, 5, 1, 7, 1, 0, 4, R, 2),
            // Phrygian dominant: the flattened second and raised third of a desert air.
            Tune(BiomeDefinition.DesertName, 440f, 0.26f,
                0, 2, 1, 1, 4, 1, 5, 1, 7, 2, 8, 1, 7, 1, 5, 1, 4, 1, 1, 2, 0, 1, 1, 1, 4, 1, 7, 1, 8, 1, 10, 1, 8, 2, 7, 1, 4, 1, 1, 1, 0, 3, R, 1),
            // Minor pentatonic over long held notes.
            Tune(BiomeDefinition.SteppeName, 349.23f, 0.34f,
                0, 3, 3, 1, 5, 2, 7, 3, 10, 1, 7, 2, 5, 1, 3, 1, 0, 4, R, 1, 7, 2, 10, 1, 12, 3, 10, 1, 7, 1, 5, 2, 0, 3, R, 1),
            // A lilting major waltz.
            Tune(BiomeDefinition.BeachName, 659.25f, 0.24f,
                0, 2, 4, 1, 7, 2, 9, 1, 7, 3, 5, 2, 4, 1, 2, 3, 0, 2, 2, 1, 4, 2, 7, 1, 12, 3, 11, 2, 9, 1, 7, 3, R, 3),
            // Aeolian, slow, rising and falling like a swell.
            Tune(BiomeDefinition.OceanName, 329.63f, 0.44f,
                0, 2, 3, 1, 7, 2, 8, 1, 7, 2, 3, 1, 5, 2, 3, 1, 2, 1, 0, 3, R, 1, -2, 1, 0, 1, 3, 2, 2, 1, 0, 4, R, 2),
        };

        /// <summary>Every tune, one per biome.</summary>
        public static IReadOnlyList<FluteTune> All => Tunes;

        /// <summary>The biome's tune; the grassland's for a biome without one (or none: a lab without a map).</summary>
        public static FluteTune For(string biome)
        {
            foreach (FluteTune tune in Tunes)
            {
                if (tune.Biome == biome)
                {
                    return tune;
                }
            }
            return Tunes[0];
        }

        // Pairs of (semitone, beats).
        private static FluteTune Tune(string biome, float root, float beat, params float[] pairs)
        {
            var notes = new FluteNote[pairs.Length / 2];
            for (int i = 0; i < notes.Length; i++)
            {
                float semitone = pairs[i * 2];
                notes[i] = new FluteNote(semitone == R ? R : (int)semitone, pairs[i * 2 + 1]);
            }
            return new FluteTune(biome, root, beat, notes);
        }
    }
}
