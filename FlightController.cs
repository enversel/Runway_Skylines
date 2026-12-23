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
        private Vector3? _returnToLanding;
        private readonly bool _hideCursor;
        private readonly AircraftView _aircraft = new AircraftView();
        private readonly PilotView _pilotView = new PilotView();
        private readonly FlightAudio _audio = new FlightAudio();
        private readonly FlightCallouts _callouts = new FlightCallouts();
        private readonly FlightCalloutAudio _calloutAudio = new FlightCalloutAudio();
        private ExitGesture _exit = new ExitGesture();
        private readonly FocusLookInput _lookInput = new FocusLookInput();
        private readonly FocusLookInput _bailInput = new FocusLookInput();
        private readonly BailoutButtons _avatarButtons = new BailoutButtons();
        private readonly GamepadControls _gamepadInput = new GamepadControls();
        private readonly FocusLookInput _padBailInput = new FocusLookInput();
        private System.Numerics.Vector2 _placementPointer = new System.Numerics.Vector2(.5f);
        private bool _controllerPlacement;
        public bool GamepadActive { get; private set; }
        public float PlacementPointerX => _controllerPlacement ? _placementPointer.X : -1f;
        public float PlacementPointerY => _controllerPlacement ? 1f - _placementPointer.Y : -1f;
        private bool _focusInterrupted, _reportedCityTextFocus;
        private Camera _cockpitCamera;
        private float _nearClip;
        public bool Suspended { get; private set; }
        public bool ExitPending { get; private set; }
        private double _exitUntil;
        private int _frame = -1;
        private double _nextLeftRepeat, _nextRightRepeat;
        private float _thirdPersonDistance = 21f;
        private Vector3 _noseDirection = Vector3.forward;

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
                cameras.activeCamera == null || ((Keyboard.current == null || Mouse.current == null) && Gamepad.current == null))
                throw new InvalidOperationException("Return to the city camera and connect a mouse and keyboard or a gamepad.");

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
            // A quick Alt+Tab can happen while the UI system is not updating.
            // Record the interruption even if both Update calls see a focused window.
            Application.focusChanged += OnApplicationFocusChanged;
            _aircraft.Create();
        }

        public void Launch()
        {
            if (!Setup.Launch()) return;
            _ownsCamera = true;
            AttachCamera();
            if (Setup.Point.HasValue)
            {
                var point = Setup.Point.Value;
                Mod.Log.Info($"Runway Skylines launch surface: {point.Y:F2} m; terrain: {Height(point.X, point.Z):F2} m.");
            }
            _audio.Begin();
            _calloutAudio.Begin();
            if (_cameras.activeCamera != null) UpdateView();
            else Suspend();
        }

        private void AttachCamera()
        {
            _armed = false;
            _lookInput.Reset();
            _bailInput.Reset();
            _padBailInput.Reset();
            _gamepadInput.Reset();
            _avatarButtons.Reset();
            InputManager.instance.hideCursor = true;
            _cameras.activeCameraController = _view;
            _view.inputEnabled = false;
            _view.collisionsEnabled = false;
            _view.fov = 68;
            _view.dutch = 0;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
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

        private void ZoomPlacementAnalog(float axis, float seconds)
        {
            if (axis == 0 || seconds <= 0) return;
            var camera = _cameras.gamePlayController;
            if (camera == null) return;
            var range = camera.zoomRange;
            camera.zoom = Mathf.Clamp(camera.zoom * Mathf.Exp(-axis * seconds * 1.4f), range.min, range.max);
        }

        private void OnApplicationFocusChanged(bool focused)
        {
            // Only set a flag in the event. Audio/camera operations stay in the
            // normal UI-system update/stop paths and their exception handling.
            if (!focused) _focusInterrupted = true;
        }

        public bool Suspend(string reason = "UI system paused")
        {
            if (!Suspended)
            {
                Mod.Log.Info($"Runway Skylines flight input suspended ({reason}).");
                _audio.Suspend(true);
                _calloutAudio.Suspend(true);
                RestoreClip();
                _armed = false;
                _lookInput.Reset();
                _bailInput.Reset();
                _padBailInput.Reset();
                _gamepadInput.Reset();
                _avatarButtons.Reset();
                Session?.Bailout.CancelHold();
                _exit = new ExitGesture();
                _exitUntil = 0;
                ExitPending = false;
                Suspended = true;
            }
            return true;
        }

        private void RestoreClip()
        {
            if (_cockpitCamera != null) _cockpitCamera.nearClipPlane = _nearClip;
            _cockpitCamera = null;
        }

        private PadFrame ReadGamepad(Gamepad pad)
        {
            if (pad == null || !pad.enabled)
                return _gamepadInput.Sample(-1, default, default, 0, 0, PadButtons.None);
            var l = pad.leftStick.ReadValue();
            var r = pad.rightStick.ReadValue();
            PadButtons buttons = PadButtons.None;
            if (pad.buttonSouth.isPressed) buttons |= PadButtons.Accept;
            if (pad.buttonEast.isPressed) buttons |= PadButtons.Back;
            if (pad.buttonWest.isPressed) buttons |= PadButtons.West;
            if (Setting.PadPressed(pad, FlightKey.View)) buttons |= PadButtons.View;
            if (Setting.PadPressed(pad, FlightKey.YawLeft)) buttons |= PadButtons.ShoulderLeft;
            if (Setting.PadPressed(pad, FlightKey.YawRight)) buttons |= PadButtons.ShoulderRight;
            if (Setting.PadPressed(pad, FlightKey.Flaps)) buttons |= PadButtons.Flaps;
            if (Setting.PadPressed(pad, FlightKey.Gear)) buttons |= PadButtons.Gear;
            if (pad.dpad.right.isPressed) buttons |= PadButtons.ZoomIn;
            if (pad.dpad.left.isPressed) buttons |= PadButtons.ZoomOut;
            if (pad.rightStickButton.isPressed) buttons |= PadButtons.Look;
            return _gamepadInput.Sample(pad.deviceId, new System.Numerics.Vector2(l.x, l.y),
                new System.Numerics.Vector2(r.x, r.y), Setting.PadValue(pad, FlightKey.PowerDown),
                Setting.PadValue(pad, FlightKey.PowerUp), buttons);
        }

        public bool Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !kb.enabled) kb = null;
            var mouse = Mouse.current;
            if (mouse != null && !mouse.enabled) mouse = null;
            var gamepad = Gamepad.current;
            if (gamepad != null && !gamepad.enabled) gamepad = null;
            if (!Active) return false;
            if (_frame == Time.frameCount) return true;
            _frame = Time.frameCount;
            double clock = Time.realtimeSinceStartupAsDouble;
            if (_focusInterrupted)
            {
                _focusInterrupted = false;
                Suspend("window focus changed");
            }
            ExitPending = clock < _exitUntil;
            if (!Application.isFocused)
                return Suspend("window unfocused");
            // Unity disables or resets some input devices while unfocused, then
            // asynchronously synchronizes them on return. Do not sample them
            // until ready or force changes to the city's global input devices.
            if (gamepad == null && (kb == null || mouse == null))
            {
                if (kb?.escapeKey.wasPressedThisFrame == true && _exit.Press(clock)) return false;
                return Suspend("keyboard/mouse and gamepad unavailable");
            }
            if (_cameras.activeCamera == null || InputManager.instance == null)
                return Suspend("camera/input manager unavailable");
            var expected = _ownsCamera ? _view : _previous;
            if (!ReferenceEquals(_cameras.activeCameraController, expected))
            {
                // Let capture/photo controllers finish. Reclaim only our original gameplay camera.
                if (!_ownsCamera || !ReferenceEquals(_cameras.activeCameraController, _previous))
                    return Suspend("another camera owns the view");
                Suspend("reclaiming gameplay camera");
                AttachCamera();
                if (_cameras.activeCamera == null) return Suspend("camera unavailable after reclaim");
            }
            if (_ownsCamera && (Suspended || Cursor.lockState != CursorLockMode.Locked || Cursor.visible))
            {
                InputManager.instance.hideCursor = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                _armed = false;
                _lookInput.Reset();
                _bailInput.Reset();
                _padBailInput.Reset();
                _gamepadInput.Reset();
                _avatarButtons.Reset();
                Session?.Bailout.CancelHold();
            }
            bool resuming = Suspended;
            if (resuming)
            {
                if (Session?.Bailout.Active != true)
                {
                    _audio.Suspend(false);
                    _calloutAudio.Suspend(false);
                }
                Suspended = false;
                Mod.Log.Info($"Runway Skylines flight input resumed: stage={Setup.Stage}, keyboardEnabled={kb != null}, mouseEnabled={mouse != null}, gamepad={gamepad != null}, cityTextFocus={InputManager.instance.hasInputFieldFocus}.");
            }
            var pad = ReadGamepad(gamepad);
            float frameDt = resuming ? 0 : Mathf.Min(Time.unscaledDeltaTime, .1f);
            var mouseDelta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0;
            bool keyboardActivity = kb?.anyKey.wasPressedThisFrame == true || mouseDelta.sqrMagnitude > 1 ||
                wheel != 0 || mouse?.leftButton.wasPressedThisFrame == true || mouse?.rightButton.wasPressedThisFrame == true;
            if (gamepad == null || keyboardActivity && !pad.HasInput) GamepadActive = false;
            else if (pad.HasInput || kb == null || mouse == null) GamepadActive = true;
            if (kb?.escapeKey.wasPressedThisFrame == true || pad.Pressed(PadButtons.Back))
            {
                if (_exit.Press(clock)) return false;
                _exitUntil = clock + 1;
                ExitPending = true;
            }
            _heights = _terrain.GetHeightData();
            bool shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            var im = InputManager.instance;
            bool canUsePlacementInput = im != null && !im.hasInputFieldFocus;
            if (Setup.Stage == Stage.Preview)
            {
                float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
                if (GamepadActive && canUsePlacementInput)
                {
                    if (!_controllerPlacement && mouse != null)
                    {
                        var point = mouse.position.ReadValue();
                        _placementPointer = System.Numerics.Vector2.Clamp(
                            new System.Numerics.Vector2(point.x / Mathf.Max(1, Screen.width), point.y / Mathf.Max(1, Screen.height)),
                            new System.Numerics.Vector2(.02f), new System.Numerics.Vector2(.98f));
                    }
                    _controllerPlacement = true;
                    _placementPointer = GamepadControls.MovePointer(_placementPointer, pad.Left, frameDt, aspect);
                }
                else _controllerPlacement = false;
                var screenPoint = _controllerPlacement || mouse == null
                    ? new Vector2(_placementPointer.X * Screen.width, _placementPointer.Y * Screen.height)
                    : mouse.position.ReadValue();
                var ray = _cameras.activeCamera.ScreenPointToRay(screenPoint);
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
                    if (PlacementRotation.RotateHeld(Setting.Pressed(kb, FlightKey.YawLeft, true) || pad.Pressed(PadButtons.ShoulderLeft), Setting.Pressed(kb, FlightKey.YawLeft) || pad.IsHeld(PadButtons.ShoulderLeft), now, ref _nextLeftRepeat))
                        turn -= PlacementRotation.CoarseRadians;
                    if (PlacementRotation.RotateHeld(Setting.Pressed(kb, FlightKey.YawRight, true) || pad.Pressed(PadButtons.ShoulderRight), Setting.Pressed(kb, FlightKey.YawRight) || pad.IsHeld(PadButtons.ShoulderRight), now, ref _nextRightRepeat))
                        turn += PlacementRotation.CoarseRadians;
                    // The placement map covers the viewport, so controlOverWorld is false
                    // even over terrain. Raw wheel input is ours during this stage.
                    if (shift) turn += PlacementRotation.WheelDelta(wheel);
                    else ZoomPlacement(wheel);
                    if (pad.Power != 0) ZoomPlacementAnalog(pad.Power, frameDt);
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
                if (canUsePlacementInput && pad.Pressed(PadButtons.Accept)) Setup.Place();
                return true;
            }
            if (Setup.Stage == Stage.Placed)
            {
                _nextLeftRepeat = _nextRightRepeat = 0;
                if (canUsePlacementInput && !shift) ZoomPlacement(wheel);
                if (canUsePlacementInput)
                {
                    ZoomPlacementAnalog(pad.Power, frameDt);
                    if (pad.Pressed(PadButtons.West)) Setup.Reposition();
                    else if (pad.Pressed(PadButtons.Accept)) Launch();
                }
                return true;
            }

            // Ignore the click which launched the session and the cursor lock's first delta.
            var delta = mouseDelta / Mathf.Max(1, Screen.height);
            var padLook = pad.LookDelta(frameDt);
            // Placement still defers to actual city text fields. In active flight,
            // we own the locked camera and the global gameplay-input barrier.
            // Cohtml may leave its city text-focus flag set after Alt+Tab; using
            // that unrelated flag here can null every flight key indefinitely.
            if (_ownsCamera && im != null && im.hasInputFieldFocus && !_reportedCityTextFocus)
            {
                _reportedCityTextFocus = true;
                Mod.Log.Info("Runway Skylines flight input: city text focus ignored while the flight camera is owned.");
            }
            var flightKb = _ownsCamera && !resuming ? kb : null;
            bool look = _lookInput.Sample(kb?.cKey.isPressed == true,
                !resuming && kb?.cKey.wasPressedThisFrame == true);
            // Require a fresh airborne press; a key held from taxi/parking cannot arm an exit.
            if (Session.Plane.Grounded && !Session.Bailout.Active)
            {
                _bailInput.Reset();
                _padBailInput.Reset();
            }
            bool padBail = !Session.Plane.Grounded && _padBailInput.Sample(pad.IsHeld(PadButtons.West), pad.Pressed(PadButtons.West));
            bool keyboardBail = !Session.Plane.Grounded && _bailInput.Sample(kb?.jKey.isPressed == true, !resuming && kb?.jKey.wasPressedThisFrame == true);
            var input = new PilotInput {
                Aspect = (float)Screen.width / Mathf.Max(1, Screen.height),
                Mouse = pad.Looking ? padLook : _armed ? new System.Numerics.Vector2(delta.x, delta.y) : default,
                Pitch = GamepadControls.Pitch(
                    Axis(Setting.Pressed(flightKb, FlightKey.PitchDown), Setting.Pressed(flightKb, FlightKey.PitchUp)),
                    pad.Left.Y, Setting.KeyboardPitchInverted, Setting.ControllerPitchInverted),
                Yaw = GamepadControls.Combine(Axis(Setting.Pressed(flightKb, FlightKey.YawLeft), Setting.Pressed(flightKb, FlightKey.YawRight)), pad.Yaw),
                Roll = GamepadControls.Combine(Axis(Setting.Pressed(flightKb, FlightKey.RollLeft), Setting.Pressed(flightKb, FlightKey.RollRight)), pad.Left.X),
                Power = GamepadControls.Combine(Axis(Setting.Pressed(flightKb, FlightKey.PowerDown), Setting.Pressed(flightKb, FlightKey.PowerUp)), pad.Power),
                ToggleFlaps = Setting.Pressed(flightKb, FlightKey.Flaps, true) || pad.Pressed(PadButtons.Flaps),
                ToggleGear = Setting.Pressed(flightKb, FlightKey.Gear, true) || pad.Pressed(PadButtons.Gear),
                ChangeView = Setting.Pressed(flightKb, FlightKey.View, true) || pad.Pressed(PadButtons.View),
                Look = look || pad.Looking,
                BailHeld = keyboardBail || padBail,
                Fire = _armed && (mouse?.leftButton.isPressed == true || mouse?.leftButton.wasPressedThisFrame == true)
            };
            if (mouse?.leftButton.isPressed != true) _armed = true;
            bool wasBailed = Session.Bailout.Active;
            if (wasBailed)
            {
                // Avatar keyboard movement and P remain fixed; the pad uses its left/right
                // sticks and selected gamepad view binding. No click-arming gate.
                input.ChangeView = (!resuming && _avatarButtons.View(kb?.pKey.isPressed == true)) || pad.Pressed(PadButtons.View);
                input.Mouse = !resuming ? new System.Numerics.Vector2(delta.x, delta.y) + padLook : default;
                input.BailMove = resuming ? default : new System.Numerics.Vector2(
                    GamepadControls.Combine(Axis(kb?.aKey.isPressed == true, kb?.dKey.isPressed == true), pad.Left.X),
                    GamepadControls.Combine(Axis(kb?.sKey.isPressed == true, kb?.wKey.isPressed == true), pad.Left.Y));
                if (input.ChangeView)
                    Mod.Log.Info($"Runway Skylines avatar P: view={(!Session.Bailout.ThirdPerson ? "third" : "first")}, phase={Session.Bailout.Phase}.");
            }
            var position = wasBailed ? Session.Bailout.Position : Session.Plane.Position;
            _roadDecks.Refresh(position, position, 450f, Time.unscaledTime);
            float dt = resuming ? 0 : Mathf.Min(Time.unscaledDeltaTime, .1f);
            Session.Advance(dt, input, _height, _roadDecks.Surfaces);
            if (Session.Bailout.Active)
            {
                if (!wasBailed)
                {
                    _audio.Suspend(true);
                    _calloutAudio.Suspend(true);
                    _aircraft.HidePreview();
                    _avatarButtons.Reset();
                    // Observe a released P immediately, without inheriting a held key.
                    if (kb?.pKey.isPressed != true) _avatarButtons.View(false);
                    _gamepadInput.Reset();
                    Mod.Log.Info($"Runway Skylines avatar controls armed: WASD, P, mouse or gamepad; firstView={(!Session.Bailout.ThirdPerson)}.");
                    Mod.Log.Info("Runway Skylines pilot bailout activated.");
                }
                if (Session.Bailout.Phase == BailoutPhase.Landed)
                {
                    _returnToLanding = ToUnity(Session.Bailout.Position);
                    Mod.Log.Info($"Runway Skylines pilot touched down: {_returnToLanding.Value}; returning to city at landing location.");
                    // End the temporary session through the usual UI/camera/input
                    // cleanup; do not change the city's current simulation speed.
                    return false;
                }
                UpdateBailoutView();
                return true;
            }
            if (Session.Plane.Crashed) return false;
            _audio.Tick(Session.Plane, Session.Pilot, dt);
            var cue = _callouts.Update(Session.Plane, Session.Pilot, _height, dt, SurfaceReference(Session.Plane.Position));
            _calloutAudio.Tick(cue, _callouts.WarningActive, Session.Plane.Grounded, dt);
            if (Session.Pilot.ThirdPerson)
            {
                if (PlacementRotation.WheelDelta(wheel) != 0)
                    _thirdPersonDistance = Mathf.Clamp(_thirdPersonDistance * ZoomFactor(wheel, 1.12f), 8f, 72f);
                if (pad.Zoom != 0)
                    _thirdPersonDistance = Mathf.Clamp(_thirdPersonDistance * Mathf.Exp(-pad.Zoom * frameDt * 1.4f), 8f, 72f);
            }
            UpdateView();
            return true;
        }

        private float SurfaceReference(NVector p) =>
            _roadDecks.Surfaces.HeightBelow(p.X, p.Z, p.Y - FlightModel.WheelHeight + .03f, _height);

        private static NVector ToNumerics(Vector3 v) => new NVector(v.x, v.y, v.z);
        private static Vector3 ToUnity(NVector v) => new Vector3(v.X, v.Y, v.Z);

        // The cinematic controller writes a target anchor, not the rendered
        // camera. In CS2 1.7.0f1 SnapToTarget invalidates Cinemachine's previous
        // state, bypassing its camera damping for the next evaluation. Both
        // the moving model and its view need the same frame's pose.
        private void ApplyOwnedCameraPose(Vector3 position, Quaternion rotation)
        {
            if (!_ownsCamera || Suspended || !ReferenceEquals(_cameras.activeCameraController, _view))
                return;
            _view.position = position;
            _view.rotation = rotation.eulerAngles;
            _view.SnapToTarget();
            // UIUpdate may run after CameraUpdateSystem. Make the currently
            // owned rendered camera match now, as well as the anchor that
            // Cinemachine will consume on its next evaluation. No other
            // camera/controller or global camera settings are modified.
            var camera = _cameras.activeCamera;
            if (camera != null)
                camera.transform.SetPositionAndRotation(position, rotation);
        }

        private void UpdateView()
        {
            var plane = Session.Plane;
            var pilot = Session.Pilot;
            var q = plane.Attitude;
            var body = new Quaternion(q.X, q.Y, q.Z, q.W);
            var look = pilot.LookAngles * Mathf.Rad2Deg;
            var position = ToUnity(plane.Position);
            // Blend to the three-point stance around the main axle near contact.
            // SurfaceReference uses the same one-sided bridge deck as the solver.
            float floor = SurfaceReference(plane.Position);
            float ground = Mathf.SmoothStep(0, 1, 1 - (position.y - FlightModel.WheelHeight - floor) / 2)
                * Mathf.SmoothStep(0, 1, plane.Motion.Gear);
            if (ground > 0)
            {
                var level = Quaternion.Euler(0, body.eulerAngles.y, 0);
                var tail = position - level * Vector3.forward * 5.65f;
                float rise = _roadDecks.Surfaces.HeightBelow(tail.x, tail.z, floor + 1f, _height) - floor;
                if (Mathf.Abs(rise) > 1) rise = 0;
                float pitch = FlightMotion.GroundPitch(rise);
                body = Quaternion.Slerp(body, level * Quaternion.Euler(-pitch * Mathf.Rad2Deg, 0, 0), ground);
                position.y += ground * (FlightMotion.GroundHeight(pitch) - FlightModel.WheelHeight);
            }
            _noseDirection = body * Vector3.forward;
            _aircraft.Follow(position, body, plane, pilot);
            // The visible cockpit seat is an airframe-local point, transformed
            // with the same adjusted world pose as the aircraft. Keep it as the
            // chase/free-look orbit centre and first-person eye, never the tail.
            var head = position + body * new Vector3(0, .435f, -1.465f);
            if (pilot.ThirdPerson)
            {
                RestoreClip();
                var orbit = body * Quaternion.Euler(12 - look.Y, look.X, 0);
                var eye = head - orbit * Vector3.forward * _thirdPersonDistance;
                eye.y = Mathf.Max(eye.y,
                    _roadDecks.Surfaces.HeightBelow(eye.x, eye.z, eye.y + .03f, _height) + 1.5f);
                // The 12-degree offset keeps the airframe visible below the
                // neutral chase view, but must not tilt the view axis itself.
                // Normal chase looks parallel to the visible body's forward
                // axis, even if terrain clearance has raised the camera.
                // Only explicit C free-look rotates about the cockpit point.
                var rotation = pilot.Looking
                    ? Quaternion.LookRotation(head - eye, orbit * Vector3.up)
                    : body;
                ApplyOwnedCameraPose(eye, rotation);
            }
            else
            {
                if (_cockpitCamera != _cameras.activeCamera)
                {
                    RestoreClip();
                    _cockpitCamera = _cameras.activeCamera;
                    _nearClip = _cockpitCamera.nearClipPlane;
                }
                _cockpitCamera.nearClipPlane = Mathf.Min(_nearClip, .035f);
                ApplyOwnedCameraPose(head, body * Quaternion.Euler(-look.Y, Mathf.Clamp(look.X,-115,115), 0));
            }
        }

        // Orientation-only marker: project the visible airframe's forward axis at
        // infinity, independently of the desired direction and viewport centre.
        public Vector2 NoseViewport()
        {
            var cam = _cameras.activeCamera;
            if (cam == null || Session == null) return new Vector2(-1, -1);
            var uv = cam.WorldToViewportPoint(cam.transform.position + _noseDirection * 1000f);
            if (uv.z <= 0 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1)
                return new Vector2(-1, -1);
            return new Vector2(uv.x, 1 - uv.y);
        }

        // During the transient avatar phase the aircraft camera and its mesh
        // no longer represent the player. P toggles between an unobstructed
        // eye-level view and an external view; the mouse always controls the view.
        private void UpdateBailoutView()
        {
            RestoreClip();
            var bail = Session.Bailout;
            var feet = ToUnity(bail.Position);
            var head = feet + Vector3.up * 1.64f;
            var body = Quaternion.Euler(0, bail.Heading * Mathf.Rad2Deg, 0);
            var look = bail.LookAngles * Mathf.Rad2Deg;
            bool open = bail.Phase == BailoutPhase.Parachute;
            _pilotView.Follow(feet, bail.Heading, open, bail.ThirdPerson, bail.Phase == BailoutPhase.Landed);
            if (bail.ThirdPerson)
            {
                var orbit = body * Quaternion.Euler(12 - look.Y, look.X, 0);
                var eye = head - orbit * Vector3.forward * 11f;
                eye.y = Mathf.Max(eye.y,
                    _roadDecks.Surfaces.HeightBelow(eye.x, eye.z, eye.y + .03f, _height) + 1.4f);
                ApplyOwnedCameraPose(eye, Quaternion.LookRotation(head - eye, orbit * Vector3.up));
            }
            else
            {
                ApplyOwnedCameraPose(head, body * Quaternion.Euler(-look.Y, look.X, 0));
            }
        }

        public float BailAltitude() => Session?.Bailout.Active == true
            ? Session.Bailout.Altitude(_height, _roadDecks.Surfaces) : 0;

        public string Instruments(bool feet)
        {
            if (Session == null)
            {
                if (!Setup.Point.HasValue) return "placement.noPoint";
                float heading = (Setup.Heading * Mathf.Rad2Deg + 360) % 360;
                return FormattableString.Invariant($"placement.point|{heading:000}|{Setup.Point.Value.Y:F0}");
            }
            var plane = Session.Plane;
            var pilot = Session.Pilot;
            var p = plane.Position;
            float stall = FlightModel.StallSpeed(p.Y, plane.Motion.Flap) * 3.6f;
            string mode = pilot.Looking ? "둘러보기" : plane.Grounded ? "지상" : plane.Stalled ? "실속" : "비행";
            float agl = p.Y - SurfaceReference(p);
            string altitude = feet ? FormattableString.Invariant($"{agl / .3048f:F0} ft") : FormattableString.Invariant($"{agl:F0} m");
            string Extension(float fraction) => fraction >= .999f ? "전개" : fraction <= .001f ? "접힘" : "작동";
            string power = pilot.Throttle > 1 ? "WEP" : "출력";
            // Legacy telemetry tokens are internal protocol values, not UI strings.
            // Keep them invariant for the compact ASCII HUD parser across all locales.
            return FormattableString.Invariant($"{(pilot.ThirdPerson ? "3인칭" : "1인칭")}   {mode}   {plane.Speed * 3.6f:F0} km/h   AGL {altitude}   {power} {pilot.Throttle * 100:F0}%   실속 기준 {stall:F0} km/h\n플랩 {Extension(plane.Motion.Flap)}   기어 {Extension(plane.Motion.Gear)}   뱅크 {plane.Bank * Mathf.Rad2Deg:F0}°   발사 {Session.Bursts}");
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
            Application.focusChanged -= OnApplicationFocusChanged;
            try
            {
                RestoreClip();
                if (_ownsCamera && _view != null)
                {
                    if (ReferenceEquals(_cameras.activeCameraController, _view))
                    {
                        if (_returnToLanding.HasValue && ReferenceEquals(_previous, _cameras.gamePlayController))
                        {
                            // The native city camera's pivot is a world focus point.
                            // Keep the player's original city zoom and rotation; only
                            // change the location on a completed bailout.
                            _cameras.gamePlayController.pivot = _returnToLanding.Value;
                            _cameras.activeCameraController = _previous;
                            // Reapply after activation in case the game matches controllers.
                            _cameras.gamePlayController.pivot = _returnToLanding.Value;
                            Mod.Log.Info($"Runway Skylines city camera returned at landing pivot {_cameras.gamePlayController.pivot}.");
                        }
                        else _cameras.activeCameraController = _previous;
                    }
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
                            finally
                            {
                                try { _aircraft.Dispose(); }
                                finally { _pilotView.Dispose(); }
                            }
                        }
                    }
                }
            }
        }
    }
}
