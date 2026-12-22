# Spike 0c - Windows.Data.Pdf rendering

Generated: 2026-12-22 16:48:29 +07:00

| Check | Result | Detail |
|---|---|---|
| Runtime | INFO | .NET 10.0.16, process X64 |
| OS | INFO | Microsoft Windows 10.0.26200 (X64) |
| Package identity | INFO | none (unpackaged) |
| Test PDF | INFO | 1 page A4, Helvetica, 665 bytes (generated) |
| StorageFile.GetFileFromPathAsync + PdfDocument.LoadFromFileAsync | PASS | PageCount=1 |
| PdfDocument.LoadFromStreamAsync (InMemoryRandomAccessStream) | PASS | PageCount=1 |
| PdfDocument.LoadFromStreamAsync (MemoryStream.AsRandomAccessStream) | PASS | PageCount=1 |
| DestinationWidth honoured exactly | FAIL | requested DestinationWidth=2479 px, got 3471x4911 px (ratio 1.400, effective 420 DPI) |
| PdfPage.RenderToStreamAsync at 300 DPI + BitmapDecoder to pixels | PASS | PdfPage.Size=793.3x1122.7 DIP, render+decode 434 ms |
| Display scaling (HKCU AppliedDPI) | INFO | 144 |
| OCR of rendered PDF page (Tesseract fast/eng) finds expected tokens | PASS | all expected tokens found |
| Packaged run (MSIX loose layout) | BLOCKED | Windows Developer Mode is off; Add-AppxPackage -Register needs it. Not substituted. |

## Notes

- Test PDF uses a standard Type1 font with ASCII text; embedded-font and Vietnamese PDFs are not covered by this spike.
