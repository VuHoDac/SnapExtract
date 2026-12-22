# Downloads the pinned tessdata models used by the OCR benchmark and verifies size + SHA-256.
# Usage: pwsh tools/SnapExtract.OcrBenchmark/fetch-models.ps1 [-Destination <dir>]
param(
    [string]$Destination = (Join-Path $PSScriptRoot 'out/models')
)

$ErrorActionPreference = 'Stop'

$models = @(
    @{ Variant = 'fast'; Repo = 'tessdata_fast'; Commit = '87416418657359cb625c412a48b6e1d6d41c29bd'; File = 'eng.traineddata'; Size = 4113088; Sha256 = '7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2' }
    @{ Variant = 'fast'; Repo = 'tessdata_fast'; Commit = '87416418657359cb625c412a48b6e1d6d41c29bd'; File = 'vie.traineddata'; Size = 531275; Sha256 = '79df64caf7bcfb2a27df5042ecb6121e196eada34da774956995747636d5bfa1' }
    @{ Variant = 'fast'; Repo = 'tessdata_fast'; Commit = '87416418657359cb625c412a48b6e1d6d41c29bd'; File = 'script/Vietnamese.traineddata'; Size = 1667794; Sha256 = '30546eea618459e79761f962391e6879778b026ad7b4459a11664a1b654758bd' }
    @{ Variant = 'best'; Repo = 'tessdata_best'; Commit = 'e12c65a915945e4c28e237a9b52bc4a8f39a0cec'; File = 'eng.traineddata'; Size = 15400601; Sha256 = '8280aed0782fe27257a68ea10fe7ef324ca0f8d85bd2fd145d1c2b560bcb66ba' }
    @{ Variant = 'best'; Repo = 'tessdata_best'; Commit = 'e12c65a915945e4c28e237a9b52bc4a8f39a0cec'; File = 'vie.traineddata'; Size = 12435550; Sha256 = 'b6b49293d95d0b6dbd8780174627e82c75be957b6f4ed9862155540d6b00bb45' }
    @{ Variant = 'best'; Repo = 'tessdata_best'; Commit = 'e12c65a915945e4c28e237a9b52bc4a8f39a0cec'; File = 'script/Vietnamese.traineddata'; Size = 12435419; Sha256 = '763c04c791888e912efa4a23b55f795baf371bd953697535b1dc9935045c8fd5' }
)

foreach ($m in $models) {
    $target = Join-Path $Destination (Join-Path $m.Variant $m.File)
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null

    if (-not (Test-Path $target)) {
        $url = "https://raw.githubusercontent.com/tesseract-ocr/$($m.Repo)/$($m.Commit)/$($m.File)"
        Write-Host "Downloading $($m.Variant)/$($m.File)"
        Invoke-WebRequest -Uri $url -OutFile $target
    }

    $hash = (Get-FileHash -Algorithm SHA256 $target).Hash.ToLowerInvariant()
    $size = (Get-Item $target).Length
    if ($hash -ne $m.Sha256 -or $size -ne $m.Size) {
        throw "Verification failed for $($m.Variant)/$($m.File)"
    }

    Write-Host "OK $($m.Variant)/$($m.File)"
}
