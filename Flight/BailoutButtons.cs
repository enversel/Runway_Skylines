namespace RunwaySkylines.Flight
{
    // The avatar is a separate game input mode. Sample held transitions here
    // rather than relying on a press edge in the native aircraft update.
    internal sealed class BailoutButtons
    {
        private bool _viewReady;

        public void Reset() => _viewReady = false;

        public bool View(bool held)
        {
            if (!held) { _viewReady = true; return false; }
            if (!_viewReady) return false;
            _viewReady = false;
            return true;
        }
    }
}
