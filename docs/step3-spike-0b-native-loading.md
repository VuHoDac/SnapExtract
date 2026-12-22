# Spike 0b - Native Tesseract loading

Generated: 2026-12-22 16:47:52 +07:00

| Check | Result | Detail |
|---|---|---|
| Runtime | INFO | .NET 10.0.16, process X64 |
| OS | INFO | Microsoft Windows 10.0.26200 (X64) |
| Package identity | INFO | none (unpackaged) |
| App base directory | INFO | D:\MS-projects\SnapExtract\tools\SnapExtract.OcrBenchmark\bin\Debug\net10.0-windows10.0.19041.0\win-x64\ |
| TESSDATA_PREFIX | INFO | <unset> |
| Native file deployed: x64\tesseract50.dll | PASS | 2,788,352 bytes |
| Native file deployed: x64\leptonica-1.82.0.dll | PASS | 4,168,192 bytes |
| x86 natives in output | INFO | present (package copies both; packaging must exclude x86) |
| Model files verified (size + SHA-256) | PASS |  |
| TesseractEngine created (datapath = folder containing *.traineddata) | PASS | version 5.0.0, init 70 ms |
| OCR of rendered test line returns expected tokens | PASS | 6 words, mean confidence 0.95, 194 ms |
| Word boxes present | INFO | 6/6 |
| Loaded module | INFO | leptonica-1.82.0.dll -> D:\MS-projects\SnapExtract\tools\SnapExtract.OcrBenchmark\bin\Debug\net10.0-windows10.0.19041.0\win-x64\x64\leptonica-1.82.0.dll |
| Loaded module | INFO | MSVCP140.dll -> C:\Windows\SYSTEM32\MSVCP140.dll |
| Loaded module | INFO | tesseract50.dll -> D:\MS-projects\SnapExtract\tools\SnapExtract.OcrBenchmark\bin\Debug\net10.0-windows10.0.19041.0\win-x64\x64\tesseract50.dll |
| Loaded module | INFO | VCRUNTIME140.dll -> C:\Windows\SYSTEM32\VCRUNTIME140.dll |
| Loaded module | INFO | VCRUNTIME140_1.dll -> C:\Windows\SYSTEM32\VCRUNTIME140_1.dll |
| Packaged run (MSIX loose layout) | BLOCKED | Windows Developer Mode is off; Add-AppxPackage -Register needs it. Not substituted. |

## Notes

- VC++ runtime DLLs were loaded from System32 (machine-wide install). Under MSIX they must come from the Microsoft.VCLibs.140.00.UWPDesktop framework dependency; unverified until the packaged run.
- Datapath: the wrapper's XML docs say 'parent of tessdata', but native Tesseract 5 accepted the folder that directly contains *.traineddata.
