using Colossal.Logging;
using Colossal.IO.AssetDatabase;
using Game;
using Game.Modding;

namespace RunwaySkylines
{
    public sealed class Mod : IMod
    {
        internal static event System.Action Disposing;
        internal static Setting Settings { get; private set; }
        private Setting _setting;
        internal static readonly ILog Log = LogManager.GetLogger("RunwaySkylines.Mod")
            .SetShowsErrorsInUI(false);

        public void OnLoad(UpdateSystem updateSystem)
        {
            try
            {
                _setting = new Setting(this);
                _setting.RegisterInOptionsUI();
                _setting.RegisterKeyBindings();
                Settings = _setting;
                AssetDatabase.global.LoadSettings("RunwaySkylines", _setting, new Setting(this));
                SettingsLocale.Register(_setting);
            }
            catch (System.Exception ex)
            {
                Log.Error("Runway Skylines settings initialization: " + ex);
            }
            updateSystem.UpdateAt<RunwayUISystem>(SystemUpdatePhase.UIUpdate);
            Log.Info("Runway Skylines loaded. M1 flight prototype.");
        }

        public void OnDispose()
        {
            Disposing?.Invoke();
            _setting?.UnregisterInOptionsUI();
            Settings = null;
            _setting = null;
            Log.Info("Runway Skylines disposed.");
        }
    }
}
