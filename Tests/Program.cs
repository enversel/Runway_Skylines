using System;
using System.Linq;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using RunwaySkylines.Flight;
using static System.MathF;

internal static class Program
{
    private static float Flat(float x, float z) => 0;
    private static int _checks;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        Console.WriteLine("PASS " + name);
        _checks++;
    }

    private static FlightModel Fly(PilotInput input, int ticks, float height = 500, float speed = 75)
    {
        var aircraft = new FlightModel(Vector3.Zero, 0, speed, height);
        var controls = new Controls();
        controls.Sample(input);
        for (int i = 0; i < ticks; ++i)
        {
            controls.Tick(input.Power);
            aircraft.Step(controls, Flat);
        }
        return aircraft;
    }

    private static void Placement()
    {
        double nextRepeat = 0;
        Check(Abs(PlacementRotation.CoarseRadians * 180 / PI - 45) < .001f &&
            Abs(PlacementRotation.FineRadians * 180 / PI - 2.5f) < .001f, "placement 45 and 2.5 degree steps");
        Check(Abs(PlacementRotation.WheelDelta(120) + PlacementRotation.FineRadians) < .0001f &&
            Abs(PlacementRotation.WheelDelta(-240) - 2 * PlacementRotation.FineRadians) < .0001f &&
            Abs(PlacementRotation.WheelDelta(1) + PlacementRotation.FineRadians) < .0001f &&
            PlacementRotation.WheelDelta(0) == 0 &&
            PlacementRotation.WheelDelta(float.NaN) == 0, "placement wheel ticks and invalid deltas");
        Check(PlacementRotation.RotateHeld(true, true, 1, ref nextRepeat) &&
            !PlacementRotation.RotateHeld(false, true, 1.05, ref nextRepeat) &&
            PlacementRotation.RotateHeld(false, true, 1.13, ref nextRepeat) &&
            !PlacementRotation.RotateHeld(false, false, 1.14, ref nextRepeat) && nextRepeat == 0,
            "placement key press and held repeat");
        var setup = new Takeoff(0);
        setup.Place();
        Check(setup.Stage == Stage.Preview && !setup.Launch(), "empty click and premature launch ignored");
        var point = Takeoff.Pick(new Vector3(1, 100, 0), Vector3.Normalize(new Vector3(0,-1,1)),
            (x,z) => 10 + .5f*z);
        Check(point.HasValue && Vector3.Distance(point.Value, new Vector3(1,40,60)) < .01f &&
            !Takeoff.Pick(Vector3.UnitY, Vector3.UnitZ, Flat).HasValue, "terrain ray and sky miss");
        setup.Move(point, .3f);
        setup.Place();
        setup.Move(null, 1);
        Check(setup.Point == point && setup.Heading == .3f, "placed location and heading stay locked");
        setup.Reposition();
        setup.Move(new Vector3(5,10,20), PI/2 - .3f);
        setup.Place();
        Check(setup.Launch() && !setup.Launch() && setup.Stage == Stage.Flying &&
            setup.Session.Plane.Position == new Vector3(5,10 + FlightModel.WheelHeight,20) &&
            setup.Session.Plane.Forward.X > .999f, "reposition and launch once on selected heading");
    }

    private static void ThrottleControls()
    {
        var pilot = new Controls();
        for (int i = 0; i < 240; i++) pilot.Tick(1);
        Check(pilot.Throttle == 1.10f, "holding W reaches 110 percent maximum");
        pilot.Tick(0);
        Check(pilot.Throttle > 1f && pilot.Throttle < 1.10f, "W release gradually reduces boost");
        for (int i = 0; i < 120; i++) pilot.Tick(0);
        Check(pilot.Throttle == 1f, "boost recovers to exactly 100 percent");
        pilot.Tick(0);
        Check(pilot.Throttle == 1f, "normal power remains set after W release");
        pilot.Tick(-1);
        float reduced = pilot.Throttle;
        pilot.Tick(0);
        Check(reduced < 1f && pilot.Throttle == reduced, "S lowers power and neutral retains cruise setting");
        for (int i = 0; i < 240; i++) pilot.Tick(1);
        pilot.Sample(new PilotInput { Look = true });
        pilot.Tick(0);
        Check(pilot.Throttle > 1f && pilot.Throttle < 1.10f, "boost recovers when looking without W");
    }

    private static void AudioMix()
    {
        var idle = FlightAudioMix.Resolve(0, 0, true, true);
        Check(idle.Low == 1 && idle.Mid == 0 && idle.High == 0 && idle.Roll == 0,
            "audio idle only; stationary wheels silent");
        var mid = FlightAudioMix.Resolve(.55f, 12, true, true);
        Check(mid.Mid > .99f && mid.Roll > 0, "audio mid power and rolling");
        var full = FlightAudioMix.Resolve(1.10f, 45, false, true);
        Check(full.High == 1 && full.Low == 0 && full.Mid == 0 && full.Roll == 0,
            "audio high power; no ground roll airborne");
        bool bounded = true;
        for (int i = 0; i <= 110; i++)
        {
            var m = FlightAudioMix.Resolve(i / 100f, 30, true, true);
            bounded &= m.Low >= 0 && m.Mid >= 0 && m.High >= 0 &&
                Abs(m.Low + m.Mid + m.High - 1) < .0001f;
        }
        Check(bounded, "audio crossfade weights sum to one");
        Check(FlightAudioMix.Resolve(.3f, 30, true, false).Roll == 0,
            "audio ground roll requires deployed gear");
        Check(FlightAudioMix.Touchdown(false, true, true, false) &&
            !FlightAudioMix.Touchdown(true, true, true, false) &&
            !FlightAudioMix.Touchdown(false, true, false, false) &&
            !FlightAudioMix.Touchdown(false, true, true, true),
            "audio touchdown occurs once on a successful contact");
        float followed = FlightAudioMix.Follow(0, 1, .1f);
        Check(followed > 0 && followed < 1 && FlightAudioMix.Follow(0, 1, 0) == 0,
            "audio gain rises smoothly");
    }

    private static void ControlsAndCamera()
    {
        var session = new FlightSession(Vector3.Zero, 0);
        var pilot = session.Pilot;
        Check(pilot.ThirdPerson && pilot.GearDown && !pilot.Flaps && pilot.Throttle == 0,
            "third person, wheels down, flaps up, power idle");
        var toggle = new PilotInput { ToggleGear = true, ToggleFlaps = true, ChangeView = true };
        session.Advance(.1f, toggle, Flat);
        Check(!pilot.ThirdPerson && !pilot.GearDown && pilot.Flaps, "F/L/P once across 12 substeps");
        session.Advance(.1f, toggle, Flat);
        Check(pilot.ThirdPerson && pilot.GearDown && !pilot.Flaps, "F/L/P reversible");
        session.Advance(.01f, new PilotInput { Mouse = new Vector2(.8f,.4f) }, Flat);
        Check(pilot.Aim.X > 0 && pilot.Aim.Y > 0 && pilot.Aim.Length() <= 1, "bounded mouse direction");
        var held = pilot.Aim;
        for (int i = 0; i < 50; i++) session.Advance(.1f, default, Flat);
        Check(Vector2.Distance(held, pilot.Aim) < .0001f, "stationary nose keeps mouse destination for five seconds");
        for (int i = 0; i < 30; i++) session.Advance(.1f, new PilotInput { Power = 1 }, Flat);
        Check(pilot.Aim.Length() > .5f && pilot.Throttle == 1.10f, "pending turn persists during acceleration at 110% WEP");
        session.Advance(.1f, new PilotInput {
            Look = true, Mouse = new Vector2(.2f,.1f), Power = -1, Yaw = 1, Pitch = -1,
            Roll = 1, Fire = true, ToggleGear = true, ToggleFlaps = true, ChangeView = true
        }, Flat);
        Check(pilot.LookAngles.Length() > .5f && pilot.Aim == Vector2.Zero && pilot.Throttle < 1.1f && pilot.Throttle > 1f &&
            !pilot.GearDown && pilot.Flaps && !pilot.ThirdPerson && session.Bursts == 0 &&
            pilot.Yaw == 1 && pilot.Roll == 1 && pilot.Pitch == -1, "free look ignores mouse steering and permits manual axes and other controls");
        session.Advance(.02f, new PilotInput { Mouse = Vector2.One, ToggleGear = true, ToggleFlaps = true, ChangeView = true }, Flat);
        Check(pilot.LookAngles == Vector2.Zero && pilot.Aim == Vector2.Zero, "no release jump");
        for (int i = 0; i < 60; i++) session.Advance(.1f, new PilotInput { Power = -1 }, Flat);
        Check(pilot.Throttle == 0 && pilot.Brake && session.Plane.Speed == 0, "S idle and braking without reverse");
        session.Advance(.1f, new PilotInput { Fire = true }, Flat);
        Check(session.Bursts == 1 && session.Tracers.Count(x => x.Life > 0) == 2, "paired wing tracers");
        for (int i = 0; i < 14; i++) session.Advance(.1f, default, Flat);
        Check(session.Tracers.All(x => x.Life <= 0), "projectile cleanup");
        var fast = new FlightSession(Vector3.Zero, 0);
        fast.Advance(.003f, new PilotInput { Fire = true }, Flat);
        fast.Advance(.006f, default, Flat);
        Check(fast.Bursts == 1, "short click between fixed steps");
    }

    private static void MouseGuidance()
    {
        foreach (int sign in new[] { -1, 1 })
        {
            // Cross the +/- pi seam. Issue a single diagonal command, then release.
            float start = sign * (PI - .08f);
            var plane = new FlightModel(Vector3.Zero, start, 90, 1800);
            var controls = new Controls();
            controls.Sample(new PilotInput { Mouse = new Vector2(sign * .28f, .13f), ToggleGear = true });
            var target = Vector3.Transform(Vector3.Normalize(new Vector3(sign * .42f, .195f, 1)),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, start));
            for (int i = 0; i < 1500; i++)
            {
                if (i > 0) controls.Sample(default);
                controls.Tick(1);
                plane.Step(controls, Flat);
                if (i == 119)
                    Check(sign * plane.Bank > 25 * PI / 180 && controls.Aim.Length() > .25f &&
                        sign * controls.Target.Turn > .1f, "bank into held target across heading seam " + sign);
            }
            Check(Vector3.Distance(plane.Forward, target) < .01f && controls.Aim.Length() < .02f &&
                Abs(plane.Bank) < .03f, "capture elevation and heading and level wings " + sign);
            controls.Sample(new PilotInput { Yaw = sign, Pitch = -1 });
            for (int i = 0; i < 40; i++) plane.Step(controls, Flat);
            Check(controls.Aim.Length() < .001f, "manual pitch and yaw rebase the previous destination " + sign);
        }

        // A tiny mouse correction must not swing the aircraft almost sideways.
        foreach (int sign in new[] { -1, 1 })
        {
            var fine = new FlightModel(Vector3.Zero, 0, 110, 1800);
            var fineControls = new Controls();
            fineControls.Sample(new PilotInput { Mouse = new Vector2(sign * .035f, 0), ToggleGear = true });
            float peakBank = 0;
            for (int i = 0; i < 1200; i++)
            {
                if (i > 0) fineControls.Sample(default);
                fineControls.Tick(1);
                fine.Step(fineControls, Flat);
                peakBank = Max(peakBank, Abs(fine.Bank));
            }
            Check(peakBank < 14 * PI / 180 && Abs(fine.Bank) < .03f &&
                fineControls.Aim.Length() < .02f, "small mouse correction stays shallow and settles " + sign);

            var reverse = new FlightModel(Vector3.Zero, 0, 90, 1800);
            var reverseControls = new Controls();
            reverseControls.Sample(new PilotInput { Mouse = new Vector2(sign * .6f, 0), ToggleGear = true });
            for (int i = 0; i < 120; i++)
            {
                if (i > 0) reverseControls.Sample(default);
                reverseControls.Tick(1);
                reverse.Step(reverseControls, Flat);
            }
            Check(sign * reverse.Bank > 30 * PI / 180, "large mouse turn still banks " + sign);
            float before = sign * reverseControls.Aim.X;
            reverseControls.Sample(new PilotInput { Mouse = new Vector2(-sign * .5f, 0) });
            reverseControls.Target.Track(reverse, false, false);
            Check(sign * reverseControls.Aim.X < before - .2f, "mouse marker changes immediately while banked " + sign);
            float bankBefore = sign * reverse.Bank;
            for (int i = 0; i < 120; i++)
            {
                reverseControls.Sample(default);
                reverseControls.Tick(1);
                reverse.Step(reverseControls, Flat);
            }
            Check(sign * reverse.Bank < bankBefore - 20 * PI / 180, "existing bank responds to new mouse target " + sign);
        }

        // A clipped HUD marker must respond immediately to an inward mouse movement.
        var markerPlane = new FlightModel(Vector3.Zero, 0, 90, 800);
        var markerControls = new Controls();
        markerControls.Sample(new PilotInput { Mouse = new Vector2(.8f, 0) });
        markerControls.Target.Track(markerPlane, false, false);
        float edge = markerControls.Aim.X;
        markerControls.Sample(new PilotInput { Mouse = new Vector2(-.05f, 0) });
        markerControls.Target.Track(markerPlane, false, false);
        Check(edge > .99f && markerControls.Aim.X < edge - .05f, "retarget clipped destination immediately");

        var slow = Fly(new PilotInput { Mouse = new Vector2(.4f, 0) }, 100, speed: 39);
        Check(Abs(slow.Bank) < .5f, "bank limited near stall");
        var taxi = new FlightSession(Vector3.Zero, 0);
        taxi.Advance(.003f, new PilotInput { Mouse = new Vector2(.12f, 0) }, Flat);
        for (int i = 0; i < 60; i++) taxi.Advance(.1f, new PilotInput { Power = 1 }, Flat);
        Check(Abs(Atan2(taxi.Plane.Forward.X, taxi.Plane.Forward.Z) - Atan(.18f)) < .002f &&
            taxi.Pilot.Aim.Length() < .005f, "mouse between physics ticks steers taxi to requested heading");
    }

    private static void Aerodynamics()
    {
        Check(Abs(FlightModel.Density(0) - 1.225f) < .001f &&
            Abs(FlightModel.Density(5000) - .736f) < .002f, "ISA at sea level and 5 km");
        float drag = Fly(default, 1).Drag;
        Check(Abs(Fly(default, 1, speed: 150).Drag / drag - 4) < .01f &&
            Fly(default, 1, height: 5000).Drag < drag, "quadratic drag and lower drag at altitude");
        Check(Fly(new PilotInput { ToggleGear = true }, 1).Drag < drag &&
            Fly(new PilotInput { ToggleFlaps = true }, 1).Drag > drag &&
            Fly(new PilotInput { ToggleFlaps = true }, 1).Lift > Fly(default, 1).Lift, "gear and flap forces");
        var slow = Fly(default, 50, speed: 20);
        Check(slow.Stalled && slow.Velocity.Y < 0, "underspeed loses altitude");
        foreach (int sign in new[] { -1, 1 })
        {
            Check(sign * Fly(new PilotInput { Roll = sign }, 45).Bank > .3f, "roll " + sign);
            Check(sign * Fly(new PilotInput { Yaw = sign }, 45).Forward.X > .04f, "yaw " + sign);
            Check(sign * Fly(new PilotInput { Pitch = sign }, 45).Forward.Y > .04f, "pitch " + sign);
            var turn = Fly(new PilotInput { Mouse = new Vector2(sign * .25f, 0) }, 140);
            Check(sign * turn.Velocity.X > 1 && sign * turn.Forward.X > 0, "mouse bank turns path " + sign);
            var pitch = Fly(new PilotInput { Mouse = new Vector2(0, sign * .25f) }, 65);
            Check(sign * pitch.Forward.Y > .02f, "mouse pitch " + sign);
        }
        var landing = Fly(default, 180, height: .25f, speed: 42);
        Check(landing.Grounded && !landing.Crashed, "soft touchdown with wheels down");
        var impact = Fly(new PilotInput { ToggleGear = true }, 240, height: 1, speed: 10);
        Check(impact.Crashed && impact.Speed == 0, "gear-up ground contact ends flight");
    }

    private static float Liftoff(float altitude, bool flaps)
    {
        var session = new FlightSession(new Vector3(0,altitude,0), 0);
        var p = session.Plane;
        for (int i = 0; i < 3600 && p.Grounded; i++)
            session.Advance(FlightModel.StepSeconds, new PilotInput {
                Power = 1, Pitch = 1, ToggleFlaps = i == 0 && flaps
            }, (x,z) => altitude);
        float speed = p.Speed;
        Check(!p.Grounded && speed >= FlightModel.StallSpeed(altitude, flaps) && p.Position.Z < 450,
            $"liftoff at {altitude} m, flaps={flaps}: {speed*3.6f:F1} km/h after {p.Position.Z:F1} m");
        for (int i = 0; i < 40; i++)
            session.Advance(.1f, new PilotInput { Power = 1, Pitch = 1 }, (x,z) => altitude);
        Check(!p.Crashed && p.Position.Y > altitude + 4, "sustained climb");
        return speed;
    }

    private static FlightSession Replay(int fps)
    {
        var s = new FlightSession(Vector3.Zero, .18f);
        for (int i = 0; i < 38 * fps; i++)
        {
            s.Advance(1f/fps, new PilotInput {
                Power = 1, Pitch = i < 18*fps ? 1 : 0, ToggleGear = i == 19*fps,
                Roll = i >= 24*fps && i < 25*fps ? .45f : 0, Fire = i >= 31*fps,
                Mouse = i == 28*fps ? new Vector2(.22f, .04f) : default
            }, Flat);
        }
        return s;
    }

    private static void CheckAircraft()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("RunwaySkylines.Spitfire");
        using var reader = new System.IO.BinaryReader(stream);
        Check(reader.ReadUInt32() == 0x314D5352, "aircraft resource header");
        var texture = reader.ReadBytes(reader.ReadInt32());
        Check(texture[0] == 137 && texture[1] == 80 && texture[2] == 78 && texture[3] == 71, "embedded PNG");
        Vector3 ReadVector() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        int triangles = 0;
        for (int i = 0; i < 4; i++)
        {
            var pivot = ReadVector();
            int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
            triangles += indices / 3;
            for (int j = 0; j < vertices; j++)
            {
                var point = pivot + ReadVector();
                lo = Vector3.Min(lo, point);
                hi = Vector3.Max(hi, point);
                ReadVector();
                reader.ReadSingle();
                reader.ReadSingle();
            }
            for (int j = 0; j < indices; j++)
                if (reader.ReadUInt16() >= vertices) throw new Exception("invalid mesh index");
        }
        Check(stream.Position == stream.Length && triangles == 1788 &&
            Abs(hi.Z - 2.6f) < .01f && Abs(hi.X - lo.X - 11.23f) < .01f && Abs(hi.Z - lo.Z - 9.12f) < .01f,
            "airframe, propeller and gear dimensions, indices and nose alignment");
    }

    private static void CheckPlayerAircraft()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("RunwaySkylines.SpitfireHigh");
        using var data = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new BinaryReader(data);
        Check(reader.ReadUInt32() == 0x344D5352, "player aircraft RSM4");
        void CheckPng(int width, int height, byte colorType)
        {
            byte[] png = reader.ReadBytes(reader.ReadInt32());
            Check(BinaryPrimitives.ReadUInt32BigEndian(png) == 0x89504e47 &&
                BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == width &&
                BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == height &&
                png[24] == 8 && png[25] == colorType, $"player texture {width}x{height}, PNG type {colorType}");
        }
        CheckPng(4096, 3072, 2);
        CheckPng(2048, 1536, 6);
        int triangles = 0;
        int[] expected = { 109888, 5004, 2984, 2984, 1927, 14676, 14676, 6836, 4920,
            3444, 3800, 618, 622, 16, 16, 16, 16, 16 };
        for (int part = 0; part < expected.Length; part++)
        {
            var pivot = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
            triangles += indices / 3;
            bool valid = vertices > 0 && indices == expected[part] * 3;
            for (int j = 0; j < vertices; j++)
            {
                var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                reader.ReadBytes(12);
                var uv = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                if (part == 5 || part == 6) valid &= Abs(point.Y) <= .318f && Abs(point.Z) <= .318f;
                if (part == 7) valid &= Abs(point.Y) <= .143f && Abs(point.Z) <= .143f;
                if (part >= 9 && part <= 12) valid &= point.Z <= .0001f;
                point += pivot;
                if (part == 2 || part == 3 || part == 5 || part == 6)
                    valid &= Abs(point.X) > .4f && Abs(point.X) < 1f && Abs(point.Z) < 1f && point.Y < -.3f;
                // Acrylic occupies a single plain material swatch, separate from the frame.
                bool acrylic = uv == new Vector2(.765625f, .3125f);
                valid &= acrylic == (part == 4);
                if (acrylic) valid &= Abs(point.X) < .36f && point.Y > .20f && point.Z < -.56f && point.Z >= -2.01f;
            }
            for (int j = 0; j < indices; j++) valid &= reader.ReadUInt32() < vertices;
            Check(valid, $"player mesh {part} indices, gear placement and glazing separation");
        }
        Check(triangles == 172459 && data.ReadByte() == -1, "complete player geometry with gear and canopy");
    }

    private static void CheckWingVisuals()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("RunwaySkylines.SpitfireHigh");
        using var data = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new BinaryReader(data);
        Check(reader.ReadUInt32() == 0x344D5352, "wing extraction operates on approved RSM4");
        reader.ReadBytes(reader.ReadInt32()); reader.ReadBytes(reader.ReadInt32());
        Vector3 ReadVector() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        ReadVector(); // body local origin
        var vertices = new WingVisual.Vertex[reader.ReadInt32()];
        var indices = new int[reader.ReadInt32()];
        for (int i=0; i<vertices.Length; ++i)
            vertices[i] = new WingVisual.Vertex(ReadVector(), ReadVector(),
                new Vector2(reader.ReadSingle(), reader.ReadSingle()));
        for (int i=0; i<indices.Length; ++i) indices[i]=reader.ReadInt32();
        var parts = WingVisual.Split(vertices,indices);
        double Area(System.Collections.Generic.IReadOnlyList<WingVisual.Vertex> v,
            System.Collections.Generic.IReadOnlyList<int> ix)
        {
            double area=0;
            for(int k=0;k<ix.Count;k+=3)
                area+=Vector3.Cross(v[ix[k+1]].Position-v[ix[k]].Position,
                    v[ix[k+2]].Position-v[ix[k]].Position).Length()*.5;
            return area;
        }
        var left=parts.Positive; var right=parts.Negative;
        double original=Area(vertices,indices);
        double combined=Area(parts.Body.Vertices,parts.Body.Indices)+
            Area(left.Vertices,left.Indices)+Area(right.Vertices,right.Indices);
        Check(Abs((float)(original-combined)) < .001f,
            "wing panel partition preserves neutral skin area without overlay");
        Check(left.Indices.Count>1000 && right.Indices.Count>1000 &&
              Abs((float)(Area(left.Vertices,left.Indices)-Area(right.Vertices,right.Indices))) < .001f,
            "left/right movable skin panels symmetric");
        Check(left.Vertices.All(v => v.Position.X>=WingVisual.Inner-.0001f && v.Position.X<=WingVisual.Outer+.0001f) &&
              right.Vertices.All(v => -v.Position.X>=WingVisual.Inner-.0001f && -v.Position.X<=WingVisual.Outer+.0001f) &&
              left.Vertices.All(v => v.UV.X<.25f && v.UV.Y>0 && v.UV.Y<2f/3) &&
              right.Vertices.All(v => v.UV.X>.25f && v.UV.X<.5f && v.UV.Y>0 && v.UV.Y<2f/3),
            "wing extraction retains only original painted wing skin and UVs");
        Check(left.Vertices.Any(v => v.Normal.Y>.3f) && left.Vertices.Any(v => v.Normal.Y<-.3f) &&
              right.Vertices.Any(v => v.Normal.Y>.3f) && right.Vertices.Any(v => v.Normal.Y<-.3f),
            "both surfaces of each main wing panel move together");
        var a=left.Vertices.OrderBy(v=>v.Position.Z).First().Position;
        var b=new Vector3(-a.X,a.Y,a.Z);
        Vector3 Move(Vector3 p,int side,float degrees)
        {
            Vector3 pivot=WingVisual.Hinge(side);
            return pivot+Vector3.Transform(p-pivot,Quaternion.CreateFromAxisAngle(WingVisual.Axis(side),degrees*PI/180));
        }
        Check(Vector3.Distance(Move(a,1,0),a)<.000001f && Vector3.Distance(Move(b,-1,0),b)<.000001f &&
            Move(a,1,22).Y>a.Y+.05f && Move(b,-1,22).Y<b.Y-.05f,
            "visual hinges preserve neutral pose and deflect opposed");
        Check(Fly(new PilotInput{Roll=1},12).Motion.Aileron>5 &&
            Fly(new PilotInput{Roll=-1},12).Motion.Aileron<-5,
            "existing fictional game roll animates ailerons in both directions");
        Console.WriteLine($"Wing visual geometry: {left.Indices.Count/3}/{right.Indices.Count/3} panel triangles, neutral area delta {combined-original:F6}.");
    }

    private static void ArcadeTurnBoost()
    {
        // Isolate the fictional game's optional presentation tuning from bank/steering.
        var current = new Vector3(0, 1, 60);
        var next = new Vector3(1, 1.2f, 59);
        float angle = Atan2(next.X, next.Z);
        Check(FlightModel.LargeTurnVelocity(current, next, 10 * PI / 180) == next,
            "gentle game turn is unchanged");
        Check(FlightModel.LargeTurnVelocity(current, next, -60 * PI / 180) == next,
            "turn in opposite direction is unchanged");
        var boosted = FlightModel.LargeTurnVelocity(current, next, 60 * PI / 180);
        Check(Abs(Atan2(boosted.X, boosted.Z) / angle - 1.2f) < .0001f &&
            Abs(boosted.Length() - next.Length()) < .001f && boosted.Y == next.Y,
            "large game turn amplifies horizontal track rotation by 20 percent only");
        var left = FlightModel.LargeTurnVelocity(current, new Vector3(-1,1.2f,59), -60 * PI / 180);
        Check(Abs(left.X + boosted.X) < .001f && Abs(left.Z - boosted.Z) < .001f,
            "arcade turn assist is symmetric");
        var mid = FlightModel.LargeTurnVelocity(current, next, 35 * PI / 180);
        Check(Atan2(mid.X, mid.Z) > angle && Atan2(mid.X, mid.Z) < Atan2(boosted.X, boosted.Z),
            "smooth increase for intermediate game bank");
    }

    private static void CalloutTests()
    {
        // Test presentation decisions with abstract fictional game telemetry, not real flight data.
        FlightCue Tick(FlightCallouts c, float feet, float down = 2.5f, bool gear = true,
            bool ground = false, bool stall = false, bool terrain = false, float bank = 0)
            => c.Evaluate(feet * .3048f, 45, -down, bank, gear, ground, stall, terrain, .05f);
        void Warm(FlightCallouts c, float feet, float down = 2.5f, bool gear = true, float bank = 0)
        { for (int i = 0; i < 10; i++) Tick(c, feet, down, gear, bank: bank); }
        var c = new FlightCallouts();
        Warm(c, 65);
        var expected = new[] { FlightCue.Alt50, FlightCue.Alt40, FlightCue.Alt30, FlightCue.Alt20, FlightCue.Alt10 };
        for (int i = 0; i < expected.Length; i++)
        {
            float n = 50 - i * 10;
            Check(Tick(c, n - .1f) == expected[i] && Tick(c, n - .2f) == FlightCue.None,
                $"gear-down stable descent crosses {n} feet once");
        }
        Check(Tick(c, 15, down: -1) == FlightCue.None && Tick(c, 9) == FlightCue.None,
            "no repeated altitude cue from threshold oscillation");
        Tick(c, 0, ground: true);
        Warm(c, 30);
        Check(Tick(c, 20) == FlightCue.None, "low initial liftoff is not an armed landing");
        Warm(c, 65, gear: false);
        Check(Tick(c, 49, gear: false) == FlightCue.None, "gear-up flyby has no callout");
        Warm(c, 65, down: -2);
        Check(Tick(c, 49, down: -2) == FlightCue.None, "climb has no callout");
        Warm(c, 65, bank: 30);
        Check(Tick(c, 49, bank: 30) == FlightCue.None, "steep bank is not a stable approach");
        Warm(c, 65);
        Check(Tick(c, 48, down: 4.4f) == FlightCue.None, "sudden descent angle change resets approach stability");
        Warm(c, 65);
        Check(Tick(c, 28) == FlightCue.Alt30 && Tick(c, 27) == FlightCue.None,
            "multiple crossed thresholds play the latest only");
        Warm(c, 65);
        Check(Tick(c, 49) == FlightCue.Alt50, "go-around above arm height re-enables callouts");

        c = new FlightCallouts();
        Warm(c, 100);
        Check(Tick(c, 50, down: 12) == FlightCue.None, "momentary hazard does not chatter");
        FlightCue warning = FlightCue.None;
        for (int i = 0; i < 8; i++) { var k = Tick(c, 45, down: 12); if (k != FlightCue.None) warning = k; }
        Check(warning == FlightCue.SinkRate && c.WarningActive, "sustained steep game descent announces sink rate first");
        bool pull = false;
        for (int i = 0; i < 36; i++) pull |= Tick(c, 45, down: 12) == FlightCue.PullUp;
        Check(pull, "persistent sink rate escalates to pull up");
        Tick(c, 45, down: 2);
        Check(!c.WarningActive, "warning clears when game descent recovers");

        c = new FlightCallouts();
        for (int i = 0; i < 4; i++) warning = Tick(c, 200, terrain: true);
        Check(warning == FlightCue.Terrain && c.WarningActive, "rising terrain warning starts with terrain");
        pull = false;
        for (int i = 0; i < 36; i++) pull |= Tick(c, 200, terrain: true) == FlightCue.PullUp;
        Check(pull, "persistent terrain warning escalates");
        Tick(c, 200); Check(!c.WarningActive, "terrain warning clears on recovery");

        c = new FlightCallouts();
        warning = FlightCue.None;
        for (int i = 0; i < 16; i++) { var k = Tick(c, 500, stall: true); if (k != FlightCue.None) warning = k; }
        Check(warning == FlightCue.Stall && c.WarningActive, "sustained game stall announces stall");
        Tick(c, 0, ground: true, stall: true, terrain: true);
        Check(!c.WarningActive, "grounded game aircraft suppresses all warnings");

        var pos = new Vector3(0, 12, 0);
        Check(!FlightCallouts.RisingTerrainRisk(pos, new Vector3(0,-4,45), 0, Flat),
            "normal flat-ground descent is not terrain hazard");
        Check(FlightCallouts.RisingTerrainRisk(pos, new Vector3(0,0,45), 0, (x,z) => z > 45 ? 20 : 0),
            "rising simulated terrain enters travel path");
        Check(!FlightCallouts.RisingTerrainRisk(pos, new Vector3(0,15,45), 0, (x,z) => z > 45 ? 20 : 0),
            "climbing away from rising simulated terrain avoids warning");
    }

    private static void BridgeSurfaces()
    {
        const float deck = 18f;
        var surfaces = new LandingSurfaces();
        void AddDeck(float y, float start, float end, float endHeight) =>
            surfaces.AddStrip(new Vector3(-10, y, start), new Vector3(10, y, start),
                new Vector3(-10, endHeight, end), new Vector3(10, endHeight, end));
        AddDeck(deck, 0, 600, deck);
        AddDeck(35, 100, 150, 35);
        Check(surfaces.HeightBelow(0, 120, 50, Flat) == 35 &&
            surfaces.HeightBelow(0, 120, 25, Flat) == deck &&
            surfaces.HeightBelow(0, 120, 9, Flat) == 0,
            "stacked road supports choose only the highest deck underneath");
        Check(surfaces.HeightBelow(12, 120, 50, Flat) == 0, "no support beyond deck edge");
        var origin = new Vector3(0, 45, 70);
        var direction = Vector3.Normalize(new Vector3(0, -1, 1));
        var ground = Takeoff.Pick(origin, direction, Flat);
        var hit = surfaces.Pick(origin, direction, ground, Flat);
        Check(hit.HasValue && Abs(hit.Value.Y - deck) < .001f && hit.Value.Z < ground.Value.Z,
            "oblique placement selects visible deck before terrain hit");
        origin = new Vector3(0, 45, 125);
        hit = surfaces.Pick(origin, -Vector3.UnitY, Takeoff.Pick(origin, -Vector3.UnitY, Flat), Flat);
        Check(hit.HasValue && hit.Value.Y == 35, "placement selects upper deck when roads overlap");

        var groundTaxi = new FlightModel(new Vector3(0, 0, 20), 0, 12);
        var pilot = new Controls();
        for (int i = 0; i < 30; i++) groundTaxi.Step(pilot, Flat, surfaces);
        Check(groundTaxi.Grounded && !groundTaxi.Crashed &&
            Abs(groundTaxi.Position.Y - FlightModel.WheelHeight) < .001f,
            "ground motion under bridge does not teleport to upper deck");

        var aircraft = new FlightSession(new Vector3(0, deck, 0), 0);
        for (int i = 0; i < 3600 && aircraft.Plane.Grounded && !aircraft.Plane.Crashed; i++)
            aircraft.Advance(FlightModel.StepSeconds, new PilotInput { Power = 1, Pitch = 1 }, Flat, surfaces);
        Check(!aircraft.Plane.Grounded && !aircraft.Plane.Crashed &&
            aircraft.Plane.Position.Y >= deck + FlightModel.WheelHeight && aircraft.Plane.Position.Z < 450,
            "bridge takeoff uses supported deck height");

        var landing = new FlightModel(new Vector3(0, deck, 10), 0, 42, .25f);
        for (int i = 0; i < 180; i++) landing.Step(pilot, Flat, surfaces);
        Check(landing.Grounded && !landing.Crashed &&
            Abs(landing.Position.Y - deck - FlightModel.WheelHeight) < .001f,
            "descending aircraft lands on elevated deck, not ground below");

        var end = new FlightModel(new Vector3(0, deck, 599.95f), 0, 12);
        for (int i = 0; i < 10; i++) end.Step(pilot, Flat, surfaces);
        Check(!end.Grounded && !end.Crashed && end.Position.Y > deck,
            "rolling off deck releases contact instead of snapping to terrain");

        surfaces.Clear();
        AddDeck(10, 0, 100, 20);
        Check(Abs(surfaces.HeightBelow(0, 40, 30, Flat) - 14f) < .001f,
            "sloping deck interpolates its actual height");

        surfaces.Clear();
        // The game network car lane is an independent 3D ribbon over terrain.
        // Ascending approach, flat deck, and descending approach.
        surfaces.AddRoadLane(new Vector3(0,0,0), new Vector3(0,20,30),
            new Vector3(0,40,60), new Vector3(0,60,90), 6f);
        surfaces.AddRoadLane(new Vector3(0,60,90), new Vector3(0,60,110),
            new Vector3(0,60,130), new Vector3(0,60,150), 6f);
        surfaces.AddRoadLane(new Vector3(0,60,150), new Vector3(0,40,180),
            new Vector3(0,20,210), new Vector3(0,0,240), 6f);
        Check(Abs(surfaces.HeightBelow(0,45,100,Flat) - 30f) < .002f,
            "live lane ribbon captures raised ramp instead of terrain");
        Check(surfaces.HeightBelow(3.2f,45,100,Flat) == 0f,
            "lane ribbon does not support outside measured width");
        float follow = surfaces.FollowGround(new Vector3(0,30,45),0,45.35f,Flat,
            out bool wasDeck,out bool connected);
        Check(wasDeck && connected && Abs(follow - (45.35f*2/3)) < .002f,
            "uphill contact follows slope exceeding former tolerance");
        follow = surfaces.FollowGround(new Vector3(0,30,195),0,195.35f,Flat,
            out wasDeck,out connected);
        Check(wasDeck && connected && follow < 30 && follow > 29.7f,
            "downhill contact follows slope without falling through deck");
        follow = surfaces.FollowGround(new Vector3(0,0,45),0,45.35f,Flat,
            out wasDeck,out connected);
        Check(!wasDeck && !connected && follow == 0,
            "underpass never climbs unrelated elevated lane");
        var uphill = new FlightModel(Vector3.Zero,0,35);
        for (int i=0;i<200;i++) uphill.Step(pilot, Flat, surfaces);
        Check(uphill.Grounded && !uphill.Crashed && uphill.Position.Y > 10f &&
            Abs(uphill.Position.Y-FlightModel.WheelHeight-uphill.Position.Z*2/3) < .01f,
            "ground rolling remains attached to artificial uphill ramp");
        var downhill = new FlightModel(new Vector3(0,60,150),0,35);
        for (int i=0;i<200;i++) downhill.Step(pilot, Flat, surfaces);
        Check(downhill.Grounded && !downhill.Crashed && downhill.Position.Y < 50f &&
            Abs(downhill.Position.Y-FlightModel.WheelHeight-(240f-downhill.Position.Z)*2/3) < .01f,
            "ground rolling follows descending raised ramp");

        // A tiny height tolerance at an edge seam must not allow snapping to
        // an upper road, even when the ribbons have identical XZ coverage.
        surfaces.AddRoadLane(new Vector3(0,90,90),new Vector3(0,90,110),
            new Vector3(0,90,130),new Vector3(0,90,150),6f);
        follow=surfaces.FollowGround(new Vector3(0,60,110),0,110.5f,Flat,out wasDeck,out connected);
        Check(wasDeck && connected && Abs(follow - 60f) < .002f,
            "stacked road contact stays on same vertical layer");
    }

    private static void FocusLookChecks()
    {
        var look = new FocusLookInput();
        Check(!look.Sample(true, true) && !look.Sample(true, false),
            "initial stale held C cannot suppress flight controls");
        Check(!look.Sample(false, false) && look.Sample(true, true) && look.Sample(true, false),
            "fresh press after release enters look and hold keeps it");
        look.Reset();
        Check(!look.Sample(true, true) && !look.Sample(true, false),
            "focus interruption clears looking even with a stale held C");
        Check(!look.Sample(false, false) && !look.Sample(true, false),
            "resume requires a fresh look press, not delayed held state");
        Check(!look.Sample(false, false) && look.Sample(true, true) && !look.Sample(false, false),
            "fresh C after focus recovery can look and release normally");
        var pilot = new Controls();
        var plane = new FlightModel(Vector3.Zero, 0);
        pilot.Sample(new PilotInput { Mouse = new Vector2(.2f, .1f), Aspect = 1 });
        pilot.Target.Track(plane, false, false);
        Check(pilot.Aim.Length() > 0, "mouse steers before C");
        pilot.Sample(new PilotInput { Look = look.Sample(true, true), Mouse = Vector2.One,
            Pitch = 1, Yaw = -1, Roll = 1, ToggleGear = true, ToggleFlaps = true, ChangeView = true });
        Check(pilot.Looking && pilot.LookAngles.Length() > 0 && pilot.Aim == Vector2.Zero &&
            pilot.Pitch == 1 && pilot.Yaw == -1 && pilot.Roll == 1, "C look drops pending mouse target while keeping manual axes");
        Check(!pilot.GearDown && pilot.Flaps && !pilot.ThirdPerson, "C permits gear/flaps/view");
        for (int i = 0; i < 240; i++) pilot.Tick(1);
        Check(pilot.Throttle == 1.10f, "C permits power increase and boost");
        pilot.Tick(0);
        Check(pilot.Throttle < 1.10f && pilot.Throttle > 1f, "C permits boost recovery");
        for (int i = 0; i < 240; i++) pilot.Tick(-1);
        Check(pilot.Throttle == 0 && pilot.Brake, "C permits power decrease and ground brake");
        pilot.Sample(new PilotInput { Look = look.Sample(false, false), Mouse = Vector2.One,
            Pitch = -1, Yaw = 1, Roll = -1 });
        Check(!pilot.Looking && pilot.LookAngles == Vector2.Zero && pilot.Aim == Vector2.Zero &&
            pilot.Pitch == -1 && pilot.Yaw == 1 && pilot.Roll == -1,
            "C release drops mouse delta and preserves manual axes without a steering jump");
        pilot.Sample(new PilotInput { Mouse = new Vector2(.1f, 0), Aspect = 1 });
        pilot.Target.Track(plane, false, false);
        Check(pilot.Aim.X > 0, "mouse steering resumes on frame after C release");
        pilot.Sample(new PilotInput { Look = look.Sample(true, true) });
        Check(pilot.Looking, "look starts before focus interruption");
        look.Reset();
        pilot.Sample(new PilotInput { Look = look.Sample(true, false), Pitch = 1, Yaw = -1, Power = 1 });
        pilot.Tick(1);
        Check(!pilot.Looking && pilot.Pitch == 1 && pilot.Yaw == -1 && pilot.Throttle > 0,
            "keyboard controls resume even while the previous look button state stays held");
    }

    private static void ManualAxesInLook()
    {
        // C's mouse motion should affect only the view. The aircraft follows
        // the same manually commanded flight path as without free-look.
        foreach (int sign in new[] { -1, 1 })
        foreach (var axis in new[] { "pitch", "yaw", "roll" })
        {
            var manual = new PilotInput {
                Pitch = axis == "pitch" ? sign : 0,
                Yaw = axis == "yaw" ? sign : 0,
                Roll = axis == "roll" ? sign : 0,
            };
            var regular = Fly(manual, 60);
            var neutral = Fly(default, 60);
            manual.Look = true;
            manual.Mouse = new Vector2(.5f, .3f);
            var looking = Fly(manual, 60);
            Check(Vector3.Distance(regular.Position, looking.Position) < .0001f &&
                Vector3.Distance(regular.Forward, looking.Forward) < .0001f &&
                Vector3.Distance(regular.Up, looking.Up) < .0001f,
                $"C and camera mouse motion preserve manual {axis} {sign}");
            Check(Vector3.Distance(looking.Forward, neutral.Forward) > .001f ||
                Vector3.Distance(looking.Up, neutral.Up) > .001f,
                $"C manual {axis} {sign} changes aircraft attitude");
        }
        var idle = Fly(default, 60);
        var cameraOnly = Fly(new PilotInput { Look = true, Mouse = new Vector2(.5f, .3f) }, 60);
        Check(Vector3.Distance(idle.Position, cameraOnly.Position) < .0001f &&
            Vector3.Distance(idle.Forward, cameraOnly.Forward) < .0001f,
            "C camera movement alone cannot steer aircraft");
    }

    private static void MotionChecks()
    {
        var exit = new ExitGesture();
        Check(!exit.Press(0) && !exit.Press(1.01) && exit.Press(1.99) && !exit.Press(2.1),
            "single Escape and expired pairs ignored, second press exits once");
        var plane = new FlightModel(Vector3.Zero, 0, 90, 800);
        var pilot = new Controls();
        var m = plane.Motion;
        void Advance(int ticks, PilotInput input)
        {
            pilot.Sample(input);
            for (int i=0; i<ticks; i++) { pilot.Tick(input.Power); plane.Step(pilot, Flat); }
        }
        Advance(60, new PilotInput { ToggleGear=true, ToggleFlaps=true, Pitch=1, Yaw=-1 });
        Check(Abs(m.Gear-.875f)<.001f && Abs(m.Flap-1f/3)<.001f, "timed gear and pneumatic flaps");
        Check(m.Elevator > 20 && m.Rudder < -20, "pilot input drives both hinged surfaces");
        Advance(15, new PilotInput { ToggleGear=true, ToggleFlaps=true });
        Check(m.Gear > .875f && m.Gear < 1 && m.Flap < .333f && m.Flap > .2f, "in-flight reversal preserves travel");
        Advance(60, new PilotInput { Look=true });
        Check(m.Gear == 1 && m.Flap == 0, "actuators complete while looking around");
        Advance(490, new PilotInput { Power=1, ToggleGear=true, ToggleFlaps=true });
        Check(m.Gear == 0 && m.Flap == 1 && m.Blur > .99f, "fully retracted gear, flaps down and fast propeller");
        var approach = new FlightModel(Vector3.Zero, 0, 42, .25f);
        var gear = new Controls();
        gear.Sample(new PilotInput { ToggleGear = true });
        for (int i=0; i<10; i++) approach.Step(gear, Flat);
        gear.Sample(new PilotInput { ToggleGear = true });
        Check(!approach.Motion.GearLocked && gear.GearDown, "gear lever down does not imply locked wheels");
        for (int i=0; i<180; i++) approach.Step(gear, Flat);
        Check(approach.Grounded && !approach.Crashed && approach.Motion.GearLocked, "gear locks before touchdown");
        var taxi = new FlightModel(Vector3.Zero, 0, 8);
        taxi.Step(new Controls(), Flat);
        Check(taxi.Motion.Wheel > 0 && taxi.Motion.TailWheel > taxi.Motion.Wheel, "tyre rotation tracks axle radius");
        Check(FlightAudioMix.Wind(0, false) == 0 && FlightAudioMix.Wind(90, true) == 0 &&
            FlightAudioMix.Wind(130, false) > FlightAudioMix.Wind(45, false), "cockpit wind follows airspeed");
        foreach (float rise in new[] { -.2f, 0f, .2f })
        {
            float angle = FlightMotion.GroundPitch(rise);
            float tail = FlightMotion.GroundHeight(angle) - .650f*Cos(angle) - 5.864f*Sin(angle) - .142f;
            Check(Abs(tail-rise) < .002f, $"three point ground contact, tail rise {rise}");
        }
    }

    private static void BailoutControlChecks()
    {
        var keys = new BailoutButtons();
        Check(!keys.View(true), "avatar does not toggle on stale held P");
        Check(!keys.View(false) && keys.View(true) && !keys.View(true), "avatar P toggles once per held transition");
        Check(!keys.View(false) && keys.View(true), "avatar P toggles again after release");
        keys.Reset();
        Check(!keys.View(true), "focus interruption requires a fresh avatar P press");
        Check(!keys.View(false) && keys.View(true), "avatar P recovers after neutral");

        PilotBailout Start()
        {
            var plane = new FlightModel(Vector3.Zero, 0, 0, 200);
            var b = new PilotBailout();
            for (int i = 0; i < 30; i++) b.Hold(.1f, true, plane, true);
            return b;
        }
        var looking = Start();
        looking.Advance(.1f, new PilotInput { ChangeView = true, Mouse = new Vector2(.15f, .05f) }, Flat, null);
        Check(!looking.ThirdPerson && looking.LookAngles.X > .8f, "avatar P enters first-person and camera reacts to unmodified mouse movement");
        var previousLook = looking.LookAngles;
        looking.Advance(.1f, new PilotInput { ChangeView = true }, Flat, null);
        Check(looking.ThirdPerson && looking.LookAngles == previousLook, "avatar P returns third-person without recentering");
        looking.Advance(.1f, new PilotInput { Mouse = new Vector2(1, 1) }, Flat, null);
        Check(Abs(looking.LookAngles.X) <= PI && looking.LookAngles.Y == 1.48f,
            "avatar look wraps yaw and clamps pitch for full mouse orbit");
        looking.Advance(.1f, new PilotInput { Mouse = new Vector2(1, -1) }, Flat, null);
        Check(Abs(looking.LookAngles.X) <= PI && looking.LookAngles.Y == -1.48f,
            "avatar can keep turning past a full yaw revolution");
        Vector3 Move(Vector2 direction, int frames)
        {
            var b = Start();
            var initial = b.Position;
            for (int i = 0; i < frames; i++) b.Advance(.1f, new PilotInput { BailMove = direction }, Flat, null);
            return b.Position - initial;
        }
        var right = Move(Vector2.UnitX, 20);
        var left = Move(-Vector2.UnitX, 20);
        var forward = Move(Vector2.UnitY, 20);
        var back = Move(-Vector2.UnitY, 20);
        Check(right.X > 2 && left.X < -2 && forward.Z > 2 && back.Z < -2,
            "all four WASD directions move descending avatar without changing aircraft");
        var diagonal = Move(Vector2.One, 20);
        Check(Abs(new Vector2(diagonal.X, diagonal.Z).Length() - right.X) < .01f,
            "avatar diagonal speed is normalized");
        Check(Abs(diagonal.Y - Move(Vector2.Zero, 20).Y) < .01f,
            "avatar steering does not change automatic descent");
        var release = Start();
        for (int i = 0; i < 30; i++) release.Advance(.1f, new PilotInput { BailMove = Vector2.UnitX }, Flat, null);
        float moving = release.Position.X;
        for (int i = 0; i < 10; i++) release.Advance(.1f, default, Flat, null);
        float slowing = release.Position.X;
        for (int i = 0; i < 10; i++) release.Advance(.1f, default, Flat, null);
        Check(slowing > moving && release.Position.X - slowing < slowing - moving,
            "avatar movement decelerates smoothly when WASD released");
    }

    private static void BailoutChecks()
    {
        var airplane = new FlightModel(Vector3.Zero, .6f, 70, 100);
        var bail = new PilotBailout();
        Check(bail.Phase == BailoutPhase.Seated && !bail.Active && bail.HoldProgress == 0, "bailout begins seated");
        for (int i = 0; i < 29; i++) bail.Hold(.1f, true, airplane, true);
        Check(!bail.Active && bail.HoldProgress > .95f && bail.HoldProgress < 1, "J must remain held for three active seconds");
        bail.Hold(.01f, false, airplane, true);
        Check(bail.HoldProgress == 0 && !bail.Active, "J release cancels the countdown");
        for (int i = 0; i < 15; i++) bail.Hold(.1f, true, airplane, true);
        bail.CancelHold();
        Check(bail.HoldProgress == 0, "focus loss cancels partial bailout countdown");
        for (int i = 0; i < 30; i++) bail.Hold(.1f, true, airplane, true);
        Check(bail.Active && bail.Phase == BailoutPhase.Freefall && bail.ThirdPerson && bail.Position.Y > airplane.Position.Y,
            "continuous J activates arcade freefall and existing camera preference");
        bail.Advance(.1f, new PilotInput { ChangeView = true }, Flat, null);
        Check(!bail.ThirdPerson && bail.Position.Y < airplane.Position.Y + .6f, "P gives first-person view during descent");
        bail.Advance(.1f, new PilotInput { Mouse = new Vector2(.3f, .1f) }, Flat, null);
        Check(bail.LookAngles.Length() > 0, "mouse always controls avatar free-look");
        var heldLook = bail.LookAngles;
        bail.Advance(.1f, default, Flat, null);
        Check(bail.LookAngles == heldLook, "avatar view persists with no mouse input");
        for (int i = 0; i < 15; i++) bail.Advance(.1f, default, Flat, null);
        Check(bail.Phase == BailoutPhase.Parachute && bail.Altitude(Flat, null) > 0,
            "arcade parachute automatically opens during descent");
        for (int i = 0; i < 500; i++) bail.Advance(.1f, default, Flat, null);
        Check(bail.Phase == BailoutPhase.Landed && bail.Position.Y == 0 && bail.Altitude(Flat, null) == 0,
            "avatar lands on terrain and remains in landed mode");

        var low = new PilotBailout();
        airplane = new FlightModel(Vector3.Zero, 0, 0, 5);
        for (int i = 0; i < 30; i++) low.Hold(.1f, true, airplane, false);
        low.Advance(.1f, default, Flat, null);
        Check(low.Phase == BailoutPhase.Parachute, "low-altitude arcade bailout deploys immediately");
        var session = new FlightSession(Vector3.Zero, 0);
        for (int i = 0; i < 40; i++) session.Advance(.1f, new PilotInput { BailHeld = true }, Flat);
        Check(!session.Bailout.Active && session.Bailout.HoldProgress == 0, "J cannot arm bailout on ground");
        for (int i = 0; i < 3600 && session.Plane.Grounded; i++)
            session.Advance(FlightModel.StepSeconds, new PilotInput { Power = 1, Pitch = 1 }, Flat);
        Check(!session.Plane.Grounded && !session.Plane.Crashed, "bailout session is airborne");
        for (int i = 0; i < 40; i++) session.Advance(.1f, new PilotInput { Power = 1, Pitch = 1 }, Flat);
        for (int i = 0; i < 30; i++) session.Advance(.1f, new PilotInput { BailHeld = true, Power = 1, Pitch = 1 }, Flat);
        Check(session.Bailout.Active, "held J activates airborne session");
        var airplanePosition = session.Plane.Position;
        float previousPower = session.Pilot.Throttle;
        for (int i = 0; i < 500; i++) session.Advance(.1f, new PilotInput { Power = -1, BailHeld = true }, Flat);
        Check(session.Bailout.Phase == BailoutPhase.Landed && session.Plane.Position == airplanePosition && session.Pilot.Throttle == previousPower,
            "active avatar phase leaves abandoned aircraft controls unchanged");
        var fresh = new FlightSession(Vector3.Zero, 0);
        Check(!fresh.Bailout.Active && fresh.Bailout.HoldProgress == 0, "new session resets bailout");
    }

    private static void Gamepad()
    {
        // All four preference combinations and same-axis keyboard priority.
        foreach (bool kbInvert in new[] { false, true })
        foreach (bool padInvert in new[] { false, true })
        {
            float keyboardUp = kbInvert ? -1f : 1f;
            float controllerBack = padInvert ? -.6f : .6f;
            Check(GamepadControls.Pitch(1, 0, kbInvert, padInvert) == keyboardUp &&
                GamepadControls.Pitch(-1, 0, kbInvert, padInvert) == -keyboardUp, "keyboard inversion independent");
            Check(GamepadControls.Pitch(0, -.6f, kbInvert, padInvert) == controllerBack &&
                GamepadControls.Pitch(0, .6f, kbInvert, padInvert) == -controllerBack, "controller inversion independent");
            Check(GamepadControls.Pitch(1, .6f, kbInvert, padInvert) == keyboardUp &&
                GamepadControls.Pitch(0, 0, kbInvert, padInvert) == 0, "pitch priority and neutral");
        }
        var gate = new GamepadControls();
        PadFrame Sample(int id, Vector2 left = default, Vector2 right = default, float lt = 0, float rt = 0,
            PadButtons buttons = PadButtons.None) => gate.Sample(id, left, right, lt, rt, buttons);
        Check(!Sample(1, new Vector2(.8f), buttons: PadButtons.Accept).HasInput,
            "gamepad held input cannot cross connection/entry boundary");
        Sample(1);
        var pad = Sample(1, new Vector2(.55f, .2f), new Vector2(.2f, .6f), rt: .75f,
            buttons: PadButtons.Accept | PadButtons.ShoulderRight);
        Check(pad.Pressed(PadButtons.Accept) && pad.Yaw == 1 &&
            pad.Left.X > 0 && pad.Left.X < 1 && pad.Power > .6f && pad.Power < .8f && pad.Looking,
            "gamepad analog axes and independent fresh buttons");
        Check(!Sample(1, buttons: PadButtons.Accept).Pressed(PadButtons.Accept), "gamepad accept is edge-triggered");
        Sample(1);
        Check(Sample(1, buttons: PadButtons.Accept).Pressed(PadButtons.Accept), "gamepad accepts new press after release");
        gate.Reset();
        Check(!Sample(1, rt: 1, buttons: PadButtons.West | PadButtons.View).HasInput,
            "gamepad focus/flight stage reset rejects held throttle and buttons");
        Sample(1);
        Check(Sample(1, buttons: PadButtons.View).Pressed(PadButtons.View), "gamepad fresh view press");
        Check(!Sample(2, buttons: PadButtons.Back).HasInput, "new controller cannot inherit held exit");
        Sample(2);
        Check(Sample(2, buttons: PadButtons.Back).Pressed(PadButtons.Back), "new gamepad fresh exit");
        Check(!Sample(-1).HasInput && !Sample(2, buttons: PadButtons.Back).HasInput,
            "gamepad disconnection clears state; reconnection needs neutral");
        Check(GamepadControls.RelativeControlPath("<Gamepad>/rightTrigger") == "righttrigger" &&
            GamepadControls.RelativeControlPath("/dpad/up") == "dpad/up" &&
            GamepadControls.RelativeControlPath("/DualShockGamepad/dpad/down") == "dpad/down" &&
            GamepadControls.RelativeControlPath("/buttonWest") == "buttonwest",
            "gamepad normalizes device and relative paths without aliasing reserved buttons");
        Check(GamepadControls.Deadzone(new Vector2(.02f, .05f)) == Vector2.Zero &&
            GamepadControls.Deadzone(new Vector2(float.NaN, 1)) == Vector2.Zero,
            "gamepad deadzone rejects drift and invalid input");
        Check(Abs(GamepadControls.Deadzone(new Vector2(1, 1)).Length()-1) < .001f,
            "gamepad diagonal radial magnitude bounded");
        Sample(2);
        var negative = Sample(2, lt: 1, buttons: PadButtons.ShoulderLeft | PadButtons.ZoomOut);
        Check(negative.Power == -1 && negative.Yaw == -1 && negative.Zoom == -1, "gamepad brake/yaw/zoom negative axis");
        Check(GamepadControls.Combine(-1, .5f) == -1 && GamepadControls.Combine(0, .3f) == .3f,
            "keyboard takes same-axis priority without disabling other analog axes");
        var pointer = new Vector2(.5f);
        for (int i=0;i<60;i++) pointer = GamepadControls.MovePointer(pointer, Vector2.UnitX, 1f/60, 2);
        var pointer30 = new Vector2(.5f);
        for (int i=0;i<30;i++) pointer30 = GamepadControls.MovePointer(pointer30, Vector2.UnitX, 1f/30, 2);
        Check(Vector2.Distance(pointer, pointer30) < .0001f && pointer.X > .8f, "gamepad pointer frame rate independence");
        Check(GamepadControls.MovePointer(new Vector2(.98f), Vector2.One, .1f, 2) == new Vector2(.98f), "gamepad pointer stays within viewport");
        var look = new PadFrame { Right = Vector2.UnitX };
        Check(look.LookDelta(1f/60).X > 0 && Abs(look.LookDelta(1f/60).X*60 - look.LookDelta(1f/30).X*30) < .0001f,
            "gamepad look delta frame rate independence");
    }

    public static void Main()
    {
        Gamepad();
        BailoutControlChecks();
        BailoutChecks();
        MotionChecks();
        FocusLookChecks();
        ManualAxesInLook();
        CheckAircraft();
        CheckPlayerAircraft();
        CheckWingVisuals();
        Placement();
        ThrottleControls();
        AudioMix();
        CalloutTests();
        BridgeSurfaces();
        ControlsAndCamera();
        MouseGuidance();
        ArcadeTurnBoost();
        Aerodynamics();
        var clean = Liftoff(0, false);
        Check(Liftoff(0, true) < clean && Liftoff(2000, false) > clean, "flap and density shift rotation speed");
        var a = Replay(30);
        var b = Replay(144);
        Check(!a.Plane.Crashed && !a.Plane.Grounded && a.Bursts == b.Bursts &&
            Vector3.Distance(a.Plane.Position, b.Plane.Position) < .1f,
            "same timed flight at 30 and 144 FPS");
        Console.WriteLine($"{_checks} checks passed.");
    }
}
