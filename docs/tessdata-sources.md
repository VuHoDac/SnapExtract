# Tesseract language data sources

SnapExtract ships the two model files below. They are pinned: do not replace them with another commit, repository or variant without updating this file, the build check and the deployment test together.

## Source

- Repository: <https://github.com/tesseract-ocr/tessdata_fast>
- Commit: `87416418657359cb625c412a48b6e1d6d41c29bd`
- Retrieved: 2026-12-24, from `https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/<commit>/<file>`

| File | Language | Size (bytes) | SHA-256 |
|---|---|---|---|
| `assets/tessdata/eng.traineddata` | English (default) | 4,113,088 | `7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2` |
| `assets/tessdata/vie.traineddata` | Vietnamese (optional) | 531,275 | `79df64caf7bcfb2a27df5042ecb6121e196eada34da774956995747636d5bfa1` |

These are the "fast" integer LSTM models, so they work only with Tesseract's LSTM engine mode. The Step 3 benchmark used the same files. The OCR engine is still provisional: no benchmarked configuration passed every quality gate.

## License and redistribution

- License: Apache License 2.0 (`LICENSE` in the source repository at the pinned commit). That commit has no `NOTICE` file.
- Redistribution, including commercial use, is allowed. Recipients must receive a copy of the Apache-2.0 license text.
- The files are unmodified. If they are ever changed, the changed files must carry a notice saying so.
- The license text is not bundled with the application yet. It must be included in the third-party notices before release (Step 14).

## Deployment and verification

- `SnapExtract.Infrastructure.csproj` copies both files to `tessdata/` in the build and publish output of every project that references it. The application never downloads models.
- The `VerifyTessdata` target in that project checks both SHA-256 values before each build and fails the build on a mismatch or a missing file.
- `TesseractOcrEngineIntegrationTests.DeployedModel_MatchesPinnedHash` checks the copies in the test output.

## Updating a model

1. Download the file from an exact commit and check it against a hash obtained independently.
2. Update the table above, the `Sha256` values in `SnapExtract.Infrastructure.csproj` and the values in `DeployedModel_MatchesPinnedHash`.
3. Re-run the OCR benchmark, because the existing results apply only to the files listed here.
