namespace TurnInlay.Runtime;

internal sealed class TurnInlayBuiltInSidecarStartupException : InvalidOperationException
{
    public TurnInlayBuiltInSidecarStartupException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
