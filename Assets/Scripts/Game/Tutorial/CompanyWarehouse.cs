using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The Mining Corp's warehouse on the tutorial map (GL514), across the work fields' open south end
    /// (<see cref="CompanyWork.Warehouse"/>), its walls, floor and roof terrain voxels (GL899, <see cref="WriteVoxels"/>).
    /// Only two rooms open: the dorm hall, through the back door, with the player's sleeping roll and their name on the
    /// wall beside it, and off it the crew lead's room, with a crate of valuables at the end of his bed. The
    /// company stores behind them stay locked. Crates of supplies stand round the yard. Every crate is the company's:
    /// taking from one is theft (<see cref="CompanyCrate"/>).
    /// </summary>
    public class CompanyWarehouse : MonoBehaviour
    {
        private const float WallHeight = CompanyBuildings.WallHeight;
        private const float Thick = CompanyBuildings.WallThickness;
        // The dirt reaches this far past the walls, so no grass or bush stands against them (GL520).
        private const float Margin = 0.8f;
        private const float DoorWidth = CompanyBuildings.DoorWidth;
        private const float DoorHeight = CompanyBuildings.DoorHeight;
        // How high a worker lies on a sleeping roll (its top is 0.28 m over the floor).
        private const float RollTop = 0.25f;

        private static readonly Color DarkPlank = new Color(0.36f, 0.27f, 0.18f);

        private LowPolyMeshBuilder mesh;
        private Material material;
        private Material textMaterial;
        private GameObject cratePrefab;
        private GameObject rollPrefab;
        private TextMesh bunkName;

        private const float DoorX = CompanyBuildings.BackDoorX;

        /// <summary>Where the player starts (map space): by the back door, facing the crew lead.</summary>
        public static readonly Vector3 Spawn = new Vector3(DoorX, CompanyWork.Ground, 18.2f);

        /// <summary>Where the crew lead stands (map space), out in the work fields.</summary>
        public static readonly Vector3 LeadSpot = new Vector3(DoorX, CompanyWork.Ground, 20.6f);

        /// <summary>Where the ore cart stands (map space): GL989, on the level ground behind the warehouse, east of the back door.</summary>
        public static readonly Vector3 CartSpot = new Vector3(59.2f, CompanyWork.Ground, 18.6f);

        /// <summary>Where the tool shed stands (map space): GL989, on the level ground behind the warehouse, west of the back door, its door facing it.</summary>
        public static readonly Vector3 ShedSpot = new Vector3(40.8f, CompanyWork.Ground, 18.5f);

        // GL998: the dorm hall's rolls lie in two rows along its side walls, heads to the wall, an aisle down the middle from
        // the back door to the stores' door. The west row has the player's roll at its north end (by the name sign) and three
        // diggers'; the east row three more, the crew lead's doorway past them.
        private const float WestRowX = 44.8f, EastRowX = 49.7f;
        private static readonly Vector2[] WorkerBeds =
        {
            new Vector2(WestRowX, 8.3f), new Vector2(WestRowX, 10.3f), new Vector2(WestRowX, 12.3f),
            new Vector2(EastRowX, 8.3f), new Vector2(EastRowX, 10.3f), new Vector2(EastRowX, 12.3f),
        };
        private static readonly Vector2 PlayerBed = new Vector2(WestRowX, 14.3f);

        // How far the middle of the mattress lies from the roll's middle, towards its foot.
        private const float MattressOffset = 0.05f;

        /// <summary>Where a worker lies in the dorm hall bunk <paramref name="index"/> (map space, middle of the mattress).</summary>
        public static Vector3 WorkerBedSpot(int index)
        {
            Vector2 at = WorkerBeds[index % WorkerBeds.Length];
            return new Vector3(at.x, G + RollTop, at.y) - WorkerBedHeading(index) * MattressOffset;
        }

        /// <summary>The way bunk <paramref name="index"/>'s head points (map space): to the wall its row stands against.</summary>
        public static Vector3 WorkerBedHeading(int index)
        {
            return WorkerBeds[index % WorkerBeds.Length].x < DoorX ? Vector3.left : Vector3.right;
        }

        /// <summary>Number of bunks the diggers have.</summary>
        public static int WorkerBedCount => WorkerBeds.Length;

        /// <summary>Just inside the back door, in the dorm hall (map space): the diggers pass it to reach their bunks.</summary>
        public static readonly Vector3 DoorInside = new Vector3(DoorX, CompanyWork.Ground, 14.6f);

        /// <summary>Just outside the back door (map space).</summary>
        public static readonly Vector3 DoorOutside = new Vector3(DoorX, CompanyWork.Ground, 17.6f);

        /// <summary>Where a digger stops in the aisle at its bunk's foot before lying down (map space).</summary>
        public static Vector3 WorkerBedSide(int index)
        {
            Vector2 at = WorkerBeds[index % WorkerBeds.Length];
            return new Vector3(at.x, CompanyWork.Ground, at.y) - WorkerBedHeading(index) * 1.5f;
        }

        // A roll's yaw for a head pointing along heading (a roll's head is +z at yaw 0).
        private static float Yaw(Vector3 heading)
        {
            return Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        }

        /// <summary>The player's bunk.</summary>
        public SleepingRoll Bunk { get; private set; }

        /// <summary>
        /// Builds the warehouse, the beds and the crates under a parent placed like the world (map space), filling the yard's
        /// crates from one list and the crew lead's crate from another.
        /// </summary>
        public static CompanyWarehouse Build(Transform map, Material material, MiningCorpTutorial tutorial, ItemDefinition[] supplies, ItemDefinition[] valuables, Material textMaterial = null, GameObject cratePrefab = null,
            GameObject rollPrefab = null)
        {
            var go = new GameObject("Company warehouse");
            go.transform.SetParent(map, false);
            CompanyWarehouse house = go.AddComponent<CompanyWarehouse>();
            house.material = material;
            house.textMaterial = textMaterial;
            house.cratePrefab = cratePrefab;
            house.rollPrefab = rollPrefab;
            // The walls, floor and roof are terrain voxels (GL899, WriteVoxels); only the painted loading doors and the
            // locked door are models.
            house.mesh = new LowPolyMeshBuilder();
            house.BuildDoors();
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = house.mesh.Make("Company warehouse");
            go.AddComponent<MeshRenderer>().sharedMaterial = material;

            house.Bunk = house.Bed(new Vector3(PlayerBed.x, 0f, PlayerBed.y), Yaw(Vector3.left), true);
            house.NameSign(new Vector3(CompanyWork.Warehouse.xMin + Thick * 0.5f + 0.05f, G + 1.5f, PlayerBed.y));
            for (int i = 0; i < WorkerBeds.Length; i++)
            {
                house.Bed(new Vector3(WorkerBeds[i].x, 0f, WorkerBeds[i].y), Yaw(WorkerBedHeading(i)), false);
            }
            // GL998: the crew lead's room (5 x 4 m) north of the stores: the lead's roll along its east wall, head north, the
            // crate at its foot and a small table by the south wall (BuildDoors).
            house.Bed(new Vector3(55.6f, 0f, 14.7f), 0f, false);
            house.Crate(new Vector3(55.6f, 0f, 13.1f), 0f, tutorial, valuables, "The crew lead's crate");
            // One on the back wall facing the work fields (GL526), one inside the dorm hall (GL546) west of the stores' door,
            // and the Employee of the Month east of it (GL999).
            float hallSouthFace = CompanyBuildings.HallSouth + Thick * 0.5f + 0.05f;
            house.RulesSign(new Vector3(52.5f, G + 2.4f, CompanyWork.Warehouse.yMax + Thick * 0.5f + 0.05f));
            house.RulesSign(new Vector3(45f, G + 2.4f, hallSouthFace));
            EmployeePoster.Build(go.transform, new Vector3(49.6f, G + 1.7f, hallSouthFace), 0f, material, textMaterial);
            house.Lamp(new Vector3(DoorX, WallHeight - 0.6f, 11.5f));
            house.Lamp(new Vector3(53.8f, WallHeight - 0.6f, 13.7f));

            // GL989: all on the company's level ground behind the warehouse and beside it, clear of the pit.
            Vector3[] yard = { new Vector3(44.2f, 0f, 17.4f), new Vector3(52.5f, 0f, 17.6f), new Vector3(41.2f, 0f, 12f), new Vector3(58.8f, 0f, 12.2f) };
            for (int i = 0; i < yard.Length; i++)
            {
                ItemDefinition item = supplies != null && supplies.Length > 0 ? supplies[i % supplies.Length] : null;
                var loot = new System.Collections.Generic.List<ItemDefinition>();
                if (item != null)
                {
                    loot.Add(item);
                }
                for (int v = 0; valuables != null && valuables.Length > 0 && v < 3; v++)
                {
                    loot.Add(valuables[(i * 2 + v) % valuables.Length]);
                }
                house.Crate(yard[i], 20f * i, tutorial, loot.ToArray(), "A supply crate");
            }
            return house;
        }

        private static float G => CompanyWork.Ground;

        /// <summary>
        /// Turns the ground under the warehouse to a material without grass (dirt), so no grass grows up through its
        /// floor. Map space, through the world's edit path.
        /// </summary>
        /// <param name="origin">Where the map space's origin is in the world's own space: zero on the Tutorial map, the quarry pit's offset on the bounded map (GL734).</param>
        public static void ClearGround(WorldView world, Vector3 origin = default)
        {
            VoxelMaterial dirt = world.Config.Materials != null ? world.Config.Materials.Find("Dirt") : null;
            if (dirt == null || world.World == null)
            {
                return;
            }
            WorldGrid grid = world.World.Grid;
            Rect r = CompanyWork.Warehouse;
            Vector3Int min = grid.WorldToNearestSample(origin + new Vector3(r.xMin - Margin, G - 0.75f, r.yMin - Margin));
            Vector3Int max = grid.WorldToNearestSample(origin + new Vector3(r.xMax + Margin, G + 0.75f, r.yMax + Margin));
            for (int x = min.x; x <= max.x; x++)
            {
                for (int y = min.y; y <= max.y; y++)
                {
                    for (int z = min.z; z <= max.z; z++)
                    {
                        world.World.SetMaterial(new Vector3Int(x, y, z), dirt.Id);
                    }
                }
            }
        }

        // The front's big loading doors, painted on the outside of the south wall, and the stores' locked door in its doorway.
        private void BuildDoors()
        {
            Rect r = CompanyWork.Warehouse;
            mesh.Box(new Vector3(r.center.x, G + 1.8f, r.yMin - Thick * 0.5f - 0.03f), new Vector3(6f, 3.6f, 0.05f), Quaternion.identity, DarkPlank);
            Door(new Vector3(CompanyBuildings.StoreDoorX, G + DoorHeight * 0.5f, CompanyBuildings.HallSouth), new Vector3(DoorWidth, DoorHeight, Thick * 0.6f));
            Table(new Vector3(53.2f, G, CompanyBuildings.LeadSouth + Thick * 0.5f + 0.5f));
        }

        // GL998: the crew lead's small table and stool, against the south wall of the lead's room.
        private void Table(Vector3 at)
        {
            var top = new Vector3(1.2f, 0.05f, 0.7f);
            mesh.Box(at + new Vector3(0f, 0.75f, 0f), top, Quaternion.identity, DarkPlank);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    mesh.Box(at + new Vector3(sx * 0.52f, 0.37f, sz * 0.27f), new Vector3(0.06f, 0.74f, 0.06f), Quaternion.identity, DarkPlank);
                }
            }
            mesh.Box(at + new Vector3(0f, 0.22f, 0.65f), new Vector3(0.4f, 0.44f, 0.4f), Quaternion.identity, new Color(0.43f, 0.32f, 0.22f));
            var solid = new GameObject("Table");
            solid.transform.SetParent(transform, false);
            solid.transform.localPosition = at + new Vector3(0f, 0.39f, 0f);
            solid.AddComponent<BoxCollider>().size = new Vector3(top.x, 0.78f, top.z);
        }

        /// <summary>
        /// Writes the warehouse into the terrain (GL899): stone, oak boards and maple boards, as a settlement building is
        /// (<see cref="CompanyBuildings.Warehouse"/>). Run after <see cref="ClearGround"/>, which would turn its floor to dirt.
        /// Writing it again only puts back what's there, so it can run as more ground loads.
        /// </summary>
        public static void WriteVoxels(WorldView world, Vector3 origin = default)
        {
            if (TryKinds(world, out CompanyBuildings.Kinds kinds))
            {
                SquareVoxels.Build(world.World, CompanyBuildings.Warehouse(origin, world.World.Grid.VoxelSize, kinds), world.Config.IsoLevel);
            }
        }

        /// <summary>The materials the company's buildings are made of, as settlement buildings (stone, oak boards, maple boards).</summary>
        internal static bool TryKinds(WorldView world, out CompanyBuildings.Kinds kinds)
        {
            kinds = default;
            MaterialRegistry registry = world.Config.Materials;
            if (registry == null || world.World == null)
            {
                return false;
            }
            VoxelMaterial stone = registry.Find("Stone");
            VoxelMaterial boards = registry.Find("Oak boards");
            VoxelMaterial trim = registry.Find("Maple boards");
            if (stone == null || boards == null || trim == null)
            {
                return false;
            }
            kinds = new CompanyBuildings.Kinds(stone.Id, boards.Id, trim.Id);
            return true;
        }

        // A shut door that only says it's locked.
        private void Door(Vector3 centre, Vector3 size)
        {
            mesh.Box(centre, size, Quaternion.identity, DarkPlank);
            var door = new GameObject("Locked door");
            door.transform.SetParent(transform, false);
            door.transform.localPosition = centre;
            door.AddComponent<BoxCollider>().size = size;
            door.AddComponent<LockedDoor>();
        }

        // The game's own sleeping roll (GL899) lying on the floor at a point, its head towards +z turned by yaw; the
        // player's own can be slept in.
        private SleepingRoll Bed(Vector3 centre, float yaw, bool own)
        {
            if (rollPrefab == null)
            {
                return null;
            }
            GameObject go = ModelCopy.Copy(rollPrefab, transform, own ? "Your sleeping roll" : "Sleeping roll", colliders: true);
            go.transform.localPosition = new Vector3(centre.x, G, centre.z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!own)
            {
                return null;
            }
            SleepingRoll roll = go.AddComponent<SleepingRoll>();
            roll.FitsGround = false;
            roll.Label = "Sleep in your bunk";
            return roll;
        }

        // A board on the wall beside the player's roll that will carry their name (GL899), facing +x into the hall.
        private void NameSign(Vector3 at)
        {
            // GL990: a board in the road signs' design, wide enough for the longest name (written when the player gives it).
            bunkName = WallSign.Build(transform, "Name sign", "", at, 90f, NameLetters, new Vector2(NameBoardWidth, 0.4f), material, textMaterial, 899);
        }

        private const float NameLetters = 0.03f;
        private const float NameBoardWidth = 1.5f;

        // The game's own wooden crate (GL553), a StorageChest with an inventory; taking from it is theft (CompanyCrate).
        private void Crate(Vector3 at, float yaw, MiningCorpTutorial tutorial, ItemDefinition[] loot, string title)
        {
            if (cratePrefab == null)
            {
                return;
            }
            GameObject go = Instantiate(cratePrefab, transform);
            go.name = title;
            go.transform.localPosition = new Vector3(at.x, G, at.z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (go.TryGetComponent(out PlacedObject placed))
            {
                placed.Fixed = true;
                placed.Item = null;
            }
            if (!go.TryGetComponent(out StorageChest chest))
            {
                return;
            }
            chest.MadeOf(1f);
            chest.Rename(title + " (company property: do not take)");
            if (loot != null)
            {
                foreach (ItemDefinition item in loot)
                {
                    chest.Storage.Add(item);
                }
            }
            go.AddComponent<CompanyCrate>().Watch(chest, tutorial);
        }

        /// <summary>Writes the player's name on the sign by their sleeping roll (GL530, GL899).</summary>
        public void NameBunk(string name)
        {
            if (bunkName != null)
            {
                WallSign.Rewrite(bunkName, name, NameBoardWidth, NameLetters);
            }
        }

        // The Mining Corp's rules on a board on the warehouse's back wall, facing the work fields (GL526).
        private void RulesSign(Vector3 at)
        {
            // GL990: in the road signs' design.
            WallSign.Build(transform, "Rules sign", "MINING CORP RULES\n\n1. No Stealing\n2. Fill your quota", at, 0f, 0.032f,
                new Vector2(2.4f, 1.4f), material, textMaterial, 526 + Mathf.RoundToInt(at.x));
        }

        private void Lamp(Vector3 at)
        {
            var go = new GameObject("Lamp");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(at.x, G + at.y, at.z);
            Light lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 10f;
            lamp.intensity = 1.6f;
            lamp.color = new Color(1f, 0.85f, 0.6f);
            lamp.shadows = LightShadows.None;
        }
    }
}
