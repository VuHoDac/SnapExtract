namespace SnapExtract.Core.Ocr;

public sealed record OcrEngineInfo
{
    public OcrEngineInfo(
        string name,
        string version,
        bool providesWordConfidence,
        bool providesWordBounds,
        IEnumerable<OcrLanguage> availableLanguages)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentNullException.ThrowIfNull(availableLanguages);

        Name = name;
        Version = version;
        ProvidesWordConfidence = providesWordConfidence;
        ProvidesWordBounds = providesWordBounds;
        AvailableLanguages = availableLanguages.Distinct().ToArray();
    }

    public string Name { get; }
    public string Version { get; }
    public bool ProvidesWordConfidence { get; }
    public bool ProvidesWordBounds { get; }

    // Languages whose model data is actually installed, not merely supported by the engine in general.
    public IReadOnlyList<OcrLanguage> AvailableLanguages { get; }

    public bool SupportsAll(IEnumerable<OcrLanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        return languages.All(l => AvailableLanguages.Contains(l));
    }
}
