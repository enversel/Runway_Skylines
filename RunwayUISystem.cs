using Colossal.UI.Binding;
using Game;
using Game.SceneFlow;
using Game.UI;
using UnityEngine.Scripting;

namespace RunwaySkylines
{
    // Deliberately only transient UI state. No simulation, input, or camera changes.
    public sealed partial class RunwayUISystem : UISystemBase
    {
        private const string Group = "RunwaySkylines";
        private ValueBinding<bool> _menuOpen;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(_menuOpen = new ValueBinding<bool>(Group, "MenuOpen", false));
            AddBinding(new TriggerBinding(Group, "ToggleMenu", ToggleMenu));
            AddBinding(new TriggerBinding(Group, "CloseMenu", CloseMenu));
            Mod.Log.Info("Runway Skylines UI bindings registered.");
        }

        [Preserve]
        protected override void OnUpdate()
        {
            // Close stale UI on a load or when leaving playable city mode.
            if (_menuOpen.value && !IsCityReady())
                SetMenuOpen(false);
        }

        private static bool IsCityReady()
        {
            var manager = GameManager.instance;
            return manager != null && manager.gameMode == GameMode.Game && !manager.isGameLoading;
        }

        private void ToggleMenu() => SetMenuOpen(!_menuOpen.value && IsCityReady());
        private void CloseMenu() => SetMenuOpen(false);

        private void SetMenuOpen(bool open)
        {
            if (_menuOpen.value == open) return;
            _menuOpen.Update(open);
            Mod.Log.Info(open ? "Runway Skylines menu opened." : "Runway Skylines menu closed.");
        }
    }
}
