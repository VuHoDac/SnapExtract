using System.Globalization;
using SnapExtract.OcrBenchmark.Benchmark;
using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Metrics;
using SnapExtract.OcrBenchmark.Spikes;

namespace SnapExtract.OcrBenchmark;

internal static class Program
{
    // STA: WPF rendering (corpus generation) requires it; WinRT calls are moved to the thread pool.
    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        if (args.Length == 0)
        {
            return Usage();
        }

        var options = ParseOptions(args.Skip(1).ToArray());
        string Require(string key) => options.TryGetValue(key, out var value) ? value : throw new BenchmarkException($"Missing --{key}.");
        string? Optional(string key) => options.GetValueOrDefault(key);

        try
        {
            return args[0] switch
            {
                "selftest" => SelfTest.Run(),
                "spike-native" => NativeSpike.Run(Require("models"), Optional("report")),
                "spike-pdf" => PdfSpike.Run(Require("models"), Require("work"), Optional("report")),
                "corpus" => WriteCorpus(Require("out")),
                "diagnose" => Diagnostics.Run(
                    Require("models"),
                    Require("modelset"),
                    Require("lang"),
                    Enum.Parse<Tesseract.PageSegMode>(Require("psm")),
                    Optional("mitigation") switch
                    {
                        null => null,
                        "lines" => new Engines.Mitigation(true, false),
                        "num" => new Engines.Mitigation(false, true),
                        "lines+num" => new Engines.Mitigation(true, true),
                        var other => throw new BenchmarkException($"Unknown --mitigation '{other}'."),
                    }),
                "run" => BenchmarkRunner.Run(new BenchmarkSettings(
                    Require("models"),
                    Require("report"),
                    Require("raw"),
                    "SnapExtract.OcrBenchmark " + string.Join(' ', args))),
                "mitigate" => MitigationRunner.Run(new MitigationSettings(
                    Require("models"),
                    Require("report"),
                    Require("raw"),
                    Require("baseline-raw"),
                    Require("images"),
                    "SnapExtract.OcrBenchmark " + string.Join(' ', args))),
                "linediff" => MitigationRunner.LineRemovalDiff(Require("out"), Require("doc"), Require("degradation"), Optional("realign") == "true", int.Parse(Optional("dpi") ?? "300", CultureInfo.InvariantCulture)),
                _ => Usage(),
            };
        }
        catch (BenchmarkException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    // Writes PNG previews + ground-truth text so the corpus can be inspected; output folder is git-ignored.
    private static int WriteCorpus(string outDir)
    {
        Directory.CreateDirectory(outDir);
        foreach (var doc in CorpusDocuments.All)
        {
            var clean = PageRenderer.Render(doc, 300, Degradation.Clean);
            PageRenderer.SavePng(clean.Image, Path.Combine(outDir, $"{doc.Id}-300-clean.png"));
            File.WriteAllText(Path.Combine(outDir, $"{doc.Id}.gt.txt"), clean.Truth.Text);
            Console.WriteLine($"{doc.Id}: {clean.Truth.Words.Count} words, {clean.Truth.Words.Count(w => w.IsNumeric)} numeric, " +
                              $"{clean.Truth.Words.Sum(w => TextMetrics.CountDiacritics(w.Text))} marked letters, {clean.Truth.Cells.Count} cells");
        }

        var sample = CorpusDocuments.All.First(d => d.Group == DocGroup.Vi);
        foreach (var degradation in Enum.GetValues<Degradation>())
        {
            var page = PageRenderer.Render(sample, 200, degradation);
            PageRenderer.SavePng(page.Image, Path.Combine(outDir, $"{sample.Id}-200-{degradation.ToString().ToLowerInvariant()}.png"));
        }

        return 0;
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length - 1; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                throw new BenchmarkException($"Unexpected argument '{args[i]}'.");
            }

            options[args[i][2..]] = args[i + 1];
        }

        return options;
    }

    private static int Usage()
    {
        Console.Error.WriteLine("""
            Usage:
              selftest
              spike-native --models <dir> [--report <md>]
              spike-pdf    --models <dir> --work <dir> [--report <md>]
              corpus       --out <dir>
              diagnose     --models <dir> --modelset fast|best --lang <tess langs> --psm Auto|SingleColumn|SingleBlock [--mitigation lines|num|lines+num]
              run          --models <dir> --report <md> --raw <csv>
              mitigate     --models <dir> --report <md> --raw <csv> --baseline-raw <archived csv> --images <dir>
              linediff     --out <dir> --doc <id> --degradation Clean|Noise|Skew|Jpeg [--realign true] [--dpi 150|200|300]
            """);
        return 2;
    }
}
