using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Clube.Game.Tests
{
    public class LabListTests
    {
        [Test]
        public void OffersTheFourLabs()
        {
            CollectionAssert.AreEqual(
                new[] { "VoxelLab", "ChunkLab", "WorldLab", "ProceduralWorldLab" },
                LabList.All.Select(entry => GameScenes.For(entry.Mode)).ToArray());
        }

        [Test]
        public void EveryLabsSceneIsInTheBuildSettings()
        {
            string[] built = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => Path.GetFileNameWithoutExtension(scene.path))
                .ToArray();
            foreach (LabList.Entry entry in LabList.All)
            {
                CollectionAssert.Contains(built, GameScenes.For(entry.Mode));
            }
        }
    }
}
