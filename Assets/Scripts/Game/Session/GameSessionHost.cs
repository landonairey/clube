using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Runs the menu's game in the world scene (GL203, GL205): gives the world the session's seed before it
    /// starts, puts a loaded save back (the edited chunks before the world streams, then the player, the
    /// clock, drying clay and what was built, once the player is switched on), and gathers it all into a
    /// <see cref="GameSave"/> for Save and Exit. Played straight from the Editor (no session) it changes
    /// nothing, and saving still works.
    /// </summary>
    [RequireComponent(typeof(WorldView))]
    public class GameSessionHost : MonoBehaviour, IWorldConfigOverride
    {
        [Tooltip("Every item, to find the saved ones by id.")]
        [SerializeField]
        private ItemCatalog catalog;

        [Tooltip("The player, whose state is saved; may start switched off (the lab's camera toggle switches it on).")]
        [SerializeField]
        private PlayerSaveState player;

        [SerializeField]
        private GameClock clock;

        [SerializeField]
        private DroppedGroundDrying drying;

        private WorldView worldView;
        private BushScatter bushes;

        // A loaded save still to be put back on the player and the built objects.
        private GameSave restoring;

        /// <summary>Every item, for components that restore their own saved items (GL610: dropped items).</summary>
        public ItemCatalog Catalog => catalog;

        /// <summary>The world's materials, for the same.</summary>
        public MaterialRegistry Materials => worldView != null && worldView.Config != null ? worldView.Config.Materials : null;

        /// <summary>The game mode saved with the game: the session's, or World when played from the Editor.</summary>
        public GameMode Mode => GameSession.IsActive ? GameSession.Mode : editorMode;

        [Tooltip("The game mode a game played straight from the Editor is saved as: this scene's mode.")]
        [SerializeField]
        private GameMode editorMode = GameMode.World;

        public void Apply(WorldConfig playCopy)
        {
            if (GameSession.IsActive)
            {
                playCopy.Terrain.Seed = GameSession.Seed;
            }
        }

        private void Awake()
        {
            worldView = GetComponent<WorldView>();
            bushes = GetComponent<BushScatter>();
        }

        private void Start()
        {
            GameSave save = GameSession.IsActive ? GameSession.Loaded : null;
            if (save == null || worldView.World == null)
            {
                return;
            }
            // Before the world streams its first chunk (WorldView.Update), so edited ones aren't generated.
            WorldSaving.Restore(worldView.World, save.Chunks);
            if (bushes != null)
            {
                bushes.Restore(save.RemovedBushes);
            }
            if (clock != null)
            {
                clock.Restore(save.Days);
            }
            if (drying != null && worldView.Config.Materials != null)
            {
                foreach (DryingSave sample in save.Drying)
                {
                    drying.Drying.Restore(sample.Sample, worldView.Config.Materials.Get(sample.Material), sample.ReadyAt);
                }
            }
            restoring = save;
            GameSession.ForgetLoaded();
        }

        private void Update()
        {
            // Stations find the player's skills, and "? ore" comes from the player's knowledge: wait for the player.
            if (restoring == null || (player != null && (!player.isActiveAndEnabled || !player.IsReady)))
            {
                return;
            }
            var items = new ItemLookup(catalog, player != null ? player.Ores : null);
            MaterialRegistry materials = worldView.Config.Materials;
            if (player != null && restoring.Player != null)
            {
                player.Restore(restoring.Player, items, materials);
            }
            PlacedObjectSaving.Restore(restoring.Placed, items, materials);
            foreach (ISavedValues saved in SavedValues())
            {
                saved.RestoreValues(restoring.Values);
            }
            restoring = null;
        }

        /// <summary>True while a loaded save waits for the player to be restored into (it moves them, GL994).</summary>
        public bool IsRestoring => restoring != null;

        /// <summary>The world's name (GL206): the session's, or the default when played from the Editor.</summary>
        public string WorldName => GameSession.IsActive ? GameSession.WorldName : SaveNames.DefaultWorldName;

        /// <summary>The name a save gets when the player doesn't type one (GL207): world, mode, the game's day (GL260) and the time now.</summary>
        public string DefaultSaveName => SaveNames.DefaultSaveName(WorldName, Mode.ToString(), Day, DateTime.Now);

        // The day the game is on, from the sky's clock; day 1 without one.
        private int Day => GetComponent<DayNightCycle>() is DayNightCycle sky ? sky.Day : 1;

        // Every component in the scene that keeps named values (GL442).
        private static IEnumerable<ISavedValues> SavedValues()
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour is ISavedValues saved)
                {
                    yield return saved;
                }
            }
        }

        /// <summary>Everything a save keeps, as it is now, under a name.</summary>
        public GameSave Capture(string saveName)
        {
            var save = new GameSave
            {
                Header = new SaveHeader
                {
                    SaveName = saveName,
                    WorldName = WorldName,
                    Mode = Mode.ToString(),
                    Seed = worldView.Config.Terrain.Seed,
                    SavedAt = DateTime.UtcNow,
                    Build = BuildInfo.Version,
                },
                Days = clock != null ? clock.Days : 0d,
                Placed = PlacedObjectSaving.Capture(),
            };
            if (worldView.World != null)
            {
                save.Chunks = WorldSaving.Capture(worldView.World);
            }
            if (bushes != null)
            {
                save.RemovedBushes = new List<Vector2Int>(bushes.RemovedCells);
            }
            if (player != null && player.IsReady)
            {
                save.Player = player.Capture();
            }
            foreach (ISavedValues saved in SavedValues())
            {
                saved.SaveValues(save.Values);
            }
            if (drying != null)
            {
                foreach ((Vector3Int sample, VoxelMaterial material, double readyAt) in drying.Drying.Waiting)
                {
                    save.Drying.Add(new DryingSave { Sample = sample, Material = material.Id, ReadyAt = readyAt });
                }
            }
            return save;
        }

        /// <summary>
        /// Writes the game as a save of this name, replacing one of the same name (GL207); an empty name takes
        /// <see cref="DefaultSaveName"/>. False, with the reason, when it couldn't.
        /// </summary>
        public bool Save(string saveName, out string problem)
        {
            if (restoring != null)
            {
                // Still putting a save back: saving now would lose the part not yet restored.
                problem = "The game is still loading.";
                return false;
            }
            if (GameSession.IsActive && GameSession.Tutorial)
            {
                // The quarry is no place to come back to (GL479): the game saves once the tutorial is over.
                problem = "The tutorial can't be saved.";
                return false;
            }
            if (ArrivalCutscene.IsPlaying)
            {
                // The player is on a cart, in the air or on the ground (GL583): a save now would load mid-ride.
                problem = "Wait for the arrival to finish.";
                return false;
            }
            string name = SaveNames.Clean(saveName);
            return SaveSlots.Write(Capture(name.Length > 0 ? name : DefaultSaveName), out problem);
        }
    }
}
