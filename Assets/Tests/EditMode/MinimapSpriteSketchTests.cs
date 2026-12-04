using System;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL981: the minimap's sprites are ink outlines round a pale fill, facing up.</summary>
    public class MinimapSpriteSketchTests
    {
        private const int Side = 32;

        [Test]
        public void ShapesAreFilledInsideAndClearOutside()
        {
            foreach (Func<Vector2, float> shape in new Func<Vector2, float>[]
                { MinimapSpriteSketch.Person, MinimapSpriteSketch.Porter, MinimapSpriteSketch.Animal, MinimapSpriteSketch.Wagon, MinimapSpriteSketch.Boat })
            {
                Color32[] pixels = MinimapSpriteSketch.Paint(shape, Side, 3);
                Assert.Greater(pixels[Index(Side / 2, Side / 2 - 2)].a, 200, "the middle is filled");
                Assert.AreEqual(0, pixels[Index(0, 0)].a, "a corner is clear");
                Assert.AreEqual(0, pixels[Index(Side - 1, Side - 1)].a, "a corner is clear");
            }
        }

        [Test]
        public void TheOutlineIsInkAndTheFillPale()
        {
            Color32[] pixels = MinimapSpriteSketch.Paint(p => MinimapSpriteSketch.Circle(p, Vector2.zero, 0.6f), Side, 0);
            Color32 middle = pixels[Index(Side / 2, Side / 2)];
            Assert.Greater(middle.r, 240, "the fill is pale, for the kind's tint");
            int darkest = 255;
            for (int x = Side / 2; x < Side; x++)
            {
                Color32 pixel = pixels[Index(x, Side / 2)];
                if (pixel.a > 200)
                {
                    darkest = Mathf.Min(darkest, pixel.r);
                }
            }
            Assert.Less(darkest, 90, "an ink line crosses the edge");
        }

        [Test]
        public void AnAnimalsHeadIsAtTheTopTheWayItFaces()
        {
            Assert.Less(MinimapSpriteSketch.Animal(new Vector2(0f, 0.6f)), 0f);
            Assert.Greater(MinimapSpriteSketch.Animal(new Vector2(0f, -0.95f)), 0f);
            Assert.Less(MinimapSpriteSketch.Boat(new Vector2(0f, 0.7f)), 0f, "the bow reaches the top");
            Assert.Greater(MinimapSpriteSketch.Boat(new Vector2(0.35f, 0.7f)), 0f, "and narrows to a point");
        }

        private static int Index(int x, int y)
        {
            return y * Side + x;
        }
    }
}
