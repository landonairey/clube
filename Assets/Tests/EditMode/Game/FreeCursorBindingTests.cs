using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Clube.Game.Tests
{
    /// <summary>GL923: Right Alt does whatever Left Alt does.</summary>
    public class FreeCursorBindingTests
    {
        private static InputActionAsset Actions => AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");

        [Test]
        public void FreeCursorAnswersEitherAlt()
        {
            InputAction action = Actions.FindAction("FreeCursor", true);

            CollectionAssert.Contains(System.Linq.Enumerable.Select(action.bindings, binding => binding.path), "<Keyboard>/alt");
        }

        [Test]
        public void NoBindingTakesOnlyOneAlt()
        {
            foreach (InputActionMap map in Actions.actionMaps)
            {
                foreach (InputBinding binding in map.bindings)
                {
                    StringAssert.DoesNotContain("leftAlt", binding.path, binding.action);
                    StringAssert.DoesNotContain("rightAlt", binding.path, binding.action);
                }
            }
        }
    }
}
