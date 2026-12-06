using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Vexillum.Runtime
{
    /// <summary>Tasti usati dal gioco.</summary>
    public enum GameKey
    {
        W, A, S, D, Q, E, H, F, T,
        Up, Down, Left, Right,
        Space, Plus, Minus, Escape, Delete, F1,
        Shift, Ctrl, Alt,
        X, P, B, M, G, F2, Tab,
        Alpha0, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9,
    }

    /// <summary>
    /// Input indipendente dal backend: usa il vecchio Input Manager se attivo, altrimenti l'Input System.
    /// Così il progetto funziona con qualunque impostazione di "Active Input Handling".
    /// Coordinate del mouse in pixel, origine in basso a sinistra.
    /// </summary>
    public static class InputShim
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        static KeyCode Map(GameKey k)
        {
            switch (k)
            {
                case GameKey.W: return KeyCode.W;
                case GameKey.A: return KeyCode.A;
                case GameKey.S: return KeyCode.S;
                case GameKey.D: return KeyCode.D;
                case GameKey.Q: return KeyCode.Q;
                case GameKey.E: return KeyCode.E;
                case GameKey.H: return KeyCode.H;
                case GameKey.F: return KeyCode.F;
                case GameKey.T: return KeyCode.T;
                case GameKey.Up: return KeyCode.UpArrow;
                case GameKey.Down: return KeyCode.DownArrow;
                case GameKey.Left: return KeyCode.LeftArrow;
                case GameKey.Right: return KeyCode.RightArrow;
                case GameKey.Space: return KeyCode.Space;
                case GameKey.Plus: return KeyCode.Equals;
                case GameKey.Minus: return KeyCode.Minus;
                case GameKey.Escape: return KeyCode.Escape;
                case GameKey.Delete: return KeyCode.Delete;
                case GameKey.F1: return KeyCode.F1;
                case GameKey.Shift: return KeyCode.LeftShift;
                case GameKey.Ctrl: return KeyCode.LeftControl;
                case GameKey.Alt: return KeyCode.LeftAlt;
                case GameKey.X: return KeyCode.X;
                case GameKey.P: return KeyCode.P;
                case GameKey.B: return KeyCode.B;
                case GameKey.M: return KeyCode.M;
                case GameKey.G: return KeyCode.G;
                case GameKey.F2: return KeyCode.F2;
                case GameKey.Tab: return KeyCode.Tab;
                default: return KeyCode.Alpha0 + (k - GameKey.Alpha0);
            }
        }

        public static bool Held(GameKey k)
        {
            if (k == GameKey.Shift) return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (k == GameKey.Ctrl) return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand);
            if (k == GameKey.Alt) return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (k == GameKey.Plus) return Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus) || Input.GetKey(KeyCode.Plus);
            if (k == GameKey.Minus) return Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus);
            return Input.GetKey(Map(k));
        }

        public static bool Pressed(GameKey k)
        {
            if (k == GameKey.Plus) return Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus);
            if (k == GameKey.Minus) return Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);
            return Input.GetKeyDown(Map(k));
        }

        public static bool MouseHeld(int button) { return Input.GetMouseButton(button); }
        public static bool MouseDown(int button) { return Input.GetMouseButtonDown(button); }
        public static bool MouseUp(int button) { return Input.GetMouseButtonUp(button); }
        public static Vector2 MousePosition { get { return Input.mousePosition; } }
        public static float Scroll { get { return Input.mouseScrollDelta.y; } }
#elif ENABLE_INPUT_SYSTEM
        static Key Map(GameKey k)
        {
            switch (k)
            {
                case GameKey.W: return Key.W;
                case GameKey.A: return Key.A;
                case GameKey.S: return Key.S;
                case GameKey.D: return Key.D;
                case GameKey.Q: return Key.Q;
                case GameKey.E: return Key.E;
                case GameKey.H: return Key.H;
                case GameKey.F: return Key.F;
                case GameKey.T: return Key.T;
                case GameKey.Up: return Key.UpArrow;
                case GameKey.Down: return Key.DownArrow;
                case GameKey.Left: return Key.LeftArrow;
                case GameKey.Right: return Key.RightArrow;
                case GameKey.Space: return Key.Space;
                case GameKey.Plus: return Key.Equals;
                case GameKey.Minus: return Key.Minus;
                case GameKey.Escape: return Key.Escape;
                case GameKey.Delete: return Key.Delete;
                case GameKey.F1: return Key.F1;
                case GameKey.Shift: return Key.LeftShift;
                case GameKey.Ctrl: return Key.LeftCtrl;
                case GameKey.Alt: return Key.LeftAlt;
                case GameKey.X: return Key.X;
                case GameKey.P: return Key.P;
                case GameKey.B: return Key.B;
                case GameKey.M: return Key.M;
                case GameKey.G: return Key.G;
                case GameKey.F2: return Key.F2;
                case GameKey.Tab: return Key.Tab;
                case GameKey.Alpha0: return Key.Digit0;
                // Nell'Input System l'ordine è Digit1..Digit9, poi Digit0
                default: return Key.Digit1 + (k - GameKey.Alpha1);
            }
        }

        public static bool Held(GameKey k)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (k == GameKey.Shift) return kb.shiftKey.isPressed;
            if (k == GameKey.Ctrl) return kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed;
            if (k == GameKey.Alt) return kb.altKey.isPressed;
            if (k == GameKey.Plus) return kb[Key.Equals].isPressed || kb[Key.NumpadPlus].isPressed;
            if (k == GameKey.Minus) return kb[Key.Minus].isPressed || kb[Key.NumpadMinus].isPressed;
            return kb[Map(k)].isPressed;
        }

        public static bool Pressed(GameKey k)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (k == GameKey.Plus) return kb[Key.Equals].wasPressedThisFrame || kb[Key.NumpadPlus].wasPressedThisFrame;
            if (k == GameKey.Minus) return kb[Key.Minus].wasPressedThisFrame || kb[Key.NumpadMinus].wasPressedThisFrame;
            return kb[Map(k)].wasPressedThisFrame;
        }

        static UnityEngine.InputSystem.Controls.ButtonControl Button(int b)
        {
            var m = Mouse.current;
            if (m == null) return null;
            return b == 0 ? m.leftButton : (b == 1 ? m.rightButton : m.middleButton);
        }

        public static bool MouseHeld(int button) { var b = Button(button); return b != null && b.isPressed; }
        public static bool MouseDown(int button) { var b = Button(button); return b != null && b.wasPressedThisFrame; }
        public static bool MouseUp(int button) { var b = Button(button); return b != null && b.wasReleasedThisFrame; }
        public static Vector2 MousePosition { get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; } }

        public static float Scroll
        {
            get
            {
                if (Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                return Mathf.Abs(y) > 20f ? y / 120f : y;
            }
        }
#else
        public static bool Held(GameKey k) { return false; }
        public static bool Pressed(GameKey k) { return false; }
        public static bool MouseHeld(int button) { return false; }
        public static bool MouseDown(int button) { return false; }
        public static bool MouseUp(int button) { return false; }
        public static Vector2 MousePosition { get { return Vector2.zero; } }
        public static float Scroll { get { return 0f; } }
#endif
    }
}
