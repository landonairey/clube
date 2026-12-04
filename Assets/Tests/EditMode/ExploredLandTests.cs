using Clube.Core;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    public class ExploredLandTests
    {
        private static readonly Rect Area = new Rect(-500f, -500f, 1000f, 1000f);

        [Test]
        public void NothingIsExploredAtFirst()
        {
            var land = new ExploredLand(Area);
            Assert.AreEqual(0, land.ExploredCount);
            Assert.IsFalse(land.IsExplored(Vector2.zero));
        }

        [Test]
        public void ExploringRevealsCellsWithinReachOnly()
        {
            var land = new ExploredLand(Area, 20f);
            Assert.IsTrue(land.Explore(Vector2.zero, 100f));
            Assert.IsTrue(land.IsExplored(new Vector2(5f, 5f)));
            Assert.IsTrue(land.IsExplored(new Vector2(80f, 0f)));
            Assert.IsFalse(land.IsExplored(new Vector2(150f, 0f)));
            Assert.IsFalse(land.IsExplored(new Vector2(90f, 90f)), "a corner past the reach stays unexplored");
            // About a circle of 100 m in 20 m cells: pi * 25 ~ 79.
            Assert.That(land.ExploredCount, Is.InRange(68, 90));
        }

        [Test]
        public void ExploringAgainChangesNothing()
        {
            var land = new ExploredLand(Area);
            land.Explore(Vector2.zero);
            int version = land.Version, count = land.ExploredCount;
            Assert.IsFalse(land.Explore(Vector2.zero));
            Assert.AreEqual(version, land.Version);
            Assert.AreEqual(count, land.ExploredCount);
        }

        [Test]
        public void SaveAndRestoreKeepTheCells()
        {
            var land = new ExploredLand(Area);
            land.Explore(new Vector2(200f, -300f));
            land.Explore(new Vector2(-450f, 450f));
            var restored = new ExploredLand(Area);
            Assert.IsTrue(restored.Restore(land.Save()));
            Assert.AreEqual(land.ExploredCount, restored.ExploredCount);
            Assert.AreEqual(land.Save(), restored.Save());
        }

        [Test]
        public void RestoreAddsToWhatIsExploredNow()
        {
            var saved = new ExploredLand(Area);
            saved.Explore(new Vector2(300f, 300f));
            var land = new ExploredLand(Area);
            land.Explore(new Vector2(-300f, -300f));
            land.Restore(saved.Save());
            Assert.IsTrue(land.IsExplored(new Vector2(300f, 300f)));
            Assert.IsTrue(land.IsExplored(new Vector2(-300f, -300f)));
        }

        [Test]
        public void RestoreRefusesAnotherMapsGridOrGarbage()
        {
            var other = new ExploredLand(new Rect(0f, 0f, 400f, 400f));
            other.Explore(new Vector2(200f, 200f));
            var land = new ExploredLand(Area);
            Assert.IsFalse(land.Restore(other.Save()));
            Assert.IsFalse(land.Restore("nonsense"));
            Assert.IsFalse(land.Restore($"{land.Columns}x{land.Rows}:!!!"));
            Assert.AreEqual(0, land.ExploredCount);
        }

        [Test]
        public void ComposeShowsTheFullPictureWhereExploredAndTheSketchElsewhere()
        {
            const int Resolution = 50;
            var land = new ExploredLand(Area);
            land.Explore(Vector2.zero);
            var full = new Color32[Resolution * Resolution];
            var sketch = new Color32[Resolution * Resolution];
            var into = new Color32[Resolution * Resolution];
            for (int i = 0; i < full.Length; i++)
            {
                full[i] = new Color32(0, 200, 0, 255);
                sketch[i] = new Color32(230, 220, 190, 255);
            }
            land.Compose(full, sketch, Resolution, into);
            int middle = Resolution / 2 + Resolution / 2 * Resolution;
            Assert.AreEqual(full[middle], into[middle]);
            Assert.AreEqual(sketch[0], into[0]);
        }
    }
}
