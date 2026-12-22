namespace SnapExtract.Core.Abstractions;

// Implementations must encrypt at rest and must never log or echo secret values.
public interface ISecretStore
{
    /// <summary>Returns the secret, or null if none is stored under <paramref name="name"/>.</summary>
    Task<string?> GetAsync(string name, CancellationToken cancellationToken);

    Task SetAsync(string name, string secret, CancellationToken cancellationToken);

    Task DeleteAsync(string name, CancellationToken cancellationToken);
}
