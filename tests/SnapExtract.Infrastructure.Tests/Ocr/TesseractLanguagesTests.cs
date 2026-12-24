using SnapExtract.Core.Ocr;
using SnapExtract.Infrastructure.Ocr;
using Tesseract;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

public sealed class TesseractLanguagesTests
{
    [Theory]
    [InlineData("en", "eng")]
    [InlineData("vi", "vie")]
    [InlineData(" EN ", "eng")]
    [InlineData("Vi", "vie")]
    public void ToCode_MapsNeutralCodeToTesseractModel(string neutral, string expected)
        => Assert.Equal(expected, TesseractLanguages.ToCode(OcrLanguage.FromCode(neutral)));

    [Fact]
    public void ToLanguageString_KeepsRequestOrder()
    {
        Assert.Equal("vie+eng", TesseractLanguages.ToLanguageString([OcrLanguage.Vietnamese, OcrLanguage.English]));
        Assert.Equal("eng+vie", TesseractLanguages.ToLanguageString([OcrLanguage.English, OcrLanguage.Vietnamese]));
        Assert.Equal("vie", TesseractLanguages.ToLanguageString([OcrLanguage.Vietnamese]));
    }

    [Fact]
    public void UnsupportedLanguage_ThrowsOcrEngineExceptionNamingTheCode()
    {
        var ex = Assert.Throws<OcrEngineException>(() => TesseractLanguages.ToLanguageString([OcrLanguage.English, OcrLanguage.FromCode("fr")]));

        Assert.Contains("'fr'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TryGetCode_ReturnsFalseForUnmappedLanguage()
    {
        Assert.False(TesseractLanguages.TryGetCode(OcrLanguage.FromCode("de"), out var code));
        Assert.Equal(string.Empty, code);
    }

    [Fact]
    public void Supported_IsEnglishAndVietnamese()
        => Assert.Equal(new[] { OcrLanguage.English, OcrLanguage.Vietnamese }, TesseractLanguages.Supported.ToArray());

    [Fact]
    public void ModelFileName_UsesTraineddataExtension()
        => Assert.Equal("vie.traineddata", TesseractLanguages.ModelFileName("vie"));

    [Theory]
    [InlineData(OcrLayoutHint.Auto, PageSegMode.Auto, 3)]
    [InlineData(OcrLayoutHint.SingleColumn, PageSegMode.SingleColumn, 4)]
    [InlineData(OcrLayoutHint.SingleBlock, PageSegMode.SingleBlock, 6)]
    public void LayoutHint_MapsToBenchmarkedPageSegMode(OcrLayoutHint hint, PageSegMode expected, int psm)
    {
        var mode = TesseractLayout.ToPageSegMode(hint);

        Assert.Equal(expected, mode);
        Assert.Equal(psm, (int)mode);
    }

    [Fact]
    public void UnknownLayoutHint_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => TesseractLayout.ToPageSegMode((OcrLayoutHint)99));
}
