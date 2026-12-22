using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;

namespace SnapExtract.Core.Abstractions;

// Replaceable OCR backend: Application and UI depend only on this contract and Core result types.
public interface IOcrEngine : IDisposable
{
    OcrEngineInfo Info { get; }

    /// <summary>Recognizes one page. Progress is reported in [0, 1]. Throws <see cref="OcrEngineException"/> on engine failure.</summary>
    Task<OcrPageResult> RecognizeAsync(
        PageImage page,
        OcrRequest request,
        IProgress<double>? progress,
        CancellationToken cancellationToken);
}
