using System.Diagnostics;
using System.Globalization;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Engines;
using SnapExtract.OcrBenchmark.Metrics;
using Tesseract;
using Rect = System.Windows.Rect;

namespace SnapExtract.OcrBenchmark.Benchmark;

internal sealed record MitigationSettings(string ModelsRoot, string ReportPath, string RawCsvPath, string ArchivedRawCsvPath, string ImageDir, string CommandLine);

internal sealed record VariantInfo(string Id, string BaseId, Mitigation Mitigation);

internal enum ChangeKind
{
    Corrected,
    Introduced,
    StillWrong,
}

internal sealed record WordChange(string BaseId, string VariantId, string DocId, string Truth, string? Before, string? After, float? AfterConfidence, bool IsNumeric, ChangeKind Kind);

internal sealed record PixelChange(string DocId, int Dpi, Degradation Degradation, bool HasRuledTable, double AngleDegrees, double ChangedShare, double ChangedShareRealigned);

internal sealed record ReproCheck(int Compared, int Identical, int Missing, IReadOnlyList<string> Differences, double? ArchivedMedianMs, double? RerunMedianMs);

internal sealed record MitigationRun(
    MitigationSettings Settings,
    DateTimeOffset Started,
    TimeSpan Duration,
    IReadOnlyList<ConfigInfo> Configs,
    IReadOnlyList<VariantInfo> Variants,
    IReadOnlyList<RunResult> Results,
    IReadOnlyList<ColdStart> ColdStarts,
    IReadOnlyDictionary<(string VariantId, string Phase), ReRecognitionStats> ReStats,
    IReadOnlyList<PixelChange> PixelChanges,
    IReadOnlyList<WordChange> Changes,
    ReproCheck Repro,
    long PeakWorkingSetBytes);

// Option A: baseline vs ruled-line removal vs numeric re-recognition, same corpus, ground truth and metrics as `run`.
internal static class MitigationRunner
{
    // Same four configurations the baseline run promoted to Phase B.
    private static readonly (string ModelSet, string Language, PageSegMode SegMode)[] BaseConfigs =
    [
        ("fast", "vie", PageSegMode.SingleColumn),
        ("fast", "vie", PageSegMode.Auto),
        ("best", "vie+eng", PageSegMode.SingleColumn),
        ("best", "vie+eng", PageSegMode.Auto),
    ];

    private static readonly Mitigation[] Mitigations =
    [
        new(false, false),
        new(true, false),
        new(false, true),
        new(true, true),
    ];

    private static readonly int[] Dpis = [150, 200, 300];

    // Gray-level difference that counts a pixel as changed by preprocessing (anti-aliasing noise stays below it).
    private const int ChangedPixelDelta = 32;

    public static int Run(MitigationSettings settings)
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

        var phaseAPages = docs.Select(d => (Doc: d, Dpi: 300, Degradation: Degradation.Clean)).ToArray();
        var phaseBPages = docs
            .SelectMany(d => Dpis.SelectMany(dpi => Enum.GetValues<Degradation>().Select(g => (Doc: d, Dpi: dpi, Degradation: g))))
            .Where(p => !(p.Dpi == 300 && p.Degradation == Degradation.Clean))
            .ToArray();

        // Render everything up front so latency excludes rendering.
        foreach (var (doc, dpi, degradation) in phaseAPages.Concat(phaseBPages))
        {
            Page(doc, dpi, degradation);
        }

        var pixelChanges = MeasureLineRemoval(docs, Page, settings.ImageDir);

        var configs = new List<ConfigInfo>();
        var variants = new List<VariantInfo>();
        var results = new List<RunResult>();
        var coldStarts = new List<ColdStart>();
        var reStats = new Dictionary<(string, string), ReRecognitionStats>();
        var phaseAOcr = new Dictionary<(string Config, string Doc), OcrPageResult>();

        void RunPages(IBenchEngine engine, string phase, IEnumerable<(DocSpec Doc, int Dpi, Degradation Degradation)> pages)
        {
            foreach (var (doc, dpi, degradation) in pages)
            {
                var page = Page(doc, dpi, degradation);
                var stopwatch = Stopwatch.StartNew();
                var ocr = engine.Recognize(page.Image);
                var latency = stopwatch.Elapsed.TotalMilliseconds;
                var eval = Evaluator.Evaluate(page.Truth, ocr);

                if (phase == BenchmarkRunner.PhaseA)
                {
                    phaseAOcr[(engine.Id, doc.Id)] = ocr;
                    if (!coldStarts.Any(c => c.ConfigId == engine.Id))
                    {
                        coldStarts.Add(new ColdStart(engine.Id, engine.InitMilliseconds, latency));
                    }
                }

                results.Add(new RunResult(engine.Id, phase, doc.Id, doc.Group, dpi, degradation, latency, eval));
                var cer = eval.CerReference > 0 ? 100.0 * eval.CerEdits / eval.CerReference : 0;
                Console.WriteLine($"  [{phase}] {engine.Id,-44} {doc.Id,-15} {dpi,3}dpi {degradation,-5} CER {cer,6:F2}% {latency,7:F0} ms");
            }
        }

        // Baseline uses the unmodified baseline engine class; mitigations use the experiment engine.
        IBenchEngine Create((string ModelSet, string Language, PageSegMode SegMode) c, Mitigation m)
            => m.Suffix.Length == 0
                ? new TesseractBenchEngine(settings.ModelsRoot, c.ModelSet, c.Language, c.SegMode)
                : new MitigatedTesseractBenchEngine(settings.ModelsRoot, c.ModelSet, c.Language, c.SegMode, m);

        foreach (var phase in new[] { BenchmarkRunner.PhaseA, BenchmarkRunner.PhaseB })
        {
            foreach (var baseConfig in BaseConfigs)
            {
                string? baseId = null;
                foreach (var mitigation in Mitigations)
                {
                    using var engine = Create(baseConfig, mitigation);
                    baseId ??= engine.Id;
                    if (phase == BenchmarkRunner.PhaseA)
                    {
                        var modelBytes = ModelManifest.FilesFor(baseConfig.ModelSet, baseConfig.Language).Sum(f => f.Size);
                        configs.Add(new ConfigInfo(engine.Id, engine.Family, baseConfig.ModelSet, baseConfig.Language, engine.Layout, engine.Info.Version, modelBytes, true));
                        variants.Add(new VariantInfo(engine.Id, baseId, mitigation));
                    }

                    Console.WriteLine($"Phase {phase}: {engine.Id}");
                    RunPages(engine, phase, phase == BenchmarkRunner.PhaseA ? phaseAPages : phaseBPages);
                    if (engine is MitigatedTesseractBenchEngine mitigated)
                    {
                        reStats[(engine.Id, phase)] = mitigated.Stats;
                    }
                }
            }
        }

        var changes = CompareWords(variants, docs, phaseAOcr, id => Page(CorpusDocuments.All.First(d => d.Id == id), 300, Degradation.Clean).Truth);

        RawCsv.Write(settings.RawCsvPath, results);
        var repro = CheckReproduction(settings.ArchivedRawCsvPath, settings.RawCsvPath, variants.Where(v => v.Mitigation.Suffix.Length == 0).Select(v => v.Id).ToHashSet());

        using var process = Process.GetCurrentProcess();
        var run = new MitigationRun(settings, started, total.Elapsed, configs, variants, results, coldStarts, reStats, pixelChanges, changes, repro, process.PeakWorkingSet64);
        MitigationReportWriter.Write(settings.ReportPath, run);
        Console.WriteLine($"Done in {total.Elapsed}. Report: {settings.ReportPath}");
        return 0;
    }

    // Untimed: how much of each image the line removal touches; PNGs of 300 DPI pages saved for visual inspection.
    private static List<PixelChange> MeasureLineRemoval(IReadOnlyList<DocSpec> docs, Func<DocSpec, int, Degradation, RenderedPage> page, string imageDir)
    {
        Directory.CreateDirectory(imageDir);
        var changes = new List<PixelChange>();
        foreach (var doc in docs)
        {
            var hasRuled = doc.Blocks.OfType<TableBlock>().Any(t => t.Ruled);
            foreach (var degradation in Enum.GetValues<Degradation>())
            {
                var image = page(doc, 300, degradation).Image;
                using var original = TesseractBenchEngine.ToPix(image);
                var (cleaned, angle) = MitigatedTesseractBenchEngine.RemoveRuledLines(original);
                using var cleanedDisposer = cleaned;
                using var realigned = cleaned.Rotate((float)(-angle * Math.PI / 180), RotationMethod.AreaMap, RotationFill.White, 0, 0);
                changes.Add(new PixelChange(doc.Id, 300, degradation, hasRuled, angle, ChangedShare(image, cleaned), ChangedShare(image, realigned)));
                if (degradation is Degradation.Clean or Degradation.Skew)
                {
                    cleaned.Save(Path.Combine(imageDir, $"{doc.Id}-300-{degradation.ToString().ToLowerInvariant()}-lines-removed.png"), ImageFormat.Png);
                }
            }
        }

        return changes;
    }

    private static unsafe double ChangedShare(PageImage image, Pix pix)
    {
        var data = pix.GetData();
        var basePointer = (uint*)data.Data;
        var source = image.Pixels.Span;
        long changed = 0;
        for (var y = 0; y < image.Height; y++)
        {
            var line = basePointer + (y * data.WordsPerLine);
            var row = source.Slice(y * image.Stride, image.Width);
            for (var x = 0; x < image.Width; x++)
            {
                if (Math.Abs(PixData.GetDataByte(line, x) - row[x]) > ChangedPixelDelta)
                {
                    changed++;
                }
            }
        }

        return (double)changed / ((long)image.Width * image.Height);
    }

    // Diagnostic: diff image (erased ink black, added ink grey, kept ink faint) + rotation estimate from left/right ink centroids.
    public static unsafe int LineRemovalDiff(string outDir, string docId, string degradation, bool realign, int dpi)
    {
        Directory.CreateDirectory(outDir);
        var doc = CorpusDocuments.All.FirstOrDefault(d => d.Id == docId) ?? throw new BenchmarkException($"Unknown document '{docId}'.");
        var image = PageRenderer.Render(doc, dpi, Enum.Parse<Degradation>(degradation, ignoreCase: true)).Image;
        using var original = TesseractBenchEngine.ToPix(image);
        var (rawCleaned, angle0) = MitigatedTesseractBenchEngine.RemoveRuledLines(original);
        using var rawDisposer = rawCleaned;
        using var cleaned = realign ? rawCleaned.Rotate((float)(-angle0 * Math.PI / 180), RotationMethod.AreaMap, RotationFill.White, 0, 0) : rawCleaned.Clone();
        if (!realign)
        {
            cleaned.Save(Path.Combine(outDir, $"{docId}-{dpi}-{degradation.ToLowerInvariant()}-lines-removed.png"), ImageFormat.Png);
        }

        Console.WriteLine($"recovered line-removal rotation {angle0:F3} deg, realigned={realign}, size {cleaned.Width}x{cleaned.Height}");

        var data = cleaned.GetData();
        var basePointer = (uint*)data.Data;
        var source = image.Pixels.Span;
        var diff = new byte[image.Width * image.Height];
        long erased = 0, added = 0;
        var thirds = new (double SumY, long Count)[2, 2];
        for (var y = 0; y < image.Height; y++)
        {
            var line = basePointer + (y * data.WordsPerLine);
            for (var x = 0; x < image.Width; x++)
            {
                var before = source[(y * image.Stride) + x] < 128;
                var after = PixData.GetDataByte(line, x) < 128;
                diff[(y * image.Width) + x] = (before, after) switch
                {
                    (true, false) => 0,
                    (false, true) => 128,
                    (true, true) => 225,
                    _ => 255,
                };
                erased += before && !after ? 1 : 0;
                added += !before && after ? 1 : 0;

                var third = x < image.Width / 3 ? 0 : x >= 2 * image.Width / 3 ? 1 : -1;
                if (third >= 0)
                {
                    if (before)
                    {
                        thirds[0, third].SumY += y;
                        thirds[0, third].Count++;
                    }

                    if (after)
                    {
                        thirds[1, third].SumY += y;
                        thirds[1, third].Count++;
                    }
                }
            }
        }

        double Centroid(int img, int third) => thirds[img, third].SumY / Math.Max(1, thirds[img, third].Count);
        var dyLeft = Centroid(1, 0) - Centroid(0, 0);
        var dyRight = Centroid(1, 1) - Centroid(0, 1);
        var angle = Math.Atan2(dyRight - dyLeft, 2 * image.Width / 3.0) * 180 / Math.PI;

        var path = Path.Combine(outDir, $"{docId}-{dpi}-{degradation.ToLowerInvariant()}-lines-diff{(realign ? "-realigned" : string.Empty)}.png");
        PageRenderer.SavePng(new PageImage(1, image.Width, image.Height, image.Width, PagePixelFormat.Gray8, dpi, diff), path);
        Console.WriteLine($"{docId} {degradation}: ink erased {erased} px, ink added {added} px, centroid dy left {dyLeft:F2} px, right {dyRight:F2} px, implied rotation {angle:F3} deg -> {path}");
        return 0;
    }

    // Reference word -> box-matched OCR word, baseline vs variant, using the evaluator's own matching rule.
    private static List<WordChange> CompareWords(
        IReadOnlyList<VariantInfo> variants,
        IReadOnlyList<DocSpec> docs,
        IReadOnlyDictionary<(string Config, string Doc), OcrPageResult> ocr,
        Func<string, GroundTruth> truthOf)
    {
        var changes = new List<WordChange>();
        foreach (var variant in variants.Where(v => v.Mitigation.Suffix.Length > 0))
        {
            foreach (var doc in docs)
            {
                var truth = truthOf(doc.Id);
                var before = ocr[(variant.BaseId, doc.Id)];
                var after = ocr[(variant.Id, doc.Id)];
                foreach (var word in truth.Words)
                {
                    var (beforeText, _) = Matched(word, before);
                    var (afterText, afterConfidence) = Matched(word, after);
                    if (beforeText == afterText)
                    {
                        continue;
                    }

                    var kind = afterText == word.Text ? ChangeKind.Corrected : beforeText == word.Text ? ChangeKind.Introduced : ChangeKind.StillWrong;
                    changes.Add(new WordChange(variant.BaseId, variant.Id, doc.Id, word.Text, beforeText, afterText, afterConfidence, word.IsNumeric, kind));
                }
            }
        }

        return changes;
    }

    private static (string? Text, float? Confidence) Matched(GtWord word, OcrPageResult ocr)
    {
        var rects = ocr.Words.Select(w => new Rect(w.Bounds.X, w.Bounds.Y, w.Bounds.Width, w.Bounds.Height)).ToArray();
        var best = Evaluator.BestMatch(word.Box, rects, word.Box);
        return best >= 0 ? (TextMetrics.Normalize(ocr.Words[best].Text), ocr.Words[best].Confidence?.Value) : (null, null);
    }

    // Every metric column except latency must equal the archived baseline run for the same (config, page).
    private static ReproCheck CheckReproduction(string archivedPath, string rerunPath, IReadOnlySet<string> baselineIds)
    {
        if (!File.Exists(archivedPath))
        {
            throw new BenchmarkException($"Archived baseline CSV not found: {archivedPath}");
        }

        static Dictionary<string, string[]> Load(string path, IReadOnlySet<string> ids)
            => File.ReadAllLines(path).Skip(1)
                .Select(l => l.Split(','))
                .Where(c => ids.Contains(c[0]))
                .ToDictionary(c => string.Join(',', c.Take(6)), c => c);

        var archived = Load(archivedPath, baselineIds);
        var rerun = Load(rerunPath, baselineIds);
        int identical = 0, missing = 0;
        var differences = new List<string>();
        foreach (var (key, row) in rerun)
        {
            if (!archived.TryGetValue(key, out var old))
            {
                missing++;
                continue;
            }

            if (row.Skip(7).SequenceEqual(old.Skip(7)))
            {
                identical++;
            }
            else
            {
                differences.Add(key);
            }
        }

        static double? Median(IEnumerable<string[]> rows, string phase)
            => Gates.Median(rows.Where(r => r[1] == phase).Select(r => double.Parse(r[6], CultureInfo.InvariantCulture)));

        return new ReproCheck(rerun.Count, identical, missing, differences, Median(archived.Values, BenchmarkRunner.PhaseA), Median(rerun.Values, BenchmarkRunner.PhaseA));
    }
}
