using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Metrics;

namespace SnapExtract.OcrBenchmark.Benchmark;

internal sealed record ConfigInfo(string Id, string Family, string ModelSet, string Languages, string Layout, string EngineVersion, long ModelBytes, bool ProvidesConfidence);

internal sealed record RunResult(
    string ConfigId,
    string Phase,
    string DocId,
    DocGroup Group,
    int Dpi,
    Degradation Degradation,
    double LatencyMs,
    PageEvaluation Eval);

internal sealed record ColdStart(string ConfigId, double InitMs, double FirstPageMs);
