using System.IO;
using System.Runtime.InteropServices;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Tesseract;

namespace SnapExtract.Infrastructure.Ocr;

// Provisional local adapter (Step 3 baseline: fast vie, PSM 3); no engine has passed all gates, so callers depend on IOcrEngine only.
public sealed class TesseractOcrEngine : IOcrEngine
{
    private const string EngineName = "Tesseract";
    private const string NotStartedVersion = "not started";

    private readonly string _modelDirectory;

    // TesseractEngine is not thread-safe: one recognition at a time, the gate is held until the native call returns.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _stateLock = new();
    private volatile OcrEngineInfo _info;
    private TesseractEngine? _engine;
    private string? _engineLanguages;
    private bool _busy;
    private bool _disposed;

    public TesseractOcrEngine(TesseractOcrOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _modelDirectory = options.ModelDirectory;
        _info = CreateInfo(NotStartedVersion);
    }

    // Version reads "not started" until the native engine is first initialised; results always carry the native version.
    public OcrEngineInfo Info => _info;

    public async Task<OcrPageResult> RecognizeAsync(
        PageImage page,
        OcrRequest request,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        var languages = TesseractLanguages.ToLanguageString(request.Languages);
        var segMode = TesseractLayout.ToPageSegMode(request.Layout);
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        lock (_stateLock)
        {
            if (_disposed)
            {
                _gate.Release();
                throw new ObjectDisposedException(GetType().FullName);
            }

            _busy = true;
        }

        // Not tied to the token: once started, the worker must run to its finally to release the gate and engine.
        var work = Task.Run(() => RecognizeExclusive(page, request, languages, segMode, progress, cancellationToken), CancellationToken.None);
        try
        {
            return await work.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!work.IsCompleted)
        {
            // Native recognition cannot be interrupted: the caller is released now, the worker finishes in the background.
            _ = work.ContinueWith(static t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            // A running worker still uses the native engine; it disposes it on exit instead.
            if (!_busy)
            {
                DisposeEngine();
            }
        }
    }

    private OcrPageResult RecognizeExclusive(
        PageImage page,
        OcrRequest request,
        string languages,
        PageSegMode segMode,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            return RecognizeCore(page, request, languages, segMode, progress, cancellationToken);
        }
        finally
        {
            lock (_stateLock)
            {
                _busy = false;
                if (_disposed)
                {
                    DisposeEngine();
                }
            }

            _gate.Release();
        }
    }

    // Flow: start/reuse engine -> copy raw pixels into a Pix -> recognize -> read words -> map to Core.
    private OcrPageResult RecognizeCore(
        PageImage page,
        OcrRequest request,
        string languages,
        PageSegMode segMode,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0d);

        var engine = EnsureEngine(languages, request.Languages);
        progress?.Report(0.1d);
        cancellationToken.ThrowIfCancellationRequested();

        List<RawOcrWord> rawWords;
        try
        {
            using var pix = CreatePix(page);
            cancellationToken.ThrowIfCancellationRequested();
            using var result = engine.Process(pix, segMode);
            rawWords = ReadWords(result, cancellationToken);
        }
        catch (OutOfMemoryException ex)
        {
            throw new OcrEngineException($"There is not enough memory to recognize page {page.PageNumber}.", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OcrEngineException)
        {
            throw new OcrEngineException($"Text recognition failed on page {page.PageNumber}.", ex);
        }

        progress?.Report(0.9d);
        var pageResult = TesseractResultMapper.ToPageResult(
            page.PageNumber, page.Width, page.Height, rawWords, _info, request.Languages);
        progress?.Report(1d);
        return pageResult;
    }

    // Runs only inside the gate; the engine is rebuilt when the language set changes (init costs 0.1–2 s per Step 3).
    private TesseractEngine EnsureEngine(string languages, IReadOnlyList<OcrLanguage> requested)
    {
        if (_engine is not null && _engineLanguages == languages)
        {
            return _engine;
        }

        foreach (var language in requested)
        {
            if (!File.Exists(ModelPath(TesseractLanguages.ToCode(language))))
            {
                throw new OcrEngineException($"OCR language data for '{language.Code}' is not installed.");
            }
        }

        DisposeEngine();
        try
        {
            // LSTM only: the fast/best model sets measured in Step 3 contain no legacy engine data.
            _engine = new TesseractEngine(_modelDirectory, languages, EngineMode.LstmOnly);
        }
        catch (Exception ex)
        {
            // Covers missing/incompatible natives (DllNotFound, BadImageFormat, TypeInitialization) and rejected model files.
            throw new OcrEngineException("The OCR engine could not be started. Its native components or language data may be missing or damaged.", ex);
        }

        _engineLanguages = languages;
        _info = CreateInfo(string.IsNullOrWhiteSpace(_engine.Version) ? "unknown" : _engine.Version);
        return _engine;
    }

    private void DisposeEngine()
    {
        _engine?.Dispose();
        _engine = null;
        _engineLanguages = null;
    }

    private OcrEngineInfo CreateInfo(string version)
        => new(EngineName, version, providesWordConfidence: true, providesWordBounds: true, InstalledLanguages());

    // Languages whose model file is present now; an unreadable or missing folder means none.
    private IEnumerable<OcrLanguage> InstalledLanguages()
    {
        try
        {
            return TesseractLanguages.Supported
                .Where(l => TesseractLanguages.TryGetCode(l, out var code) && File.Exists(ModelPath(code)))
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [];
        }
    }

    private string ModelPath(string code) => Path.Combine(_modelDirectory, TesseractLanguages.ModelFileName(code));

    // Raw pixels only, packed row by row: encoded files never reach Leptonica's decoders.
    private static Pix CreatePix(PageImage page)
    {
        var gray = page.Format == PagePixelFormat.Gray8;
        var pix = Pix.Create(page.Width, page.Height, gray ? 8 : 32);
        try
        {
            pix.XRes = page.Dpi;
            pix.YRes = page.Dpi;

            var data = pix.GetData();
            var rowBytes = LeptonicaPixelPacker.RowBytes(data.WordsPerLine);
            var sourceRowBytes = page.Width * (gray ? 1 : 4);
            var buffer = new byte[rowBytes];
            var pixels = page.Pixels.Span;

            for (var y = 0; y < page.Height; y++)
            {
                var row = pixels.Slice(y * page.Stride, sourceRowBytes);
                if (gray)
                {
                    LeptonicaPixelPacker.PackGray8Row(row, buffer);
                }
                else
                {
                    LeptonicaPixelPacker.PackBgra32Row(row, buffer);
                }

                Marshal.Copy(buffer, 0, data.Data + ((nint)y * rowBytes), rowBytes);
            }

            return pix;
        }
        catch
        {
            pix.Dispose();
            throw;
        }
    }

    // Word-level walk; block/line ordinals advance on the iterator's "beginning of" flags (same reading as the Step 3 benchmark).
    private static List<RawOcrWord> ReadWords(Page result, CancellationToken cancellationToken)
    {
        // GetIterator triggers the actual recognition: this is the long, non-interruptible native call.
        using var iterator = result.GetIterator();
        cancellationToken.ThrowIfCancellationRequested();

        var words = new List<RawOcrWord>();
        int block = -1, line = -1;
        iterator.Begin();
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (iterator.IsAtBeginningOf(PageIteratorLevel.Block))
            {
                block++;
            }

            if (iterator.IsAtBeginningOf(PageIteratorLevel.TextLine))
            {
                line++;
            }

            var text = iterator.GetText(PageIteratorLevel.Word);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            RawBox? box = iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var rect)
                ? new RawBox(rect.X1, rect.Y1, rect.X2, rect.Y2)
                : null;

            words.Add(new RawOcrWord(
                text,
                box,
                iterator.GetConfidence(PageIteratorLevel.Word),
                Math.Max(0, block),
                Math.Max(0, line)));
        }
        while (iterator.Next(PageIteratorLevel.Word));

        return words;
    }
}
