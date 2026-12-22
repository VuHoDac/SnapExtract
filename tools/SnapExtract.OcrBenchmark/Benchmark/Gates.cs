using SnapExtract.OcrBenchmark.Corpus;

namespace SnapExtract.OcrBenchmark.Benchmark;

internal enum GateStatus
{
    Pass,
    Fail,
    Proxy,
    NotApplicable,
}

internal sealed record GateResult(string Name, string Threshold, double? Value, bool Met, GateStatus Status);

// Plan v2 go-thresholds, evaluated on 300 DPI clean pages (Phase A).
internal static class Gates
{
    public const float ConfidenceThreshold = 0.6f;

    public static IReadOnlyList<GateResult> Evaluate(ConfigInfo config, IReadOnlyList<RunResult> phaseA)
    {
        var runs = phaseA.Where(r => r.ConfigId == config.Id).ToArray();
        var en = runs.Where(r => r.Group == DocGroup.En).ToArray();
        var vi = runs.Where(r => r.Group == DocGroup.Vi).ToArray();
        var viMixed = runs.Where(r => r.Group != DocGroup.En).ToArray();

        var cerEn = Ratio(en.Sum(r => r.Eval.CerEdits), en.Sum(r => r.Eval.CerReference));
        var cerVi = Ratio(vi.Sum(r => r.Eval.CerEdits), vi.Sum(r => r.Eval.CerReference));
        var der = Ratio(viMixed.Sum(r => r.Eval.DiacriticErrors), viMixed.Sum(r => r.Eval.DiacriticReference));
        var numeric = Ratio(runs.Sum(r => r.Eval.NumericHits), runs.Sum(r => r.Eval.NumericReference));
        var cells = Ratio(runs.Sum(r => r.Eval.CellHits), runs.Sum(r => r.Eval.CellReference));
        var boxes = Ratio(runs.Sum(r => r.Eval.OcrWordsWithBox), runs.Sum(r => r.Eval.OcrWords));
        var latency = Median(runs.Select(r => r.LatencyMs));
        var (recall, _, _) = Confidence(runs, ConfidenceThreshold);

        return
        [
            Gate("CER English", "<= 2%", cerEn, v => v <= 0.02),
            Gate("CER Vietnamese", "<= 4%", cerVi, v => v <= 0.04),
            Gate("Diacritic error rate (VI + mixed)", "<= 3%", der, v => v <= 0.03),
            Gate("Numeric token exact match", ">= 99%", numeric, v => v >= 0.99),
            new GateResult("Table cell exact match (proxy, oracle cell geometry)", ">= 95%", cells, cells >= 0.95, GateStatus.Proxy),
            config.ProvidesConfidence
                ? Gate($"Confidence recall of wrong words @ {ConfidenceThreshold:0.0#}", ">= 80%", recall, v => v >= 0.80)
                : new GateResult($"Confidence recall of wrong words @ {ConfidenceThreshold:0.0#}", ">= 80%", null, false, GateStatus.NotApplicable),
            Gate("Word bounding boxes present", "100%", boxes, v => v >= 1.0),
            Gate("Median latency per A4 page @ 300 DPI (this machine)", "<= 3000 ms", latency, v => v <= 3000),
        ];
    }

    public static (double? Recall, double? Precision, double? Flagged) Confidence(IEnumerable<RunResult> runs, float threshold)
    {
        var outcomes = runs.SelectMany(r => r.Eval.WordOutcomes).Where(o => o.Confidence.HasValue).ToArray();
        var wrong = outcomes.Count(o => !o.Correct);
        var flagged = outcomes.Count(o => o.Confidence!.Value < threshold);
        var wrongFlagged = outcomes.Count(o => !o.Correct && o.Confidence!.Value < threshold);
        return (Ratio(wrongFlagged, wrong), Ratio(wrongFlagged, flagged), Ratio(flagged, outcomes.Length));
    }

    public static double? Ratio(double numerator, double denominator) => denominator > 0 ? numerator / denominator : null;

    public static double? Median(IEnumerable<double> values) => Percentile(values, 0.5);

    public static double? Percentile(IEnumerable<double> values, double p)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        var rank = p * (sorted.Length - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        return sorted[lower] + ((sorted[upper] - sorted[lower]) * (rank - lower));
    }

    private static GateResult Gate(string name, string threshold, double? value, Func<double, bool> test)
    {
        var met = value.HasValue && test(value.Value);
        return new GateResult(name, threshold, value, met, met ? GateStatus.Pass : GateStatus.Fail);
    }
}
