using SnapExtract.Infrastructure.Ocr;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

// Expected bytes follow Leptonica's word layout on little-endian x64 (each 4-byte group reversed).
public sealed class LeptonicaPixelPackerTests
{
    [Fact]
    public void Gray8_PixelsAreByteSwappedWithinEachWordAndPaddingIsZero()
    {
        byte[] source = [1, 2, 3, 4, 5];
        var destination = new byte[8];
        Array.Fill(destination, (byte)0xEE);

        LeptonicaPixelPacker.PackGray8Row(source, destination);

        Assert.Equal(new byte[] { 4, 3, 2, 1, 0, 0, 0, 5 }, destination);
    }

    [Fact]
    public void Gray8_ShortDestinationThrows()
        => Assert.Throws<ArgumentException>(() => LeptonicaPixelPacker.PackGray8Row(new byte[5], new byte[4]));

    [Fact]
    public void Bgra32_OpaquePixelBecomesRgbWord()
    {
        byte[] source = [10, 20, 30, 255];
        var destination = new byte[4];

        LeptonicaPixelPacker.PackBgra32Row(source, destination);

        // Little-endian bytes of 0xRRGGBBAA: A, B, G, R.
        Assert.Equal(new byte[] { 255, 10, 20, 30 }, destination);
    }

    [Fact]
    public void Bgra32_TransparentPixelBecomesWhite()
    {
        byte[] source = [0, 0, 0, 0];
        var destination = new byte[4];

        LeptonicaPixelPacker.PackBgra32Row(source, destination);

        Assert.Equal(new byte[] { 255, 255, 255, 255 }, destination);
    }

    [Theory]
    [InlineData(0, 255, 0)]
    [InlineData(0, 0, 255)]
    [InlineData(0, 128, 127)]
    [InlineData(200, 128, 227)]
    [InlineData(255, 77, 255)]
    public void OverWhite_CompositesStraightAlpha(int channel, int alpha, int expected)
        => Assert.Equal(expected, LeptonicaPixelPacker.OverWhite((byte)channel, (byte)alpha));

    [Fact]
    public void Bgra32_PartialPixelRowThrows()
        => Assert.Throws<ArgumentException>(() => LeptonicaPixelPacker.PackBgra32Row(new byte[6], new byte[8]));

    [Fact]
    public void RowBytes_IsFourBytesPerWord()
        => Assert.Equal(12, LeptonicaPixelPacker.RowBytes(3));
}
