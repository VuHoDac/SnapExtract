using SnapExtract.Application.Errors;
using SnapExtract.Application.Import;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;
using Xunit;

namespace SnapExtract.Tests.Application;

public class DocumentImportServiceTests
{
    [Theory]
    [InlineData("scan.png")]
    [InlineData("SCAN.JPG")]
    [InlineData("photo.jpeg")]
    [InlineData("fax.tif")]
    [InlineData("fax.TIFF")]
    [InlineData("old.bmp")]
    public void CanImport_AcceptsSupportedExtensions(string fileName)
    {
        var service = new DocumentImportService([new FakeLoader()]);

        Assert.True(service.CanImport(Path.Combine("C:", "data", fileName)));
    }

    [Theory]
    [InlineData("report.pdf")]
    [InlineData("animation.gif")]
    [InlineData("noextension")]
    [InlineData("")]
    public void CanImport_RejectsOtherFiles(string fileName)
    {
        var service = new DocumentImportService([new FakeLoader()]);

        Assert.False(service.CanImport(fileName));
    }

    [Fact]
    public async Task ImportImageAsync_UnsupportedExtension_ThrowsWithoutCallingLoader()
    {
        var loader = new FakeLoader();
        var service = new DocumentImportService([loader]);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(
            () => service.ImportImageAsync("report.pdf", TestContext.Current.CancellationToken));

        Assert.Equal(AppErrorCode.UnsupportedFile, ex.Code);
        Assert.Equal(0, loader.OpenCount);
    }

    [Fact]
    public async Task ImportImageAsync_ReturnsFirstPageAndDisposesSourceWithDocument()
    {
        var loader = new FakeLoader();
        var service = new DocumentImportService([loader]);

        var imported = await service.ImportImageAsync("scan.png", TestContext.Current.CancellationToken);

        Assert.Equal(1, imported.FirstPage.PageNumber);
        Assert.Equal("scan.png", imported.Document.DisplayName);
        Assert.False(loader.Source!.Disposed);

        await imported.DisposeAsync();
        Assert.True(loader.Source!.Disposed);
    }

    [Fact]
    public async Task ImportImageAsync_RenderFailure_DisposesSource()
    {
        var loader = new FakeLoader { RenderError = ImportErrors.Invalid("scan.png") };
        var service = new DocumentImportService([loader]);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(
            () => service.ImportImageAsync("scan.png", TestContext.Current.CancellationToken));

        Assert.Equal(AppErrorCode.InvalidImage, ex.Code);
        Assert.True(loader.Source!.Disposed);
    }

    private sealed class FakeLoader : IDocumentLoader
    {
        public int OpenCount { get; private set; }

        public FakePageSource? Source { get; private set; }

        public Exception? RenderError { get; init; }

        public bool CanLoad(string filePath) => ImageFormats.IsSupported(filePath);

        public Task<IPageSource> OpenAsync(string filePath, CancellationToken cancellationToken)
        {
            OpenCount++;
            Source = new FakePageSource(Path.GetFileName(filePath), RenderError);
            return Task.FromResult<IPageSource>(Source);
        }
    }

    private sealed class FakePageSource(string fileName, Exception? renderError) : IPageSource
    {
        public bool Disposed { get; private set; }

        public SourceDocument Document { get; } = new(Guid.NewGuid(), fileName, DocumentKind.Image, 1, null);

        public Task<PageImage> RenderPageAsync(int pageNumber, int dpi, CancellationToken cancellationToken)
            => renderError is not null
                ? Task.FromException<PageImage>(renderError)
                : Task.FromResult(new PageImage(pageNumber, 2, 1, 2, PagePixelFormat.Gray8, 96, new byte[2]));

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
