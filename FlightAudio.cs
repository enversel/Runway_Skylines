using System;
using System.IO;
using RunwaySkylines.Flight;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace RunwaySkylines
{
    // Session-local sound only. Embedded Vorbis files are decoded by Unity.
    // No game data writes; load failures leave flight playable without audio.
    internal sealed class FlightAudio : IDisposable
    {
        private static readonly string[] Names = {
            "spitfire_engine_start",
            "spitfire_engine_low_loop",
            "spitfire_engine_mid_loop",
            "spitfire_engine_high_loop",
            "spitfire_gear_roll_loop",
            "spitfire_gear_touchdown",
            "spitfire_gear_actuator",
            "spitfire_flaps_actuator",
            "spitfire_wind_loop"
        };

        private readonly UnityWebRequest[] _requests = new UnityWebRequest[Names.Length];
        private readonly AudioClip[] _clips = new AudioClip[Names.Length];
        private readonly AudioSource[] _sources = new AudioSource[Names.Length];
        private string _directory;
        private GameObject _root;
        private bool _begun, _ready, _disposed, _wasGrounded = true;
        private float _elapsed;
        private bool _gearCommand = true, _flapCommand;
        public void Suspend(bool value)
        {
            foreach (var source in _sources)
                if (source != null)
                {
                    if (value) source.Pause();
                    else source.UnPause();
                }
        }
        private static float Master => .80f * Mathf.Clamp01((Mod.Settings?.SoundVolumePercent ?? 100) / 100f);

        public void Begin()
        {
            if (_disposed || _begun) return;
            _begun = true;
            try
            {
                _directory = Path.Combine(Path.GetTempPath(), "RunwaySkylinesAudio-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_directory);
                for (int i = 0; i < Names.Length; i++)
                {
                    string path = Path.Combine(_directory, Names[i] + ".ogg");
                    using (var stream = typeof(FlightAudio).Assembly.GetManifestResourceStream("RunwaySkylines.Audio." + Names[i] + ".ogg"))
                    {
                        if (stream == null) throw new InvalidDataException("Missing flight audio " + Names[i]);
                        using (var file = File.Create(path)) stream.CopyTo(file);
                    }

                    // Async local file decode. Nothing is downloaded from the network.
                    var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
                    _requests[i] = request;
                    request.SendWebRequest();
                }
            }
            catch (Exception ex) { Disable(ex); }
        }

        private void FinishLoading(bool grounded)
        {
            for (int i = 0; i < _requests.Length; i++)
            {
                if (!_requests[i].isDone) return;
                if (_requests[i].result != UnityWebRequest.Result.Success)
                    throw new InvalidDataException(Names[i] + ": " + _requests[i].error);
            }

            _root = new GameObject("RunwaySkylines.FlightAudio") { hideFlags = HideFlags.HideAndDontSave };
            for (int i = 0; i < _requests.Length; i++)
            {
                var clip = DownloadHandlerAudioClip.GetContent(_requests[i]);
                if (clip == null || clip.samples <= 0) throw new InvalidDataException("Could not decode " + Names[i]);
                _clips[i] = clip;
                clip.name = Names[i];
                clip.hideFlags = HideFlags.HideAndDontSave;

                var source = _root.AddComponent<AudioSource>();
                _sources[i] = source;
                source.playOnAwake = false;
                source.spatialBlend = 0f; // player-centric audio stays consistent between camera views.
                source.loop = (i >= 1 && i <= 4) || i == 8;
                source.clip = clip;
                source.volume = source.loop ? 0 : Master;
                if (source.loop)
                {
                    // Independent positions in the long recordings avoid synchronized boundaries.
                    source.timeSamples = (int)((long)clip.samples * (i * 173 % 997) / 997);
                    source.Play();
                }
            }
            _ready = true;
            if (grounded && _elapsed < 2f) _sources[0].Play();
            Mod.Log.Info("Runway Skylines flight audio V2 ready.");
            // Keep requests and files until session cleanup so decoded assets stay valid
            // on Unity backends with different download-handler lifetime behavior.
        }

        public void Tick(FlightModel plane, Controls pilot, float dt)
        {
            float throttle = pilot.Throttle, speed = plane.Speed;
            bool grounded = plane.Grounded, gearDown = plane.Motion.GearLocked, crashed = plane.Crashed;
            if (!_begun || _disposed) return;
            _elapsed += Mathf.Max(0, dt);
            bool touchdown = FlightAudioMix.Touchdown(_wasGrounded, grounded, gearDown, crashed);
            _wasGrounded = grounded;
            try
            {
                if (!_ready)
                {
                    if (_elapsed > 12f) throw new TimeoutException("Flight audio decode timeout");
                    FinishLoading(grounded);
                    if (!_ready) return;
                }
                var mix = FlightAudioMix.Resolve(throttle, speed, grounded, gearDown);
                Set(1, mix.Low, mix.Pitch, dt);
                Set(2, mix.Mid, mix.Pitch, dt);
                Set(3, mix.High, mix.Pitch, dt);
                Set(4, mix.Roll, mix.RollPitch, dt);
                Actuator(6, ref _gearCommand, pilot.GearDown, plane.Motion.Gear);
                Actuator(7, ref _flapCommand, pilot.Flaps, plane.Motion.Flap);
                Set(8, FlightAudioMix.Wind(speed, pilot.ThirdPerson), .85f + Mathf.Clamp01(speed/160) * .35f, dt);
                // Short launch cue yields to the responsive engine layers during acceleration.
                _sources[0].volume = Master == 0 ? 0 : FlightAudioMix.Follow(_sources[0].volume,
                    Master * Mathf.Lerp(.80f, .12f, Mathf.Clamp01(throttle * 2)), dt);
                _sources[5].volume = Master;
                if (touchdown)
                    _sources[5].PlayOneShot(_clips[5], .85f);
            }
            catch (Exception ex) { Disable(ex); }
        }

        private void Actuator(int index, ref bool previous, bool down, float position)
        {
            var source = _sources[index];
            source.volume = Master * .86f;
            if (previous == down) return;
            previous = down;
            source.Stop();
            // On reversal skip the already travelled fraction so the lock coincides with the stop.
            source.timeSamples = (int)((source.clip.samples-1) * (down ? position : 1-position));
            source.Play();
        }

        private void Set(int index, float weight, float pitch, float dt)
        {
            var source = _sources[index];
            source.volume = Master == 0 ? 0 : FlightAudioMix.Follow(source.volume, Master * weight, dt);
            source.pitch = FlightAudioMix.Follow(source.pitch, pitch, dt, 5f);
        }

        private void Disable(Exception ex)
        {
            Mod.Log.Error("Flight audio unavailable; flight remains playable: " + ex.Message);
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var source in _sources)
                if (source != null) source.Stop();
            if (_root != null) Object.Destroy(_root);
            foreach (var clip in _clips)
                if (clip != null) Object.Destroy(clip);
            foreach (var request in _requests)
            {
                if (request == null) continue;
                try
                {
                    if (!request.isDone) request.Abort();
                    request.Dispose();
                }
                catch (Exception ex) { Mod.Log.Info("Flight audio cleanup: " + ex.Message); }
            }
            if (_directory != null)
            {
                try { Directory.Delete(_directory, true); }
                catch (Exception ex) { Mod.Log.Info("Flight audio temporary cleanup: " + ex.Message); }
            }
        }
    }
}
