using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    // GL983, GL984: the grind wheel's work, one item a turn by its table.
    public class GrindingTests
    {
        private VoxelMaterial stoneMaterial;
        private VoxelMaterial ore;
        private ItemDefinition raw, crushed, pulverized, stone, crushedStone;
        private GrindingTable table;

        [SetUp]
        public void SetUp()
        {
            stoneMaterial = VoxelMaterial.Create(0, "Stone");
            ore = VoxelMaterial.Create(19, "Cassiterite", VoxelMaterialCategory.Ore);
            raw = ItemDefinition.Create("cassiterite", "Cassiterite", 256);
            crushed = ItemDefinition.Create("crushed-cassiterite", "Crushed cassiterite", 256);
            pulverized = ItemDefinition.Create("pulverized-cassiterite", "Pulverized cassiterite", 256);
            stone = ItemDefinition.Create("stone", "Stone", 256);
            crushedStone = ItemDefinition.Create("crushed-stone", "Crushed stone", 256);
            table = GrindingTable.Create(crushedStone,
                new GrindingTable.Row(raw, crushed, true),
                new GrindingTable.Row(crushed, pulverized, true),
                new GrindingTable.Row(stone, crushedStone, false));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in new Object[] { table, stoneMaterial, ore, raw, crushed, pulverized, stone, crushedStone })
            {
                Object.DestroyImmediate(made);
            }
        }

        private Composition Ore(float share) => Composition.From(new Content(ore, share), new Content(stoneMaterial, 1f - share));

        [Test]
        public void RawOre_GrindsToCrushedOre_AndCrushedStone()
        {
            var input = new Inventory(4);
            var output = new Inventory(4);
            input.Add(raw, 3, Ore(0.2f));

            Assert.IsTrue(Grinding.GrindOne(input, output, table, null));

            Assert.AreEqual(2f, input.AmountOf(raw), 1e-3f, "One item a turn.");
            // Half of the 80% rock comes off: 0.6 of an item of crushed ore and 0.4 of crushed stone.
            Assert.AreEqual(0.6f, output.AmountOf(crushed), 2e-3f);
            Assert.AreEqual(0.4f, output.AmountOf(crushedStone), 2e-3f);
        }

        [Test]
        public void CrushedOre_GrindsToPulverizedOre_Richer()
        {
            var input = new Inventory(4);
            var output = new Inventory(4);
            Composition crushedContents = Crushing.Crush(Ore(0.2f), out _);
            input.Add(crushed, 2, crushedContents);

            Assert.IsTrue(Grinding.GrindOne(input, output, table, null));

            Assert.AreEqual(1f, input.AmountOf(crushed), 1e-3f);
            Assert.Greater(output.AmountOf(pulverized), 0f);
            Composition powder = output.ContentsOf(pulverized);
            Assert.Greater(powder.FractionOf(ore), crushedContents.FractionOf(ore), "A second grind knocks off more rock.");
        }

        [Test]
        public void CrushedStone_DoesNotGrind()
        {
            var input = new Inventory(4);
            var output = new Inventory(4);
            input.Add(crushedStone, 5);

            Assert.AreEqual(-1, Grinding.NextSlot(input, table));
            Assert.IsFalse(Grinding.GrindOne(input, output, table, null));
            Assert.AreEqual(5f, input.AmountOf(crushedStone), 1e-3f);
            Assert.AreEqual(0f, output.AmountOf(crushedStone), 1e-3f);
        }

        [Test]
        public void SkipsWhatDoesNotGrind_ToTheNextSlot()
        {
            var input = new Inventory(4);
            var output = new Inventory(4);
            input.Add(crushedStone, 5);
            input.Add(stone, 2);

            Assert.IsTrue(Grinding.GrindOne(input, output, table, null));
            Assert.AreEqual(1f, input.AmountOf(stone), 1e-3f);
            Assert.AreEqual(1f, output.AmountOf(crushedStone), 1e-3f, "Stone grinds whole into crushed stone.");
        }

        [Test]
        public void FullOutputs_TakeNothing()
        {
            var input = new Inventory(4);
            var output = new Inventory(1);
            input.Add(raw, 3, Ore(0.2f));
            output.Add(stone, 256);

            Assert.IsFalse(Grinding.GrindOne(input, output, table, null));
            Assert.AreEqual(3f, input.AmountOf(raw), 1e-3f);
            Assert.AreEqual(0f, output.AmountOf(crushed), 1e-3f);
        }
    }
}
