using SnapExtract.Core.Settings;

namespace SnapExtract.Core.Abstractions;

public interface ISettingsStore
{
    /// <summary>Loads settings, falling back to defaults for anything not stored.</summary>
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken);
}
