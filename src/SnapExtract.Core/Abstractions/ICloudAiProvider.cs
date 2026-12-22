using SnapExtract.Core.Cloud;

namespace SnapExtract.Core.Abstractions;

// Optional and never invoked automatically; callers obtain CloudConsent from the user for each request.
public interface ICloudAiProvider
{
    string Name { get; }

    /// <summary>True when credentials are present; does not imply the user consented to anything.</summary>
    bool IsConfigured { get; }

    /// <summary>Processes the consented pages. Must reject a request whose consent names a different provider.</summary>
    Task<CloudAiResult> ProcessAsync(CloudAiRequest request, CancellationToken cancellationToken);
}
