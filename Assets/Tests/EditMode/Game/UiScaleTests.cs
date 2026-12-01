using NUnit.Framework;

namespace Clube.Game.Tests
{
    /// <summary>The UI scale's factors (GL936, GL949): Auto by the window's height over 2160, the fixed sizes as named.</summary>
    public sealed class UiScaleTests
    {
        [TestCase(1080, 0.5f)]
        [TestCase(1440, 2f / 3f)]
        [TestCase(2160, 1f)]
        [TestCase(720, 1f / 3f)]
        public void AutoFollowsTheWindowHeight(int height, float expected)
        {
            Assert.That(UiScale.FactorFor(UiScaleMode.Auto, height), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void FixedSizesIgnoreTheWindow()
        {
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent50, 2160), Is.EqualTo(0.5f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent67, 1080), Is.EqualTo(2f / 3f).Within(0.001f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent75, 1080), Is.EqualTo(0.75f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent100, 1080), Is.EqualTo(1f));
        }

        [TestCase(0, UiScaleMode.Auto)]
        [TestCase(1, UiScaleMode.Percent100)]
        [TestCase(2, UiScaleMode.Percent100)]
        [TestCase(3, UiScaleMode.Percent100)]
        [TestCase(4, UiScaleMode.Percent100)]
        [TestCase(5, UiScaleMode.Percent50)]
        [TestCase(6, UiScaleMode.Percent67)]
        [TestCase(7, UiScaleMode.Percent75)]
        [TestCase(99, UiScaleMode.Auto)]
        public void OldSavedSettingsMapToTheNearestChoice(int saved, UiScaleMode expected)
        {
            Assert.That(UiScale.FromSaved(saved), Is.EqualTo(expected));
        }

        [Test]
        public void EveryModeHasALabel()
        {
            foreach (UiScaleMode mode in UiScale.Modes)
            {
                Assert.That(UiScale.Label(mode), Is.Not.Empty);
            }
        }
    }
}
