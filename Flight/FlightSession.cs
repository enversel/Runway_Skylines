using System;
using System.Numerics;
using static System.Math;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    // Deltas are relative to screen height. Edge-triggered buttons are consumed once per frame.
    public struct PilotInput
    {
        public Vector2 Mouse;
        public Vector2 BailMove;
        public float Aspect;
        public float Yaw, Pitch, Roll, Power;
        public bool ToggleFlaps, ToggleGear, Fire, Look, ChangeView;
        public bool BailHeld;
    }

    public sealed class Controls
    {
        internal MouseAim Target { get; } = new MouseAim();
        public Vector2 Aim => Target.Cursor;
        public Vector2 LookAngles { get; private set; }
        public float Throttle { get; private set; }
        public bool Flaps { get; private set; }
        public bool GearDown { get; private set; } = true;
        public bool Brake { get; private set; }
        public bool Looking { get; private set; }
        public bool ThirdPerson { get; private set; } = true;
        public bool Firing { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Roll { get; private set; }

        public void Sample(PilotInput input)
        {
            bool leavingLook = Looking && !input.Look;
            Looking = input.Look;
            if (input.ChangeView) ThirdPerson = !ThirdPerson;
            if (input.ToggleFlaps) Flaps = !Flaps;
            if (input.ToggleGear) GearDown = !GearDown;
            // Manual flight axes are independent of the mouse camera.
            // C cancels only the pending mouse destination.
            Yaw = input.Yaw;
            Pitch = input.Pitch;
            Roll = input.Roll;
            if (Looking)
            {
                LookAngles = Vector2.Clamp(LookAngles + input.Mouse * 3.2f,
                    new Vector2(-(float)PI, -1.48f), new Vector2((float)PI, 1.48f));
                Target.Reset();
                Firing = false;
                return;
            }
            LookAngles = Vector2.Zero;
            if (!leavingLook) Target.Move(input.Mouse, input.Aspect);
            Firing = input.Fire;
        }

        private void RecoverThrottle()
        {
            // Releasing boost returns to cruise power gradually, never below 100%.
            if (Throttle > 1f)
                Throttle = Max(1f, Throttle - .15f * FlightModel.StepSeconds);
        }

        public void Tick(float power)
        {
            if (power == 0) RecoverThrottle();
            else Throttle = Limit(Throttle + power * .55f * FlightModel.StepSeconds, 0, 1.10f);
            Brake = power < 0 && Throttle == 0;
        }
    }

    public sealed class FlightSession
    {
        public struct Tracer
        {
            public Vector3 Position, Velocity;
            public float Life;
        }

        private float _remaining, _cooldown;
        private int _next;
        private bool _pendingShot;
        public FlightModel Plane { get; }
        public Controls Pilot { get; } = new Controls();
        public PilotBailout Bailout { get; } = new PilotBailout();
        public Tracer[] Tracers { get; } = new Tracer[24];
        public int Bursts { get; private set; }

        public FlightSession(Vector3 groundPoint, float heading)
        {
            Plane = new FlightModel(groundPoint, heading);
        }

        public void Advance(float seconds, PilotInput input, Func<float, float, float> terrain, LandingSurfaces surfaces = null)
        {
            bool wasBailed = Bailout.Active;
            if (Bailout.Hold(seconds, input.BailHeld, Plane, Pilot.ThirdPerson))
            {
                // Do not carry the final aircraft mouse/keyboard impulse into
                // the newly created avatar's camera.
                if (!wasBailed)
                {
                    input.Mouse = default;
                    input.BailMove = default;
                    input.ChangeView = false;
                }
                Bailout.Advance(seconds, input, terrain, surfaces);
                return;
            }
            Pilot.Sample(input);
            // A press can start and end between two physics ticks on high refresh rate displays.
            if (Pilot.Looking) _pendingShot = false;
            else _pendingShot |= Pilot.Firing;
            const float dt = FlightModel.StepSeconds;
            _remaining += Limit(seconds, 0, .1f);
            while (_remaining + 1e-7f >= dt && !Plane.Crashed)
            {
                _remaining -= dt;
                Pilot.Tick(input.Power);
                Plane.Step(Pilot, terrain, surfaces);
                UpdateTracers(dt, terrain);
            }
        }

        private void UpdateTracers(float dt, Func<float, float, float> terrain)
        {
            for (int i = 0; i < Tracers.Length; i++)
            {
                ref var t = ref Tracers[i];
                if (t.Life <= 0) continue;
                t.Life -= dt;
                t.Velocity.Y -= FlightModel.Gravity * dt;
                t.Position += t.Velocity * dt;
                if (t.Position.Y <= terrain(t.Position.X, t.Position.Z)) t.Life = 0;
            }
            _cooldown = Max(0, _cooldown - dt);
            bool fire = Pilot.Firing || _pendingShot;
            _pendingShot = false;
            if (!fire || Plane.Crashed || _cooldown > 0) return;
            for (int wing = -1; wing <= 1; wing += 2)
            {
                Tracers[_next] = new Tracer {
                    Position = Plane.Position + Plane.Right * (2.3f * wing) + Plane.Forward * 2,
                    Velocity = Plane.Velocity + Plane.Forward * 740, Life = 1.15f
                };
                _next = (_next + 1) % Tracers.Length;
            }
            Bursts++;
            _cooldown = .1f;
        }
    }
}
