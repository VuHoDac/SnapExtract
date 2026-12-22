using SnapExtract.Core.Ocr;
using Xunit;

namespace SnapExtract.Tests.Core;

public class OcrValueObjectTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(87.5f, 0.875f)]
    [InlineData(100f, 1f)]
    [InlineData(-1f, 0f)]
    [InlineData(100.4f, 1f)]
    public void Confidence_FromPercentage_NormalizesAndClamps(float percentage, float expected)
    {
        Assert.Equal(expected, Confidence.FromPercentage(percentage).Value, 5);
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void Confidence_RejectsOutOfRange(float value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Confidence(value));
    }

    [Fact]
    public void Confidence_FromPercentage_RejectsNaN()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Confidence.FromPercentage(float.NaN));
    }

    [Fact]
    public void BoundingBox_ComputesEdgesCentreAndUnion()
    {
        var a = new BoundingBox(10, 20, 30, 40);
        var b = BoundingBox.FromEdges(5, 50, 25, 70);

        Assert.Equal(40, a.Right);
        Assert.Equal(60, a.Bottom);
        Assert.Equal(25.0, a.CenterX);
        Assert.Equal(40.0, a.CenterY);
        Assert.Equal(BoundingBox.FromEdges(5, 20, 40, 70), a.Union(b));
    }

    [Fact]
    public void BoundingBox_RejectsNegativeSize()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundingBox(0, 0, -1, 5));
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData(" VI ", "vi")]
    public void OcrLanguage_FromCode_Normalizes(string input, string expected)
    {
        Assert.Equal(expected, OcrLanguage.FromCode(input).Code);
    }

    [Fact]
    public void OcrLanguage_FromCode_EqualsWellKnownInstance()
    {
        Assert.Equal(OcrLanguage.Vietnamese, OcrLanguage.FromCode("vi"));
    }

    [Theory]
    [InlineData("vie")]
    [InlineData("e1")]
    [InlineData("")]
    public void OcrLanguage_FromCode_RejectsEngineSpecificOrInvalidCodes(string code)
    {
        Assert.ThrowsAny<ArgumentException>(() => OcrLanguage.FromCode(code));
    }

    [Fact]
    public void OcrRequest_RemovesDuplicatesAndKeepsPrimaryFirst()
    {
        var request = new OcrRequest([OcrLanguage.Vietnamese, OcrLanguage.English, OcrLanguage.FromCode("vi")]);

        Assert.Equal(new[] { OcrLanguage.Vietnamese, OcrLanguage.English }, request.Languages);
    }

    [Fact]
    public void OcrRequest_RequiresAtLeastOneLanguage()
    {
        Assert.Throws<ArgumentException>(() => new OcrRequest([]));
    }
}
