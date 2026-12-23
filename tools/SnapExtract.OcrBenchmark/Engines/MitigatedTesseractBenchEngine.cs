using System.Diagnostics;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Tesseract;
using CoreOcrWord = SnapExtract.Core.Ocr.OcrWord;

namespace SnapExtract.OcrBenchmark.Engines;

internal sealed record Mitigation(bool RemoveRuledLines, bool NumericReRecognition)
{
    public string Suffix => (RemoveRuledLines, NumericReRecognition) switch
    {
        (true, true) => "+lines+num",
        (true, false) => "+lines",
        (false, true) => "+num",
        _ => string.Empty,
    };
}

internal sealed record ReRecognitionStats(int Candidates, int Replaced, int Unchanged, int Empty, int OutsideRegion);

// Option A experiment (tool-only): ruled-line removal and/or whitelisted re-recognition of numeric words, wrapper features only.
internal sealed class MitigatedTesseractBenchEngine : IBenchEngine
{
    public const string NumericWhitelist = "0123456789.,/-:%$+()";

    // Characters Tesseract commonly emits for digits or ruled lines; a word may contain them and still be a numeric candidate.
    private const string Confusables = "|!_IlOoSJ'`";

    private readonly TesseractEngine _engine;
    private readonly PageSegMode _segMode;
    private readonly Mitigation _mitigation;
    private int _candidates, _replaced, _unchanged, _empty, _outside;

    public MitigatedTesseractBenchEngine(string modelsRoot, string modelSet, string tessLanguages, PageSegMode segMode, Mitigation mitigation)
    {
        var stopwatch = Stopwatch.StartNew();
        _engine = new TesseractEngine(Path.Combine(modelsRoot, modelSet), tessLanguages, EngineMode.LstmOnly);
        InitMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

        _segMode = segMode;
        _mitigation = mitigation;
        ModelSet = modelSet;
        Languages = tessLanguages;
        Layout = $"PSM {(int)segMode} ({segMode})";
        BaseId = $"tess-{modelSet}-{tessLanguages.Replace("script/", string.Empty).Replace('+', '_')}-psm{(int)segMode}";
        Id = BaseId + mitigation.Suffix;

        var neutral = tessLanguages.Split('+')
            .Select(l => l is "eng" ? OcrLanguage.English : OcrLanguage.Vietnamese)
            .Distinct();
        Info = new OcrEngineInfo("Tesseract", _engine.Version, providesWordConfidence: true, providesWordBounds: true, neutral);
    }

    public string Id { get; }
    public string BaseId { get; }
    public string Family => "Tesseract (NuGet Tesseract 5.2.0)";
    public string ModelSet { get; }
    public string Languages { get; }
    public string Layout { get; }
    public double InitMilliseconds { get; }
    public OcrEngineInfo Info { get; }

    public ReRecognitionStats Stats => new(_candidates, _replaced, _unchanged, _empty, _outside);

    public OcrPageResult Recognize(PageImage page)
    {
        var (pix, angle) = Preprocess(page);
        using (pix)
        {
            // Whitelist is engine-global state: always cleared before the full-page pass.
            _engine.SetVariable("tessedit_char_whitelist", string.Empty);
            List<CoreOcrWord> words;
            using (var result = _engine.Process(pix, _segMode))
            {
                words = TesseractBenchEngine.ReadWords(result, out _);
            }

            if (_mitigation.NumericReRecognition)
            {
                words = ReRecognizeNumeric(pix, page, words);
            }

            if (angle != 0)
            {
                words = words.Select(w => new CoreOcrWord(w.Text, MapBack(w.Bounds, angle, page.Width, page.Height), w.Confidence, w.BlockIndex, w.LineIndex, w.IndexInLine)).ToList();
            }

            return new OcrPageResult(page.PageNumber, page.Width, page.Height, words, Info, Info.AvailableLanguages);
        }
    }

    // Returns the image actually sent to Tesseract (caller owns it) and the rotation line removal applied to it.
    public (Pix Image, double AngleDegrees) Preprocess(PageImage page)
    {
        var pix = TesseractBenchEngine.ToPix(page);
        if (!_mitigation.RemoveRuledLines)
        {
            return (pix, 0);
        }

        using (pix)
        {
            return RemoveRuledLines(pix);
        }
    }

    // Leptonica line removal is horizontal-only: rotate 90° for vertical rules, then rotate back.
    // RemoveLines() also deskews internally without reporting the angle; Deskew(thresh 170, default sweep) runs the same search to recover it.
    internal static (Pix Image, double AngleDegrees) RemoveRuledLines(Pix source)
    {
        var horizontalAngle = SkewAngle(source);
        using var noHorizontal = source.RemoveLines();
        using var rotated = noHorizontal.Rotate90(1);
        var verticalAngle = SkewAngle(rotated);
        using var noVertical = rotated.RemoveLines();
        var result = noVertical.Rotate90(-1);
        if (result.Width != source.Width || result.Height != source.Height || result.Depth != 8)
        {
            result.Dispose();
            throw new BenchmarkException($"Line removal changed geometry: {source.Width}x{source.Height} -> {result.Width}x{result.Height}.");
        }

        // A rotation about the centre is unchanged by conjugation with the 90° turn, so both passes add up.
        return (result, horizontalAngle + verticalAngle);
    }

    private static double SkewAngle(Pix pix)
    {
        using var unused = pix.Deskew(new ScewSweep(4, 7, 1), 2, 170, out var scew);
        return scew.Angle;
    }

    // Undo a clockwise-positive rotation about the image centre (Leptonica convention) and return the axis-aligned bound.
    internal static BoundingBox MapBack(BoundingBox box, double angleDegrees, int width, int height)
    {
        var theta = -angleDegrees * Math.PI / 180;
        double cx = width / 2.0, cy = height / 2.0, cos = Math.Cos(theta), sin = Math.Sin(theta);
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (x, y) in new[] { (box.X, box.Y), (box.Right, box.Y), (box.X, box.Bottom), (box.Right, box.Bottom) })
        {
            var rx = cx + ((x - cx) * cos) - ((y - cy) * sin);
            var ry = cy + ((x - cx) * sin) + ((y - cy) * cos);
            minX = Math.Min(minX, rx);
            minY = Math.Min(minY, ry);
            maxX = Math.Max(maxX, rx);
            maxY = Math.Max(maxY, ry);
        }

        return BoundingBox.FromEdges(
            Math.Clamp((int)Math.Round(minX), 0, width),
            Math.Clamp((int)Math.Round(minY), 0, height),
            Math.Clamp((int)Math.Round(maxX), 0, width),
            Math.Clamp((int)Math.Round(maxY), 0, height));
    }

    internal static bool IsNumericCandidate(string text)
        => text.Any(char.IsAsciiDigit) && text.All(c => NumericWhitelist.Contains(c) || Confusables.Contains(c));

    // Candidate word -> padded region -> SingleLine pass with digit whitelist -> replace in place (may split into several words).
    private List<CoreOcrWord> ReRecognizeNumeric(Pix pix, PageImage page, List<CoreOcrWord> words)
    {
        var output = new List<CoreOcrWord>(words.Count);
        _engine.SetVariable("tessedit_char_whitelist", NumericWhitelist);
        try
        {
            foreach (var word in words)
            {
                if (!IsNumericCandidate(word.Text) || word.Bounds.Width <= 0 || word.Bounds.Height <= 0)
                {
                    output.Add(word);
                    continue;
                }

                _candidates++;
                var region = PaddedRegion(word.Bounds, page.Width, page.Height);
                List<CoreOcrWord> redone;
                using (var result = _engine.Process(pix, region, PageSegMode.SingleLine))
                {
                    redone = TesseractBenchEngine.ReadWords(result, out _);
                }

                if (redone.Count == 0)
                {
                    _empty++;
                    output.Add(word);
                    continue;
                }

                if (redone.Any(w => !Inside(w.Bounds, region)))
                {
                    _outside++;
                }

                if (redone.Count == 1 && redone[0].Text == word.Text)
                {
                    _unchanged++;
                    output.Add(word);
                    continue;
                }

                _replaced++;
                output.AddRange(redone.Select(w => new CoreOcrWord(w.Text, w.Bounds, w.Confidence, word.BlockIndex, word.LineIndex, 0)));
            }
        }
        finally
        {
            _engine.SetVariable("tessedit_char_whitelist", string.Empty);
        }

        return Renumber(output);
    }

    // Small margin so the LSTM sees some background; kept below a typical word gap to avoid pulling in neighbours.
    private static Rect PaddedRegion(BoundingBox box, int pageWidth, int pageHeight)
    {
        var padX = (int)Math.Ceiling(box.Height * 0.25);
        var padY = (int)Math.Ceiling(box.Height * 0.2);
        var x1 = Math.Max(0, box.X - padX);
        var y1 = Math.Max(0, box.Y - padY);
        var x2 = Math.Min(pageWidth, box.X + box.Width + padX);
        var y2 = Math.Min(pageHeight, box.Y + box.Height + padY);
        return new Rect(x1, y1, x2 - x1, y2 - y1);
    }

    private static bool Inside(BoundingBox box, Rect region)
        => box.X >= region.X1 - 1 && box.Y >= region.Y1 - 1 && box.X + box.Width <= region.X2 + 1 && box.Y + box.Height <= region.Y2 + 1;

    private static List<CoreOcrWord> Renumber(List<CoreOcrWord> words)
    {
        var renumbered = new List<CoreOcrWord>(words.Count);
        foreach (var line in words.GroupBy(w => (w.BlockIndex, w.LineIndex)))
        {
            var index = 0;
            renumbered.AddRange(line.Select(w => new CoreOcrWord(w.Text, w.Bounds, w.Confidence, w.BlockIndex, w.LineIndex, index++)));
        }

        return renumbered;
    }

    public void Dispose() => _engine.Dispose();
}
