using Windows.Win32;

namespace DisplaySelector.Core.Native;

public static class ParentConsole
{
    private const uint AttachParentProcess = unchecked((uint)-1);

    public static bool TryAttachToParent() => PInvoke.AttachConsole(AttachParentProcess);
}
