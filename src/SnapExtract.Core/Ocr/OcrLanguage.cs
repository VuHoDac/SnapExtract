namespace SnapExtract.Core.Ocr;

// Neutral ISO 639-1 code ("en", "vi"); each engine adapter maps it to its own identifier (e.g. "vie").
public sealed record OcrLanguage
{
    private OcrLanguage(string code) => Code = code;

    public static OcrLanguage English { get; } = new("en");
    public static OcrLanguage Vietnamese { get; } = new("vi");

    public string Code { get; }

    public static OcrLanguage FromCode(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        var normalized = code.Trim().ToLowerInvariant();
        if (normalized.Length != 2 || !normalized.All(char.IsAsciiLetterLower))
        {
            throw new ArgumentException($"'{code}' is not an ISO 639-1 language code.", nameof(code));
        }

        return new OcrLanguage(normalized);
    }

    public override string ToString() => Code;
}
