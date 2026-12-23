using System;
using System.Collections.Generic;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace RunwaySkylines
{
    internal sealed class SettingsLocale : IDictionarySource
    {
        private readonly Setting _setting;
        private readonly bool _ko;

        private SettingsLocale(Setting setting, string locale)
        {
            _setting = setting;
            _ko = locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Register(Setting setting)
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null) return;
            foreach (var locale in manager.GetSupportedLocales())
                manager.AddSource(locale, new SettingsLocale(setting, locale));
        }

        private string L(string en, string ko) => _ko ? ko : en;

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            var entries = new Dictionary<string, string> {
                [_setting.GetSettingsLocaleID()] = "Runway Skylines",
                [_setting.GetOptionTabLocaleID(Setting.TabGeneral)] = L("General", "일반"),
                [_setting.GetOptionGroupLocaleID(Setting.GroupKeys)] = L("Flight controls", "비행 조작"),
                [_setting.GetOptionGroupLocaleID(Setting.GroupAudio)] = L("Sound", "사운드"),
                [_setting.GetBindingMapLocaleID()] = "Runway Skylines",
                [_setting.GetOptionLabelLocaleID(nameof(Setting.SoundVolumePercent))] = L("Flight sound volume (%)", "비행 사운드 볼륨 (%)"),
                [_setting.GetOptionDescLocaleID(nameof(Setting.SoundVolumePercent))] = L("0 mutes engine and flight effects; 100 keeps the original balance.", "0은 엔진 및 비행 효과음을 끄고, 100은 기존 볼륨을 유지합니다."),
                [_setting.GetOptionLabelLocaleID(nameof(Setting.NarrationVolumePercent))] = L("Narration and warning volume (%)", "나레이션 및 경고음 볼륨 (%)"),
                [_setting.GetOptionDescLocaleID(nameof(Setting.NarrationVolumePercent))] = L("Adjust altitude callouts and spoken warnings separately from flight effects.", "고도 콜아웃과 음성 경고의 음량을 비행 효과음과 별도로 조절합니다."),
                [_setting.GetOptionLabelLocaleID(nameof(Setting.ResetControls))] = L("Reset flight controls", "비행 조작 초기화"),
                [_setting.GetOptionDescLocaleID(nameof(Setting.ResetControls))] = L("Restore the original keyboard controls.", "기본 비행 키 할당을 복원합니다."),
            };
            Add(entries, nameof(Setting.PowerUpKey), Setting.ActionPowerUp, L("Increase power", "출력 증가"));
            Add(entries, nameof(Setting.PowerDownKey), Setting.ActionPowerDown, L("Decrease power", "출력 감소"));
            Add(entries, nameof(Setting.PitchDownKey), Setting.ActionPitchDown, L("Pitch down", "기수 내리기"));
            Add(entries, nameof(Setting.PitchUpKey), Setting.ActionPitchUp, L("Pitch up", "기수 올리기"));
            Add(entries, nameof(Setting.YawLeftKey), Setting.ActionYawLeft, L("Yaw left / Placement left", "기수 왼쪽 / 배치 왼쪽 회전"));
            Add(entries, nameof(Setting.YawRightKey), Setting.ActionYawRight, L("Yaw right / Placement right", "기수 오른쪽 / 배치 오른쪽 회전"));
            Add(entries, nameof(Setting.RollLeftKey), Setting.ActionRollLeft, L("Roll left", "좌측 롤"));
            Add(entries, nameof(Setting.RollRightKey), Setting.ActionRollRight, L("Roll right", "우측 롤"));
            Add(entries, nameof(Setting.FlapsKey), Setting.ActionFlaps, L("Toggle flaps", "플랩 전환"));
            Add(entries, nameof(Setting.GearKey), Setting.ActionGear, L("Toggle landing gear", "랜딩기어 전환"));
            Add(entries, nameof(Setting.ViewKey), Setting.ActionView, L("Change camera view", "시점 전환"));
            return entries;
        }

        private void Add(Dictionary<string, string> entries, string property, string action, string label)
        {
            entries[_setting.GetOptionLabelLocaleID(property)] = label;
            entries[_setting.GetOptionDescLocaleID(property)] = L("Remap this control. Escape always exits; mouse and wheel controls stay fixed.", "이 조작의 키를 변경합니다. Esc 종료, 마우스 및 휠 조작은 고정입니다.");
            entries[_setting.GetBindingKeyLocaleID(action)] = label;
            entries[_setting.GetBindingKeyHintLocaleID(action)] = label;
        }

        public void Unload() { }
    }
}
