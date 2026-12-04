using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    public class CompanyBuildingsTests
    {
        private const float Voxel = 0.25f;
        private static readonly CompanyBuildings.Kinds Kinds = new CompanyBuildings.Kinds(1, 2, 3);

        private static Vector3Int At(Vector3 map, Vector3 origin = default)
        {
            return Vector3Int.FloorToInt((map + origin) / Voxel);
        }

        [Test]
        public void WarehouseWallsAreStoneAtTheFootAndBoardsAbove()
        {
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(Vector3.zero, Voxel, Kinds);
            float g = CompanyWork.Ground;
            float north = CompanyWork.Warehouse.yMax;
            Assert.AreEqual(Kinds.Stone, blocks[At(new Vector3(45f, g + 0.3f, north))]);
            Assert.AreEqual(Kinds.Boards, blocks[At(new Vector3(45f, g + 2f, north))]);
        }

        [Test]
        public void WarehouseFloorIsFlushWithTheGround()
        {
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(Vector3.zero, Voxel, Kinds);
            float g = CompanyWork.Ground;
            Assert.AreEqual(Kinds.Boards, blocks[At(new Vector3(CompanyBuildings.BackDoorX, g - 0.1f, 12f))]);
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(CompanyBuildings.BackDoorX, g + 0.1f, 12f))), "nothing stands on the floor in the hall");
        }

        [Test]
        public void WarehouseDoorwaysAreOpen()
        {
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(Vector3.zero, Voxel, Kinds);
            float g = CompanyWork.Ground;
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(CompanyBuildings.BackDoorX, g + 1f, CompanyWork.Warehouse.yMax))));
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(CompanyBuildings.LeadWest, g + 1f, CompanyBuildings.LeadDoorZ))));
            Assert.IsTrue(blocks.ContainsKey(At(new Vector3(CompanyBuildings.BackDoorX, g + CompanyBuildings.DoorHeight + 0.3f, CompanyWork.Warehouse.yMax))), "wall over the door");
        }

        [Test]
        public void TheWarehouse_IsHalfItsFormerFloor_AndItsGroundAndPitStillFit()
        {
            // GL998: half the 26 x 15 m of GL989, on the same middle; the levelled ground narrowed with it, the pit past its back.
            Rect r = CompanyWork.Warehouse;
            Assert.LessOrEqual(r.width * r.height, 26f * 15f * 0.5f + 1e-3f);
            Assert.AreEqual(50f, r.center.x, 1e-3f);
            Rect grounds = CompanyWork.Grounds;
            Assert.IsTrue(grounds.Contains(r.min) && grounds.Contains(r.max), "the warehouse stands on the level ground");
            Assert.Less(grounds.width, 38f, "the ground cut shrinks with it");
            Assert.GreaterOrEqual(CompanyWork.PitCentre.y - CompanyWork.PitRim, grounds.yMax, "the pit stays off the level ground");
        }

        [Test]
        public void TheLeadsRoom_IsWalledOffFromTheStores_WithItsDoorIntoTheHall()
        {
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(Vector3.zero, Voxel, Kinds);
            float g = CompanyWork.Ground;
            float east = (CompanyBuildings.LeadWest + CompanyWork.Warehouse.xMax) * 0.5f;
            Assert.IsTrue(blocks.ContainsKey(At(new Vector3(east, g + 2f, CompanyBuildings.LeadSouth))), "the lead's room's south wall");
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(CompanyBuildings.StoreDoorX, g + 1f, CompanyBuildings.HallSouth))), "the stores' doorway");
            Assert.Greater(CompanyBuildings.LeadDoorZ, CompanyBuildings.LeadSouth + CompanyBuildings.DoorWidth * 0.5f, "the lead's door opens into that room");
        }

        [Test]
        public void WarehouseRoofRidgeIsTrimOverTheMiddle()
        {
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(Vector3.zero, Voxel, Kinds);
            float ridge = CompanyWork.Ground + CompanyBuildings.WallHeight + CompanyBuildings.Rise;
            Rect r = CompanyWork.Warehouse;
            Assert.AreEqual(Kinds.Trim, blocks[At(new Vector3(r.center.x, ridge - 0.1f, r.center.y))]);
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(r.center.x, ridge - 1.5f, r.center.y))), "the hall is open up to the roof");
        }

        [Test]
        public void WarehouseFollowsTheOrigin()
        {
            var origin = new Vector3(100f, 30f, -50f);
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Warehouse(origin, Voxel, Kinds);
            Assert.AreEqual(Kinds.Boards, blocks[At(new Vector3(45f, CompanyWork.Ground + 2f, CompanyWork.Warehouse.yMax), origin)]);
        }

        [Test]
        public void ShedIsClosedWithBoardWallsAndATrimRoof()
        {
            var at = new Vector3(34f, CompanyWork.Ground, 27f);
            Dictionary<Vector3Int, byte> blocks = CompanyBuildings.Shed(Vector3.zero, at, Voxel, Kinds);
            float front = at.x + CompanyBuildings.ShedDepth * 0.5f - 0.1f;
            Assert.AreEqual(Kinds.Stone, blocks[At(new Vector3(front, at.y + 0.1f, at.z))]);
            Assert.AreEqual(Kinds.Boards, blocks[At(new Vector3(front, at.y + 1.2f, at.z))]);
            Assert.AreEqual(Kinds.Trim, blocks[At(new Vector3(at.x, at.y + 2.35f, at.z))]);
            Assert.IsFalse(blocks.ContainsKey(At(new Vector3(at.x, at.y + 1f, at.z))), "hollow inside");
        }
    }
}
