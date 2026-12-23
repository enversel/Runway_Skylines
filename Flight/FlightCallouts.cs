using System;
using System.Numerics;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    public enum FlightCue
    {
        None, Alt50, Alt40, Alt30, Alt20, Alt10, SinkRate, Terrain, PullUp, Stall
    }

    // Presentation-only heuristics for the fictional CS2 arcade flight experience.
    // Never controls the aircraft or models/certifies actual aircraft warning equipment.
    public sealed class FlightCallouts
    {
        private static readonly int[] Altitudes = { 50, 40, 30, 20, 10 };
        private const float FeetPerMetre = 1f / .3048f;
        private const float Degrees = 180f / (float)Math.PI;
        private float _previousFeet = float.NaN, _stableAngle, _stableFor, _warningFor, _sinceCue;
        private int _spoken;
        private bool _armed;
        private FlightCue _candidate, _active;

        public bool WarningActive => _active != FlightCue.None;
        public static bool IsWarning(FlightCue cue) => cue >= FlightCue.SinkRate;

        // TerrainSystem supplies ground elevation only, not a building collider/obstacle map.
        // A rising ground surface must intrude into the projected short arcade travel path;
        // a normal descent toward flat ground must not produce a terrain warning.
        public static bool RisingTerrainRisk(Vector3 position, Vector3 velocity, float ground,
            Func<float, float, float> terrain)
        {
            float horizontal = (float)Math.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
            if (horizontal < 8 || float.IsNaN(ground)) return false;
            // Limit sampling cost and consider rising ground, never flat landing rollout.
            for (int i = 1; i <= 12; i++)
            {
                float seconds = i * .25f;
                float h = terrain(position.X + velocity.X * seconds, position.Z + velocity.Z * seconds);
                if (float.IsNaN(h) || float.IsInfinity(h)) continue;
                float clearance = position.Y + velocity.Y * seconds - FlightModel.WheelHeight - h;
                if (h > ground + 3f && clearance < 3f) return true;
            }
            return false;
        }

        public FlightCue Update(FlightModel plane, Controls controls, Func<float,float,float> terrain, float dt, float? contactReference = null)
        {
            float terrainGround = terrain(plane.Position.X, plane.Position.Z);
            float ground = contactReference ?? terrainGround;
            float clearance = Math.Max(0, plane.Position.Y - ground - FlightModel.WheelHeight);
            float horizontal = (float)Math.Sqrt(plane.Velocity.X * plane.Velocity.X + plane.Velocity.Z * plane.Velocity.Z);
            // Existing in-game lift limit, not real-world aircraft data.
            float liftDemand = (.24f + .38f * plane.Motion.Flap) + 5.1f * plane.Alpha;
            float liftLimit = 1.48f + .44f * plane.Motion.Flap;
            bool nearStall = liftDemand >= liftLimit * .95f || liftDemand <= -1.14f;
            bool terrainRisk = !plane.Grounded && RisingTerrainRisk(plane.Position, plane.Velocity, terrainGround, terrain);
            return Evaluate(clearance, horizontal, plane.Velocity.Y, plane.Bank * Degrees, plane.Motion.GearLocked,
                plane.Grounded || plane.Crashed, nearStall, terrainRisk, dt);
        }

        // Finite game telemetry in metres, m/s and degrees. Ground clearance is wheel-reference
        // height, zero at the model's touchdown, rather than fuselage-centre altitude.
        public FlightCue Evaluate(float clearance, float horizontalSpeed, float verticalSpeed, float bankDegrees,
            bool gearDown, bool grounded, bool nearStall, bool terrainRisk, float dt)
        {
            dt = Limit(dt, 0, .1f);
            if (grounded || float.IsNaN(clearance) || float.IsInfinity(clearance))
            {
                _armed = false; _spoken = 0; _stableFor = 0; _previousFeet = float.NaN;
                _active = _candidate = FlightCue.None; _warningFor = _sinceCue = 0;
                return FlightCue.None;
            }
            float feet = Math.Max(0, clearance) * FeetPerMetre;
            float down = Math.Max(0, -verticalSpeed);
            float descent = (float)Math.Atan2(down, Math.Max(.01f, horizontalSpeed)) * Degrees;
            if (feet > 60f) { _armed = true; _spoken = 0; }
            // Gear-down, shallow and stable approach. A pull-up/stall/steep descent must
            // never be mistaken for a normal landing. Do not require flaps.
            bool stable = _armed && gearDown && down > .20f && down <= 4.5f &&
                descent >= .5f && descent <= 8f && Math.Abs(bankDegrees) <= 12f && !nearStall && !terrainRisk;
            if (!stable) _stableFor = 0;
            else
            {
                if (_stableFor == 0 || Math.Abs(descent - _stableAngle) > 2f)
                {
                    _stableAngle = descent;
                    _stableFor = 0;
                }
                _stableFor += dt;
            }

            // Tuned for the game model's forgiving landing envelope. No real GPWS claim.
            bool sinkRisk = clearance <= 45f && down > 5.5f && (clearance / down < 6f);
            FlightCue candidate = terrainRisk ? FlightCue.Terrain :
                sinkRisk ? FlightCue.SinkRate : nearStall ? FlightCue.Stall : FlightCue.None;
            if (candidate != _candidate) { _candidate = candidate; _warningFor = 0; }
            _warningFor += dt;
            _sinceCue += dt;
            FlightCue cue = FlightCue.None;
            if (candidate == FlightCue.None)
            {
                _active = FlightCue.None;
            }
            else if (_warningFor >= (candidate == FlightCue.Stall ? .45f : .18f))
            {
                if (_active != candidate)
                {
                    _active = candidate;
                    _sinceCue = 0;
                    cue = candidate;
                }
                else if (_sinceCue >= (candidate == FlightCue.Stall ? 1.5f :
                    _warningFor < 2f ? 1.25f : 1.35f))
                {
                    // First announce the hazard, then repeat the approved urgent phrase
                    // while that hazard persists. Stall repeats its own announcement.
                    cue = candidate == FlightCue.Stall ? FlightCue.Stall : FlightCue.PullUp;
                    _sinceCue = 0;
                }
            }
            // Consume crossed callouts even if the approach is not stable. This avoids
            // announcing stale thresholds after gear extension, warning or frame skips.
            if (_armed && !float.IsNaN(_previousFeet))
            {
                for (int i = 0; i < Altitudes.Length; i++)
                {
                    int mask = 1 << i;
                    if ((_spoken & mask) != 0 || _previousFeet <= Altitudes[i] || feet > Altitudes[i]) continue;
                    _spoken |= mask;
                    if (_stableFor >= .35f && candidate == FlightCue.None)
                        cue = (FlightCue)((int)FlightCue.Alt50 + i);
                }
            }
            _previousFeet = feet;
            return cue;
        }
    }
}
