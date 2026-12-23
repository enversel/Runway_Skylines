using System;
using Colossal.IO.AssetDatabase;
using Game.Input;
using Game.Modding;
using Game.Settings;
using RunwaySkylines.Flight;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace RunwaySkylines
{
    internal enum FlightKey { PowerUp, PowerDown, PitchDown, PitchUp, YawLeft, YawRight, RollLeft, RollRight, Flaps, Gear, View }

    [FileLocation("ModsSettings/RunwaySkylines/settings")]
    [SettingsUITabOrder(typeof(Setting), nameof(GetTabOrder))]
    [SettingsUIGroupOrder(GroupKeys, GroupPad, GroupAudio)]
    [SettingsUIShowGroupName(GroupKeys, GroupPad, GroupAudio)]
    [SettingsUIKeyboardAction(ActionPowerUp, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionPowerDown, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionPitchDown, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionPitchUp, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionYawLeft, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionYawRight, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionRollLeft, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionRollRight, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionFlaps, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionGear, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIKeyboardAction(ActionView, ActionType.Button, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadPowerUp, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadPowerDown, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadYawLeft, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadYawRight, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadFlaps, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadGear, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    [SettingsUIGamepadAction(ActionPadView, ActionType.Button, rebindOptions: RebindOptions.Key, modifierOptions: ModifierOptions.Disallow, canBeEmpty: true, usages: new[] { "RunwaySkylines" })]
    public sealed class Setting : ModSetting
    {
        public const string TabKeyboard = "Keyboard";
        public const string TabController = "Controller";
        public const string TabGeneral = "General";
        public const string GroupKeys = "Keys";
        public const string GroupPad = "Pad";
        public const string GroupAudio = "Audio";
        public const string ActionPowerUp = "RunwaySkylines.PowerUp";
        public const string ActionPowerDown = "RunwaySkylines.PowerDown";
        public const string ActionPitchDown = "RunwaySkylines.PitchDown";
        public const string ActionPitchUp = "RunwaySkylines.PitchUp";
        public const string ActionYawLeft = "RunwaySkylines.YawLeft";
        public const string ActionYawRight = "RunwaySkylines.YawRight";
        public const string ActionRollLeft = "RunwaySkylines.RollLeft";
        public const string ActionRollRight = "RunwaySkylines.RollRight";
        public const string ActionFlaps = "RunwaySkylines.Flaps";
        public const string ActionGear = "RunwaySkylines.Gear";
        public const string ActionView = "RunwaySkylines.View";

        public const string ActionPadPowerUp = "RunwaySkylines.PadPowerUp";
        public const string ActionPadPowerDown = "RunwaySkylines.PadPowerDown";
        public const string ActionPadYawLeft = "RunwaySkylines.PadYawLeft";
        public const string ActionPadYawRight = "RunwaySkylines.PadYawRight";
        public const string ActionPadFlaps = "RunwaySkylines.PadFlaps";
        public const string ActionPadGear = "RunwaySkylines.PadGear";
        public const string ActionPadView = "RunwaySkylines.PadView";

        public Setting(IMod mod) : base(mod) { }

        // The same callback attribute is used by the game's own InputSettings.
        // Put the controller tab first when a gamepad is already connected,
        // without changing any active input scheme or opening another page.
        private string[] GetTabOrder() =>
            Gamepad.all.Count > 0
                ? new[] { TabController, TabKeyboard, TabGeneral }
                : new[] { TabKeyboard, TabController, TabGeneral };


        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.W, ActionPowerUp)]
        public ProxyBinding PowerUpKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.S, ActionPowerDown)]
        public ProxyBinding PowerDownKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.G, ActionPitchDown)]
        public ProxyBinding PitchDownKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.T, ActionPitchUp)]
        public ProxyBinding PitchUpKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.Q, ActionYawLeft)]
        public ProxyBinding YawLeftKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.E, ActionYawRight)]
        public ProxyBinding YawRightKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.A, ActionRollLeft)]
        public ProxyBinding RollLeftKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.D, ActionRollRight)]
        public ProxyBinding RollRightKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.F, ActionFlaps)]
        public ProxyBinding FlapsKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.L, ActionGear)]
        public ProxyBinding GearKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.P, ActionView)]
        public ProxyBinding ViewKey { get; set; }

        [SettingsUISection(TabKeyboard, GroupKeys)]
        public bool InvertKeyboardPitch { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIButton]
        public bool ResetControls
        {
            set
            {
                if (!value) return;
                ResetKeyBindings();
                InvertKeyboardPitch = false;
                InvertControllerPitch = false;
            }
        }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.RightTrigger, ActionPadPowerUp)]
        public ProxyBinding PadPowerUpKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.LeftTrigger, ActionPadPowerDown)]
        public ProxyBinding PadPowerDownKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.LeftShoulder, ActionPadYawLeft)]
        public ProxyBinding PadYawLeftKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.RightShoulder, ActionPadYawRight)]
        public ProxyBinding PadYawRightKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.DpadUp, ActionPadFlaps)]
        public ProxyBinding PadFlapsKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.DpadDown, ActionPadGear)]
        public ProxyBinding PadGearKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        [SettingsUIGamepadBinding(BindingGamepad.North, ActionPadView)]
        public ProxyBinding PadViewKey { get; set; }

        [SettingsUISection(TabController, GroupPad)]
        public bool InvertControllerPitch { get; set; }

        [SettingsUISection(TabGeneral, GroupAudio)]
        [SettingsUISlider(min = 0, max = 100, step = 5, scalarMultiplier = 1)]
        public int SoundVolumePercent { get; set; } = 100;

        [SettingsUISection(TabGeneral, GroupAudio)]
        [SettingsUISlider(min = 0, max = 100, step = 5, scalarMultiplier = 1)]
        public int NarrationVolumePercent { get; set; } = 100;

        public override void SetDefaults()
        {
            SoundVolumePercent = 100;
            NarrationVolumePercent = 100;
            InvertKeyboardPitch = false;
            InvertControllerPitch = false;
        }

        internal static bool KeyboardPitchInverted => Mod.Settings?.InvertKeyboardPitch == true;
        internal static bool ControllerPitchInverted => Mod.Settings?.InvertControllerPitch == true;

        private static FlightKey ActualPitchUp => KeyboardPitchInverted ? FlightKey.PitchDown : FlightKey.PitchUp;
        private static FlightKey ActualPitchDown => KeyboardPitchInverted ? FlightKey.PitchUp : FlightKey.PitchDown;

        internal ProxyBinding Binding(FlightKey key)
        {
            switch (key)
            {
                case FlightKey.PowerUp: return PowerUpKey;
                case FlightKey.PowerDown: return PowerDownKey;
                case FlightKey.PitchDown: return PitchDownKey;
                case FlightKey.PitchUp: return PitchUpKey;
                case FlightKey.YawLeft: return YawLeftKey;
                case FlightKey.YawRight: return YawRightKey;
                case FlightKey.RollLeft: return RollLeftKey;
                case FlightKey.RollRight: return RollRightKey;
                case FlightKey.Flaps: return FlapsKey;
                case FlightKey.Gear: return GearKey;
                case FlightKey.View: return ViewKey;
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        private static string DefaultPath(FlightKey key)
        {
            switch (key)
            {
                case FlightKey.PowerUp: return "/w";
                case FlightKey.PowerDown: return "/s";
                case FlightKey.PitchDown: return "/g";
                case FlightKey.PitchUp: return "/t";
                case FlightKey.YawLeft: return "/q";
                case FlightKey.YawRight: return "/e";
                case FlightKey.RollLeft: return "/a";
                case FlightKey.RollRight: return "/d";
                case FlightKey.Flaps: return "/f";
                case FlightKey.Gear: return "/l";
                case FlightKey.View: return "/p";
                default: return "";
            }
        }

        // Native options own binding registration/persistence. Flight polls those
        // bindings directly only while it owns the gameplay input barrier.
        // This keeps registered actions from overriding normal city controls.
        private static string KeyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        private static ButtonControl Control(Keyboard keyboard, string path)
        {
            string name = KeyPath(path);
            return keyboard == null || name.Length == 0 ? null :
                keyboard.TryGetChildControl<ButtonControl>(name);
        }

        private static bool ModifierPressed(Keyboard kb, string path)
        {
            switch (KeyPath(path).ToLowerInvariant())
            {
                case "shift": return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                case "ctrl": return kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                case "alt": return kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                default: return Control(kb, path)?.isPressed == true;
            }
        }

        internal static bool Pressed(Keyboard kb, FlightKey key, bool down = false)
        {
            if (kb == null) return false;
            var settings = Mod.Settings;
            string path = DefaultPath(key);
            if (settings != null)
            {
                var binding = settings.Binding(key);
                path = binding.path;
                if (binding.modifiers != null)
                    foreach (var modifier in binding.modifiers)
                        if (!ModifierPressed(kb, modifier.m_Path)) return false;
            }
            var control = Control(kb, path);
            // Escape, C and J remain fixed controls even if assigned in options.
            if (control == null || control == kb.escapeKey || control == kb.cKey || control == kb.jKey) return false;
            return down ? control.wasPressedThisFrame : control.isPressed;
        }

        private static string Label(string path)
        {
            string name = KeyPath(path);
            if (name.Length == 0 || name.Equals("escape", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("c", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("j", StringComparison.OrdinalIgnoreCase)) return "-";
            var key = Control(Keyboard.current, path);
            return (key?.displayName ?? name).ToUpperInvariant();
        }

        internal static string KeyLabel(FlightKey key)
        {
            var settings = Mod.Settings;
            if (settings == null) return Label(DefaultPath(key));
            var binding = settings.Binding(key);
            var label = Label(binding.path);
            if (label == "-") return label;
            if (binding.modifiers != null)
                foreach (var modifier in binding.modifiers)
                    label = Label(modifier.m_Path) + "+" + label;
            return label;
        }

        private ProxyBinding PadBinding(FlightKey key)
        {
            switch (key)
            {
                case FlightKey.PowerUp: return PadPowerUpKey;
                case FlightKey.PowerDown: return PadPowerDownKey;
                case FlightKey.YawLeft: return PadYawLeftKey;
                case FlightKey.YawRight: return PadYawRightKey;
                case FlightKey.Flaps: return PadFlapsKey;
                case FlightKey.Gear: return PadGearKey;
                case FlightKey.View: return PadViewKey;
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        private static string DefaultPadPath(FlightKey key)
        {
            switch (key)
            {
                case FlightKey.PowerUp: return "<Gamepad>/rightTrigger";
                case FlightKey.PowerDown: return "<Gamepad>/leftTrigger";
                case FlightKey.YawLeft: return "<Gamepad>/leftShoulder";
                case FlightKey.YawRight: return "<Gamepad>/rightShoulder";
                case FlightKey.Flaps: return "<Gamepad>/dpad/up";
                case FlightKey.Gear: return "<Gamepad>/dpad/down";
                case FlightKey.View: return "<Gamepad>/buttonNorth";
                default: return "";
            }
        }

        private static string PadPath(FlightKey key)
        {
            string path = DefaultPadPath(key);
            var settings = Mod.Settings;
            if (path.Length == 0 || settings == null) return path;
            var binding = settings.PadBinding(key);
            return ReferenceEquals(binding, null) ? path : binding.path;
        }

        private static ButtonControl PadControl(Gamepad pad, string path)
        {
            if (pad == null || string.IsNullOrEmpty(path)) return null;
            var control = InputControlPath.TryFindControl<ButtonControl>(pad, path);
            // Native bindings may store either an absolute device path or a
            // device-relative child path (for example /dpad/up). Unity's
            // root-relative lookup also supports plain child paths. Normalize
            // the seven standard control names as a fallback across layouts.
            if (control == null)
            {
                switch (GamepadControls.RelativeControlPath(path))
                {
                    case "righttrigger": control = pad.rightTrigger; break;
                    case "lefttrigger": control = pad.leftTrigger; break;
                    case "leftshoulder": control = pad.leftShoulder; break;
                    case "rightshoulder": control = pad.rightShoulder; break;
                    case "dpad/up": control = pad.dpad.up; break;
                    case "dpad/down": control = pad.dpad.down; break;
                    case "buttonnorth": case "y": case "triangle": control = pad.buttonNorth; break;
                }
            }
            // Accept exactly the seven remappable buttons. The native rebinding
            // picker can offer other controls, but those must never bypass the
            // fixed placement, camera, bailout and exit interactions. A
            // reserved, cleared or unavailable assignment is treated as unset.
            if (control == pad.rightTrigger || control == pad.leftTrigger ||
                control == pad.leftShoulder || control == pad.rightShoulder ||
                control == pad.dpad.up || control == pad.dpad.down ||
                control == pad.buttonNorth)
                return control;
            return null;
        }

        internal static bool PadPressed(Gamepad pad, FlightKey key) =>
            PadControl(pad, PadPath(key))?.isPressed == true;

        internal static float PadValue(Gamepad pad, FlightKey key)
        {
            var control = PadControl(pad, PadPath(key));
            if (control == null) return 0f;
            if (control == pad.rightTrigger || control == pad.leftTrigger)
                return UnityEngine.Mathf.Clamp01(control.ReadValue());
            return control.isPressed ? 1f : 0f;
        }

        private static string PadButtonLabel(Gamepad pad, ButtonControl control)
        {
            if (pad == null || control == null) return "-";
            if (control == pad.rightTrigger) return "RT";
            if (control == pad.leftTrigger) return "LT";
            if (control == pad.leftShoulder) return "LB";
            if (control == pad.rightShoulder) return "RB";
            if (control == pad.dpad.up) return "D-pad ↑";
            if (control == pad.dpad.down) return "D-pad ↓";
            if (control == pad.buttonNorth) return "Y";
            return "-";
        }

        internal static string PadLabel(FlightKey key)
        {
            var pad = Gamepad.current;
            if (pad == null && Gamepad.all.Count > 0) pad = Gamepad.all[0];
            if (pad == null) return "-";
            return PadButtonLabel(pad, PadControl(pad, PadPath(key)));
        }

        internal static string Pair(FlightKey first, FlightKey second) => KeyLabel(first) + "/" + KeyLabel(second);

        // UI bindings carry only key labels, separated by newlines (a keyboard
        // display name can contain punctuation such as |). Locale-specific
        // sentence templates live in Lang/UI and are rendered by the UI.
        internal static string TakeoffHint => string.Join("\n",
            KeyLabel(FlightKey.PowerUp), KeyLabel(ActualPitchUp), KeyLabel(FlightKey.PowerDown));

        internal static string FlightHint => string.Join("\n",
            Pair(FlightKey.PowerUp, FlightKey.PowerDown),
            Pair(ActualPitchUp, ActualPitchDown),
            Pair(FlightKey.YawLeft, FlightKey.YawRight),
            Pair(FlightKey.RollLeft, FlightKey.RollRight),
            KeyLabel(FlightKey.Flaps), KeyLabel(FlightKey.Gear), KeyLabel(FlightKey.View));
    }
}
