using System;
using System.Text;
using Game;
using Game.Input;
using Game.Rendering;
using Game.Simulation;
using RunwaySkylines.Flight;
using Stage = global::RunwaySkylines.Flight.Stage;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using NVector = System.Numerics.Vector3;

namespace RunwaySkylines
{
    // Owns only transient presentation and input. No entities or city simulation data are written.
    internal sealed class FlightController : IDisposable
    {
        private readonly CameraUpdateSystem _cameras;
        private readonly TerrainSystem _terrain;
        private readonly RoadDeckSampler _roadDecks;
        private readonly IGameCameraController _previous;
        private readonly CinematicCameraController _view;
        private readonly Vector3 _position, _rotation;
        private readonly bool _input, _collisions, _cursorVisible;
        private readonly float _fov, _dutch;
        private readonly CursorLockMode _lock;
        private readonly StringBuilder _points = new StringBuilder(256);
        private readonly Func<float, float, float> _height;
        private InputBarrier _barrier;
        private TerrainHeightData _heights;
        private bool _armed, _ownsCamera;
        private readonly bool _hideCursor;
        private readonly AircraftView _aircraft = new AircraftView();
        private readonly FlightAudio _audio = new FlightAudio();
        private readonly FlightCallouts _callouts = new FlightCallouts();
        private readonly FlightCalloutAudio _calloutAudio = new FlightCalloutAudio();
        private int _frame = -1;
        private double _nextLeftRepeat, _nextRightRepeat;
        private float _thirdPersonDistance = 21f;

        public Takeoff Setup { get; private set; }
        public FlightSession Session => Setup.Session;
        public bool Active => _barrier != null;

        public FlightController(CameraUpdateSystem cameras, TerrainSystem terrain, Unity.Entities.World world)
        {
            _cameras = cameras;
            _terrain = terrain;
            _roadDecks = new RoadDeckSampler(world);
            _height = Height;
            _previous = cameras.activeCameraController;
            _view = cameras.cinematicCameraController;
            if (_previous == null || !ReferenceEquals(_previous, cameras.gamePlayController) || _view == null ||
                cameras.activeCamera == null || Keyboard.current == null || Mouse.current == null)
                throw new InvalidOperationException("Return to the city camera and connect a mouse and keyboard.");

            _position = _view.position;
            _rotation = _view.rotation;
            _input = _view.inputEnabled;
            _collisions = _view.collisionsEnabled;
            _fov = _view.fov;
            _dutch = _view.dutch;
            _lock = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            _hideCursor = InputManager.instance.hideCursor;
        }

        public void Start()
        {
            Setup = new Takeoff(_cameras.activeCamera.transform.eulerAngles.y * Mathf.Deg2Rad);
            _barrier = InputManager.instance.CreateGlobalBarrier("RunwaySkylines.Flight");
            _barrier.blocked = true;
            _aircraft.Create();
        }

        public void Launch()
        {
            if (!Setup.Launch()) return;
            _ownsCamera = true;
            InputManager.instance.hideCursor = true;
            _cameras.activeCameraController = _view;
            _view.inputEnabled = false;
            _view.collisionsEnabled = false;
            _view.fov = 68;
            _view.dutch = 0;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (Setup.Point.HasValue)
            {
                var point = Setup.Point.Value;
                Mod.Log.Info($"Runway Skylines launch surface: {point.Y:F2} m; terrain: {Height(point.X, point.Z):F2} m.");
            }
            _audio.Begin();
            _calloutAudio.Begin();
            UpdateView();
        }

        private float Height(float x, float z) =>
            TerrainUtils.SampleHeight(ref _heights, new float3(x, 0, z));

        private static float Axis(bool negative, bool positive) => (positive ? 1 : 0) - (negative ? 1 : 0);

        // Fine rotation already normalizes both 120-unit and normalized wheel ticks.
        // Its negative-up convention also makes forward wheel motion reduce camera distance.
        private static float ZoomFactor(float wheel, float step) =>
            Mathf.Pow(step, PlacementRotation.WheelDelta(wheel) / PlacementRotation.FineRadians);

        private void ZoomPlacement(float wheel)
        {
            if (PlacementRotation.WheelDelta(wheel) == 0) return;
            var camera = _cameras.gamePlayController;
            if (camera == null) return;
            var range = camera.zoomRange;
            // The full-screen placement overlay owns the pointer, and the global barrier
            // deliberately blocks city actions. Adjust the native gameplay camera directly
            // instead of allowing underlying city input through the overlay.
            camera.zoom = Mathf.Clamp(camera.zoom * ZoomFactor(wheel, 1.18f), range.min, range.max);
        }

        public bool Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (!Active || !Application.isFocused || _cameras.activeCamera == null ||
                _cameras.activeCameraController != (_ownsCamera ? _view : _previous) ||
                kb == null || mouse == null || kb.escapeKey.wasPressedThisFrame)
                return false;
            if (_frame == Time.frameCount) return true;
            _frame = Time.frameCount;

            _heights = _terrain.GetHeightData();
            float wheel = mouse.scroll.ReadValue().y;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            var im = InputManager.instance;
            bool canUsePlacementInput = im != null && !im.hasInputFieldFocus;
            if (Setup.Stage == Stage.Preview)
            {
                var ray = _cameras.activeCamera.ScreenPointToRay(mouse.position.ReadValue());
                var origin = ToNumerics(ray.origin);
                var direction = ToNumerics(ray.direction);
                var terrainHit = Takeoff.Pick(origin, direction, _height);
                // The ray can intersect a deck before its terrain hit, especially
                // with an oblique camera. Query the ray corridor plus guide area.
                // Cap the corridor even at distant city-camera zoom; the final
                // portion covers practical bridge heights and the takeoff guide.
                var end = terrainHit ?? (origin + direction * 2400f);
                var start = end - direction * Math.Min(1200f, NVector.Distance(origin, end));
                _roadDecks.Refresh(start, end, 500f, Time.unscaledTime);
                var ground = _roadDecks.Surfaces.Pick(origin, direction, terrainHit, _height);
                float turn = 0;
                if (canUsePlacementInput)
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (PlacementRotation.RotateHeld(Setting.Pressed(kb, FlightKey.YawLeft, true), Setting.Pressed(kb, FlightKey.YawLeft), now, ref _nextLeftRepeat))
                        turn -= PlacementRotation.CoarseRadians;
                    if (PlacementRotation.RotateHeld(Setting.Pressed(kb, FlightKey.YawRight, true), Setting.Pressed(kb, FlightKey.YawRight), now, ref _nextRightRepeat))
                        turn += PlacementRotation.CoarseRadians;
                    // The placement map covers the viewport, so controlOverWorld is false
                    // even over terrain. Raw wheel input is ours during this stage.
                    if (shift) turn += PlacementRotation.WheelDelta(wheel);
                    else ZoomPlacement(wheel);
                }
                else _nextLeftRepeat = _nextRightRepeat = 0;
                Setup.Move(ground, turn);
                if (ground.HasValue)
                {
                    var point = ground.Value;
                    _aircraft.Preview(ToUnity(point), Setup.Heading * Mathf.Rad2Deg,
                        (x, z) => _roadDecks.Surfaces.HeightBelow(x, z, point.Y + 1f, _height));
                }
                else _aircraft.HidePreview();
                return true;
            }
            if (Setup.Stage == Stage.Placed)
            {
                _nextLeftRepeat = _nextRightRepeat = 0;
                if (canUsePlacementInput && !shift) ZoomPlacement(wheel);
                return true;
            }

            // Ignore the click which launched the session and the cursor lock's first delta.
            var delta = mouse.delta.ReadValue() / Mathf.Max(1, Screen.height);
            var flightKb = im != null && !im.hasInputFieldFocus ? kb : null;
            var input = new PilotInput {
                Aspect = (float)Screen.width / Mathf.Max(1, Screen.height),
                Mouse = _armed ? new System.Numerics.Vector2(delta.x, delta.y) : default,
                Pitch = Axis(Setting.Pressed(flightKb, FlightKey.PitchDown), Setting.Pressed(flightKb, FlightKey.PitchUp)),
                Yaw = Axis(Setting.Pressed(flightKb, FlightKey.YawLeft), Setting.Pressed(flightKb, FlightKey.YawRight)),
                Roll = Axis(Setting.Pressed(flightKb, FlightKey.RollLeft), Setting.Pressed(flightKb, FlightKey.RollRight)),
                Power = Axis(Setting.Pressed(flightKb, FlightKey.PowerDown), Setting.Pressed(flightKb, FlightKey.PowerUp)),
                ToggleFlaps = Setting.Pressed(flightKb, FlightKey.Flaps, true),
                ToggleGear = Setting.Pressed(flightKb, FlightKey.Gear, true),
                ChangeView = Setting.Pressed(flightKb, FlightKey.View, true),
                Look = mouse.rightButton.isPressed,
                Fire = _armed && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame)
            };
            if (!mouse.leftButton.isPressed) _armed = true;
            var position = Session.Plane.Position;
            _roadDecks.Refresh(position, position, 450f, Time.unscaledTime);
            Session.Advance(Time.unscaledDeltaTime, input, _height, _roadDecks.Surfaces);
            if (Session.Plane.Crashed) return false;
            _audio.Tick(Session.Pilot.Throttle, Session.Plane.Speed, Session.Plane.Grounded,
                Session.Pilot.GearDown, Session.Plane.Crashed, Time.unscaledDeltaTime);
            var cue = _callouts.Update(Session.Plane, Session.Pilot, _height, Time.unscaledDeltaTime, SurfaceReference(Session.Plane.Position));
            _calloutAudio.Tick(cue, _callouts.WarningActive, Session.Plane.Grounded, Time.unscaledDeltaTime);
            if (Session.Pilot.ThirdPerson && PlacementRotation.WheelDelta(wheel) != 0)
                _thirdPersonDistance = Mathf.Clamp(_thirdPersonDistance * ZoomFactor(wheel, 1.12f), 8f, 72f);
            UpdateView();
            return true;
        }

        private float SurfaceReference(NVector p) =>
            _roadDecks.Surfaces.HeightBelow(p.X, p.Z, p.Y - FlightModel.WheelHeight + .03f, _height);

        private static NVector ToNumerics(Vector3 v) => new NVector(v.x, v.y, v.z);
        private static Vector3 ToUnity(NVector v) => new Vector3(v.X, v.Y, v.Z);

        private void UpdateView()
        {
            var plane = Session.Plane;
            var pilot = Session.Pilot;
            var q = plane.Attitude;
            var body = new Quaternion(q.X, q.Y, q.Z, q.W);
            var look = pilot.LookAngles * Mathf.Rad2Deg;
            var position = ToUnity(plane.Position);
            _aircraft.Follow(position, body, pilot.ThirdPerson, pilot.GearDown, pilot.Throttle);
            if (pilot.ThirdPerson)
            {
                var orbit = body * Quaternion.Euler(12 - look.Y, look.X, 0);
                var eye = position - orbit * Vector3.forward * _thirdPersonDistance;
                eye.y = Mathf.Max(eye.y,
                    _roadDecks.Surfaces.HeightBelow(eye.x, eye.z, eye.y + .03f, _height) + 1.5f);
                _view.position = eye;
                _view.rotation = Quaternion.LookRotation(position + orbit * Vector3.up * 1.6f - eye,
                    orbit * Vector3.up).eulerAngles;
            }
            else
            {
                _view.position = position + body * new Vector3(0, .95f, -1.25f);
                _view.rotation = (body * Quaternion.Euler(-look.Y, look.X, 0)).eulerAngles;
            }
        }

        public string Instruments()
        {
            if (Session == null)
            {
                if (!Setup.Point.HasValue) return "지면 위로 커서를 이동하세요.";
                float heading = (Setup.Heading * Mathf.Rad2Deg + 360) % 360;
                return $"방위 {heading:000}°   지면 {Setup.Point.Value.Y:F0} m";
            }
            var plane = Session.Plane;
            var pilot = Session.Pilot;
            var p = plane.Position;
            float stall = FlightModel.StallSpeed(p.Y, pilot.Flaps) * 3.6f;
            string mode = pilot.Looking ? "둘러보기" : plane.Grounded ? "지상" : plane.Stalled ? "실속" : "비행";
            string power = pilot.Throttle > 1 ? "WEP" : "출력";
            return $"{(pilot.ThirdPerson ? "3인칭" : "1인칭")}   {mode}   {plane.Speed * 3.6f:F0} km/h   AGL {p.Y - SurfaceReference(p):F0} m   " +
                $"{power} {pilot.Throttle * 100:F0}%   실속 기준 {stall:F0} km/h\n" +
                $"플랩 {(pilot.Flaps ? "전개" : "접힘")}   기어 {(pilot.GearDown ? "전개" : "접힘")}   " +
                $"뱅크 {plane.Bank * Mathf.Rad2Deg:F0}°   발사 {Session.Bursts}";
        }

        public string TracerPoints()
        {
            // Integer thousandths of viewport. Only the projected light is drawn, never city damage.
            _points.Clear();
            var camera = _cameras.activeCamera;
            if (camera == null) return "";
            foreach (var shot in Session.Tracers)
            {
                if (shot.Life <= 0) continue;
                var p = shot.Position;
                Vector3 uv = camera.WorldToViewportPoint(new Vector3(p.X, p.Y, p.Z));
                if (uv.z < 1 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) continue;
                if (_points.Length > 0) _points.Append(' ');
                _points.Append(Mathf.RoundToInt(1000 * uv.x)).Append(',')
                    .Append(Mathf.RoundToInt(1000 * (1 - uv.y)));
            }
            return _points.ToString();
        }

        public void Dispose()
        {
            if (!Active) return;
            try
            {
                if (_ownsCamera && _view != null)
                {
                    if (ReferenceEquals(_cameras.activeCameraController, _view))
                        _cameras.activeCameraController = _previous;
                    _view.inputEnabled = _input;
                    _view.collisionsEnabled = _collisions;
                    _view.position = _position;
                    _view.rotation = _rotation;
                    _view.fov = _fov;
                    _view.dutch = _dutch;
                }
            }
            finally
            {
                var barrier = _barrier;
                _barrier = null;
                try
                {
                    if (_ownsCamera)
                    {
                        Cursor.lockState = _lock;
                        Cursor.visible = _cursorVisible;
                        InputManager.instance.hideCursor = _hideCursor;
                    }
                }
                finally
                {
                    try { barrier.Dispose(); }
                    finally
                    {
                        try { _audio.Dispose(); }
                        finally
                        {
                            try { _calloutAudio.Dispose(); }
                            finally { _aircraft.Dispose(); }
                        }
                    }
                }
            }
        }
    }
}
