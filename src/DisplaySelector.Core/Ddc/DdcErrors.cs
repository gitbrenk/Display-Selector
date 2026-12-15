namespace DisplaySelector.Core.Ddc;

public enum DdcError
{
    NotSupported,
    NoResponse,
}

public sealed class DdcException : Exception
{
    public DdcException(DdcError code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    public DdcError Code { get; }

    public static DdcException Create(DdcError code, Exception? innerException = null) =>
        new(code, GetUserMessage(code), innerException);

    public static string GetUserMessage(DdcError code) => code switch
    {
        DdcError.NotSupported =>
            "DDC/CI is not supported or is disabled. Turn on DDC/CI in the monitor's on-screen menu.",
        DdcError.NoResponse =>
            "The monitor did not respond. Check that DDC/CI is turned on in its on-screen menu.",
        _ => "DDC/CI communication failed.",
    };
}

public sealed class DdcNativeException : Exception
{
    public DdcNativeException(string operation, int status)
        : base($"{operation} failed with status 0x{status:X8}.")
    {
        Status = status;
    }

    public int Status { get; }
}
