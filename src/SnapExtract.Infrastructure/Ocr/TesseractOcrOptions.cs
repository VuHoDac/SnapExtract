using System.IO;

namespace SnapExtract.Infrastructure.Ocr;

public sealed record TesseractOcrOptions
{
    // Folder that directly contains <code>.traineddata (verified by spike 0b); which model set (fast/best) lives there is a packaging choice.
    public string ModelDirectory
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value;
        }
    } = Path.Combine(AppContext.BaseDirectory, "tessdata");
}
