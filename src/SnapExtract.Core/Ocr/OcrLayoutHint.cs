namespace SnapExtract.Core.Ocr;

// Engine-neutral page layout hint; adapters map it to their segmentation modes (chosen by the Step 3 benchmark).
public enum OcrLayoutHint
{
    Auto,
    SingleColumn,
    SingleBlock,
}
