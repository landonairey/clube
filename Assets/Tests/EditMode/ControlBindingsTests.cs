using NUnit.Framework;

namespace Clube.Core.Tests
{
    /// <summary>The player's key choices (GL978): swapping, defaults and the saved text.</summary>
    public class ControlBindingsTests
    {
        private static ControlBindings Make()
        {
            var bindings = new ControlBindings();
            bindings.Add("jump", "<Keyboard>/space");
            bindings.Add("use", "<Keyboard>/e");
            bindings.Add("attack", "<Mouse>/leftButton");
            return bindings;
        }

        [Test]
        public void AssigningAFreeKeyChangesOnlyThatEntry()
        {
            ControlBindings bindings = Make();
            var changed = bindings.Assign("use", "<Keyboard>/f");
            Assert.AreEqual(new[] { "use" }, changed.ToArray());
            Assert.AreEqual("<Keyboard>/f", bindings.Find("use").Path);
            Assert.AreEqual("<Keyboard>/space", bindings.Find("jump").Path);
        }

        [Test]
        public void AssigningAKeyInUseSwapsTheTwo()
        {
            ControlBindings bindings = Make();
            var changed = bindings.Assign("jump", "<Keyboard>/e");
            Assert.AreEqual(2, changed.Count);
            Assert.AreEqual("<Keyboard>/e", bindings.Find("jump").Path);
            Assert.AreEqual("<Keyboard>/space", bindings.Find("use").Path);
        }

        [Test]
        public void AssigningTheSameKeyChangesNothing()
        {
            ControlBindings bindings = Make();
            Assert.IsEmpty(bindings.Assign("jump", "<keyboard>/SPACE"));
            Assert.IsTrue(bindings.Find("jump").IsDefault);
        }

        [Test]
        public void ResetPutsEveryKeyBack()
        {
            ControlBindings bindings = Make();
            bindings.Assign("jump", "<Keyboard>/e");
            bindings.Assign("attack", "<Mouse>/rightButton");
            bindings.ResetToDefaults();
            foreach (ControlBindings.Entry entry in bindings.Entries)
            {
                Assert.IsTrue(entry.IsDefault, entry.Id);
            }
        }

        [Test]
        public void SavedTextHoldsOnlyChangesAndLoadsBack()
        {
            ControlBindings bindings = Make();
            Assert.AreEqual(string.Empty, bindings.SaveText());
            bindings.Assign("jump", "<Keyboard>/e");
            string text = bindings.SaveText();

            ControlBindings loaded = Make();
            loaded.LoadText(text);
            Assert.AreEqual("<Keyboard>/e", loaded.Find("jump").Path);
            Assert.AreEqual("<Keyboard>/space", loaded.Find("use").Path);
            Assert.AreEqual("<Mouse>/leftButton", loaded.Find("attack").Path);
        }

        [Test]
        public void LoadingIgnoresUnknownIdsAndClashes()
        {
            ControlBindings bindings = Make();
            // "use" saved onto attack's key without attack moving: the clash goes back to its default.
            bindings.LoadText("gone=<Keyboard>/z\nuse=<Mouse>/leftButton\n");
            Assert.AreEqual("<Keyboard>/e", bindings.Find("use").Path);
            Assert.AreEqual("<Mouse>/leftButton", bindings.Find("attack").Path);
        }
    }
}
