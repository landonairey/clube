using NUnit.Framework;

namespace Clube.Core.Tests
{
    public class ToolAdviceTests
    {
        private static T Asset<T>(string path) where T : UnityEngine.Object
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>($"Assets/Config/{path}.asset");
            Assert.IsTrue(asset != null, path);
            return asset;
        }

        [TestCase("Hand", "Dirt", ToolTip.Shovel)]
        [TestCase("Stone hand axe", "Sand", ToolTip.Shovel)]
        [TestCase("Stone hatchet", "Clay", ToolTip.Shovel)]
        [TestCase("Stone pick", "Grass", ToolTip.Shovel)]
        [TestCase("Shovel", "Dirt", ToolTip.None)]
        [TestCase("Hand", "Wood", ToolTip.Axe)]
        [TestCase("Stone pick", "Wood", ToolTip.Axe)]
        [TestCase("Shovel", "Leaves", ToolTip.Axe)]
        [TestCase("Stone hand axe", "Wood", ToolTip.None)]
        [TestCase("Bronze hatchet", "Leaves", ToolTip.None)]
        [TestCase("Hand", "Granite", ToolTip.Pick)]
        [TestCase("Shovel", "Stone", ToolTip.Pick)]
        [TestCase("Stone hand axe", "Cassiterite", ToolTip.Pick)]
        [TestCase("Stone hatchet", "Stone", ToolTip.Pick)]
        [TestCase("Stone pick", "Stone", ToolTip.None)]
        [TestCase("Bronze chisel", "Stone", ToolTip.None)]
        public void TheWrongKindOfToolCallsForItsTip(string tool, string material, ToolTip expected)
        {
            ToolTip tip = ToolAdvice.For(
                Asset<ToolDefinition>($"Items/{tool}"), Asset<VoxelMaterial>($"Materials/{material}"), tool == "Hand");

            Assert.AreEqual(expected, tip);
        }

        [Test]
        public void EachTipShowsOnceAndStaysShownThroughASave()
        {
            var seen = new ToolTipsSeen();
            Assert.IsFalse(seen.Take(ToolTip.None));
            Assert.IsTrue(seen.Take(ToolTip.Shovel));
            Assert.IsFalse(seen.Take(ToolTip.Shovel));
            Assert.IsTrue(seen.Take(ToolTip.Axe));

            var loaded = new ToolTipsSeen();
            loaded.Restore(seen.Save());

            Assert.IsFalse(loaded.Take(ToolTip.Shovel));
            Assert.IsFalse(loaded.Take(ToolTip.Axe));
            Assert.IsTrue(loaded.Take(ToolTip.Pick));
        }
    }
}
