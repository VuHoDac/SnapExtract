using SnapExtract.Core.Ocr;
using Tesseract;

namespace SnapExtract.Infrastructure.Ocr;

internal static class TesseractLayout
{
    // Modes measured in Step 3: Auto = PSM 3 (provisional baseline), SingleColumn = PSM 4, SingleBlock = PSM 6.
    public static PageSegMode ToPageSegMode(OcrLayoutHint hint) => hint switch
    {
        OcrLayoutHint.Auto => PageSegMode.Auto,
        OcrLayoutHint.SingleColumn => PageSegMode.SingleColumn,
        OcrLayoutHint.SingleBlock => PageSegMode.SingleBlock,
        _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, "Unknown layout hint."),
    };
}
