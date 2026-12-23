# Option C - Alternative OCR engine: PaddleOCR on ONNX Runtime

> **Historical record (2026-12-23).** These are historical benchmark results. After the decision gate (Option 1: drop PaddleOCR), the PaddleOCR benchmark implementation and the downloaded models were removed from the active repository, so the original reproduction commands (`fetch-paddle-models.ps1`, `alt-engine`, `paddle-diagnose`) are no longer available. The recorded results and measurements are preserved unchanged for historical reference. No PaddleOCR engine is selected for SnapExtract. The raw data is in `ocr-benchmark-paddleocr-raw.csv`, which is left unchanged because a comment line would break CSV parsing.

Status: **evaluation complete, stopped at the OCR engine decision gate.** No engine is selected; no production code, Core contract, threshold or Tesseract benchmark was changed; nothing is committed.

Measured data: [ocr-benchmark-paddleocr.md](ocr-benchmark-paddleocr.md) (generated) and [ocr-benchmark-paddleocr-raw.csv](ocr-benchmark-paddleocr-raw.csv) (480 page rows). Every number below comes from those files or from the commands in section 5. Nothing is estimated.

## 1. Summary

| Question | Answer |
|---|---|
| Can PaddleOCR be evaluated reliably on Windows x64? | Yes. The official PaddlePaddle ONNX exports run on `Microsoft.ML.OnnxRuntime` 1.32.0 (CPU) in-process from .NET 10, with no Python. There is no blocker. |
| Does it outperform Tesseract overall? | **No.** It is much better on English text and on numbers (the v5 latin pair is the only configuration that passes the numeric gate). It is much worse on Vietnamese, confidence, latency and memory. |
| Vietnamese diacritics | **Structurally unreachable.** The recognition dictionaries of every published PaddleOCR model tested lack 88-92 of the 134 precomposed Vietnamese letters (all hook-above and dot-below forms, among others). That alone puts the Vietnamese CER floor at 9.8-11.6%, against a gate of ≤ 4%. Only 36-48% of marked letters come out exactly right, against 95.4% for Tesseract. |
| Numeric | v5 mobile + latin: 99.07% (PASS). v6 tiny 97.66%, v6 small 96.26%, Tesseract 91.59%, Tesseract +num 96.73%. |
| Confidence | Not usable as a review signal. Recall of wrong words at 0.6 is 0.26-0.70%, and letters the model cannot represent are deleted at confidence 1.00. |
| Latency / memory | Median per 300 DPI page: 3.7-6.9 s (gate ≤ 3 s; Tesseract 0.6 s). Peak working set: 2.8-3.7 GB (Tesseract 0.28 GB). |
| Licenses | Commercial use is permitted. Models are Apache-2.0, ONNX Runtime is MIT, and the PaddleOCR reference pipeline is Apache-2.0. Obligations are listed in section 3. |

## 2. Feasibility

### What was evaluated

| Config | Detection | Recognition | Model bytes | Why |
|---|---|---|---|---|
| paddle-v5-mobile-latin | PP-OCRv5_mobile_det | latin_PP-OCRv5_mobile_rec | 12.28 MB | The model PaddleOCR 3.x documents for Vietnamese (`lang='vi'` → latin). |
| paddle-v6-tiny | PP-OCRv6_tiny_det | PP-OCRv6_tiny_rec | 6.01 MB | The smallest official pair. |
| paddle-v6-small | PP-OCRv6_small_det | PP-OCRv6_small_rec | 29.75 MB | The smallest pair with the widest dictionary (18,708 characters). |

PP-OCRv6 **medium** was not run. Its recognition dictionary is identical to small's, so it has the same Vietnamese floor, and the models are larger (59.4 MB det + 73.3 MB rec). Server models were not considered for an offline desktop app.

**Smallest practical model.** v6 tiny (6.0 MB) is the smallest model, but it is the worst on Vietnamese: it lacks even `ơ` and `ư`, and its DER is 57%. If PaddleOCR were pursued for English and numeric only, v5 mobile + latin (12.3 MB) gives the best numeric result. No published PaddleOCR model meets the Vietnamese requirement at any size tested.

### How it runs

- `tools/SnapExtract.OcrBenchmark/Engines/PaddleOnnxBenchEngine.cs` (benchmark only) re-implements the documented PaddleOCR text pipeline in C#:
  - Detection: DB detection with the `limit_type=min`, side 64, max 4000 resize, and the thresholds from each model's `inference.yml`.
  - Box processing: min-area boxes, unclip, and `sorted_boxes` reading order.
  - Recognition: perspective line crops, the 90° rotation PaddleOCR applies to tall crops, and CTC greedy decoding.
- Models are pinned by commit and verified by size and SHA-256 (`fetch-paddle-models.ps1`, `PaddleManifest.cs`).
- The class-count guard checks the dictionary length (plus blank and space) against each model's output classes at load.
- Words, word boxes and word confidences are **derived**, because PaddleOCR emits lines:
  - Words: split on the space class.
  - Boxes: the CTC timestep window, tightened to ink.
  - Confidence: the mean of per-character max probabilities.
  - Box coverage is 100% for all configurations.

### Fidelity caveat (important)

The pipeline is a re-implementation. It was **not** cross-checked against the official Python `paddleocr` output on the same images, because that would need a Python/PaddlePaddle install, which is outside the benchmark project's isolation. Known deviations:

- 8-connected components instead of `cv2.findContours`.
- Bilinear instead of bicubic crop sampling.
- No document orientation, unwarping or text-line orientation models.

How much this caveat matters per conclusion:

- **Vietnamese:** the conclusion does not depend on fidelity. It follows from the model dictionaries, which are deterministic.
- **English CER:** already near 0, so fidelity hardly matters.
- **Numeric, column merges, latency, memory and confidence:** could differ under the official runtime. In particular, I cannot determine whether the merged columns on `en-expenses` (`1,284.6018,715.40`) come from the model or from this adapter.

## 3. License and deployment assessment

### Licenses (verified 2026-12-23)

| Component | License | Evidence | Commercial use |
|---|---|---|---|
| 6 model repos used (`PaddlePaddle/PP-OCRv5_mobile_det_onnx`, `latin_PP-OCRv5_mobile_rec_onnx`, `PP-OCRv6_{tiny,small}_{det,rec}_onnx`) | Apache-2.0 | Hugging Face API `https://huggingface.co/api/models/PaddlePaddle/<repo>/revision/<pinned commit>`: `cardData.license = apache-2.0`, `gated = false`, `private = false` for all 6 at the pinned commits. Repos: https://huggingface.co/PaddlePaddle | Yes. The license is declared in the model card metadata only: the repos contain no LICENSE/NOTICE file. Training-data provenance is not stated in the repos and was not verified. |
| PaddleOCR (pipeline whose algorithm was re-implemented) | Apache-2.0 | https://github.com/PaddlePaddle/PaddleOCR/blob/main/LICENSE (GitHub license API: `Apache-2.0`) | Yes. No PaddleOCR code is shipped. Attribution is advisable if a production port follows its pipeline. |
| Paddle2ONNX (produced the ONNX exports) | Apache-2.0 | https://github.com/PaddlePaddle/Paddle2ONNX/blob/develop/LICENSE | Not shipped. |
| Microsoft.ML.OnnxRuntime 1.32.0 (+ `.Managed`) | MIT | Package `LICENSE` ("MIT License, Copyright (c) Microsoft Corporation"), nuspec `<license type="file">`; https://github.com/microsoft/onnxruntime/blob/main/LICENSE | Yes. The package's `ThirdPartyNotices.txt` (6,325 lines: protobuf, Eigen, abseil, oneDNN, re2, flatbuffers, and others) must ship with the app. |
| System.Numerics.Tensors 9.0.0 (transitive) | MIT (.NET) | Dependency of `Microsoft.ML.OnnxRuntime.Managed` 1.32.0 nuspec | Yes. |

**Obligations if adopted:**

- Ship the Apache-2.0 license text for the models.
- Ship the ONNX Runtime MIT notice and its ThirdPartyNotices.
- Keep the attribution for the models.

**Telemetry: a privacy item, not a license item.** The package's `Privacy.md` says ONNX Runtime official builds collect trace events and that telemetry is "ON by default".

- In the shipped `win-x64/onnxruntime.dll`, static inspection found no WinHTTP import and no `ORT_DISABLE_TELEMETRY` string, but did find a TraceLogging reference. That is consistent with the Windows ETW/TraceLogging backend (OS-consented diagnostic data) rather than an in-process HTTPS uploader. This is indirect evidence; network behaviour was not traced.
- A production adapter must call `OrtEnv.Instance().DisableTelemetryEvents()`. The benchmark engine now does this, plus `ORT_DISABLE_TELEMETRY=1`. That change came **after** the measured run; a re-check reproduced the same per-document results.
- The benchmark processed only the synthetic corpus, and the docs say model metadata is not uploaded.

### Native dependencies and footprint (win-x64)

| | Tesseract (current) | PaddleOCR on ONNX Runtime |
|---|---|---|
| Native DLLs | `tesseract50.dll` 2.79 MB, `leptonica-1.82.0.dll` 4.17 MB | `onnxruntime.dll` 20.60 MB, `onnxruntime_providers_shared.dll` 0.02 MB |
| Managed DLLs | Tesseract wrapper | `Microsoft.ML.OnnxRuntime.dll` 0.25 MB, `System.Numerics.Tensors.dll` 0.41 MB |
| Models | `vie.traineddata` 0.51 MB | 6.01 MB (v6 tiny) - 29.75 MB (v6 small); 12.28 MB (v5 latin) |
| VC++ runtime imports | MSVCP140, VCRUNTIME140, VCRUNTIME140_1 | MSVCP140, MSVCP140_1, VCRUNTIME140, VCRUNTIME140_1 (same VC++ 2015-2022 redistributable family; ORT docs: "Windows builds require Visual C++ 2019 runtime") |
| Other imports | WS2_32, USER32, GDI32 | ADVAPI32, dbghelp, SETUPAPI, dxgi; delay-load SHELL32 |
| Added install size vs today | - | about +21.3 MB runtime plus 6-30 MB models |
| Other RIDs in package | - | win-arm64, linux, osx, android, ios (NuGet package 175.85 MB; only win-x64 is copied for this RID) |

### Memory (measured)

Peak working set of one benchmark process recognising the 8 Phase A pages (300 DPI clean), including the WPF corpus rendering. Peaks were read with `Process.PeakWorkingSet64`, polled every 100 ms.

| Process | Peak working set |
|---|---|
| Tesseract fast vie PSM 3 (`diagnose`) | 276 MB |
| paddle-v6-tiny (`paddle-diagnose`) | 2,782 MB |
| paddle-v6-small | 3,530 MB |
| paddle-v5-mobile-latin | 3,708 MB |

The likely cause is unverified. PaddleOCR's documented resize does not shrink a 2480×3508 page, so detection runs at full page resolution on ORT's default arena allocator. Lower memory would need a different detection resize or ORT memory options. Either would change the pipeline under test, so neither was tried.

### MSIX implications

- **Natives:** `onnxruntime.dll` is a plain Win32 DLL loaded from the app directory, the same pattern as the Tesseract natives. Spike 0b showed in-app native loading works unpackaged. The packaged (MSIX) run is still **blocked** (Developer Mode off), so packaged loading is unverified for both engines.
- **VC++ runtime:** the same requirement as Tesseract, so no new prerequisite class. Under MSIX, all of MSVCP140, MSVCP140_1, VCRUNTIME140 and VCRUNTIME140_1 must come from the `Microsoft.VCLibs.140.00.UWPDesktop` framework dependency (or app-local copies). That is already an open item from spike 0b.
- **Package size:** grows by about 27-51 MB uncompressed, depending on the model.
- **Model files:** read-only content in the package (no download at runtime), pinned by SHA-256.
- **Memory:** a 2.8-3.7 GB peak per page batch is a deployment risk on 8 GB office machines.
- **Telemetry:** must be disabled in code; see the licenses section above.

## 4. Baseline comparison (Phase A: 300 DPI clean, gate corpus)

All rows come from one run on the unchanged corpus, ground truth, DPI and degradation variants, metrics and thresholds. The Tesseract rows reproduce the archived Step 3 baseline:

- 95/96 `tess-fast-vie-psm3` rows are identical on all accuracy columns. The one difference is `en-invoice`, 150 DPI clean, Phase B.
- The Phase A row equals `docs/ocr-benchmark.md` on every accuracy metric.
- Latency differs between runs: the archived Phase A median was 1172 ms, this run 626 ms. Compare latency only within one run.

| Config | CER EN | CER VI | CER Mixed | DER | Marked-letter exact | Numeric | Boxes | Conf recall @0.6 (precision) | Median ms | P95 ms | Peak WS | Gates met |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| a. tess-fast-vie-psm3 (baseline) | 1.76% | **1.81%** | **0.27%** | 4.50% | **95.36%** | 91.59% | 100% | **25.56% (41.82%)** | **626** | 791 | **276 MB** | 4/7 |
| b. tess-fast-vie-psm3+num | 1.47% | 1.58% | 0.27% | 4.50% | 95.36% | 96.73% | 100% | 22.78% (34.62%) | 861 | 1036 | - | 4/7 |
| c1. paddle-v5-mobile-latin | **0.04%** | 11.28% | 4.89% | 3.44%* | 47.68% | **99.07%** | 100% | 0.50% (66.67%) | 6909 | 7739 | 3,708 MB | 3/7 |
| c2. paddle-v6-tiny | 0.11% | 13.77% | 6.03% | 57.35% | 36.03% | 97.66% | 100% | 0.70% (100%) | 3747 | 4048 | 2,782 MB | 2/7 |
| c3. paddle-v6-small | 0.15% | 10.44% | 4.96% | 8.34%* | 48.08% | 96.26% | 100% | 0.26% (100%) | 4864 | 6843 | 3,530 MB | 2/7 |

\* DER understates PaddleOCR's errors; see section 6.

Phase B (150/200/300 DPI × Clean/Noise/Skew/Jpeg) is in the generated report. In short:

- PaddleOCR's English CER stays at or below 0.92% under every degradation.
- PaddleOCR's Vietnamese CER stays at 10-16% everywhere.
- v6 tiny drops to 87.5% numeric under noise.
- Tesseract's numeric accuracy ranges 87.9-93.5% (baseline) and 91.0-95.8% (+num).

Character-set floors (lower bounds on CER from the dictionaries alone; the VI gate is ≤ 4%):

| Config | VI CER floor | Mixed CER floor | Marked letters representable |
|---|---|---|---|
| paddle-v5-mobile-latin | 10.08% | 4.49% | 376/755 |
| paddle-v6-tiny | 11.57% | 5.16% | 320/755 |
| paddle-v6-small | 9.83% | 4.42% | 385/755 |

## 5. Reproducible commands and environment

Environment of the measured run:

- **Machine:** Intel Core Ultra 7 255H, 16 logical processors, Windows 11 Pro 10.0.26200 x64, unpackaged.
- **Runtimes:** .NET 10.0.16; Microsoft.ML.OnnxRuntime 1.32.0 (CPU EP, default threads, ORT_ENABLE_ALL); NuGet Tesseract 5.2.0 (native 5.0.0).
- **Duration:** 19 min 40 s for 480 pages.

```powershell
# Models: Tesseract tessdata (Step 3) and PaddleOCR ONNX (Option C). Both pinned and SHA-256 verified, written to git-ignored out/models
pwsh tools/SnapExtract.OcrBenchmark/fetch-models.ps1
pwsh tools/SnapExtract.OcrBenchmark/fetch-paddle-models.ps1

dotnet build tools/SnapExtract.OcrBenchmark -c Release
$exe = "tools/SnapExtract.OcrBenchmark/bin/Release/net10.0-windows10.0.19041.0/win-x64/SnapExtract.OcrBenchmark.exe"
& $exe selftest

# Full comparison: a + b + three PaddleOCR pairs, Phase A + B, reproduction check against the Step 3 raw CSV
& $exe alt-engine --models tools/SnapExtract.OcrBenchmark/out/models --report docs/ocr-benchmark-paddleocr.md --raw docs/ocr-benchmark-paddleocr-raw.csv --baseline-raw docs/ocr-benchmark-raw.csv

# Per-document detail (word and numeric errors) for one pair or the Tesseract baseline
& $exe paddle-diagnose --models tools/SnapExtract.OcrBenchmark/out/models --pair paddle-v6-small [--dpi 300] [--degradation Clean]
& $exe diagnose --models tools/SnapExtract.OcrBenchmark/out/models --modelset fast --lang vie --psm Auto [--mitigation num]
```

The peak-memory figures came from running the last two commands once per configuration, each in its own process, and sampling `PeakWorkingSet64`.

## 6. Metrics that are not directly comparable

| Metric | Why | How it is handled |
|---|---|---|
| **DER** | PaddleOCR deletes letters it cannot represent (`việc` → `vic`, `PHẦN` → `PHN`). DER counts only same-base wrong marks; deletions only add to the denominator. So DER looks *better* than reality: v5 latin scores 3.44%, close to the gate, while getting only 47.7% of marked letters right. | **Marked-letter exact accuracy** is reported next to DER. The DER gate value for PaddleOCR is not meaningful. |
| **Confidence recall** | Tesseract word confidence comes from the engine. PaddleOCR has no word confidence, so it is derived here (mean of per-character max softmax). Both are on [0, 1] and are tested at the same 0.6 threshold, but their semantics differ. | A threshold sweep and a calibration table are included. Even at t = 0.99, recall is only 20-74%, and words at ≥ 0.99 are only 74-87% correct. The low recall is not an artefact of the threshold choice. |
| **Word boxes** | Tesseract's boxes are native. PaddleOCR's are derived from CTC timesteps, because PaddleOCR's own `return_word_box` method is undocumented. | Coverage is comparable. Box-matched metrics (numeric, DER, cells, confidence) depend on the derivation. |
| **Latency** | ORT uses its default thread pool; Tesseract's internal threading was not inspected. | Wall clock is reported as is; thread usage is not controlled for either engine. Even multi-threaded, PaddleOCR misses the 3 s gate at 300 DPI. |
| **Reading order** | Tesseract has layout analysis; PaddleOCR uses line `sorted_boxes`. | Both enter CER unchanged; differences count against whichever engine has them. |

## 7. Acceptance gate status (thresholds unchanged)

| Gate | a. Tesseract | b. +num | c1. v5 latin | c2. v6 tiny | c3. v6 small |
|---|---|---|---|---|---|
| CER EN ≤ 2% | PASS | PASS | PASS | PASS | PASS |
| CER VI ≤ 4% | PASS | PASS | FAIL (floor 10.1%) | FAIL (floor 11.6%) | FAIL (floor 9.8%) |
| DER ≤ 3% | FAIL 4.50% | FAIL 4.50% | FAIL 3.44%* | FAIL 57.35% | FAIL 8.34%* |
| Numeric ≥ 99% | FAIL 91.59% | FAIL 96.73% | **PASS 99.07%** | FAIL 97.66% | FAIL 96.26% |
| Conf recall ≥ 80% | FAIL 25.56% | FAIL 22.78% | FAIL 0.50% | FAIL 0.70% | FAIL 0.26% |
| Boxes 100% | PASS | PASS | PASS | PASS | PASS |
| Median ≤ 3000 ms | PASS | PASS | FAIL | FAIL | FAIL |
| **Met** | **4/7** | **4/7** | 3/7 | 2/7 | 2/7 |

The table-cell proxy is reported but, as in Step 3, not counted. No configuration passes all gates.

## 8. Recommendation and trade-offs

This is input for the decision gate, not a selection.

**Finding: PaddleOCR with its published models does not outperform Tesseract for SnapExtract.** The deciding factor is Vietnamese. It is not a tuning problem: the recognition models cannot emit most Vietnamese tone-marked letters. On the Tesseract baseline's other failing gates, PaddleOCR fixes numeric only in one configuration (v5 latin). It makes confidence worse (silent high-confidence deletions) and adds latency, memory, 27-51 MB and a telemetry item.

| Option (for decision) | Technical | Commercial / effort |
|---|---|---|
| 1. Do not pursue PaddleOCR; continue with Tesseract fast-vie (+num) as the benchmarked baseline | Keeps 1.6-1.8% VI CER and 95% marked-letter accuracy. DER, numeric and confidence gates remain open. | No new dependency or licenses. Smallest footprint. |
| 2. Hybrid: Tesseract for text plus PaddleOCR v5 latin to re-read numeric tokens | Could combine Tesseract Vietnamese with Paddle's 99% numeric accuracy. **Not measured** in this spike. | +about 33 MB; ORT memory and latency per crop (lower than full pages, unmeasured); two engines to maintain. Needs a new spike. |
| 3. PaddleOCR with a Vietnamese-capable recognition model (fine-tuned or third-party) | The only route for PaddleOCR to reach the VI gate. None of the official PaddlePaddle models reviewed covers Vietnamese. | Training data, training effort and a license and provenance review for any community model. Out of the scope approved for Option C. |
| 4. Validate this adapter against the official Python PaddleOCR | Would settle the fidelity caveat for numeric, column merges, latency and memory. It would not change the Vietnamese result. | Python/PaddlePaddle install outside the repo. Low value given finding 1. |

My recommendation is option 1. If the numeric gate is still the blocker after the remaining Step 3 decisions, consider option 2 as a separately approved, bounded spike. I do not recommend options 3 and 4 at this stage.

## 9. Files touched (benchmark only, uncommitted)

- **New:**
  - `tools/SnapExtract.OcrBenchmark/Engines/PaddleOnnxBenchEngine.cs`
  - `tools/SnapExtract.OcrBenchmark/Benchmark/AltEngineRunner.cs`
  - `tools/SnapExtract.OcrBenchmark/Benchmark/AltEngineReportWriter.cs`
  - `tools/SnapExtract.OcrBenchmark/PaddleManifest.cs`
  - `tools/SnapExtract.OcrBenchmark/fetch-paddle-models.ps1`
  - `docs/ocr-benchmark-paddleocr.md` and its raw CSV
  - this file
- **Modified:**
  - `Directory.Packages.props`: one benchmark-only `PackageVersion` entry.
  - `tools/SnapExtract.OcrBenchmark/SnapExtract.OcrBenchmark.csproj`: adds the `Microsoft.ML.OnnxRuntime` reference.
  - `tools/SnapExtract.OcrBenchmark/Program.cs`: adds the `alt-engine` and `paddle-diagnose` commands.
- **Not touched:** `src/`, Core contracts, acceptance thresholds, `docs/ocr-benchmark.md`, the raw CSV and the Option A reports. Tesseract and its benchmark are unchanged.
