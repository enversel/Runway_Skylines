using System;
using System.Collections.Generic;
using System.IO;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;
using Newtonsoft.Json;

namespace RunwaySkylines
{
    /// <summary>Registers embedded UI catalogs and native options texts under the game's locale IDs.</summary>
    internal sealed class SettingsLocale : IDictionarySource
    {
        internal const string Prefix = "RunwaySkylines.";
        private const string Fallback = "en-US";
        private static readonly string[] Catalogs = {
            "en-US", "de-DE", "es-ES", "fr-FR", "ja-JP",
            "ko-KR", "pl-PL", "pt-BR", "ru-RU", "zh-HANS"
        };

        private readonly Setting _setting;
        private readonly Dictionary<string, string> _texts;

        private SettingsLocale(Setting setting, Dictionary<string, string> texts)
        {
            _setting = setting;
            _texts = texts;
        }

        internal static void Register(Setting setting)
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null) return;

            var settings = LoadCatalogs("Settings");
            var ui = LoadCatalogs("UI");
            // Follow CS2's selected language. Register English fallback for any
            // supported game locale which doesn't have a translated catalog.
            var locales = new HashSet<string>(manager.GetSupportedLocales(), StringComparer.OrdinalIgnoreCase);
            foreach (var locale in Catalogs) locales.Add(locale);
            locales.Add("zh-CN");
            foreach (var locale in locales)
            {
                var prefixed = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var entry in Merge(ui, locale))
                    prefixed[Prefix + entry.Key] = entry.Value;
                manager.AddSource(locale, new MemorySource(prefixed));
                manager.AddSource(locale, new SettingsLocale(setting, Merge(settings, locale)));
            }
        }

        private static Dictionary<string, Dictionary<string, string>> LoadCatalogs(string group)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var locale in Catalogs)
            {
                string resource = Prefix + "Lang." + group + "." + locale + ".json";
                try
                {
                    // Embedding avoids losing loose language files when the SDK
                    // cleans/redeploys the Mods folder or when publishing.
                    using (var stream = typeof(SettingsLocale).Assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null) throw new FileNotFoundException(resource);
                        using (var reader = new StreamReader(stream))
                        {
                            var texts = JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
                            if (texts == null) throw new InvalidDataException("Empty localization catalog");
                            result[locale] = texts;
                            Mod.Log.Info("Runway Skylines locale " + group + "/" + locale + " loaded (" + texts.Count + " texts).");
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Broken optional translations fall back to English instead
                    // of blocking the start of the mod.
                    Mod.Log.Error("Runway Skylines locale " + resource + ": " + ex.Message);
                }
            }
            return result;
        }

        private static string CatalogLocale(string locale)
        {
            // CS2 simplified Chinese ID, not a Traditional Chinese alias.
            if (string.Equals(locale, "zh-CN", StringComparison.OrdinalIgnoreCase)) return "zh-HANS";
            if (string.Equals(locale, "ko", StringComparison.OrdinalIgnoreCase)) return "ko-KR";
            return locale;
        }

        private static Dictionary<string, string> Merge(Dictionary<string, Dictionary<string, string>> catalogs, string locale)
        {
            var merged = new Dictionary<string, string>(StringComparer.Ordinal);
            if (catalogs.TryGetValue(Fallback, out var fallback))
                foreach (var entry in fallback)
                    if (!string.IsNullOrWhiteSpace(entry.Value)) merged[entry.Key] = entry.Value;
            if (catalogs.TryGetValue(CatalogLocale(locale), out var selected))
                foreach (var entry in selected)
                    if (!string.IsNullOrWhiteSpace(entry.Value)) merged[entry.Key] = entry.Value;
            return merged;
        }

        private string L(string key) => _texts.TryGetValue(key, out var text) ? text : key;

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            var entries = new Dictionary<string, string> {
                [_setting.GetSettingsLocaleID()] = "Runway Skylines",
                [_setting.GetOptionTabLocaleID(Setting.TabGeneral)] = L("settings.tab.General"),
                [_setting.GetOptionTabLocaleID(Setting.TabKeyboard)] = L("settings.tab.Keyboard"),
                [_setting.GetOptionTabLocaleID(Setting.TabController)] = L("settings.tab.Controller"),
                [_setting.GetOptionGroupLocaleID(Setting.GroupKeys)] = L("settings.group.Keys"),
                [_setting.GetOptionGroupLocaleID(Setting.GroupPad)] = L("settings.group.Pad"),
                [_setting.GetOptionGroupLocaleID(Setting.GroupAudio)] = L("settings.group.Audio"),
                [_setting.GetBindingMapLocaleID()] = "Runway Skylines",
            };
            AddOption(entries, nameof(Setting.SoundVolumePercent));
            AddOption(entries, nameof(Setting.NarrationVolumePercent));
            AddOption(entries, nameof(Setting.ResetControls));
            AddOption(entries, nameof(Setting.InvertKeyboardPitch));
            AddOption(entries, nameof(Setting.InvertControllerPitch));
            Add(entries, nameof(Setting.PowerUpKey), Setting.ActionPowerUp);
            Add(entries, nameof(Setting.PowerDownKey), Setting.ActionPowerDown);
            Add(entries, nameof(Setting.PitchDownKey), Setting.ActionPitchDown);
            Add(entries, nameof(Setting.PitchUpKey), Setting.ActionPitchUp);
            Add(entries, nameof(Setting.YawLeftKey), Setting.ActionYawLeft);
            Add(entries, nameof(Setting.YawRightKey), Setting.ActionYawRight);
            Add(entries, nameof(Setting.RollLeftKey), Setting.ActionRollLeft);
            Add(entries, nameof(Setting.RollRightKey), Setting.ActionRollRight);
            Add(entries, nameof(Setting.FlapsKey), Setting.ActionFlaps);
            Add(entries, nameof(Setting.GearKey), Setting.ActionGear);
            Add(entries, nameof(Setting.ViewKey), Setting.ActionView);
            AddPad(entries, nameof(Setting.PadPowerUpKey), Setting.ActionPadPowerUp);
            AddPad(entries, nameof(Setting.PadPowerDownKey), Setting.ActionPadPowerDown);
            AddPad(entries, nameof(Setting.PadYawLeftKey), Setting.ActionPadYawLeft);
            AddPad(entries, nameof(Setting.PadYawRightKey), Setting.ActionPadYawRight);
            AddPad(entries, nameof(Setting.PadFlapsKey), Setting.ActionPadFlaps);
            AddPad(entries, nameof(Setting.PadGearKey), Setting.ActionPadGear);
            AddPad(entries, nameof(Setting.PadViewKey), Setting.ActionPadView);
            return entries;
        }

        private void AddOption(Dictionary<string, string> entries, string property)
        {
            entries[_setting.GetOptionLabelLocaleID(property)] = L("settings." + property + ".label");
            entries[_setting.GetOptionDescLocaleID(property)] = L("settings." + property + ".desc");
        }

        private void Add(Dictionary<string, string> entries, string property, string action)
        {
            var label = L("settings." + property + ".label");
            entries[_setting.GetOptionLabelLocaleID(property)] = label;
            entries[_setting.GetOptionDescLocaleID(property)] = L("settings.remap.desc");
            entries[_setting.GetBindingKeyLocaleID(action)] = label;
            entries[_setting.GetBindingKeyHintLocaleID(action)] = label;
        }

        private void AddPad(Dictionary<string, string> entries, string property, string action)
        {
            var label = L("settings." + property + ".label");
            entries[_setting.GetOptionLabelLocaleID(property)] = label;
            entries[_setting.GetOptionDescLocaleID(property)] = L("settings.padRemap.desc");
            entries[_setting.GetBindingKeyLocaleID(action)] = label;
            entries[_setting.GetBindingKeyHintLocaleID(action)] = label;
        }

        public void Unload() { }
    }
}
