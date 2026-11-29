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

        private static readonly Color Plank = new Color(0.55f, 0.43f, 0.3f);
        private static readonly Color DarkPlank = new Color(0.36f, 0.27f, 0.18f);

        private LowPolyMeshBuilder mesh;
        private Material material;
        private Material textMaterial;
        private GameObject cratePrefab;
        private GameObject rollPrefab;
        private TextMesh bunkName;

        /// <summary>Where the player starts (map space): by the back door, facing the crew lead.</summary>
        public static readonly Vector3 Spawn = new Vector3(44f, CompanyWork.Ground, 18.2f);

        /// <summary>Where the crew lead stands (map space), out in the work fields.</summary>
        public static readonly Vector3 LeadSpot = new Vector3(44f, CompanyWork.Ground, 20.6f);

        /// <summary>Where the ore cart stands (map space), near the mountain's foot.</summary>
        public static readonly Vector3 CartSpot = new Vector3(52f, CompanyWork.Ground, 38f);

        /// <summary>Where the tool shed stands (map space), off to the side of the fields, its door facing the yard.</summary>
        public static readonly Vector3 ShedSpot = new Vector3(34f, CompanyWork.Ground, 27f);

        // The dorm hall's bunks along its north wall, head to +z: the six diggers sleep here (GL551).
        private static readonly float[] WorkerBedX = { 37f, 40f, 43f, 46f, 50f, 54f };
        private const float BedZ = 9.4f;

        /// <summary>Where a worker lies in the dorm hall bunk <paramref name="index"/> (map space, middle of the mattress), and the way it points (+z).</summary>
        public static Vector3 WorkerBedSpot(int index)
        {
            return new Vector3(WorkerBedX[index % WorkerBedX.Length], G + RollTop, BedZ - 0.05f);
        }

        /// <summary>Number of bunks the diggers have.</summary>
        public static int WorkerBedCount => WorkerBedX.Length;

        /// <summary>Just inside the back door, in the dorm hall (map space): the diggers pass it to reach their bunks.</summary>
        public static readonly Vector3 DoorInside = new Vector3(44f, CompanyWork.Ground, 14f);

        /// <summary>Just outside the back door (map space).</summary>
        public static readonly Vector3 DoorOutside = new Vector3(44f, CompanyWork.Ground, 17.6f);

        /// <summary>Where a digger stops beside its bunk's head before lying down (map space).</summary>
        public static Vector3 WorkerBedSide(int index)
        {
            return new Vector3(WorkerBedX[index % WorkerBedX.Length], CompanyWork.Ground, 11.6f);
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

            house.Bunk = house.Bed(new Vector3(PlayerBedX, 0f, BedZ), 0f, true);
            house.NameSign(new Vector3(CompanyWork.Warehouse.xMin + Thick * 0.5f + 0.05f, G + 1.5f, BedZ));
            foreach (float x in WorkerBedX)
            {
                house.Bed(new Vector3(x, 0f, BedZ), 0f, false);
            }
            house.Bed(new Vector3(66.4f, 0f, 14.2f), 90f, false);
            house.Crate(new Vector3(64.8f, 0f, 14.2f), 90f, tutorial, valuables, "The crew lead's crate");
            // One on the back wall facing the work fields (GL526), one inside the dorm hall (GL546).
            house.RulesSign(new Vector3(56f, G + 2.4f, CompanyWork.Warehouse.yMax + Thick * 0.5f + 0.05f));
            house.RulesSign(new Vector3(44f, G + 2.4f, 8f + Thick * 0.5f + 0.05f));
            house.Lamp(new Vector3(44f, WallHeight - 0.6f, 12f));
            house.Lamp(new Vector3(62f, WallHeight - 0.6f, 12f));

            Vector3[] yard = { new Vector3(33.4f, 0f, 19f), new Vector3(66.6f, 0f, 19.2f), new Vector3(31.4f, 0f, 38f), new Vector3(68.6f, 0f, 30f) };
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

        // The player's roll in the dorm hall, against its west wall so the name sign hangs beside it.
        private const float PlayerBedX = 33.2f;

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
            var board = new GameObject("Name sign");
            board.transform.SetParent(transform, false);
            board.transform.localPosition = at;
            board.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var boardMesh = new LowPolyMeshBuilder();
            boardMesh.Box(Vector3.zero, new Vector3(1.1f, 0.36f, 0.05f), Quaternion.identity, Plank);
            boardMesh.Box(new Vector3(0f, 0f, -0.01f), new Vector3(1.18f, 0.44f, 0.04f), Quaternion.identity, DarkPlank);
            board.AddComponent<MeshFilter>().sharedMesh = boardMesh.Make("Name sign");
            board.AddComponent<MeshRenderer>().sharedMaterial = material;
            // Local +z faces the hall here (yaw 90), so the words face it at yaw 180 (see AddText).
            bunkName = AddText(board.transform, "", new Vector3(0f, 0f, 0.04f), 180f, 0.03f, textMaterial);
        }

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
                bunkName.text = name;
            }
        }

        // The Mining Corp's rules on a board on the warehouse's back wall, facing the work fields (GL526).
        private void RulesSign(Vector3 at)
        {
            var board = new GameObject("Rules sign");
            board.transform.SetParent(transform, false);
            board.transform.localPosition = at;
            var boardMesh = new LowPolyMeshBuilder();
            boardMesh.Box(Vector3.zero, new Vector3(2.4f, 1.5f, 0.08f), Quaternion.identity, Plank);
            boardMesh.Box(new Vector3(0f, 0f, -0.01f), new Vector3(2.5f, 1.6f, 0.05f), Quaternion.identity, DarkPlank);
            board.AddComponent<MeshFilter>().sharedMesh = boardMesh.Make("Rules sign");
            board.AddComponent<MeshRenderer>().sharedMaterial = material;
            AddText(board.transform, "MINING CORP RULES\n\n1. No Stealing\n2. Fill your quota", new Vector3(0f, 0f, 0.05f), 180f, 0.032f, textMaterial);
        }

        // Words on a board: a TextMesh child, facing -z at yaw 0 (so yaw 180 reads from +z).
        internal static TextMesh AddText(Transform parent, string text, Vector3 at, float yaw, float size, Material textMaterial, Color? color = null)
        {
            var go = new GameObject("Sign text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var mesh = go.AddComponent<TextMesh>();
            Font font = GameFont.Get();
            mesh.font = font;
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color ?? new Color(0.16f, 0.1f, 0.05f);
            Material shown = textMaterial != null ? new Material(textMaterial) : font.material;
            shown.mainTexture = font.material.mainTexture;
            go.GetComponent<MeshRenderer>().sharedMaterial = shown;
            return mesh;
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
