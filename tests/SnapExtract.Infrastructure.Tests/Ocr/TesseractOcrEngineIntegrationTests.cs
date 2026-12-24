using System.IO;
using System.Security.Cryptography;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Ocr;
using SnapExtract.Infrastructure.Ocr;
using Tesseract;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

// Runs the shared contract on the real engine and the models deployed to the test output; a missing file fails, never skips.
public sealed class TesseractOcrEngineIntegrationTests : OcrEngineContractTests
{
    // Same pins as docs/tessdata-sources.md and the VerifyTessdata build target.
    [Theory]
    [InlineData("eng.traineddata", 4113088, "7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2")]
    [InlineData("vie.traineddata", 531275, "79df64caf7bcfb2a27df5042ecb6121e196eada34da774956995747636d5bfa1")]
    public void DeployedModel_MatchesPinnedHash(string fileName, long expectedSize, string expectedSha256)
    {
        using var stream = File.OpenRead(Path.Combine(new TesseractOcrOptions().ModelDirectory, fileName));

        Assert.Equal(expectedSize, stream.Length);
        Assert.Equal(expectedSha256, Convert.ToHexStringLower(SHA256.HashData(stream)));
    }

    [Fact]
    public async Task Info_ReportsNativeVersionAfterFirstUse()
    {
        using var engine = CreateEngine();
        Assert.Equal("not started", engine.Info.Version);

        var result = await engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), null, TestContext.Current.CancellationToken);

        Assert.NotEqual("not started", result.Engine.Version);
        Assert.Equal(result.Engine.Version, engine.Info.Version);
    }

    [Fact]
    public async Task OverlappingCalls_AreSerializedAndBothComplete()
    {
        using var engine = CreateEngine();
        var request = new OcrRequest([OcrLanguage.English]);
        var ct = TestContext.Current.CancellationToken;
        var firstPage = RenderText("First 11111", transparent: false);
        var secondPage = RenderText("Second 22222", transparent: false);
        using var hold = new HoldingProgress(ct);

        // The first call is held inside the engine, so the second is guaranteed to overlap it.
        var first = engine.RecognizeAsync(firstPage, request, hold, ct);
        Task<OcrPageResult> second;
        try
        {
            await hold.Entered.WaitAsync(TimeSpan.FromSeconds(60), ct);
            second = engine.RecognizeAsync(secondPage, request, null, ct);
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
        }
        finally
        {
            hold.Release();
        }

        var results = await Task.WhenAll(first, second);

        Assert.Contains("11111", results[0].ToPlainText(), StringComparison.Ordinal);
        Assert.Contains("22222", results[1].ToPlainText(), StringComparison.Ordinal);
    }

    // TesseractException means native Tesseract ran and rejected the file; missing DLLs raise a different inner exception.
    [Fact]
    public async Task DamagedModel_ThrowsOcrEngineExceptionWithoutPath()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SnapExtract.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(Path.Combine(directory, "eng.traineddata"), [1, 2, 3]);
            using var engine = new TesseractOcrEngine(new TesseractOcrOptions { ModelDirectory = directory });

            var ex = await Assert.ThrowsAsync<OcrEngineException>(
                () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), null, TestContext.Current.CancellationToken));

            Assert.IsType<TesseractException>(ex.InnerException);
            Assert.DoesNotContain(directory, ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Default options on purpose: the tests use the same tessdata location as the application.
    protected override IOcrEngine CreateEngine() => new TesseractOcrEngine(new TesseractOcrOptions());

    // Blocks the engine's worker inside its first progress report until released.
    private sealed class HoldingProgress(CancellationToken cancellationToken) : IProgress<double>, IDisposable
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _released = new();

        public Task Entered => _entered.Task;

        public void Release() => _released.Set();

        public void Report(double value)
        {
            _entered.TrySetResult();
            _released.Wait(cancellationToken);
        }

        public void Dispose() => _released.Dispose();
    }
}
