using SnapExtract.Core.Ocr;

namespace SnapExtract.Infrastructure.Ocr;

// Neutral ISO 639-1 code -> Tesseract model name; only languages measured in the Step 3 benchmark are mapped.
internal static class TesseractLanguages
{
    private static readonly KeyValuePair<OcrLanguage, string>[] Codes =
    [
        new(OcrLanguage.English, "eng"),
        new(OcrLanguage.Vietnamese, "vie"),
    ];

    public static IReadOnlyList<OcrLanguage> Supported { get; } = Codes.Select(c => c.Key).ToArray();

    public static bool TryGetCode(OcrLanguage language, out string code)
    {
        ArgumentNullException.ThrowIfNull(language);

        foreach (var (neutral, tesseract) in Codes)
        {
            if (neutral == language)
            {
                code = tesseract;
                return true;
            }
        }

        code = string.Empty;
        return false;
    }

    public static string ToCode(OcrLanguage language)
        => TryGetCode(language, out var code)
            ? code
            : throw new OcrEngineException($"OCR language '{language.Code}' is not supported by the Tesseract engine.");

    // Request order is kept: Tesseract, like OcrRequest, treats the first language as primary ("vie+eng").
    public static string ToLanguageString(IReadOnlyList<OcrLanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        if (languages.Count == 0)
        {
            throw new ArgumentException("At least one language is required.", nameof(languages));
        }

        return string.Join('+', languages.Select(ToCode));
    }

    public static string ModelFileName(string code) => code + ".traineddata";
}
