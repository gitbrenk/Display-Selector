using Windows.Win32;

namespace DisplaySelector.Core.Native;

public static class ForegroundWindow
{
    private const uint AsfwAny = unchecked((uint)-1);

    public static bool AllowForegroundActivation() => PInvoke.AllowSetForegroundWindow(AsfwAny);
}
