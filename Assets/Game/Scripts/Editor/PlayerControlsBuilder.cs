using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.EditorTools
{
    /// <summary>Writes the player's Input System actions (PlayerControls.inputactions) and finds their references.</summary>
    public static class PlayerControlsBuilder
    {
        public const string PATH = "Assets/Game/Input/PlayerControls.inputactions";

        public static void Build()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "PlayerControls";
            InputActionMap map = asset.AddActionMap("Player");

            InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            InputAction look = map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=20,y=20)");

            AddButton(map, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            AddButton(map, "Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            AddButton(map, "Crouch", "<Keyboard>/leftCtrl", "<Keyboard>/c", "<Gamepad>/buttonEast");
            AddButton(map, "Attack", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");

            Directory.CreateDirectory(Path.GetDirectoryName(PATH));
            File.WriteAllText(PATH, asset.ToJson());
            Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(PATH, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>The reference to an action of the asset, as the importer made it (one per action).</summary>
        public static InputActionReference Find(string action) =>
            AssetDatabase.LoadAllAssetsAtPath(PATH)
                .OfType<InputActionReference>()
                .First(reference => reference.action != null && reference.action.name == action);

        private static void AddButton(InputActionMap map, string name, params string[] bindings)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            foreach (string binding in bindings)
                action.AddBinding(binding);
        }
    }
}
