using System;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// GL981: one kind of moving sprite on the minimap (a row: a new kind is a new row, not new drawing code): its sketched
    /// shape, the tint it is washed with, its size and whether it turns with the way it faces.
    /// </summary>
    public sealed class MinimapSpriteKind
    {
        private const int Side = 32;

        /// <summary>Villagers.</summary>
        public static readonly MinimapSpriteKind Person = new MinimapSpriteKind("Person", MinimapSpriteSketch.Person, new Color(0.95f, 0.74f, 0.42f), 12f, true);

        /// <summary>Outlaws (GL618): red, so a waylayer on the road shows before it is met.</summary>
        public static readonly MinimapSpriteKind Outlaw = new MinimapSpriteKind("Outlaw", MinimapSpriteSketch.Person, new Color(0.88f, 0.26f, 0.2f), 12f, true);

        /// <summary>Sherpas walking a road with their packs (GL868).</summary>
        public static readonly MinimapSpriteKind Porter = new MinimapSpriteKind("Porter", MinimapSpriteSketch.Porter, new Color(0.82f, 0.64f, 0.4f), 14f, true);

        /// <summary>Carts on the roads (`MapCarts`).</summary>
        public static readonly MinimapSpriteKind Wagon = new MinimapSpriteKind("Wagon", MinimapSpriteSketch.Wagon, new Color(0.74f, 0.52f, 0.3f), 18f, true);

        /// <summary>Boats on the water routes (`MapBoats`).</summary>
        public static readonly MinimapSpriteKind Boat = new MinimapSpriteKind("Boat", MinimapSpriteSketch.Boat, new Color(0.66f, 0.47f, 0.28f), 24f, true);

        /// <summary>Animals of the herds (`AnimalHerds`); sized by their species' length.</summary>
        public static readonly MinimapSpriteKind Animal = new MinimapSpriteKind("Animal", MinimapSpriteSketch.Animal, new Color(0.96f, 0.93f, 0.82f), 12f, true);

        /// <summary>Pirate boats (GL617): a boat washed red.</summary>
        public static readonly MinimapSpriteKind Raider = new MinimapSpriteKind("Raider", MinimapSpriteSketch.Boat, new Color(0.85f, 0.3f, 0.24f), 24f, true);

        /// <summary>A vessel's size on the map: bigger vessels draw bigger, a rowing boat about 17, a ship 40.</summary>
        public static float BoatSize(VesselClass vessel)
        {
            return Mathf.Clamp(12f + vessel.Length * 1.2f, 16f, 40f);
        }

        /// <summary>An animal's size on the map by its species' length: a hare about 9, a bear about 14.</summary>
        public static float AnimalSize(AnimalSpecies species)
        {
            return Mathf.Clamp(8f + species.Length * 3f, 9f, 20f);
        }

        private readonly Func<Vector2, float> shape;
        private Texture2D icon;

        public MinimapSpriteKind(string name, Func<Vector2, float> shape, Color colour, float size, bool turns)
        {
            Name = name;
            this.shape = shape;
            Colour = colour;
            Size = size;
            Turns = turns;
        }

        public string Name { get; }

        /// <summary>The tint over the sketch's pale fill.</summary>
        public Color Colour { get; }

        /// <summary>Its size on the map, in UI units.</summary>
        public float Size { get; }

        /// <summary>True to turn with the way it faces.</summary>
        public bool Turns { get; }

        /// <summary>The sketch, painted the first time it is asked for.</summary>
        public Texture2D Icon
        {
            get
            {
                if (icon == null)
                {
                    icon = new Texture2D(Side, Side, TextureFormat.RGBA32, false)
                    {
                        name = $"Minimap {Name}",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.DontSave,
                    };
                    icon.SetPixels32(MinimapSpriteSketch.Paint(shape, Side, Name.Length * 37 + Name[0]));
                    icon.Apply(false, true);
                }
                return icon;
            }
        }
    }
}
