using System;
using System.Numerics;

namespace RunwaySkylines.Flight
{
    [Flags]
    internal enum PadButtons
    {
        None = 0, Accept = 1, Back = 2, West = 4, View = 8,
        ShoulderLeft = 16, ShoulderRight = 32, Flaps = 64, Gear = 128,
        ZoomIn = 256, ZoomOut = 512, Look = 1024
    }

    internal struct PadFrame
    {
        public Vector2 Left, Right;
        public float LeftTrigger, RightTrigger;
        public PadButtons Held, Down;
        public bool HasInput => Left != Vector2.Zero || Right != Vector2.Zero ||
            LeftTrigger > 0 || RightTrigger > 0 || Held != PadButtons.None;
        public bool IsHeld(PadButtons button) => (Held & button) != 0;
        public bool Pressed(PadButtons button) => (Down & button) != 0;
        public float Power => RightTrigger - LeftTrigger;
        public float Yaw => Axis(IsHeld(PadButtons.ShoulderLeft), IsHeld(PadButtons.ShoulderRight));
        public float Zoom => Axis(IsHeld(PadButtons.ZoomOut), IsHeld(PadButtons.ZoomIn));
        public bool Looking => Right != Vector2.Zero || IsHeld(PadButtons.Look);
        public Vector2 LookDelta(float seconds) => Right * (.55f * FlightMath.Limit(seconds, 0, .1f));
        private static float Axis(bool negative, bool positive) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }

    /// <summary>Requires neutral input after connect, focus changes and stage changes.</summary>
    internal sealed class GamepadControls
    {
        private int _device = -1;
        private bool _neutral;
        private PadButtons _previous;

        public void Reset()
        {
            _device = -1;
            _neutral = false;
            _previous = PadButtons.None;
        }

        public PadFrame Sample(int device, Vector2 left, Vector2 right, float lt, float rt, PadButtons buttons)
        {
            if (device < 0)
            {
                Reset();
                return default;
            }
            if (_device != device)
            {
                Reset();
                _device = device;
            }
            var frame = new PadFrame {
                Left = Deadzone(left), Right = Deadzone(right),
                LeftTrigger = Trigger(lt), RightTrigger = Trigger(rt), Held = buttons
            };
            // Wait for a released frame; never inherit a held confirmation,
            // bailout, trigger or stick from outside the session.
            if (!_neutral)
            {
                if (!frame.HasInput) _neutral = true;
                return default;
            }
            frame.Down = buttons & ~_previous;
            _previous = buttons;
            return frame;
        }

        internal static Vector2 Deadzone(Vector2 value)
        {
            if (float.IsNaN(value.X) || float.IsInfinity(value.X) || float.IsNaN(value.Y) || float.IsInfinity(value.Y))
                return Vector2.Zero;
            const float dead = .12f;
            float size = value.Length();
            if (size <= dead) return Vector2.Zero;
            return value / size * FlightMath.Limit((size - dead) / (1f - dead), 0, 1);
        }

        public static string RelativeControlPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            // Only exact, known suffixes can be resolved by Setting; this
            // helper never resolves a reserved control or synthesizes input.
            string normalized = path.Trim().TrimStart('/').ToLowerInvariant();
            int slash = normalized.LastIndexOf('/');
            if (slash < 0) return normalized;
            if (normalized.EndsWith("dpad/up", StringComparison.Ordinal) ||
                normalized.EndsWith("dpad/down", StringComparison.Ordinal))
                return normalized.Substring(normalized.LastIndexOf("dpad/", StringComparison.Ordinal));
            return normalized.Substring(slash + 1);
        }

        private static float Trigger(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0;
            return FlightMath.Limit((value - .06f) / .94f, 0, 1);
        }

        // A keyboard command takes priority on the same axis, without disabling
        // other live controller axes or changing the existing mouse controls.
        public static float Combine(float keyboard, float controller) =>
            keyboard != 0 ? keyboard : FlightMath.Limit(controller, -1, 1);

        // Reverse only the selected device's pitch, before resolving keyboard priority.
        // The stick's default direction is retained: pull back to pitch up.
        public static float Pitch(float keyboard, float controllerStickY, bool invertKeyboard, bool invertController) =>
            Combine(invertKeyboard ? -keyboard : keyboard, invertController ? controllerStickY : -controllerStickY);

        public static Vector2 MovePointer(Vector2 point, Vector2 stick, float seconds, float aspect)
        {
            var step = stick * (.65f * FlightMath.Limit(seconds, 0, .1f));
            return Vector2.Clamp(point + new Vector2(step.X / Math.Max(.01f, aspect), step.Y),
                new Vector2(.02f), new Vector2(.98f));
        }
    }
}
