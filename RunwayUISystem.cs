using System;
using Colossal.UI.Binding;
using Game;
using Game.Rendering;
using Game.SceneFlow;
using Game.Simulation;
using Game.UI;
using UnityEngine.Scripting;
using RunwaySkylines.Flight;
using Stage = global::RunwaySkylines.Flight.Stage;

namespace RunwaySkylines
{
    public sealed partial class RunwayUISystem : UISystemBase
    {
        private const string Group = "RunwaySkylines";
        private ValueBinding<bool> _menuOpen, _cityUI, _hints, _feet, _exitPending, _gamepadActive;
        private ValueBinding<float> _padX, _padY;
        private ValueBinding<float> _bank;
        private ValueBinding<float> _bailProgress, _bailAltitude;
        private ValueBinding<int> _bailPhase;
        private ValueBinding<bool> _bailThirdPerson;
        private ValueBinding<int> _stage;
        private ValueBinding<string> _instruments, _tracers, _notice, _flightHint, _rotationKeys, _takeoffHint, _padHint;
        private ValueBinding<float> _aimX, _aimY, _noseX, _noseY;
        private FlightController _flight;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(_menuOpen = new ValueBinding<bool>(Group, "MenuOpen", false));
            AddBinding(_gamepadActive = new ValueBinding<bool>(Group, "GamepadActive", false));
            AddBinding(_padHint = new ValueBinding<string>(Group, "PadHint", "LB/RB\nRT/LT\nD↑\nD↓\nY\nRT"));
            AddBinding(_padX = new ValueBinding<float>(Group, "PadX", -1f));
            AddBinding(_padY = new ValueBinding<float>(Group, "PadY", -1f));
            AddBinding(_cityUI = new ValueBinding<bool>(Group, "CityUI", true));
            AddBinding(_hints = new ValueBinding<bool>(Group, "Hints", true));
            AddBinding(_feet = new ValueBinding<bool>(Group, "Feet", false));
            AddBinding(_exitPending = new ValueBinding<bool>(Group, "ExitPending", false));
            AddBinding(_bank = new ValueBinding<float>(Group, "Bank", 0f));
            AddBinding(_bailProgress = new ValueBinding<float>(Group, "BailProgress", 0f));
            AddBinding(_bailAltitude = new ValueBinding<float>(Group, "BailAltitude", 0f));
            AddBinding(_bailPhase = new ValueBinding<int>(Group, "BailPhase", 0));
            AddBinding(_bailThirdPerson = new ValueBinding<bool>(Group, "BailThirdPerson", true));
            AddBinding(new TriggerBinding(Group, "ToggleCityUI", () => _cityUI.Update(!_cityUI.value)));
            AddBinding(new TriggerBinding(Group, "ToggleHints", () => _hints.Update(!_hints.value)));
            AddBinding(new TriggerBinding(Group, "UseFeet", () => _feet.Update(true)));
            AddBinding(new TriggerBinding(Group, "UseMeters", () => _feet.Update(false)));
            AddBinding(_stage = new ValueBinding<int>(Group, "Stage", 0));
            AddBinding(_instruments = new ValueBinding<string>(Group, "Instruments", ""));
            AddBinding(_tracers = new ValueBinding<string>(Group, "Tracers", ""));
            AddBinding(_notice = new ValueBinding<string>(Group, "Notice", ""));
            AddBinding(_flightHint = new ValueBinding<string>(Group, "FlightHint", Setting.FlightHint));
            AddBinding(_takeoffHint = new ValueBinding<string>(Group, "TakeoffHint", Setting.TakeoffHint));
            AddBinding(_rotationKeys = new ValueBinding<string>(Group, "RotationKeys", Setting.Pair(FlightKey.YawLeft, FlightKey.YawRight)));
            AddBinding(_aimX = new ValueBinding<float>(Group, "AimX", 0f));
            AddBinding(_aimY = new ValueBinding<float>(Group, "AimY", 0f));
            AddBinding(_noseX = new ValueBinding<float>(Group, "NoseX", -1f));
            AddBinding(_noseY = new ValueBinding<float>(Group, "NoseY", -1f));
            AddBinding(new TriggerBinding(Group, "ToggleMenu", ToggleMenu));
            AddBinding(new TriggerBinding(Group, "CloseMenu", CloseMenu));
            AddBinding(new TriggerBinding(Group, "Place", Place));
            AddBinding(new TriggerBinding(Group, "Reposition", Reposition));
            AddBinding(new TriggerBinding(Group, "StartFlight", StartFlight));
            Mod.Disposing += StopFlight;
            Mod.Log.Info("Runway Skylines UI bindings registered.");
        }

        [Preserve]
        protected override void OnUpdate()
        {
            base.OnUpdate();
            if (!IsCityReady())
            {
                StopFlight();
                SetMenuOpen(false);
                return;
            }
            if (_flight == null) return;
            try
            {
                if (!_flight.Update())
                {
                    bool crashed = _flight.Session?.Plane.Crashed == true;
                    SetMenuOpen(false);
                    StopFlight();
                    if (crashed)
                    {
                        _notice.Update("notice.landingFailed");
                        SetMenuOpen(true);
                    }
                    return;
                }
                // The controller can confirm/reposition/launch without a UI click.
                var stage = _flight.Setup.Stage;
                if (_stage.value != (int)stage)
                {
                    _stage.Update((int)stage);
                    if (stage == Stage.Flying) SetMenuOpen(false);
                }
                if (_gamepadActive.value != _flight.GamepadActive)
                    _padHint.Update(GamepadHint());
                _gamepadActive.Update(_flight.GamepadActive);
                _padX.Update(stage == Stage.Preview ? _flight.PlacementPointerX : -1f);
                _padY.Update(stage == Stage.Preview ? _flight.PlacementPointerY : -1f);
                _exitPending.Update(_flight.ExitPending);
                var bailout = _flight.Session?.Bailout;
                _bailProgress.Update(bailout?.HoldProgress ?? 0f);
                if (_flight.Suspended) return;
                _bailPhase.Update((int)(bailout?.Phase ?? BailoutPhase.Seated));
                _bailThirdPerson.Update(bailout?.ThirdPerson ?? true);
                _bailAltitude.Update(_flight.BailAltitude());
                if (bailout?.Active == true) return;
                _instruments.Update(_flight.Instruments(_feet.value));
                if (_flight.Session == null) return;
                _bank.Update(_flight.Session.Plane.Bank * UnityEngine.Mathf.Rad2Deg);
                var aim = _flight.Session.Pilot.Aim;
                _aimX.Update(aim.X);
                _aimY.Update(aim.Y);
                var nose = _flight.NoseViewport();
                _noseX.Update(nose.x);
                _noseY.Update(nose.y);
                _tracers.Update(_flight.TracerPoints());
            }
            catch (Exception ex) { FlightError(ex); }
        }

        private void BeginPlacement()
        {
            if (_flight != null || !_menuOpen.value || !IsCityReady()) return;
            try
            {
                _flight = new FlightController(World.GetOrCreateSystemManaged<CameraUpdateSystem>(),
                    World.GetOrCreateSystemManaged<TerrainSystem>(), World);
                _flight.Start();
                _notice.Update("");
                _stage.Update((int)Stage.Preview);
            }
            catch (Exception ex) { FlightError(ex); }
        }

        private void Place()
        {
            if (_flight == null || !IsCityReady()) return;
            _flight.Setup.Place();
            _stage.Update((int)_flight.Setup.Stage);
        }

        private void Reposition()
        {
            if (_flight == null || !IsCityReady()) return;
            _flight.Setup.Reposition();
            _stage.Update((int)_flight.Setup.Stage);
        }

        private void StartFlight()
        {
            if (_flight?.Setup.Stage != Stage.Placed || !IsCityReady()) return;
            try
            {
                _flight.Launch();
                _stage.Update((int)Stage.Flying);
                SetMenuOpen(false);
            }
            catch (Exception ex) { FlightError(ex); }
        }

        private void FlightError(Exception ex)
        {
            StopFlight();
            Mod.Log.Error(ex.ToString());
            _notice.Update("notice.flightError");
            SetMenuOpen(IsCityReady());
        }

        private void StopFlight()
        {
            if (_flight == null) return;
            var flight = _flight;
            _flight = null;
            try { flight.Dispose(); }
            catch (Exception ex) { Mod.Log.Error(ex.ToString()); }
            _stage.Update((int)Stage.Closed);
            _gamepadActive.Update(false);
            _padX.Update(-1f);
            _padY.Update(-1f);
            _exitPending.Update(false);
            _bank.Update(0);
            _bailProgress.Update(0f);
            _bailAltitude.Update(0f);
            _bailPhase.Update(0);
            _bailThirdPerson.Update(true);
            _aimX.Update(0);
            _aimY.Update(0);
            _noseX.Update(-1);
            _noseY.Update(-1);
            _instruments.Update("");
            _tracers.Update("");
        }

        protected override void OnStopRunning()
        {
            if (IsCityReady()) _flight?.Suspend();
            else
            {
                StopFlight();
                SetMenuOpen(false);
            }
            base.OnStopRunning();
        }

        protected override void OnDestroy()
        {
            Mod.Disposing -= StopFlight;
            StopFlight();
            base.OnDestroy();
        }

        private static bool IsCityReady()
        {
            var manager = GameManager.instance;
            return manager != null && manager.gameMode == GameMode.Game && !manager.isGameLoading;
        }

        private static string GamepadHint()
        {
            string Label(FlightKey key) => Setting.PadLabel(key);
            return string.Join("\n",
                Label(FlightKey.YawLeft) + "/" + Label(FlightKey.YawRight),
                Label(FlightKey.PowerUp) + "/" + Label(FlightKey.PowerDown),
                Label(FlightKey.Flaps), Label(FlightKey.Gear), Label(FlightKey.View), Label(FlightKey.PowerUp),
                Setting.ControllerPitchInverted ? "inverted" : "normal");
        }

        private void ToggleMenu()
        {
            if (_flight?.Setup.Stage == Stage.Flying) return;
            if (_menuOpen.value) { CloseMenu(); return; }
            if (!IsCityReady()) return;
            _flightHint.Update(Setting.FlightHint);
            _takeoffHint.Update(Setting.TakeoffHint);
            _rotationKeys.Update(Setting.Pair(FlightKey.YawLeft, FlightKey.YawRight));
            _padHint.Update(GamepadHint());
            SetMenuOpen(true);
            BeginPlacement();
        }

        private void CloseMenu()
        {
            StopFlight();
            SetMenuOpen(false);
        }

        private void SetMenuOpen(bool open)
        {
            if (_menuOpen.value == open) return;
            _menuOpen.Update(open);
            Mod.Log.Info(open ? "Runway Skylines menu opened." : "Runway Skylines menu closed.");
        }
    }
}
