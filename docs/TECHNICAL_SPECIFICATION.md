# SnapExtract – Technical Specification
## MVP Implementation Guide

**Version:** 1.0  
**Date:** 22 December 2026  
**Platform:** Windows 10/11 x64  
**Framework:** .NET 10 LTS  
**UI:** WPF + MVVM  
**Distribution:** Microsoft Store – MSIX  
**Database:** SQLite  
**OCR:** Tesseract 5  
**Architecture:** Local-first, Hybrid-ready

---

# 1. Technical Decisions

## 1.1 Technology stack

| Component | Selected technology | Notes |
|---|---|---|
| Runtime | .NET 10 | Windows desktop |
| UI | WPF | Native Windows application |
| Pattern | MVVM | CommunityToolkit.Mvvm |
| Dependency Injection | Microsoft.Extensions.DependencyInjection | Built-in DI |
| OCR | Tesseract 5 | Local/offline OCR |
| OCR output | TSV / hOCR | Bounding boxes and confidence |
| Image loading | WPF Imaging / Windows Imaging Component | Initial image handling |
| Image processing | SkiaSharp or OpenCvSharp | Add only if required |
| PDF rendering | PDFium adapter | Render scanned pages to images |
| Database | SQLite | Local metadata and results |
| Database access | Microsoft.Data.Sqlite | Lightweight access |
| Excel | ClosedXML | XLSX export |
| CSV | Custom .NET service | UTF-8 output |
| Logging | Serilog | Local diagnostic logs |
| Testing | xUnit | Unit and integration tests |
| Packaging | MSIX | Microsoft Store |

### OCR engine decision

Use Tesseract 5 as the first implementation.

Reasons:

- Runs locally without an API.
- Supports multiple languages.
- Returns word-level bounding boxes.
- Returns confidence values.
- TSV output is useful for table reconstruction.
- No need to build an OCR backend.

Important implementation requirements:

- Do not assume that installing the Tesseract NuGet wrapper automatically provides all native binaries and language models.
- Package the required engine binaries and `.traineddata` files.
- Test the complete deployment on a clean Windows machine.
- Check the license of the engine, wrapper, native dependencies and language models before distribution.
- Keep the OCR engine behind an interface so it can be replaced later.

### MVP language support

Start with:

- English.
- Vietnamese, if the selected model performs adequately in testing.

Do not bundle every available language model. Additional language packs can be considered later to reduce installer size.

---

# 2. Solution Architecture

## 2.1 Architecture overview

```text
SnapExtract.sln
│
├── SnapExtract.App
│   └── WPF UI
│       ├── Views
│       ├── ViewModels
│       ├── Controls
│       └── Resources
│
├── SnapExtract.Core
│   ├── Models
│   ├── Interfaces
│   ├── Enums
│   └── Exceptions
│
├── SnapExtract.Application
│   ├── Services
│   ├── Workflows
│   ├── DTOs
│   └── Validation
│
├── SnapExtract.Infrastructure
│   ├── OCR
│   ├── Image
│   ├── PDF
│   ├── Capture
│   ├── TableExtraction
│   ├── Export
│   ├── Persistence
│   ├── CloudAI
│   └── Logging
│
└── SnapExtract.Tests
    ├── Unit
    ├── Integration
    └── TestData
```

## 2.2 Dependency rules

Allowed dependencies:

```text
App
 ├── Application
 ├── Core
 └── Infrastructure (DI registration only)

Application
 └── Core

Infrastructure
 ├── Application
 └── Core

Core
 └── No external project dependency
```

Rules:

1. Core must not reference WPF.
2. Application must not reference Tesseract directly.
3. Application must not reference SQLite directly.
4. Infrastructure implements interfaces defined in Core or Application.
5. ViewModels call Application services, not Infrastructure classes.
6. Cloud AI must not be required for local OCR.
7. UI must not contain OCR or table extraction algorithms.

---

# 3. Domain Models

## 3.1 Document

Represents an imported file or captured image.

```csharp
public sealed class Document
{
    public Guid Id { get; init; }

    public string FileName { get; set; } = string.Empty;

    public string SourceType { get; set; } = string.Empty;

    public string? OriginalPath { get; set; }

    public int PageCount { get; set; }

    public DateTime CreatedAtUtc { get; init; }

    public DocumentStatus Status { get; set; }
}
```

`SourceType` values:

- Image
- Pdf
- ScreenCapture

`DocumentStatus`:

```csharp
public enum DocumentStatus
{
    Imported,
    Processing,
    Completed,
    Failed
}
```

## 3.2 OCR result

```csharp
public sealed class OcrResult
{
    public Guid Id { get; init; }

    public Guid DocumentId { get; init; }

    public int PageNumber { get; init; }

    public string FullText { get; set; } = string.Empty;

    public string Language { get; set; } = "eng";

    public DateTime ProcessedAtUtc { get; init; }

    public List<OcrBlock> Blocks { get; set; } = [];
}
```

## 3.3 OCR block

Each block represents an OCR-recognized word or text segment.

```csharp
public sealed class OcrBlock
{
    public Guid Id { get; init; }

    public string Text { get; set; } = string.Empty;

    public float Confidence { get; set; }

    public BoundingBox Bounds { get; set; } = new();

    public int PageNumber { get; set; }

    public int BlockNumber { get; set; }

    public int ParagraphNumber { get; set; }

    public int LineNumber { get; set; }

    public int WordNumber { get; set; }
}
```

```csharp
public sealed class BoundingBox
{
    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }
}
```

Confidence should be normalized to a consistent range of 0–1 in the application model. Preserve the original engine value only if needed for diagnostics.

## 3.4 Table result

```csharp
public sealed class ExtractedTable
{
    public Guid Id { get; init; }

    public Guid DocumentId { get; init; }

    public int PageNumber { get; init; }

    public List<TableColumn> Columns { get; set; } = [];

    public List<TableRow> Rows { get; set; } = [];
}
```

```csharp
public sealed class TableColumn
{
    public int Index { get; set; }

    public string Header { get; set; } = string.Empty;

    public float StartX { get; set; }

    public float EndX { get; set; }
}
```

```csharp
public sealed class TableRow
{
    public int Index { get; set; }

    public List<TableCell> Cells { get; set; } = [];
}
```

```csharp
public sealed class TableCell
{
    public int ColumnIndex { get; set; }

    public string Text { get; set; } = string.Empty;

    public float Confidence { get; set; }

    public bool RequiresReview { get; set; }
}
```

## 3.5 Extraction modes

```csharp
public enum ExtractionMode
{
    Text,
    Table
}
```

```csharp
public enum OcrEngineType
{
    Local,
    Cloud
}
```

Cloud should not be the default engine.

---

# 4. Database Design

## 4.1 Database location

Use the Windows application data directory:

```text
%LOCALAPPDATA%\SnapExtract\
    snapextract.db
    logs\
    cache\
```

Use SQLite.

Do not store original images or PDFs in SQLite.

For MVP, OCR history stores document metadata and extracted results. The source file remains at its original location. If the file is moved or deleted, the stored OCR result should remain accessible.

## 4.2 Database schema

### Table: documents

```sql
CREATE TABLE documents (
    id TEXT PRIMARY KEY,
    file_name TEXT NOT NULL,
    source_type TEXT NOT NULL,
    original_path TEXT NULL,
    page_count INTEGER NOT NULL DEFAULT 1,
    status TEXT NOT NULL,
    created_at_utc TEXT NOT NULL,
    updated_at_utc TEXT NOT NULL
);

CREATE INDEX idx_documents_created_at
ON documents(created_at_utc DESC);
```

### Table: ocr_results

```sql
CREATE TABLE ocr_results (
    id TEXT PRIMARY KEY,
    document_id TEXT NOT NULL,
    page_number INTEGER NOT NULL,
    full_text TEXT NOT NULL,
    language TEXT NOT NULL,
    average_confidence REAL NULL,
    processed_at_utc TEXT NOT NULL,

    FOREIGN KEY(document_id)
        REFERENCES documents(id)
        ON DELETE CASCADE,

    UNIQUE(document_id, page_number)
);
```

### Table: ocr_blocks

```sql
CREATE TABLE ocr_blocks (
    id TEXT PRIMARY KEY,
    ocr_result_id TEXT NOT NULL,
    text TEXT NOT NULL,
    confidence REAL NOT NULL,
    x INTEGER NOT NULL,
    y INTEGER NOT NULL,
    width INTEGER NOT NULL,
    height INTEGER NOT NULL,
    block_number INTEGER NOT NULL,
    paragraph_number INTEGER NOT NULL,
    line_number INTEGER NOT NULL,
    word_number INTEGER NOT NULL,

    FOREIGN KEY(ocr_result_id)
        REFERENCES ocr_results(id)
        ON DELETE CASCADE
);

CREATE INDEX idx_ocr_blocks_result
ON ocr_blocks(ocr_result_id);
```

### Table: extracted_tables

```sql
CREATE TABLE extracted_tables (
    id TEXT PRIMARY KEY,
    document_id TEXT NOT NULL,
    page_number INTEGER NOT NULL,
    created_at_utc TEXT NOT NULL,

    FOREIGN KEY(document_id)
        REFERENCES documents(id)
        ON DELETE CASCADE
);
```

### Table: table_columns

```sql
CREATE TABLE table_columns (
    id TEXT PRIMARY KEY,
    table_id TEXT NOT NULL,
    column_index INTEGER NOT NULL,
    header TEXT NOT NULL DEFAULT '',
    start_x REAL NOT NULL,
    end_x REAL NOT NULL,

    FOREIGN KEY(table_id)
        REFERENCES extracted_tables(id)
        ON DELETE CASCADE,

    UNIQUE(table_id, column_index)
);
```

### Table: table_rows

```sql
CREATE TABLE table_rows (
    id TEXT PRIMARY KEY,
    table_id TEXT NOT NULL,
    row_index INTEGER NOT NULL,

    FOREIGN KEY(table_id)
        REFERENCES extracted_tables(id)
        ON DELETE CASCADE,

    UNIQUE(table_id, row_index)
);
```

### Table: table_cells

```sql
CREATE TABLE table_cells (
    id TEXT PRIMARY KEY,
    row_id TEXT NOT NULL,
    column_index INTEGER NOT NULL,
    text TEXT NOT NULL DEFAULT '',
    confidence REAL NOT NULL DEFAULT 0,
    requires_review INTEGER NOT NULL DEFAULT 0,

    FOREIGN KEY(row_id)
        REFERENCES table_rows(id)
        ON DELETE CASCADE,

    UNIQUE(row_id, column_index)
);
```

### Table: app_settings

```sql
CREATE TABLE app_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL,
    updated_at_utc TEXT NOT NULL
);
```

## 4.3 Persistence rules

- Use parameterized SQL for all queries.
- Enable SQLite foreign keys.
- Use transactions when saving OCR results and table data.
- Store timestamps in UTC using ISO 8601.
- Store GUIDs as strings.
- Do not store API keys in `app_settings`.
- Do not store full OCR content in diagnostic logs.
- Implement a database schema version using `PRAGMA user_version`.
- Use migrations for future schema changes.

## 4.4 API key storage

If Cloud AI is implemented:

- Store secrets using Windows DPAPI or Windows Credential Manager.
- Keep only a secret reference or provider configuration in SQLite.
- Never put API keys in logs, exception messages or exported documents.
- Do not send API keys to application telemetry.

---

# 5. Class and Interface Design

## 5.1 Import service

```csharp
public interface IDocumentImportService
{
    Task<Document> ImportImageAsync(
        string filePath,
        CancellationToken cancellationToken);

    Task<Document> ImportPdfAsync(
        string filePath,
        CancellationToken cancellationToken);
}
```

Responsibilities:

- Validate file extension and content.
- Check file readability.
- Read image metadata.
- Determine PDF page count.
- Create document metadata.
- Return a Document model.

Do not run OCR inside the import service.

## 5.2 Image service

```csharp
public interface IImageProcessingService
{
    Task<ProcessedImage> PrepareForOcrAsync(
        string imagePath,
        ImageProcessingOptions options,
        CancellationToken cancellationToken);
}
```

```csharp
public sealed class ImageProcessingOptions
{
    public bool AutoRotate { get; set; } = true;

    public bool ConvertToGrayscale { get; set; }

    public bool ApplyThreshold { get; set; }

    public double ScaleFactor { get; set; } = 1.0;
}
```

Initial MVP preprocessing:

- Load image.
- Normalize orientation.
- Resize if necessary.
- Convert to grayscale only when useful.
- Preserve the original source.

Avoid implementing a large collection of image filters before measuring OCR accuracy.

## 5.3 OCR service

```csharp
public interface IOcrService
{
    Task<OcrResult> RecognizeAsync(
        OcrRequest request,
        CancellationToken cancellationToken);
}
```

```csharp
public sealed class OcrRequest
{
    public Guid DocumentId { get; init; }

    public int PageNumber { get; init; }

    public string ImagePath { get; init; } = string.Empty;

    public string Language { get; init; } = "eng";
}
```

Implementation:

```text
TesseractOcrService
    ├── Load image
    ├── Initialize engine
    ├── Select language
    ├── Run recognition
    ├── Read text
    ├── Read TSV / bounding boxes
    ├── Normalize confidence
    └── Return OcrResult
```

Tesseract engine instances should not be shared concurrently unless the chosen wrapper explicitly supports that usage.

For batch OCR, use controlled concurrency and independent engine instances.

## 5.4 PDF service

```csharp
public interface IPdfRenderer
{
    Task<int> GetPageCountAsync(
        string pdfPath,
        CancellationToken cancellationToken);

    Task<RenderedPdfPage> RenderPageAsync(
        string pdfPath,
        int pageNumber,
        int dpi,
        CancellationToken cancellationToken);
}
```

PDF handling:

1. Import PDF.
2. Read page count.
3. Display page selection.
4. Render selected page to an image.
5. Send rendered image through the same OCR pipeline.
6. Save result with page number.

MVP scope is scanned PDFs. Text-based PDF extraction can be added later as an optimization.

## 5.5 Screen capture service

```csharp
public interface IScreenCaptureService
{
    Task<CapturedImage?> CaptureRegionAsync(
        CancellationToken cancellationToken);
}
```

Responsibilities:

- Display a transparent selection overlay.
- Allow the user to draw a rectangle.
- Capture the selected region.
- Return null if the user cancels.
- Send the captured image into the normal document import workflow.

Do not implement OCR separately for screenshots.

## 5.6 Table extraction service

```csharp
public interface ITableExtractionService
{
    Task<ExtractedTable> ExtractAsync(
        OcrResult ocrResult,
        TableExtractionOptions options,
        CancellationToken cancellationToken);
}
```

```csharp
public sealed class TableExtractionOptions
{
    public float RowTolerance { get; set; } = 0.5f;

    public float ColumnTolerance { get; set; } = 0.08f;

    public bool DetectHeaders { get; set; } = true;
}
```

## 5.7 Export service

```csharp
public interface IExportService
{
    Task ExportCsvAsync(
        ExtractedTable table,
        string outputPath,
        CancellationToken cancellationToken);

    Task ExportExcelAsync(
        ExtractedTable table,
        string outputPath,
        CancellationToken cancellationToken);

    Task ExportTextAsync(
        OcrResult result,
        string outputPath,
        CancellationToken cancellationToken);
}
```

Export must use the current edited model, not the original OCR result.

## 5.8 Repository interfaces

```csharp
public interface IDocumentRepository
{
    Task SaveAsync(
        Document document,
        CancellationToken cancellationToken);

    Task<Document?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Document>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken);

    Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken);
}
```

```csharp
public interface IOcrResultRepository
{
    Task SaveAsync(
        OcrResult result,
        CancellationToken cancellationToken);

    Task<OcrResult?> GetByDocumentAsync(
        Guid documentId,
        int pageNumber,
        CancellationToken cancellationToken);
}
```

---

# 6. OCR Processing Pipeline

## 6.1 End-to-end workflow

```text
Input
  │
  ├── Image
  ├── PDF page
  └── Screen capture
  │
  ▼
Document Import
  │
  ▼
Image Validation
  │
  ▼
Image Preprocessing
  │
  ▼
Local OCR Engine
  │
  ▼
OCR Result
  │
  ├── Full text
  ├── Word bounding boxes
  ├── Confidence
  └── Line information
  │
  ▼
Extraction Mode
  │
  ├── Text Mode
  │      └── Editable text
  │
  └── Table Mode
         └── Table extraction
                │
                ▼
          Editable grid
                │
                ▼
          Save / Copy / Export
```

## 6.2 Detailed pipeline

### Step 1 – Validate input

Check:

- File exists.
- File can be opened.
- File format is supported.
- File is not empty.
- Image dimensions are within configured limits.
- PDF is readable and not password-protected, unless password support is implemented.

Return a clear error instead of crashing.

### Step 2 – Preprocessing

Recommended initial sequence:

1. Read image.
2. Correct orientation when reliable.
3. Resize extremely small images if necessary.
4. Convert to grayscale only if beneficial.
5. Preserve a reference to the original image.

Do not automatically apply thresholding to every image. It can damage colored text and fine details.

### Step 3 – OCR

Tesseract should return:

- Full recognized text.
- Word-level text.
- Bounding boxes.
- Confidence.
- Line and block grouping where available.

Use TSV or an equivalent structured output instead of parsing plain text alone.

### Step 4 – Normalize

Convert engine output into `OcrResult`.

Requirements:

- Normalize coordinates to the processed image coordinate system.
- Normalize confidence to 0–1.
- Remove invalid bounding boxes.
- Preserve original reading order.
- Keep the page number.

### Step 5 – Review

Display the result to the user.

Low-confidence text should be visually distinguishable, but must not be silently deleted or automatically replaced.

### Step 6 – Persistence

Save document metadata and OCR results to SQLite.

### Step 7 – Export

Export the latest edited result.

---

# 7. Table Extraction Strategy

## 7.1 Scope

MVP supports simple tables with:

- Clear rows.
- Mostly consistent columns.
- Horizontal text.
- Limited merged cells.
- Reasonable image quality.

Do not promise accurate reconstruction of arbitrary complex tables.

## 7.2 Algorithm

Use OCR bounding boxes to reconstruct a basic grid.

### Step 1 – Group words into lines

Each word has:

```text
X, Y, Width, Height, Text
```

Calculate:

```text
CenterY = Y + Height / 2
```

Group words with similar vertical positions.

Use a tolerance based on the median word height rather than a fixed pixel value.

### Step 2 – Sort words

Within each line:

```text
Sort by X ascending
```

Join words into text while preserving reasonable spacing.

### Step 3 – Identify row groups

Group OCR lines into rows.

A row may contain:

- One OCR line.
- Multiple wrapped lines.
- Multiple cells.

For the initial implementation, treat one visually aligned OCR line as one table row.

### Step 4 – Detect columns

For a simple table without visible grid lines:

- Analyze horizontal word positions.
- Find recurring horizontal gaps.
- Cluster word centers into column regions.
- Estimate column boundaries from recurring alignment patterns.

For tables with visible grid lines, a later enhancement can detect horizontal and vertical lines using image processing.

### Step 5 – Assign words to cells

For each word:

1. Find its row.
2. Find its column.
3. Assign the text to the corresponding cell.
4. Combine words within the same cell.
5. Calculate cell confidence.

### Step 6 – Create editable grid

Return an `ExtractedTable`.

The UI must allow:

- Edit cell.
- Add row.
- Delete row.
- Add column.
- Delete column.
- Edit header.
- Copy selected cells.

### Step 7 – Mark uncertain cells

Mark cells for review when:

- OCR confidence is low.
- The cell is empty but neighboring rows have data.
- A numeric column contains unexpected text.
- A row has a different number of detected columns.

Do not automatically change a value just because it looks unusual.

## 7.3 Table extraction limitations

MVP should not attempt to fully solve:

- Merged cells.
- Nested tables.
- Multi-page table continuation.
- Tables with complex decorative layouts.
- Rotated text within cells.
- Handwritten tables.

These cases should still allow the user to use Text mode or manually edit the extracted grid.

## 7.4 Test dataset

Create a fixed test dataset with at least:

- 10 simple tables.
- 5 invoices or receipts.
- 5 screenshots of spreadsheet-like data.
- 5 low-quality or rotated images.

Store expected output separately from application code.

Measure:

- Word recognition accuracy.
- Row detection accuracy.
- Column detection accuracy.
- Cell assignment accuracy.
- Export correctness.

Do not use only a few manually selected images to claim a general OCR accuracy percentage.

---

# 8. WPF Screen Specification

## 8.1 Main window

Window layout:

```text
┌────────────────────────────────────────────────────────────┐
│ SnapExtract                               Settings   Help  │
├──────────────┬─────────────────────────────────────────────┤
│              │                                             │
│ Home         │               OCR Workspace                 │
│              │                                             │
│ OCR          │  ┌───────────────────────────────────────┐  │
│              │  │                                       │  │
│ Batch        │  │         Drop image or PDF here        │  │
│              │  │                                       │  │
│ History      │  │        [Import] [Capture Screen]      │  │
│              │  └───────────────────────────────────────┘  │
│ Settings     │                                             │
│              │  Mode: [Text] [Table]                       │
│              │                                             │
│              │  Language: [English ▼]                      │
│              │                                             │
│              │                  [Run OCR]                  │
│              │                                             │
├──────────────┴─────────────────────────────────────────────┤
│ Ready                                                      │
└────────────────────────────────────────────────────────────┘
```

## 8.2 Screen: OCR Workspace

Controls:

| Control | Type | Purpose |
|---|---|---|
| Import Image | Button | Select image |
| Import PDF | Button | Select PDF |
| Capture Screen | Button | Capture region |
| Preview | Image control | Show input |
| Mode selector | Toggle | Text / Table |
| Language | ComboBox | OCR language |
| Run OCR | Button | Start processing |
| Progress | ProgressBar | Processing status |
| Result | TextBox/DataGrid | Display result |
| Copy | Button | Copy result |
| Export | Button | Save result |

Behavior:

- Disable Run OCR while processing.
- Keep the UI responsive.
- Show progress or an indeterminate progress state.
- Cancel long-running operations where supported.
- Do not discard the previous result if a new OCR attempt fails.

## 8.3 Screen: Text Result

Use a multiline editable TextBox.

Features:

- Select all.
- Copy.
- Save as TXT.
- Re-run OCR.
- Show OCR language.
- Show processing status.

## 8.4 Screen: Table Result

Use WPF DataGrid.

Features:

- Cell editing.
- Row insertion/deletion.
- Column insertion/deletion.
- Header editing.
- Copy selected cells.
- Export CSV.
- Export Excel.

Use a view model collection as the DataGrid source. Export must read the current collection after user edits.

## 8.5 Screen: History

Display:

- File name.
- Source type.
- Created date.
- Page count.
- Processing status.

Actions:

- Open result.
- Delete history.
- Clear history.

If the original file is no longer available, display the saved OCR result with a clear indication that the source file cannot be opened.

## 8.6 Screen: Settings

MVP settings:

- Default OCR language.
- Default extraction mode.
- Default export folder.
- History retention.
- Theme.
- Cloud AI configuration, if implemented.

---

# 9. MVVM ViewModel Design

## 9.1 WorkspaceViewModel

Responsibilities:

- Handle document import.
- Manage preview state.
- Manage extraction mode.
- Trigger OCR.
- Manage processing status.
- Display result.
- Trigger export.

Suggested properties:

```csharp
public partial class WorkspaceViewModel : ObservableObject
{
    [ObservableProperty]
    private string? selectedFilePath;

    [ObservableProperty]
    private string recognizedText = string.Empty;

    [ObservableProperty]
    private bool isProcessing;

    [ObservableProperty]
    private double progress;

    [ObservableProperty]
    private string statusMessage = "Ready";

    [ObservableProperty]
    private ExtractionMode extractionMode;

    [ObservableProperty]
    private OcrResult? currentOcrResult;

    [ObservableProperty]
    private ExtractedTable? currentTable;
}
```

Commands:

```text
ImportImageCommand
ImportPdfCommand
CaptureScreenCommand
RunOcrCommand
CancelOcrCommand
CopyResultCommand
ExportCsvCommand
ExportExcelCommand
ClearWorkspaceCommand
```

Use `AsyncRelayCommand` for asynchronous operations.

Do not put OCR implementation inside the ViewModel.

## 9.2 Navigation

Use a lightweight navigation service or a simple content view model.

Avoid adding a large third-party navigation framework to the MVP.

---

# 10. Cloud AI Architecture

Cloud AI is optional and should not block the initial local release.

## 10.1 Interface

```csharp
public interface ICloudDocumentExtractor
{
    Task<CloudExtractionResult> ExtractAsync(
        CloudExtractionRequest request,
        CancellationToken cancellationToken);
}
```

## 10.2 Provider abstraction

```text
CloudDocumentExtractor
    ├── Provider configuration
    ├── Authentication
    ├── Request builder
    ├── HTTP client
    ├── Response parser
    └── Result validation
```

## 10.3 Privacy requirements

Before sending content to a cloud provider:

1. Show the user that cloud processing will be used.
2. Identify whether the app will send OCR text or the original image.
3. Obtain confirmation.
4. Send only the minimum required data.
5. Do not log the content.
6. Handle provider errors without losing the local OCR result.

For the first commercial version, prefer BYOK. Do not include unlimited AI API usage in the $9.99 lifetime Pro license.

---

# 11. Error Handling

Create application-level error categories:

```csharp
public enum AppErrorCode
{
    UnsupportedFile,
    FileNotFound,
    FileAccessDenied,
    InvalidImage,
    InvalidPdf,
    PdfPasswordRequired,
    OcrEngineUnavailable,
    OcrLanguageUnavailable,
    OcrFailed,
    TableExtractionFailed,
    ExportFailed,
    DatabaseError,
    CloudProviderError
}
```

Requirements:

- Display user-friendly messages.
- Log technical details locally.
- Never log document contents or API keys by default.
- Preserve the input file.
- Preserve the last successful OCR result.
- Allow retry when appropriate.

---

# 12. Performance and Resource Management

## 12.1 Threading

- Do not execute OCR on the WPF UI thread.
- Use asynchronous services.
- Use cancellation tokens.
- Limit parallel OCR jobs.
- Avoid loading every page of a large PDF into memory simultaneously.

## 12.2 PDF processing

Process selected pages individually.

For batch processing, use a queue rather than starting unlimited tasks.

## 12.3 Image limits

Define configurable limits for:

- Maximum image dimensions.
- Maximum file size.
- Maximum PDF page count per batch.

The UI should explain when a file exceeds the limit.

---

# 13. Security and Privacy

- Local OCR must work without Internet.
- No automatic cloud upload.
- No document content in logs.
- API keys protected by Windows security mechanisms.
- SQLite database stored in the current user's local application data directory.
- No telemetry containing OCR content.
- Provide a clear history deletion function.
- Validate file paths and file formats.
- Review all bundled native dependencies and model licenses.
- Test MSIX installation, update and uninstall behavior.

---

# 14. Implementation Tasks for Claude Code

## Phase 0 – Repository inspection and technical validation

**Task 0.1 – Inspect environment**

- Inspect existing repository.
- Identify installed .NET SDKs.
- Identify current project structure.
- Check whether the solution already exists.
- Check dependency versions and project configuration.

Deliverable:
- Technical assessment.
- Proposed implementation plan.
- List of risks and missing prerequisites.

Do not change files in this task.

**Task 0.2 – Validate OCR integration**

Create a small isolated prototype or spike to verify:

- Tesseract initialization.
- English OCR.
- Vietnamese OCR.
- TSV parsing.
- Bounding box extraction.
- Confidence normalization.
- Native dependency deployment.

Deliverable:
- Recommended package and deployment configuration.
- Example OCR result.
- Known limitations.

Do not integrate it into the main application until the integration approach is confirmed.

## Phase 1 – Solution foundation

**Task 1.1 – Create solution**

- Create the solution structure.
- Create project references.
- Configure nullable reference types.
- Configure dependency injection.
- Configure MVVM.
- Add basic logging.
- Add xUnit project.

**Task 1.2 – Create core models**

Implement:

- Document.
- OcrResult.
- OcrBlock.
- BoundingBox.
- ExtractedTable.
- TableColumn.
- TableRow.
- TableCell.
- Enums.

Add validation and unit tests.

## Phase 2 – Import and preview

**Task 2.1 – Image import**

- Import PNG, JPG, JPEG and BMP.
- Validate input.
- Create Document model.
- Display image preview.

**Task 2.2 – PDF import**

- Add PDF rendering adapter.
- Get page count.
- Render a selected page.
- Display preview.

**Task 2.3 – Screen capture**

- Create selection overlay.
- Capture selected region.
- Support cancellation.
- Return captured image to the normal import flow.

## Phase 3 – OCR

**Task 3.1 – OCR interface**

Create `IOcrService` and request/result models.

**Task 3.2 – Tesseract implementation**

- Initialize local engine.
- Load language models.
- Recognize image.
- Read text.
- Read TSV output.
- Map bounding boxes.
- Normalize confidence.

**Task 3.3 – OCR UI**

- Add Run OCR command.
- Show processing state.
- Display recognized text.
- Support cancellation where possible.
- Add copy command.

## Phase 4 – Table extraction

**Task 4.1 – Line grouping**

- Group OCR words into lines.
- Sort words by horizontal position.
- Preserve reading order.

**Task 4.2 – Row detection**

- Group aligned lines into rows.
- Use adaptive vertical tolerance.
- Handle basic wrapped text.

**Task 4.3 – Column detection**

- Estimate recurring column positions.
- Cluster word positions.
- Assign words to cells.
- Mark uncertain cells.

**Task 4.4 – Editable DataGrid**

- Display rows and columns.
- Support cell editing.
- Support row and column operations.
- Keep the view model synchronized with edits.

## Phase 5 – Export

**Task 5.1 – CSV**

- Export UTF-8.
- Handle commas and quotation marks correctly.
- Handle newlines in cells.
- Preserve Unicode.

**Task 5.2 – XLSX**

- Create workbook.
- Create worksheet.
- Export headers and rows.
- Apply basic formatting.
- Prevent formula injection by treating OCR text as text.
- Use the current edited table model.

**Task 5.3 – Text export**

- Export recognized text to TXT.
- Preserve line breaks and Unicode.

## Phase 6 – SQLite and history

**Task 6.1 – Database initialization**

- Create database on first launch.
- Enable foreign keys.
- Add schema versioning.

**Task 6.2 – Repositories**

Implement:

- Document repository.
- OCR result repository.
- Table result persistence.

**Task 6.3 – History UI**

- Display recent documents.
- Reopen OCR results.
- Delete history.
- Handle missing original files.

## Phase 7 – Cloud AI foundation

**Task 7.1 – Provider abstraction**

- Define cloud extraction interfaces.
- Define request and response models.
- Define error handling.
- Do not couple local OCR to a provider.

**Task 7.2 – Privacy confirmation**

- Add cloud-processing confirmation dialog.
- Identify what content will be sent.
- Require explicit user confirmation.
- Add secure API key storage if a provider is implemented.

Cloud AI provider integration is not a release blocker for the first local MVP.

## Phase 8 – Packaging and release

**Task 8.1 – MSIX**

- Configure packaging.
- Set app identity and metadata.
- Verify runtime dependencies.
- Verify install, launch, update and uninstall.

**Task 8.2 – Release quality**

- Test image OCR.
- Test PDF OCR.
- Test screen capture.
- Test table editing.
- Test CSV/XLSX export.
- Test offline behavior.
- Review privacy and dependency licenses.

---

# 15. Definition of Done

A feature is considered complete when:

1. Implementation follows the project architecture.
2. Error handling is included.
3. Relevant unit tests are added.
4. No secrets or document contents are logged.
5. UI remains responsive during long-running work.
6. The feature is accessible through the intended UI workflow.
7. Documentation is updated.
8. No unrelated files or features are changed.

For release readiness:

- A user can import an image.
- Run local OCR.
- Review and edit the result.
- Extract a simple table.
- Export the edited table to XLSX.
- Complete the workflow without Internet access.

---

# 16. Recommended Development Order

Prioritize the following vertical slice:

```text
1. Create WPF application
          ↓
2. Import image
          ↓
3. Preview image
          ↓
4. Run local OCR
          ↓
5. Display editable text
          ↓
6. Extract a simple table
          ↓
7. Edit table
          ↓
8. Export XLSX
```

Only after this workflow works reliably should development expand to PDF, screen capture, history and cloud AI.

This order reduces the risk of spending most of the 30-day budget building infrastructure before validating the product's core value.

---

# 17. Final Technical Recommendation

The first release should be a Windows desktop application with no backend and no mandatory account.

The main engineering investment should go into:

1. Reliable local OCR integration.
2. Table reconstruction from OCR bounding boxes.
3. An editable and user-friendly result grid.
4. Correct Excel export.
5. Reliable MSIX packaging.

Do not invest heavily in AI, subscriptions, user accounts or complex document recognition before the basic workflow has been tested with real office documents.