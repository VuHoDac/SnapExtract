namespace SnapExtract.Core.Ocr;

public sealed record OcrRequest
{
    public OcrRequest(IEnumerable<OcrLanguage> languages, OcrLayoutHint layout = OcrLayoutHint.Auto)
    {
        ArgumentNullException.ThrowIfNull(languages);

        var list = languages.ToArray();
        if (list.Any(l => l is null))
        {
            throw new ArgumentException("Languages must not contain null.", nameof(languages));
        }

        list = list.Distinct().ToArray();
        if (list.Length == 0)
        {
            throw new ArgumentException("At least one language is required.", nameof(languages));
        }

        if (!Enum.IsDefined(layout))
        {
            throw new ArgumentOutOfRangeException(nameof(layout), layout, "Unknown layout hint.");
        }

        Languages = list;
        Layout = layout;
    }

    // Order is significant: the first entry is the primary language for engines that weight models.
    public IReadOnlyList<OcrLanguage> Languages { get; }

    public OcrLayoutHint Layout { get; }
}
