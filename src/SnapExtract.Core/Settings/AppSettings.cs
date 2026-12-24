using SnapExtract.Core.Ocr;

namespace SnapExtract.Core.Settings;

// Secrets (API keys) are deliberately absent: they live only in ISecretStore.
public sealed record AppSettings
{
    // English is the default because Europe and the Americas are the primary markets, not because of benchmark results.
    public IReadOnlyList<OcrLanguage> OcrLanguages
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Count == 0 || value.Any(l => l is null))
            {
                throw new ArgumentException("At least one non-null OCR language is required.", nameof(value));
            }

            field = value.Distinct().ToArray();
        }
    } = [OcrLanguage.English];

    // When false, nothing from processed documents is written to SQLite.
    public bool KeepHistory { get; init; } = true;

    public float LowConfidenceThreshold
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1f);
            field = value;
        }
    } = 0.6f;

    // Rasterisation DPI for PDF pages; bounded to keep memory per page predictable.
    public int PdfRenderDpi
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 72);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 600);
            field = value;
        }
    } = 300;

    public char CsvDelimiter
    {
        get;
        init
        {
            if (value is '"' or '\r' or '\n')
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Delimiter must not be a quote or line break.");
            }

            field = value;
        }
    } = ',';
}
