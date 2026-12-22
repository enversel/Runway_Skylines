using Colossal.Logging;
using Game;
using Game.Modding;

namespace RunwaySkylines
{
    public sealed class Mod : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("RunwaySkylines.Mod")
            .SetShowsErrorsInUI(false);

        public void OnLoad(UpdateSystem updateSystem)
        {
            updateSystem.UpdateAt<RunwayUISystem>(SystemUpdatePhase.UIUpdate);
            Log.Info("Runway Skylines loaded. M0 UI prototype.");
        }

        public void OnDispose()
        {
            Log.Info("Runway Skylines disposed.");
        }
    }
}
