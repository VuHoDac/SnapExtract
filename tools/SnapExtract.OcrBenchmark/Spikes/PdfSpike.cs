using System.Diagnostics;
using SnapExtract.Core.Documents;
using SnapExtract.OcrBenchmark.Engines;
using Tesseract;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
using Windows.Storage;
using Windows.Storage.Streams;

namespace SnapExtract.OcrBenchmark.Spikes;

// Plan v2 spike 0c: can Windows.Data.Pdf open and rasterise a PDF from this process, and is the output OCR-usable?
internal static class PdfSpike
{
    private const int RenderDpi = 300;
    private static readonly string[] Lines = ["SnapExtract PDF spike", "Invoice INV-2026-000184", "Total due 4,454.04"];

    public static int Run(string modelsRoot, string workDir, string? reportPath)
    {
        var report = new SpikeReport("Spike 0c - Windows.Data.Pdf rendering");
        report.Info("Runtime", RuntimeEnvironment.Runtime);
        report.Info("OS", RuntimeEnvironment.OsDescription);
        report.Info("Package identity", RuntimeEnvironment.PackageIdentity());

        Directory.CreateDirectory(workDir);
        var pdfPath = Path.Combine(Path.GetFullPath(workDir), "spike.pdf");
        var pdfBytes = MinimalPdf.Create(Lines);
        File.WriteAllBytes(pdfPath, pdfBytes);
        report.Info("Test PDF", $"1 page A4, Helvetica, {pdfBytes.Length} bytes (generated)");

        PdfDocument? document = null;

        Probe(report, "StorageFile.GetFileFromPathAsync + PdfDocument.LoadFromFileAsync", () =>
        {
            document = Wait(async () =>
            {
                var file = await StorageFile.GetFileFromPathAsync(pdfPath);
                return await PdfDocument.LoadFromFileAsync(file);
            });
            return $"PageCount={document.PageCount}";
        });

        Probe(report, "PdfDocument.LoadFromStreamAsync (InMemoryRandomAccessStream)", () =>
        {
            var doc = Wait(async () =>
            {
                var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(CryptographicBuffer.CreateFromByteArray(pdfBytes));
                stream.Seek(0);
                return await PdfDocument.LoadFromStreamAsync(stream);
            });
            document ??= doc;
            return $"PageCount={doc.PageCount}";
        });

        Probe(report, "PdfDocument.LoadFromStreamAsync (MemoryStream.AsRandomAccessStream)", () =>
        {
            var doc = Wait(async () => await PdfDocument.LoadFromStreamAsync(new MemoryStream(pdfBytes).AsRandomAccessStream()));
            document ??= doc;
            return $"PageCount={doc.PageCount}";
        });

        if (document is null)
        {
            report.Blocked("Render + OCR", "no PdfDocument could be loaded");
            report.Write(reportPath);
            return 1;
        }

        var loaded = document;
        PageImage? image = null;
        Probe(report, $"PdfPage.RenderToStreamAsync at {RenderDpi} DPI + BitmapDecoder to pixels", () =>
        {
            var stopwatch = Stopwatch.StartNew();
            var (width, height, bgra, sizeDip) = Wait(() => RenderPage(loaded, 0, RenderDpi));
            var gray = new byte[width * height];
            for (var i = 0; i < gray.Length; i++)
            {
                gray[i] = (byte)(((bgra[(i * 4) + 2] * 299) + (bgra[(i * 4) + 1] * 587) + (bgra[i * 4] * 114) + 500) / 1000);
            }

            // Effective DPI from the actual bitmap, not from the requested size.
            var requestedWidth = (uint)Math.Round(sizeDip.Width * RenderDpi / 96.0);
            var effectiveDpi = (int)Math.Round(width / (sizeDip.Width / 96.0));
            image = new PageImage(1, width, height, width, PagePixelFormat.Gray8, effectiveDpi, gray);

            var sizeCheck = $"requested DestinationWidth={requestedWidth} px, got {width}x{height} px (ratio {width / (double)requestedWidth:F3}, effective {effectiveDpi} DPI)";
            if (width == requestedWidth)
            {
                report.Pass("DestinationWidth honoured exactly", sizeCheck);
            }
            else
            {
                report.Fail("DestinationWidth honoured exactly", sizeCheck);
            }

            return $"PdfPage.Size={sizeDip.Width:F1}x{sizeDip.Height:F1} DIP, render+decode {stopwatch.Elapsed.TotalMilliseconds:F0} ms";
        });

        report.Info("Display scaling (HKCU AppliedDPI)", Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop\WindowMetrics", "AppliedDPI", null)?.ToString() ?? "unknown");

        if (image is { } rendered)
        {
            Probe(report, "OCR of rendered PDF page (Tesseract fast/eng) finds expected tokens", () =>
            {
                using var engine = new TesseractBenchEngine(modelsRoot, "fast", "eng", PageSegMode.Auto);
                var text = engine.Recognize(rendered).ToPlainText();
                var expected = new[] { "INV-2026-000184", "4,454.04", "SnapExtract" };
                var missing = expected.Where(e => !text.Contains(e, StringComparison.Ordinal)).ToArray();
                return missing.Length == 0 ? "all expected tokens found" : throw new BenchmarkException("missing tokens: " + string.Join(", ", missing));
            });
        }

        RuntimeEnvironment.ReportPackagedCase(report);
        report.Note("Test PDF uses a standard Type1 font with ASCII text; embedded-font and Vietnamese PDFs are not covered by this spike.");
        report.Write(reportPath);
        return report.AllPassed ? 0 : 1;
    }

    private static async Task<(int Width, int Height, byte[] Bgra, Windows.Foundation.Size SizeDip)> RenderPage(PdfDocument document, uint index, int dpi)
    {
        using var page = document.GetPage(index);
        var size = page.Size;
        var options = new PdfPageRenderOptions { DestinationWidth = (uint)Math.Round(size.Width * dpi / 96.0) };

        using var output = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(output, options);
        output.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(output);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var buffer = new Windows.Storage.Streams.Buffer((uint)(bitmap.PixelWidth * bitmap.PixelHeight * 4));
        bitmap.CopyToBuffer(buffer);
        CryptographicBuffer.CopyToByteArray(buffer, out var bytes);
        return (bitmap.PixelWidth, bitmap.PixelHeight, bytes, size);
    }

    // WinRT async completes on the thread pool; never block the STA thread on it.
    private static T Wait<T>(Func<Task<T>> action) => Task.Run(action).GetAwaiter().GetResult();

    private static void Probe(SpikeReport report, string check, Func<string> action)
    {
        try
        {
            report.Pass(check, action());
        }
        catch (Exception ex)
        {
            report.Fail(check, ex);
        }
    }
}
