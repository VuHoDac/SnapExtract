using System.Diagnostics;
using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Engines;
using Tesseract;

namespace SnapExtract.OcrBenchmark.Spikes;

// Plan v2 spike 0b: does the NuGet Tesseract wrapper load its x64 natives under .NET 10 (unpackaged / packaged)?
internal static class NativeSpike
{
    private const string ExpectedId = "INV-2026-000184";
    private const string ExpectedAmount = "4,454.04";

    public static int Run(string modelsRoot, string? reportPath)
    {
        var report = new SpikeReport("Spike 0b - Native Tesseract loading");
        report.Info("Runtime", RuntimeEnvironment.Runtime);
        report.Info("OS", RuntimeEnvironment.OsDescription);
        report.Info("Package identity", RuntimeEnvironment.PackageIdentity());
        report.Info("App base directory", AppContext.BaseDirectory);
        report.Info("TESSDATA_PREFIX", Environment.GetEnvironmentVariable("TESSDATA_PREFIX") ?? "<unset>");

        foreach (var native in new[] { @"x64\tesseract50.dll", @"x64\leptonica-1.82.0.dll" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, native);
            if (File.Exists(path))
            {
                report.Pass($"Native file deployed: {native}", $"{new FileInfo(path).Length:N0} bytes");
            }
            else
            {
                report.Fail($"Native file deployed: {native}", "missing from output");
            }
        }

        var x86 = Path.Combine(AppContext.BaseDirectory, "x86");
        report.Info("x86 natives in output", Directory.Exists(x86) ? "present (package copies both; packaging must exclude x86)" : "absent");

        try
        {
            ModelManifest.Verify(modelsRoot);
            report.Pass("Model files verified (size + SHA-256)");
        }
        catch (BenchmarkException ex)
        {
            report.Fail("Model files verified", ex);
            report.Write(reportPath);
            return 1;
        }

        try
        {
            var stopwatch = Stopwatch.StartNew();
            using var engine = new TesseractBenchEngine(modelsRoot, "fast", "eng", PageSegMode.Auto);
            report.Pass("TesseractEngine created (datapath = folder containing *.traineddata)", $"version {engine.Info.Version}, init {engine.InitMilliseconds:F0} ms");

            var doc = new DocSpec("spike-native", DocGroup.En, "spike", "Arial", 14, 1,
                [new ParagraphBlock($"Native loading spike {ExpectedId} total {ExpectedAmount}")]);
            var page = PageRenderer.Render(doc, 300, Degradation.Clean);
            stopwatch.Restart();
            var result = engine.Recognize(page.Image);
            var text = result.ToPlainText();
            var ok = text.Contains(ExpectedId, StringComparison.Ordinal) && text.Contains(ExpectedAmount, StringComparison.Ordinal);
            var detail = $"{result.Words.Count} words, mean confidence {result.MeanConfidence:F2}, {stopwatch.Elapsed.TotalMilliseconds:F0} ms";
            if (ok)
            {
                report.Pass("OCR of rendered test line returns expected tokens", detail);
            }
            else
            {
                report.Fail("OCR of rendered test line returns expected tokens", detail);
            }

            report.Info("Word boxes present", $"{result.Words.Count(w => w.Bounds.Width > 0 && w.Bounds.Height > 0)}/{result.Words.Count}");
        }
        catch (Exception ex)
        {
            report.Fail("TesseractEngine created / OCR", ex);
        }

        foreach (var module in RuntimeEnvironment.LoadedModules("tesseract50.dll", "leptonica-1.82.0.dll", "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll"))
        {
            report.Info("Loaded module", module);
        }

        RuntimeEnvironment.ReportPackagedCase(report);
        report.Note("VC++ runtime DLLs were loaded from System32 (machine-wide install). Under MSIX they must come from the Microsoft.VCLibs.140.00.UWPDesktop framework dependency; unverified until the packaged run.");
        report.Note("Datapath: the wrapper's XML docs say 'parent of tessdata', but native Tesseract 5 accepted the folder that directly contains *.traineddata.");
        report.Write(reportPath);
        return report.AllPassed ? 0 : 1;
    }
}
