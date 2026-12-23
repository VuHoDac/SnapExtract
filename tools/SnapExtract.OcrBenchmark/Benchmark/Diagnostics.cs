using SnapExtract.OcrBenchmark.Corpus;
using SnapExtract.OcrBenchmark.Engines;
using SnapExtract.OcrBenchmark.Metrics;
using Tesseract;
using Rect = System.Windows.Rect;

namespace SnapExtract.OcrBenchmark.Benchmark;

// Prints every numeric/diacritic mismatch for one configuration so failures can be classified; synthetic corpus only.
internal static class Diagnostics
{
    public static int Run(string modelsRoot, string modelSet, string language, PageSegMode segMode, Mitigation? mitigation = null)
    {
        ModelManifest.Verify(modelsRoot);
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        using IBenchEngine engine = mitigation is null
            ? new TesseractBenchEngine(modelsRoot, modelSet, language, segMode)
            : new MitigatedTesseractBenchEngine(modelsRoot, modelSet, language, segMode, mitigation);
        Console.WriteLine($"Diagnostics for {engine.Id} (300 DPI clean)");

        foreach (var doc in CorpusDocuments.All)
        {
            var page = PageRenderer.Render(doc, 300, Degradation.Clean);
            var ocr = engine.Recognize(page.Image);
            var rects = ocr.Words.Select(w => new Rect(w.Bounds.X, w.Bounds.Y, w.Bounds.Width, w.Bounds.Height)).ToArray();

            Console.WriteLine($"== {doc.Id}");
            foreach (var word in page.Truth.Words)
            {
                var best = Evaluator.BestMatch(word.Box, rects, word.Box);
                var matched = best >= 0 ? TextMetrics.Normalize(ocr.Words[best].Text) : null;
                var confidence = best >= 0 ? ocr.Words[best].Confidence?.Value : null;

                if (word.IsNumeric && matched != word.Text)
                {
                    Console.WriteLine($"  NUM  '{word.Text}' -> '{matched ?? "<no match>"}' conf={confidence:F2}");
                }

                if (word.HasDiacritics && matched is not null && matched != word.Text && TextMetrics.DiacriticErrors(word.Text, matched).Errors > 0)
                {
                    Console.WriteLine($"  DIA  '{word.Text}' -> '{matched}' conf={confidence:F2}");
                }
            }
        }

        return 0;
    }
}
