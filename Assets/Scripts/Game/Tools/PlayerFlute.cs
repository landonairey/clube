using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Playing the flute (GL933, GL934). With a <see cref="FluteDefinition"/> in hand, holding Attack raises it to the
    /// mouth (the bottom of the view, <see cref="HeldToolView"/>) and plays the tune of the biome the player stands in
    /// (<see cref="FluteTunes"/>, made by <see cref="FluteSynth"/> the first time and kept), round and round while held;
    /// letting go lowers it and stops. Played for <see cref="MarkSeconds"/> on a parcel, it marks that parcel for the
    /// fireflies (<see cref="FireflyLand"/>). Added to the player by <see cref="PlayerController"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerToolUser))]
    public class PlayerFlute : MonoBehaviour
    {
        /// <summary>Seconds of playing on a parcel that bring the fireflies to it (GL934).</summary>
        public const float MarkSeconds = 4f;

        // Seconds the flute takes to come up to the mouth or go down again.
        private const float RaiseSeconds = 0.25f;

        private static readonly Dictionary<(string, float), AudioClip> Clips = new Dictionary<(string, float), AudioClip>();

        private PlayerController player;
        private PlayerToolUser tools;
        private FireflyLand land;
        private AudioSource source;
        private bool playing;
        private float raised;
        private float playedHere;
        private Vector2Int playedOn;
        private string tuneBiome;

        /// <summary>The flute in hand, or null.</summary>
        public FluteDefinition Flute => tools != null ? tools.Current as FluteDefinition : null;

        /// <summary>True while Attack is held with a flute in hand: the tune is playing.</summary>
        public bool IsPlaying => playing;

        /// <summary>How far the flute is raised to the mouth, 0 to 1 (the held pose).</summary>
        public float RaisedShare => Mathf.SmoothStep(0f, 1f, raised);

        /// <summary>The biome whose tune is playing, or null.</summary>
        public string TuneBiome => playing ? tuneBiome : null;

        /// <summary>Raised when playing marks a parcel for the fireflies.</summary>
        public event System.Action<Vector2Int> MarkedParcel;

        private bool Playing => player != null && player.enabled && !player.IsCursorFree;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            tools = GetComponent<PlayerToolUser>();
            land = GetComponent<FireflyLand>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0.55f;
        }

        private void OnDisable()
        {
            Stop();
            raised = 0f;
        }

        private void Update()
        {
            InputAction use = tools.UseInput;
            FluteDefinition flute = Flute;
            bool held = flute != null && use != null && Playing && use.IsPressed();
            if (held && !playing)
            {
                Begin(flute);
            }
            else if (!held && playing)
            {
                Stop();
            }
            raised = Mathf.MoveTowards(raised, playing ? 1f : 0f, Time.deltaTime / RaiseSeconds);
            if (playing)
            {
                Keep(flute);
            }
        }

        private void Begin(FluteDefinition flute)
        {
            playing = true;
            playedHere = 0f;
            playedOn = Parcel();
            tuneBiome = BiomeHere();
            source.clip = ClipFor(tuneBiome, flute.Pitch);
            source.Play();
        }

        // While held: the tune follows the biome (a new one starts from its top), and the time on this parcel adds up.
        private void Keep(FluteDefinition flute)
        {
            string biome = BiomeHere();
            if (biome != tuneBiome)
            {
                tuneBiome = biome;
                source.clip = ClipFor(biome, flute.Pitch);
                source.Play();
            }
            if (land == null)
            {
                return;
            }
            Vector2Int parcel = Parcel();
            if (parcel != playedOn)
            {
                playedOn = parcel;
                playedHere = 0f;
            }
            playedHere += Time.deltaTime;
            if (playedHere >= MarkSeconds && land.Marked.Mark(parcel))
            {
                MarkedParcel?.Invoke(parcel);
            }
        }

        private void Stop()
        {
            playing = false;
            if (source != null)
            {
                source.Stop();
            }
        }

        private Vector2Int Parcel()
        {
            return land != null ? land.ParcelAt(Local(transform.position)) : Vector2Int.zero;
        }

        // The biome under the player: the bounded map's, or none (the grassland's tune) in a world without one.
        private string BiomeHere()
        {
            WorldView world = tools.WorldView;
            BiomeMap map = world != null ? BiomeMap.For(world.Generator) : null;
            BiomeDefinition biome = map != null ? map.At(Local(transform.position)) : null;
            return biome != null ? biome.Name : BiomeDefinition.GrasslandName;
        }

        private Vector3 Local(Vector3 point)
        {
            WorldView world = tools.WorldView;
            return world != null ? world.transform.InverseTransformPoint(point) : point;
        }

        private static AudioClip ClipFor(string biome, float pitch)
        {
            if (Clips.TryGetValue((biome, pitch), out AudioClip clip) && clip != null)
            {
                return clip;
            }
            FluteTune tune = FluteTunes.For(biome);
            float[] samples = FluteSynth.Play(tune, pitch, biome.GetHashCode());
            clip = AudioClip.Create($"Flute {biome} x{pitch:0.00}", samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            Clips[(biome, pitch)] = clip;
            return clip;
        }
    }
}
