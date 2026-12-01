using UnityEngine;
using UnityEngine.InputSystem;

namespace CleanInstall
{
    /// <summary>
    /// Gameplay input, read from the project-wide Input Actions asset ("Player" map).
    /// Falls back to an equivalent code-built map if the asset is missing so the game never starts deaf.
    /// </summary>
    public class GameInput
    {
        public readonly InputAction Move, Look, Interact, Secondary, Sprint, Skip, Pause;
        readonly InputActionMap map;

        public bool UsingGamepad { get; private set; }

        public GameInput()
        {
            var asset = InputSystem.actions;
            var found = asset != null ? asset.FindActionMap("Player") : null;
            if (found == null || found.FindAction("Secondary") == null || found.FindAction("Pause") == null) found = BuildFallback();
            map = found;
            Move = map.FindAction("Move", true);
            Look = map.FindAction("Look", true);
            Interact = map.FindAction("Interact", true);
            Secondary = map.FindAction("Secondary", true);
            Sprint = map.FindAction("Sprint", true);
            Skip = map.FindAction("Skip", true);
            Pause = map.FindAction("Pause", true);
            map.Enable();
        }

        static InputActionMap BuildFallback()
        {
            var m = new InputActionMap("Player");
            var move = m.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");
            var look = m.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick");
            var interact = m.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Mouse>/leftButton");
            interact.AddBinding("<Gamepad>/buttonSouth");
            var secondary = m.AddAction("Secondary", InputActionType.Button);
            secondary.AddBinding("<Keyboard>/q");
            secondary.AddBinding("<Mouse>/rightButton");
            secondary.AddBinding("<Gamepad>/buttonEast");
            var sprint = m.AddAction("Sprint", InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift");
            sprint.AddBinding("<Gamepad>/leftStickPress");
            var skip = m.AddAction("Skip", InputActionType.Button);
            skip.AddBinding("<Keyboard>/space");
            skip.AddBinding("<Keyboard>/enter");
            skip.AddBinding("<Gamepad>/buttonNorth");
            var pause = m.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Keyboard>/p");
            pause.AddBinding("<Gamepad>/start");
            return m;
        }

        /// <summary>Call once per frame: tracks which device the player touched last, for on-screen prompts.</summary>
        public void Tick()
        {
            var pad = Gamepad.current;
            if (pad != null && pad.wasUpdatedThisFrame)
            {
                bool used = pad.leftStick.ReadValue().sqrMagnitude > 0.09f || pad.rightStick.ReadValue().sqrMagnitude > 0.09f ||
                            pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed ||
                            pad.buttonNorth.isPressed || pad.startButton.isPressed || pad.dpad.ReadValue().sqrMagnitude > 0.2f;
                if (used) UsingGamepad = true;
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if ((kb != null && kb.anyKey.isPressed) ||
                (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.isPressed || mouse.rightButton.isPressed)))
                UsingGamepad = false;
        }

        /// <summary>True when the current Look value is a mouse delta (pixels) rather than a stick deflection.</summary>
        public bool LookIsPointer
        {
            get
            {
                var c = Look.activeControl;
                return c == null ? !UsingGamepad : c.device is Pointer;
            }
        }

        public string InteractGlyph => UsingGamepad ? "A" : "E";
        public string SecondaryGlyph => UsingGamepad ? "B" : "Q";
        public string SkipGlyph => UsingGamepad ? "Y" : "SPACE";
        public string PauseGlyph => UsingGamepad ? "START" : "ESC";
        public string MoveGlyph => UsingGamepad ? "L STICK" : "W A S D";
        public string LookGlyph => UsingGamepad ? "R STICK" : "MOUSE";
    }
}
