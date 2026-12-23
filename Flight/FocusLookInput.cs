namespace RunwaySkylines.Flight
{
    // Flight look-around temporarily suppresses mouse steering.
    // Avoid indefinitely locked mouse steering when Alt+Tab interrupts a C-key hold.
    internal sealed class FocusLookInput
    {
        private bool _sawRelease, _looking;

        public void Reset()
        {
            _sawRelease = _looking = false;
        }

        public bool Sample(bool held, bool pressedThisFrame)
        {
            if (!held)
            {
                _sawRelease = true;
                _looking = false;
            }
            else if (_sawRelease && pressedThisFrame)
            {
                _looking = true;
            }
            return _looking;
        }
    }
}
