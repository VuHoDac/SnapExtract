using SnapExtract.Core.Export;
using SnapExtract.Core.Tables;

namespace SnapExtract.Core.Abstractions;

// One implementation per format (CSV in Application, XLSX in Infrastructure).
public interface IExportService
{
    ExportFormat Format { get; }

    /// <summary>Writes the tables to <paramref name="destination"/>; the caller owns and disposes the stream.</summary>
    Task ExportAsync(
        IReadOnlyList<ExtractedTable> tables,
        Stream destination,
        TableExportOptions options,
        CancellationToken cancellationToken);
}
