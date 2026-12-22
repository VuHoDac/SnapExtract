using SnapExtract.Core.Documents;
using SnapExtract.OcrBenchmark.Engines;
using SnapExtract.OcrBenchmark.Metrics;
using Tesseract;

namespace SnapExtract.OcrBenchmark;

// Checks the metric code and the raw Pix hand-off before any benchmark number is trusted.
internal static class SelfTest
{
    public static int Run()
    {
        var failures = 0;

        void Check(string name, bool condition)
        {
            Console.WriteLine($"[{(condition ? "PASS" : "FAIL")}] {name}");
            failures += condition ? 0 : 1;
        }

        Check("Levenshtein kitten/sitting = 3", TextMetrics.CharEdits("kitten", "sitting") == 3);
        Check("Levenshtein empty/abc = 3", TextMetrics.CharEdits(string.Empty, "abc") == 3);
        Check("Token edits", TextMetrics.TokenEdits(["a", "b", "c"], ["a", "x", "c", "d"]) == 2);
        Check("Normalize collapses whitespace + NFC", TextMetrics.Normalize("  Vie\u0323\u0302t \n\n Nam ") == "Việt Nam");
        Check("Strip ệ -> e", TextMetrics.StripDiacritic('ệ') == 'e');
        Check("Strip ư -> u", TextMetrics.StripDiacritic('ư') == 'u');
        Check("Strip Đ -> D", TextMetrics.StripDiacritic('Đ') == 'D');
        Check("No diacritic on ASCII", !TextMetrics.HasDiacritic('a') && !TextMetrics.HasDiacritic('5'));
        Check("DER: Việt vs Viet = 1 error / 1", TextMetrics.DiacriticErrors("Việt", "Viet") == (1, 1, 0));
        Check("DER: exact word = 0 errors", TextMetrics.DiacriticErrors("đồng", "đồng") == (0, 2, 2));
        Check("DER: wrong base is not a diacritic error", TextMetrics.DiacriticErrors("ồ", "ă") == (0, 1, 0));
        Check("DER: spurious mark counted", TextMetrics.DiacriticErrors("tan", "tán") == (1, 0, 0));

        // Pix round trip: Leptonica stores 8-bit pixels big-endian within 32-bit words; verify via its own accessor.
        var pixels = new byte[] { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110 };
        var page = new PageImage(1, 6, 2, 6, PagePixelFormat.Gray8, 300, pixels);
        using (var pix = TesseractBenchEngine.ToPix(page))
        {
            Check("Pix round trip preserves every pixel", RoundTrip(pix, page.Width, page.Height).SequenceEqual(pixels));
            Check("Pix resolution set", pix.XRes == 300 && pix.YRes == 300);
        }

        Console.WriteLine(failures == 0 ? "Self-test passed." : $"Self-test failed: {failures}");
        return failures == 0 ? 0 : 1;
    }

    private static unsafe byte[] RoundTrip(Pix pix, int width, int height)
    {
        var data = pix.GetData();
        var result = new byte[width * height];
        var basePointer = (uint*)data.Data;
        for (var y = 0; y < height; y++)
        {
            var line = basePointer + (y * data.WordsPerLine);
            for (var x = 0; x < width; x++)
            {
                result[(y * width) + x] = (byte)PixData.GetDataByte(line, x);
            }
        }

        return result;
    }
}
