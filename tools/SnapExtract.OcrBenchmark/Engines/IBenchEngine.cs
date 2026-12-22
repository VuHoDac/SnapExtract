using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;

namespace SnapExtract.OcrBenchmark.Engines;

// Spike-only engine wrapper (not the production IOcrEngine adapter); results use Core types to exercise the contract.
internal interface IBenchEngine : IDisposable
{
    string Id { get; }
    string Family { get; }
    string ModelSet { get; }
    string Languages { get; }
    string Layout { get; }
    double InitMilliseconds { get; }
    OcrEngineInfo Info { get; }

    OcrPageResult Recognize(PageImage page);
}
