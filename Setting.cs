using System;
using Colossal.IO.AssetDatabase;
using Game.Input;
using Game.Modding;
using Game.Settings;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace RunwaySkylines
{
    internal enum FlightKey { PowerUp, PowerDown, PitchDown, PitchUp, YawLeft, YawRight, RollLeft, RollRight, Flaps, Gear, View }

    [FileLocation("ModsSettings/RunwaySkylines/settings")]
    [SettingsUIGroupOrder(GroupKeys, GroupAudio)]
    [SettingsUIShowGroupName(GroupKeys, GroupAudio)]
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
    public sealed class Setting : ModSetting
    {
        public const string TabGeneral = "General";
        public const string GroupKeys = "Keys";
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

        public Setting(IMod mod) : base(mod) { }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.W, ActionPowerUp)]
        public ProxyBinding PowerUpKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.S, ActionPowerDown)]
        public ProxyBinding PowerDownKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.G, ActionPitchDown)]
        public ProxyBinding PitchDownKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.T, ActionPitchUp)]
        public ProxyBinding PitchUpKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.Q, ActionYawLeft)]
        public ProxyBinding YawLeftKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.E, ActionYawRight)]
        public ProxyBinding YawRightKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.A, ActionRollLeft)]
        public ProxyBinding RollLeftKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.D, ActionRollRight)]
        public ProxyBinding RollRightKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.F, ActionFlaps)]
        public ProxyBinding FlapsKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.L, ActionGear)]
        public ProxyBinding GearKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIKeyboardBinding(BindingKeyboard.P, ActionView)]
        public ProxyBinding ViewKey { get; set; }

        [SettingsUISection(TabGeneral, GroupKeys)]
        [SettingsUIButton]
        public bool ResetControls { set { if (value) ResetKeyBindings(); } }

        [SettingsUISection(TabGeneral, GroupAudio)]
        [SettingsUISlider(min = 0, max = 100, step = 5, scalarMultiplier = 1)]
        public int SoundVolumePercent { get; set; } = 100;

        [SettingsUISection(TabGeneral, GroupAudio)]
        [SettingsUISlider(min = 0, max = 100, step = 5, scalarMultiplier = 1)]
        public int NarrationVolumePercent { get; set; } = 100;

        public override void SetDefaults() { SoundVolumePercent = 100; NarrationVolumePercent = 100; }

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

        internal static string Pair(FlightKey first, FlightKey second) => KeyLabel(first) + "/" + KeyLabel(second);

        // UI bindings carry only key labels, separated by newlines (a keyboard
        // display name can contain punctuation such as |). Locale-specific
        // sentence templates live in Lang/UI and are rendered by the UI.
        internal static string TakeoffHint => string.Join("\n",
            KeyLabel(FlightKey.PowerUp), KeyLabel(FlightKey.PitchUp), KeyLabel(FlightKey.PowerDown));

        internal static string FlightHint => string.Join("\n",
            Pair(FlightKey.PowerUp, FlightKey.PowerDown),
            Pair(FlightKey.PitchUp, FlightKey.PitchDown),
            Pair(FlightKey.YawLeft, FlightKey.YawRight),
            Pair(FlightKey.RollLeft, FlightKey.RollRight),
            KeyLabel(FlightKey.Flaps), KeyLabel(FlightKey.Gear), KeyLabel(FlightKey.View));
    }
}
