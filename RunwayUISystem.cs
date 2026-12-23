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
        private ValueBinding<bool> _menuOpen;
        private ValueBinding<int> _stage;
        private ValueBinding<string> _instruments, _tracers, _notice, _flightHint, _rotationKeys, _takeoffHint;
        private ValueBinding<float> _aimX, _aimY;
        private FlightController _flight;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(_menuOpen = new ValueBinding<bool>(Group, "MenuOpen", false));
            AddBinding(_stage = new ValueBinding<int>(Group, "Stage", 0));
            AddBinding(_instruments = new ValueBinding<string>(Group, "Instruments", ""));
            AddBinding(_tracers = new ValueBinding<string>(Group, "Tracers", ""));
            AddBinding(_notice = new ValueBinding<string>(Group, "Notice", ""));
            AddBinding(_flightHint = new ValueBinding<string>(Group, "FlightHint", Setting.FlightHint));
            AddBinding(_takeoffHint = new ValueBinding<string>(Group, "TakeoffHint", Setting.TakeoffHint));
            AddBinding(_rotationKeys = new ValueBinding<string>(Group, "RotationKeys", Setting.Pair(FlightKey.YawLeft, FlightKey.YawRight)));
            AddBinding(_aimX = new ValueBinding<float>(Group, "AimX", 0f));
            AddBinding(_aimY = new ValueBinding<float>(Group, "AimY", 0f));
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
                        _notice.Update("착륙 실패 · 평탄한 지점에서 다시 시도하세요.");
                        SetMenuOpen(true);
                    }
                    return;
                }
                _instruments.Update(_flight.Instruments());
                if (_flight.Session == null) return;
                var aim = _flight.Session.Pilot.Aim;
                _aimX.Update(aim.X);
                _aimY.Update(aim.Y);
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
            _notice.Update("비행을 시작할 수 없습니다. 기본 도시 카메라와 입력 장치를 확인하세요.");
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
            _aimX.Update(0);
            _aimY.Update(0);
            _instruments.Update("");
            _tracers.Update("");
        }

        protected override void OnStopRunning()
        {
            StopFlight();
            SetMenuOpen(false);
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

        private void ToggleMenu()
        {
            if (_flight?.Setup.Stage == Stage.Flying) return;
            if (_menuOpen.value) { CloseMenu(); return; }
            if (!IsCityReady()) return;
            _flightHint.Update(Setting.FlightHint);
            _takeoffHint.Update(Setting.TakeoffHint);
            _rotationKeys.Update(Setting.Pair(FlightKey.YawLeft, FlightKey.YawRight));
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
