namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeBuiltInSidecarStartupException : InvalidOperationException
{
    public OpenCodeBuiltInSidecarStartupException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
