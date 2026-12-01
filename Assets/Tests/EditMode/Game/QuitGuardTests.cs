using NUnit.Framework;
using UnityEngine;

namespace Clube.Game.Tests
{
    /// <summary>GL926: what the window's close button does, scene by scene.</summary>
    public class QuitGuardTests
    {
        private GameObject made;

        [TearDown]
        public void CleanUp()
        {
            foreach (PauseMenu menu in Object.FindObjectsByType<PauseMenu>(FindObjectsSortMode.None))
            {
                menu.Close(); // gives time and the cursor back
                Object.DestroyImmediate(menu.gameObject);
            }
            if (made != null)
            {
                Object.DestroyImmediate(made);
            }
        }

        [Test]
        public void ClosesStraightAwayOutsidePlayScenes()
        {
            Assert.IsTrue(QuitGuard.AllowsClose());
        }

        [Test]
        public void APlaySceneAsksFirstWithTheGamePaused()
        {
            made = new GameObject("menu");
            PauseMenu menu = made.AddComponent<PauseMenu>();

            Assert.IsFalse(QuitGuard.AllowsClose());

            Assert.IsTrue(menu.IsOpen);
            Assert.IsTrue(menu.IsAskingToClose);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(QuitGuard.AllowsClose(), "A second press of X still asks.");
            menu.Close();
            Assert.IsFalse(menu.IsAskingToClose);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void APlayerWithoutAPauseMenuGetsOneToAskWith()
        {
            made = new GameObject("player");
            made.AddComponent<PlayerController>();

            Assert.IsFalse(QuitGuard.AllowsClose());

            PauseMenu menu = Object.FindAnyObjectByType<PauseMenu>();
            Assert.IsNotNull(menu);
            Assert.IsTrue(menu.IsAskingToClose);
        }
    }
}
