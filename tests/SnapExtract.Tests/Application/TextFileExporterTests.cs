using System.Text;
using SnapExtract.Application.Export;
using Xunit;

namespace SnapExtract.Tests.Application;

public sealed class TextFileExporterTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("SnapExtract.Tests.");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public async Task Save_WritesUtf8WithoutBomAndWindowsLineBreaks()
    {
        var path = Path.Combine(_directory.FullName, "text.txt");

        await new TextFileExporter().SaveAsync(path, "Vi\u1EC7t Nam\nline 2\r\n\r\nend", TestContext.Current.CancellationToken);

        var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(Encoding.UTF8.GetBytes("Vi\u1EC7t Nam\r\nline 2\r\n\r\nend"), bytes);
    }

    [Fact]
    public async Task Save_ReplacesAnExistingFile()
    {
        var path = Path.Combine(_directory.FullName, "text.txt");
        await File.WriteAllTextAsync(path, "a much longer previous text", TestContext.Current.CancellationToken);

        await new TextFileExporter().SaveAsync(path, "new", TestContext.Current.CancellationToken);

        Assert.Equal("new", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Single(_directory.GetFiles());
    }

    [Fact]
    public async Task Save_WhenTheTargetCannotBeReplaced_ThrowsAndLeavesNoTemporaryFile()
    {
        // A directory at the target path makes the final replace fail on every platform.
        var path = Path.Combine(_directory.FullName, "text.txt");
        Directory.CreateDirectory(path);

        var error = await Record.ExceptionAsync(
            () => new TextFileExporter().SaveAsync(path, "new", TestContext.Current.CancellationToken));

        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Empty(_directory.GetFiles());
    }
}
