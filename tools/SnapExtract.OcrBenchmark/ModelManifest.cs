using System.Security.Cryptography;

namespace SnapExtract.OcrBenchmark;

internal sealed record ModelFile(string Variant, string RelativePath, string Repository, string Commit, long Size, string Sha256);

// Pinned model files (commit + size + SHA-256) so every benchmark run uses byte-identical language data.
internal static class ModelManifest
{
    public const string FastCommit = "87416418657359cb625c412a48b6e1d6d41c29bd";
    public const string BestCommit = "e12c65a915945e4c28e237a9b52bc4a8f39a0cec";

    public static IReadOnlyList<ModelFile> Files { get; } =
    [
        new("fast", "eng.traineddata", "tesseract-ocr/tessdata_fast", FastCommit, 4113088, "7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2"),
        new("fast", "vie.traineddata", "tesseract-ocr/tessdata_fast", FastCommit, 531275, "79df64caf7bcfb2a27df5042ecb6121e196eada34da774956995747636d5bfa1"),
        new("fast", "script/Vietnamese.traineddata", "tesseract-ocr/tessdata_fast", FastCommit, 1667794, "30546eea618459e79761f962391e6879778b026ad7b4459a11664a1b654758bd"),
        new("best", "eng.traineddata", "tesseract-ocr/tessdata_best", BestCommit, 15400601, "8280aed0782fe27257a68ea10fe7ef324ca0f8d85bd2fd145d1c2b560bcb66ba"),
        new("best", "vie.traineddata", "tesseract-ocr/tessdata_best", BestCommit, 12435550, "b6b49293d95d0b6dbd8780174627e82c75be957b6f4ed9862155540d6b00bb45"),
        new("best", "script/Vietnamese.traineddata", "tesseract-ocr/tessdata_best", BestCommit, 12435419, "763c04c791888e912efa4a23b55f795baf371bd953697535b1dc9935045c8fd5"),
    ];

    public static void Verify(string modelsRoot)
    {
        var problems = new List<string>();
        foreach (var file in Files)
        {
            var path = Path.Combine(modelsRoot, file.Variant, file.RelativePath);
            if (!File.Exists(path))
            {
                problems.Add($"missing: {file.Variant}/{file.RelativePath}");
                continue;
            }

            using var stream = File.OpenRead(path);
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            if (stream.Length != file.Size || hash != file.Sha256)
            {
                problems.Add($"mismatch: {file.Variant}/{file.RelativePath}");
            }
        }

        if (problems.Count > 0)
        {
            throw new BenchmarkException("Model verification failed (run fetch-models.ps1): " + string.Join("; ", problems));
        }
    }

    // Files a Tesseract language string loads, e.g. "vie+eng" -> vie + eng.
    public static IReadOnlyList<ModelFile> FilesFor(string variant, string tessLanguages)
        => tessLanguages.Split('+')
            .Select(lang => Files.Single(f => f.Variant == variant && f.RelativePath == lang + ".traineddata"))
            .ToArray();
}

internal sealed class BenchmarkException(string message) : Exception(message);
