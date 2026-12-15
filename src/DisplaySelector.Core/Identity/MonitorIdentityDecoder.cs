using System.Text;

namespace DisplaySelector.Core.Identity;

public static class MonitorIdentityDecoder
{
    public static string DecodeString(ushort[]? codes)
    {
        if (codes is null || codes.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(codes.Length);
        foreach (var code in codes)
        {
            if (code == 0)
            {
                break;
            }

            if (code <= char.MaxValue)
            {
                builder.Append((char)code);
            }
        }

        return builder.ToString().Trim();
    }
}
