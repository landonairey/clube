using NUnit.Framework;

namespace Clube.Core.Tests
{
    /// <summary>GL907: a bow and arrows paired across the two hands.</summary>
    public class BowPairingTests
    {
        // A small inventory: slot 0 the backpack, slots 1-5 the right hand, 6-10 the left.
        private const int Bag = 0, Right = 1, Left = 6, Count = 5;

        private Inventory inventory;
        private BowDefinition shortBow, longBow;
        private ArrowDefinition weak, strong;
        private ItemDefinition pick;

        [SetUp]
        public void SetUp()
        {
            inventory = new Inventory(11);
            ArcheryWood birch = ArcheryTuning.Woods[0], yew = ArcheryTuning.Woods[3];
            shortBow = BowDefinition.Create("birch-bow", ArcheryTuning.BowName(birch), null, birch.Range, birch.ArrowSpeed);
            longBow = BowDefinition.Create("yew-bow", ArcheryTuning.BowName(yew), null, yew.Range, yew.ArrowSpeed);
            weak = Arrow(birch, ArcheryTuning.Tips[0]);
            strong = Arrow(yew, ArcheryTuning.Tips[6]);
            pick = ItemDefinition.Create("pick", "Pick");
        }

        private static ArrowDefinition Arrow(ArcheryWood shaft, ArcheryTip tip)
        {
            return ArrowDefinition.Create(ArcheryTuning.ArrowId(shaft, tip), ArcheryTuning.ArrowName(shaft, tip), null, null,
                ArcheryTuning.ArrowDamage(shaft, tip));
        }

        private void Put(int slot, ItemDefinition item)
        {
            inventory.Set(slot, new ItemStack(item, 1));
        }

        private string Hint(int left, int right)
        {
            return BowPairing.Hint(inventory, left, right, Left, Right, Count);
        }

        [Test]
        public void ABowShootsTheArrowsInTheOtherHandEitherWayRound()
        {
            Put(Right, shortBow);
            Put(Left, weak);
            Assert.IsTrue(BowPairing.TryGetPair(inventory, Left, Right, out int bow, out int arrows));
            Assert.AreEqual(Right, bow);
            Assert.AreEqual(Left, arrows);

            Put(Right, weak);
            Put(Left, shortBow);
            Assert.IsTrue(BowPairing.TryGetPair(inventory, Left, Right, out bow, out arrows));
            Assert.AreEqual(Left, bow);
            Assert.AreEqual(Right, arrows);
        }

        [Test]
        public void NoPairWithoutArrowsInTheOtherHandsActiveSlot()
        {
            Put(Right, shortBow);
            Put(Left + 1, weak);
            Put(Bag, strong);
            Assert.IsFalse(BowPairing.TryGetPair(inventory, Left, Right, out _, out _));

            Put(Left, longBow);
            Assert.IsFalse(BowPairing.TryGetPair(inventory, Left, Right, out _, out _), "two bows");
        }

        [Test]
        public void LandingOnABowBringsUpTheBestArrowsInTheOtherHand()
        {
            Put(Right, shortBow);
            Put(Left, pick);
            Put(Left + 1, weak);
            Put(Left + 3, strong);
            Assert.AreEqual(Left + 3, BowPairing.PartnerSlot(inventory, Right, Left, Left, Count));
        }

        [Test]
        public void LandingOnArrowsBringsUpABowInTheOtherHandFromEitherSide()
        {
            Put(Left, weak);
            Put(Right + 1, shortBow);
            Put(Right + 2, longBow);
            Assert.AreEqual(Right + 2, BowPairing.PartnerSlot(inventory, Left, Right, Right, Count));

            Put(Right, strong);
            Put(Left + 4, shortBow);
            Assert.AreEqual(Left + 4, BowPairing.PartnerSlot(inventory, Right, Left + 1, Left, Count), "an empty slot gives way");
        }

        [Test]
        public void AValidPartnerIsLeftAloneWhenCyclingKinds()
        {
            // The weaker arrows and the shorter bow stay, though better ones are in the slots.
            Put(Right, longBow);
            Put(Left, weak);
            Put(Left + 1, strong);
            Assert.AreEqual(Left, BowPairing.PartnerSlot(inventory, Right, Left, Left, Count));

            Put(Right, shortBow);
            Put(Right + 1, longBow);
            Assert.AreEqual(Right, BowPairing.PartnerSlot(inventory, Left + 1, Right, Right, Count));
        }

        [Test]
        public void CyclingOffTheBowOrArrowsLeavesTheOtherHandAlone()
        {
            Put(Right, pick);
            Put(Right + 1, shortBow);
            Put(Left, weak);
            Assert.AreEqual(Left, BowPairing.PartnerSlot(inventory, Right, Left, Left, Count));
            Assert.AreEqual(Left, BowPairing.PartnerSlot(inventory, Right + 2, Left, Left, Count), "an empty slot");
        }

        [Test]
        public void NothingIsPulledFromOutsideTheOtherHandsSlots()
        {
            Put(Right, shortBow);
            Put(Right + 1, weak);
            Put(Bag, strong);
            Put(Left, pick);
            Assert.AreEqual(Left, BowPairing.PartnerSlot(inventory, Right, Left, Left, Count));
        }

        [Test]
        public void TheHintSaysWhatToEquipWhenThereIsNoPartner()
        {
            Put(Right, shortBow);
            Assert.AreEqual(BowPairing.NeedsArrows, Hint(Left, Right));
            Put(Left, pick);
            Assert.AreEqual(BowPairing.NeedsArrows, Hint(Left, Right));

            inventory.Set(Right, ItemStack.Empty);
            Put(Left, weak);
            Assert.AreEqual(BowPairing.NeedsBow, Hint(Left, Right));
        }

        [Test]
        public void NoHintForAPairOrForNeither()
        {
            Assert.IsNull(Hint(Left, Right));
            Put(Right, pick);
            Assert.IsNull(Hint(Left, Right));
            Put(Right, shortBow);
            Put(Left, weak);
            Assert.IsNull(Hint(Left, Right));
        }

        [Test]
        public void TheHintStaysQuietForAHandCycledOffButShowsWhenTheArrowsRunOut()
        {
            Put(Left, weak);
            Put(Right, pick);
            Put(Right + 1, shortBow);
            Assert.IsNull(Hint(Left, Right), "the right hand is busy and has a bow");

            Put(Right, shortBow);
            Put(Left + 1, strong);
            inventory.Set(Left, ItemStack.Empty);
            Assert.AreEqual(BowPairing.NeedsArrows, Hint(Left, Right), "the active stack is spent");
        }
    }
}
