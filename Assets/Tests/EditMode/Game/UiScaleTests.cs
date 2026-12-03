using NUnit.Framework;

namespace Clube.Game.Tests
{
    /// <summary>The UI size's factors (GL936, GL949, GL970): 75%, 100% and 125% as plain multipliers, old choices read as 100%.</summary>
    public sealed class UiScaleTests
    {
        [Test]
        public void SizesArePlainMultipliers()
        {
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent75), Is.EqualTo(0.75f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent100), Is.EqualTo(1f));
            Assert.That(UiScale.FactorFor(UiScaleMode.Percent125), Is.EqualTo(1.25f));
        }

        [Test]
        public void TheChoicesAre75100And125()
        {
            Assert.That(UiScale.Modes, Is.EqualTo(new[] { UiScaleMode.Percent75, UiScaleMode.Percent100, UiScaleMode.Percent125 }));
        }

        [TestCase(0, UiScaleMode.Percent100)]
        [TestCase(1, UiScaleMode.Percent100)]
        [TestCase(2, UiScaleMode.Percent100)]
        [TestCase(3, UiScaleMode.Percent100)]
        [TestCase(4, UiScaleMode.Percent100)]
        [TestCase(5, UiScaleMode.Percent100)]
        [TestCase(6, UiScaleMode.Percent100)]
        [TestCase(7, UiScaleMode.Percent75)]
        [TestCase(8, UiScaleMode.Percent125)]
        [TestCase(99, UiScaleMode.Percent100)]
        public void OldSavedSettingsReadAs100(int saved, UiScaleMode expected)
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
