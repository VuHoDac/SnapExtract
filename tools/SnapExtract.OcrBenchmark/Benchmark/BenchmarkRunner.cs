using System.Diagnostics;
using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Engines;
using SnapExtract.OcrBenchmark.Metrics;
using Tesseract;

namespace SnapExtract.OcrBenchmark.Benchmark;

internal sealed record BenchmarkSettings(string ModelsRoot, string ReportPath, string RawCsvPath, string CommandLine);

internal sealed record BenchmarkRun(
    BenchmarkSettings Settings,
    DateTimeOffset Started,
    TimeSpan Duration,
    IReadOnlyList<ConfigInfo> Configs,
    IReadOnlyList<RunResult> Results,
    IReadOnlyList<ColdStart> ColdStarts,
    IReadOnlyList<string> PhaseBConfigIds,
    IReadOnlyList<string> Notes,
    long PeakWorkingSetBytes);

internal static class BenchmarkRunner
{
    public const string PhaseA = "A";
    public const string PhaseB = "B";

    private const int PhaseBPerModelSet = 2;
    private static readonly string[] ModelSets = ["fast", "best"];
    private static readonly string[] TessLanguages = ["eng", "vie", "vie+eng", "script/Vietnamese"];
    private static readonly PageSegMode[] SegModes = [PageSegMode.Auto, PageSegMode.SingleColumn, PageSegMode.SingleBlock];
    private static readonly int[] Dpis = [150, 200, 300];

    public static int Run(BenchmarkSettings settings)
    {
        var started = DateTimeOffset.Now;
        var total = Stopwatch.StartNew();
        ModelManifest.Verify(settings.ModelsRoot);

        var docs = CorpusDocuments.All;
        var cache = new Dictionary<(string, int, Degradation), RenderedPage>();
        RenderedPage Page(DocSpec doc, int dpi, Degradation degradation)
        {
            var key = (doc.Id, dpi, degradation);
            if (!cache.TryGetValue(key, out var page))
            {
                page = PageRenderer.Render(doc, dpi, degradation);
                cache[key] = page;
            }

            return page;
        }

        // Render Phase A pages before any timing so latency excludes rendering.
        foreach (var doc in docs)
        {
            Page(doc, 300, Degradation.Clean);
        }

        var configs = new List<ConfigInfo>();
        var factories = new Dictionary<string, Func<IBenchEngine>>();
        var results = new List<RunResult>();
        var coldStarts = new List<ColdStart>();
        var notes = new List<string>();

        void RunPages(IBenchEngine engine, string phase, IEnumerable<(DocSpec Doc, int Dpi, Degradation Degradation)> pages)
        {
            foreach (var (doc, dpi, degradation) in pages)
            {
                var page = Page(doc, dpi, degradation);
                var stopwatch = Stopwatch.StartNew();
                var ocr = engine.Recognize(page.Image);
                var latency = stopwatch.Elapsed.TotalMilliseconds;
                var eval = Evaluator.Evaluate(page.Truth, ocr);

                if (phase == PhaseA && !coldStarts.Any(c => c.ConfigId == engine.Id))
                {
                    coldStarts.Add(new ColdStart(engine.Id, engine.InitMilliseconds, latency));
                }

                results.Add(new RunResult(engine.Id, phase, doc.Id, doc.Group, dpi, degradation, latency, eval));
                var cer = eval.CerReference > 0 ? 100.0 * eval.CerEdits / eval.CerReference : 0;
                Console.WriteLine($"  [{phase}] {engine.Id,-40} {doc.Id,-15} {dpi,3}dpi {degradation,-5} CER {cer,6:F2}% {latency,7:F0} ms");
            }
        }

        var phaseAPages = docs.Select(d => (d, 300, Degradation.Clean)).ToArray();

        // Phase A: every Tesseract configuration on every document at 300 DPI clean.
        foreach (var modelSet in ModelSets)
        {
            foreach (var language in TessLanguages)
            {
                foreach (var segMode in SegModes)
                {
                    IBenchEngine Create() => new TesseractBenchEngine(settings.ModelsRoot, modelSet, language, segMode);
                    using var engine = Create();
                    var modelBytes = ModelManifest.FilesFor(modelSet, language).Sum(f => f.Size);
                    configs.Add(new ConfigInfo(engine.Id, engine.Family, modelSet, language, engine.Layout, engine.Info.Version, modelBytes, true));
                    factories[engine.Id] = Create;
                    Console.WriteLine($"Phase A: {engine.Id}");
                    RunPages(engine, PhaseA, phaseAPages);
                }
            }
        }

        // Windows OCR baseline, only for recognizers actually installed on this machine.
        var available = WindowsOcrBenchEngine.AvailableLanguageTags();
        notes.Add($"Windows OCR installed recognizer languages: {(available.Count == 0 ? "none" : string.Join(", ", available))}; MaxImageDimension = {WindowsOcrBenchEngine.MaxImageDimension}.");
        foreach (var prefix in new[] { "en", "vi" })
        {
            var tag = available.FirstOrDefault(t => t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (tag is null)
            {
                notes.Add($"Windows OCR '{prefix}' recognizer not installed: baseline for '{prefix}' NOT run (blocker, not substituted).");
                continue;
            }

            IBenchEngine? CreateWin() => WindowsOcrBenchEngine.TryCreate(tag);
            using var engine = CreateWin();
            if (engine is null)
            {
                notes.Add($"Windows OCR engine for '{tag}' could not be created.");
                continue;
            }

            configs.Add(new ConfigInfo(engine.Id, engine.Family, engine.ModelSet, tag, engine.Layout, engine.Info.Version, 0, false));
            factories[engine.Id] = () => CreateWin() ?? throw new BenchmarkException($"Windows OCR '{tag}' unavailable.");
            Console.WriteLine($"Phase A: {engine.Id}");
            RunPages(engine, PhaseA, phaseAPages);
        }

        var phaseA = results.Where(r => r.Phase == PhaseA).ToArray();

        // Phase B selection: per model set, most gates met, then lowest combined EN + VI CER.
        var selected = configs
            .Where(c => c.Family.StartsWith("Tesseract", StringComparison.Ordinal))
            .GroupBy(c => c.ModelSet)
            .SelectMany(g => g
                .OrderByDescending(c => Gates.Evaluate(c, phaseA).Count(x => x.Status == GateStatus.Pass))
                .ThenBy(c => CombinedCer(c.Id, phaseA))
                .Take(PhaseBPerModelSet))
            .Select(c => c.Id)
            .Concat(configs.Where(c => !c.ProvidesConfidence).Select(c => c.Id))
            .ToArray();

        var phaseBPages = docs
            .SelectMany(d => Dpis.SelectMany(dpi => Enum.GetValues<Degradation>().Select(g => (d, dpi, g))))
            .Where(p => !(p.dpi == 300 && p.g == Degradation.Clean))
            .ToArray();

        foreach (var id in selected)
        {
            Console.WriteLine($"Phase B: {id}");
            using var engine = factories[id]();
            RunPages(engine, PhaseB, phaseBPages);
        }

        using var process = Process.GetCurrentProcess();
        var run = new BenchmarkRun(settings, started, total.Elapsed, configs, results, coldStarts, selected, notes, process.PeakWorkingSet64);

        RawCsv.Write(settings.RawCsvPath, results);
        ReportWriter.Write(settings.ReportPath, run, cache.Where(kv => kv.Key.Item2 == 300 && kv.Key.Item3 == Degradation.Clean).ToDictionary(kv => kv.Key.Item1, kv => kv.Value.Truth));
        Console.WriteLine($"Done in {total.Elapsed}. Report: {settings.ReportPath}");
        return 0;
    }

    private static double CombinedCer(string configId, IReadOnlyList<RunResult> phaseA)
    {
        double Cer(DocGroup group)
        {
            var runs = phaseA.Where(r => r.ConfigId == configId && r.Group == group).ToArray();
            return Gates.Ratio(runs.Sum(r => r.Eval.CerEdits), runs.Sum(r => r.Eval.CerReference)) ?? 1.0;
        }

        return Cer(DocGroup.En) + Cer(DocGroup.Vi) + Cer(DocGroup.Mixed);
    }
}
