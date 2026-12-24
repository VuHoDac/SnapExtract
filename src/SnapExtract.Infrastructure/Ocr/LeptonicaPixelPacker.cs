namespace SnapExtract.Infrastructure.Ocr;

// Leptonica stores rows as 32-bit words, most significant byte first; on little-endian x64 that reverses each 4-byte group.
internal static class LeptonicaPixelPacker
{
    public static int RowBytes(int wordsPerLine) => checked(wordsPerLine * 4);

    // 8 bpp: pixel x lives at byte x ^ 3 of the row.
    public static void PackGray8Row(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        RequireLittleEndian();
        if (destination.Length < AlignToWord(source.Length))
        {
            throw new ArgumentException("Destination row is too short.", nameof(destination));
        }

        destination.Clear();
        for (var x = 0; x < source.Length; x++)
        {
            destination[x ^ 3] = source[x];
        }
    }

    // 32 bpp word is 0xRRGGBBAA -> bytes A,B,G,R; alpha is composited onto white because Tesseract reads RGB only.
    public static void PackBgra32Row(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        RequireLittleEndian();
        if (source.Length % 4 != 0)
        {
            throw new ArgumentException("A Bgra32 row must be a whole number of pixels.", nameof(source));
        }

        if (destination.Length < source.Length)
        {
            throw new ArgumentException("Destination row is too short.", nameof(destination));
        }

        for (var i = 0; i < source.Length; i += 4)
        {
            var alpha = source[i + 3];
            destination[i] = 255;
            destination[i + 1] = OverWhite(source[i], alpha);
            destination[i + 2] = OverWhite(source[i + 1], alpha);
            destination[i + 3] = OverWhite(source[i + 2], alpha);
        }
    }

    // Straight (non-premultiplied) alpha over a white background, rounded.
    public static byte OverWhite(byte channel, byte alpha)
        => (byte)(((channel * alpha) + (255 * (255 - alpha)) + 127) / 255);

    private static int AlignToWord(int bytes) => (bytes + 3) & ~3;

    private static void RequireLittleEndian()
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("Leptonica row packing assumes a little-endian process.");
        }
    }
}
