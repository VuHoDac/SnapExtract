using SnapExtract.Core.History;

namespace SnapExtract.Core.Abstractions;

public interface IHistoryRepository
{
    /// <summary>Saves a processed document atomically; replaces an existing record with the same document id.</summary>
    Task SaveAsync(HistoryRecord record, CancellationToken cancellationToken);

    /// <summary>Lists summaries, newest first.</summary>
    Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Loads the full record, or null if it does not exist.</summary>
    Task<HistoryRecord?> GetAsync(Guid documentId, CancellationToken cancellationToken);

    Task DeleteAsync(Guid documentId, CancellationToken cancellationToken);

    Task ClearAsync(CancellationToken cancellationToken);
}
