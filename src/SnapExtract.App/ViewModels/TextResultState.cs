namespace SnapExtract.App.ViewModels;

// Outcome of the latest OCR run; an earlier result can still be shown while Running, Failed or Cancelled.
public enum TextResultState
{
    Empty,
    Running,
    Success,
    NoText,
    Failed,
    Cancelled,
}
