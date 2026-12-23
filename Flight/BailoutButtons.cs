namespace RunwaySkylines.Flight
{
    // The avatar is a separate game input mode. Sample held transitions here
    // rather than relying on a press edge in the native aircraft update.
    internal sealed class BailoutButtons
    {
        private bool _viewReady, _lookReady;

        public void Reset() => _viewReady = _lookReady = false;

        public bool View(bool held)
        {
            if (!held) { _viewReady = true; return false; }
            if (!_viewReady) return false;
            _viewReady = false;
            return true;
        }

        public bool Look(bool held)
        {
            if (!held) { _lookReady = true; return false; }
            return _lookReady;
        }
    }
}
