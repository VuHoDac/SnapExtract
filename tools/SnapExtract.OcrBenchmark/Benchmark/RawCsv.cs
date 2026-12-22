using System.Globalization;
using System.Text;

namespace SnapExtract.OcrBenchmark.Benchmark;

// Metrics only, one row per (configuration, page); never contains recognized or reference text.
internal static class RawCsv
{
    public static void Write(string path, IEnumerable<RunResult> results)
    {
        var csv = new StringBuilder();
        csv.AppendLine("config,phase,doc,group,dpi,degradation,latency_ms,cer_edits,cer_ref,wer_edits,wer_ref,bow_hits,dia_err,dia_ref,dia_exact,num_hits,num_ref,cell_hits,cell_ref,ruled_cell_hits,ruled_cell_ref,ocr_words,ocr_words_with_box,ocr_words_matched,conf_words,wrong_words,wrong_conf_below_0.6,conf_below_0.6");
        foreach (var r in results)
        {
            var e = r.Eval;
            var scored = e.WordOutcomes.Where(o => o.Confidence.HasValue).ToArray();
            var values = new object[]
            {
                r.ConfigId, r.Phase, r.DocId, r.Group, r.Dpi, r.Degradation, r.LatencyMs.ToString("F1", CultureInfo.InvariantCulture),
                e.CerEdits, e.CerReference, e.WerEdits, e.WerReference, e.BagOfWordsHits,
                e.DiacriticErrors, e.DiacriticReference, e.DiacriticExact, e.NumericHits, e.NumericReference,
                e.CellHits, e.CellReference, e.RuledCellHits, e.RuledCellReference,
                e.OcrWords, e.OcrWordsWithBox, e.OcrWordsMatched,
                scored.Length, scored.Count(o => !o.Correct),
                scored.Count(o => !o.Correct && o.Confidence!.Value < Gates.ConfidenceThreshold),
                scored.Count(o => o.Confidence!.Value < Gates.ConfidenceThreshold),
            };
            csv.AppendLine(string.Join(',', values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, csv.ToString());
    }
}
