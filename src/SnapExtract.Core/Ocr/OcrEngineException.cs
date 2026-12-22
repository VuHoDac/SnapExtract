namespace SnapExtract.Core.Ocr;

// Adapters wrap engine/native failures in this so callers never depend on engine exception types.
// Messages must describe the failure only, never recognized document text.
public sealed class OcrEngineException : Exception
{
    public OcrEngineException(string message)
        : base(message)
    {
    }

    public OcrEngineException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
