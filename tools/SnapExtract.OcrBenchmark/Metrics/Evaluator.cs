using System.Windows;
using SnapExtract.Core.Ocr;
using SnapExtract.OcrBenchmark.Corpus;

namespace SnapExtract.OcrBenchmark.Metrics;

internal readonly record struct WordOutcome(float? Confidence, bool Correct);

internal sealed record PageEvaluation(
    int CerEdits,
    int CerReference,
    int WerEdits,
    int WerReference,
    int BagOfWordsHits,
    int DiacriticErrors,
    int DiacriticReference,
    int DiacriticExact,
    int NumericHits,
    int NumericReference,
    int CellHits,
    int CellReference,
    int RuledCellHits,
    int RuledCellReference,
    int OcrWords,
    int OcrWordsWithBox,
    int OcrWordsMatched,
    IReadOnlyList<WordOutcome> WordOutcomes);

internal static class Evaluator
{
    // A word pair matches when their boxes overlap by at least this share of the smaller-side reference area.
    private const double MatchCoverage = 0.5;

    public static PageEvaluation Evaluate(GroundTruth truth, OcrPageResult ocr)
    {
        var referenceText = TextMetrics.Normalize(truth.Text);
        var hypothesisText = TextMetrics.Normalize(ocr.ToPlainText());
        var referenceTokens = Tokens(referenceText);
        var hypothesisTokens = Tokens(hypothesisText);

        var ocrWords = ocr.Words;
        var ocrRects = ocrWords.Select(w => new Rect(w.Bounds.X, w.Bounds.Y, w.Bounds.Width, w.Bounds.Height)).ToArray();
        var ocrTexts = ocrWords.Select(w => TextMetrics.Normalize(w.Text)).ToArray();

        // Reference -> OCR: numeric exact match and diacritics, independent of reading order.
        int numericHits = 0, numericRef = 0, diaErr = 0, diaRef = 0, diaExact = 0;
        foreach (var word in truth.Words)
        {
            var best = BestMatch(word.Box, ocrRects, normalizeBy: word.Box);
            var matched = best >= 0 ? ocrTexts[best] : null;

            if (word.IsNumeric)
            {
                numericRef++;
                if (matched == word.Text)
                {
                    numericHits++;
                }
            }

            if (word.HasDiacritics || (matched is not null && matched.Any(TextMetrics.HasDiacritic)))
            {
                var (errors, reference, exact) = matched is null
                    ? (0, TextMetrics.CountDiacritics(word.Text), 0)
                    : TextMetrics.DiacriticErrors(word.Text, matched);
                diaErr += errors;
                diaRef += reference;
                diaExact += exact;
            }
        }

        // OCR -> reference: correctness of each emitted word, used for confidence usefulness.
        var referenceRects = truth.Words.Select(w => w.Box).ToArray();
        var outcomes = new List<WordOutcome>(ocrWords.Count);
        int withBox = 0, matchedCount = 0;
        for (var i = 0; i < ocrWords.Count; i++)
        {
            var hasBox = ocrRects[i].Width > 0 && ocrRects[i].Height > 0;
            if (hasBox)
            {
                withBox++;
            }

            var best = hasBox ? BestMatch(ocrRects[i], referenceRects, normalizeBy: ocrRects[i]) : -1;
            if (best >= 0)
            {
                matchedCount++;
            }

            var correct = best >= 0 && ocrTexts[i] == truth.Words[best].Text;
            outcomes.Add(new WordOutcome(ocrWords[i].Confidence?.Value, correct));
        }

        // Cell proxy: OCR words whose centre lies in the known cell rectangle, joined left to right.
        int cellHits = 0, cellRef = 0, ruledHits = 0, ruledRef = 0;
        foreach (var cell in truth.Cells)
        {
            var text = string.Join(' ', Enumerable.Range(0, ocrWords.Count)
                .Where(i => cell.Box.Contains(new Point(ocrRects[i].X + (ocrRects[i].Width / 2), ocrRects[i].Y + (ocrRects[i].Height / 2))))
                .OrderBy(i => ocrRects[i].X)
                .Select(i => ocrTexts[i]));
            var hit = text == TextMetrics.Normalize(cell.Text);
            cellRef++;
            cellHits += hit ? 1 : 0;
            if (cell.Ruled)
            {
                ruledRef++;
                ruledHits += hit ? 1 : 0;
            }
        }

        return new PageEvaluation(
            TextMetrics.CharEdits(referenceText, hypothesisText),
            referenceText.Length,
            TextMetrics.TokenEdits(referenceTokens, hypothesisTokens),
            referenceTokens.Length,
            BagOfWordsHits(referenceTokens, hypothesisTokens),
            diaErr,
            diaRef,
            diaExact,
            numericHits,
            numericRef,
            cellHits,
            cellRef,
            ruledHits,
            ruledRef,
            ocrWords.Count,
            withBox,
            matchedCount,
            outcomes);
    }

    private static string[] Tokens(string normalized)
        => normalized.Length == 0 ? [] : normalized.Split(' ');

    private static int BagOfWordsHits(string[] reference, string[] hypothesis)
    {
        var available = hypothesis.GroupBy(t => t, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var hits = 0;
        foreach (var token in reference)
        {
            if (available.TryGetValue(token, out var count) && count > 0)
            {
                available[token] = count - 1;
                hits++;
            }
        }

        return hits;
    }

    internal static int BestMatch(Rect target, Rect[] candidates, Rect normalizeBy)
    {
        var area = normalizeBy.Width * normalizeBy.Height;
        if (area <= 0)
        {
            return -1;
        }

        var best = -1;
        var bestCoverage = MatchCoverage;
        for (var i = 0; i < candidates.Length; i++)
        {
            var overlap = Intersection(target, candidates[i]) / area;
            if (overlap >= bestCoverage)
            {
                bestCoverage = overlap;
                best = i;
            }
        }

        return best;
    }

    private static double Intersection(Rect a, Rect b)
    {
        var width = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
        var height = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
        return width > 0 && height > 0 ? width * height : 0;
    }
}
