using System;
using System.IO;
using RunwaySkylines.Flight;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace RunwaySkylines
{
    // One dedicated, interruptible game narration channel, independent of engine sounds.
    // A missing clip disables this channel only, leaving game flight and engine audio intact.
    internal sealed class FlightCalloutAudio : IDisposable
    {
        private static readonly string[] Names = {
            "callout_alt_50", "callout_alt_40", "callout_alt_30", "callout_alt_20", "callout_alt_10",
            "callout_sink_rate", "callout_terrain_terrain", "callout_pull_up", "callout_stall"
        };
        private readonly UnityWebRequest[] _requests = new UnityWebRequest[Names.Length];
        private readonly AudioClip[] _clips = new AudioClip[Names.Length];
        private GameObject _root;
        private AudioSource _source;
        private string _directory;
        private bool _begun, _ready, _disposed, _playingWarning;
        private float _elapsed;
        private static float Volume => Mathf.Clamp01((Mod.Settings?.NarrationVolumePercent ?? 100) / 100f);

        public void Begin()
        {
            if (_begun || _disposed) return;
            _begun = true;
            try
            {
                _directory = Path.Combine(Path.GetTempPath(), "RunwaySkylinesCallouts-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_directory);
                for (int i = 0; i < Names.Length; i++)
                {
                    string path = Path.Combine(_directory, Names[i] + ".ogg");
                    using (var stream = typeof(FlightCalloutAudio).Assembly.GetManifestResourceStream("RunwaySkylines.Audio." + Names[i] + ".ogg"))
                    {
                        if (stream == null) throw new InvalidDataException("Missing narration " + Names[i]);
                        using (var file = File.Create(path)) stream.CopyTo(file);
                    }
                    var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
                    _requests[i] = request;
                    request.SendWebRequest();
                }
            }
            catch (Exception ex) { Disable(ex); }
        }

        private void FinishLoading()
        {
            foreach (var request in _requests)
            {
                if (!request.isDone) return;
                if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
            }

            _root = new GameObject("RunwaySkylines.CalloutAudio") { hideFlags = HideFlags.HideAndDontSave };
            _source = _root.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.loop = false;
            for (int i = 0; i < Names.Length; i++)
            {
                var clip = DownloadHandlerAudioClip.GetContent(_requests[i]);
                if (clip == null || clip.samples <= 0) throw new InvalidDataException("Could not decode " + Names[i]);
                clip.name = Names[i];
                clip.hideFlags = HideFlags.HideAndDontSave;
                _clips[i] = clip;
            }
            _ready = true;
            Mod.Log.Info("Runway Skylines altitude callouts and warning audio ready.");
        }

        public void Tick(FlightCue cue, bool warningActive, bool grounded, float dt)
        {
            if (!_begun || _disposed) return;
            try
            {
                if (!_ready)
                {
                    _elapsed += Mathf.Max(0, dt);
                    if (_elapsed > 12f) throw new TimeoutException("Narration decode timeout");
                    FinishLoading();
                    if (!_ready) return;
                }
                _source.volume = Volume;
                if (grounded || Volume == 0 || (_playingWarning && !warningActive))
                {
                    _source.Stop();
                    _playingWarning = false;
                }
                if (grounded || Volume == 0 || cue == FlightCue.None) return;
                int index = (int)cue - 1;
                if (index < 0 || index >= _clips.Length) return;
                bool urgent = FlightCallouts.IsWarning(cue);
                // Starting a hazard interrupts a routine altitude callout. Routine calls
                // cannot interrupt an active hazard, and never queue stale numbers.
                if (!urgent && warningActive) return;
                _source.Stop();
                _source.clip = _clips[index];
                _playingWarning = urgent;
                _source.Play();
                Mod.Log.Info("Runway Skylines callout: " + cue);
            }
            catch (Exception ex) { Disable(ex); }
        }

        private void Disable(Exception ex)
        {
            Mod.Log.Error("Flight narration unavailable; flight remains playable: " + ex.Message);
            Dispose();
        }

        public void Suspend(bool value)
        {
            if (_source == null) return;
            if (value) _source.Pause();
            else _source.UnPause();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_source != null) _source.Stop();
            if (_root != null) Object.Destroy(_root);
            foreach (var clip in _clips)
                if (clip != null) Object.Destroy(clip);
            foreach (var req in _requests)
            {
                if (req == null) continue;
                try { if (!req.isDone) req.Abort(); req.Dispose(); }
                catch (Exception ex) { Mod.Log.Info("Narration cleanup: " + ex.Message); }
            }
            if (_directory != null)
            {
                try { Directory.Delete(_directory, true); }
                catch (Exception ex) { Mod.Log.Info("Narration temporary cleanup: " + ex.Message); }
            }
        }
    }
}
