using NUnit.Framework;

namespace Clube.Game.Tests
{
    /// <summary>The UI scale's factors (GL936): Auto by the window's height, the fixed sizes as named.</summary>
    public sealed class UiScaleTests
    {
        [TestCase(1080, 1f)]
        [TestCase(1440, 4f / 3f)]
        [TestCase(2160, 2f)]
        [TestCase(720, 1f)]
        public void AutoFollowsTheWindowHeight(int height, float expected)
        {
            Assert.That(UiScale.FactorFor(UiScaleMode.Auto, height), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void FixedSizesIgnoreTheWindow()
        {
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent100, 2160), Is.EqualTo(1f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent133, 1080), Is.EqualTo(4f / 3f).Within(0.001f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent150, 1080), Is.EqualTo(1.5f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent200, 1080), Is.EqualTo(2f));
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
