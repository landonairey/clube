using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The Mining Corp's tool shed in the tutorial (GL533): Interact hands out a new company pick when the player has none,
    /// one at a time, so a worn-out pick can be replaced (GL522). The hut itself is terrain voxels (GL899,
    /// <see cref="WriteVoxels"/>); this object carries its painted door, its sign and the box the player interacts with.
    /// </summary>
    public class ToolShed : MonoBehaviour, IInteractable
    {
        /// <summary>The tutorial that decides whether a pick is handed out.</summary>
        public MiningCorpTutorial Tutorial { get; set; }

        public string Prompt => "Take a company pickaxe";

        public void Interact(PlayerInteractor by)
        {
            if (Tutorial != null)
            {
                Tutorial.TakePickFromShed();
            }
        }

        /// <summary>
        /// Writes the shed into the terrain (GL899): stone plinth, oak-board walls, maple-board lean-to roof, its front to +x.
        /// </summary>
        /// <param name="at">The footprint's centre at ground level, map space.</param>
        /// <param name="origin">Where map space's origin is in the world.</param>
        public static void WriteVoxels(WorldView world, Vector3 at, Vector3 origin = default)
        {
            if (CompanyWarehouse.TryKinds(world, out CompanyBuildings.Kinds kinds))
            {
                SquareVoxels.Build(world.World, CompanyBuildings.Shed(origin, at, world.World.Grid.VoxelSize, kinds), world.Config.IsoLevel);
            }
        }

        /// <summary>Puts the shed's door, "Tool Shed" sign and interaction box at a point (world space), facing a direction.</summary>
        public static ToolShed Build(Vector3 at, Vector3 facing, Material material, MiningCorpTutorial tutorial, Material textMaterial)
        {
            var dark = new Color(0.36f, 0.27f, 0.18f);
            float front = CompanyBuildings.ShedDepth * 0.5f;
            var mesh = new LowPolyMeshBuilder();
            mesh.Box(new Vector3(0f, 0.85f, front + 0.02f), new Vector3(1.0f, 1.7f, 0.04f), Quaternion.identity, dark);
            mesh.Box(new Vector3(0f, 2.0f, front + 0.28f), new Vector3(2.4f, 0.42f, 0.05f), Quaternion.identity, dark);
            var go = new GameObject("Tool shed");
            go.transform.position = at;
            Vector3 flat = Vector3.ProjectOnPlane(facing, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f)
            {
                go.transform.rotation = Quaternion.LookRotation(flat);
            }
            go.AddComponent<MeshFilter>().sharedMesh = mesh.Make("Tool shed");
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            // Just outside the voxel walls, so the player's look finds it before the ground's collider.
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, CompanyBuildings.ShedFront * 0.5f, 0f);
            box.size = new Vector3(CompanyBuildings.ShedWidth + 0.1f, CompanyBuildings.ShedFront, CompanyBuildings.ShedDepth + 0.1f);
            // The sign is on the roof's front edge, facing +z at yaw 180 (see CompanyWarehouse.AddText).
            CompanyWarehouse.AddText(go.transform, "TOOL SHED", new Vector3(0f, 2.0f, front + 0.31f), 180f, 0.05f, textMaterial, Color.white);
            ToolShed shed = go.AddComponent<ToolShed>();
            shed.Tutorial = tutorial;
            return shed;
        }
    }
}
