# DigiSign — Project Documentation

> **Purpose:** Automate PDF digital signing for DICT PNPKI-issued `.p12` certificates.  
> **Stack:** ASP.NET Core 9 · Blazor Server · Entity Framework Core 9 · SQL Server · iText 8 · BouncyCastle  
> **Environment:** macOS / Windows · Docker (SQL Server) · .NET 9 SDK

---

## Table of Contents

1. [Overview](#1-overview)
2. [Architecture](#2-architecture)
3. [Technology Stack](#3-technology-stack)
4. [Project Structure](#4-project-structure)
5. [Modules & Components](#5-modules--components)
6. [Database Schema](#6-database-schema)
7. [Signing Pipeline](#7-signing-pipeline)
8. [Interface Contracts](#8-interface-contracts)
9. [Data Transfer Objects](#9-data-transfer-objects)
10. [Running the Application](#10-running-the-application)

---

## 1. Overview

DigiSign is a web-based prototype that automates the placement of **PKCS#7 CMS detached digital signatures** on PDF documents. It replaces the manual process of signing PDFs through external tools by:

- Registering signers with their PNPKI-issued `.p12` / `.pfx` certificates and optional handwritten signature images.
- Defining reusable **signing templates** that bind a signer, an anchor keyword, and signature-field dimensions.
- Detecting the anchor keyword inside a PDF at the exact glyph level and placing the cryptographic signature field immediately above it — leaving the anchor label visible below.

---

## 2. Architecture

DigiSign follows a **Clean Architecture** layering pattern with clear boundaries between Domain, Application, Infrastructure, and Presentation.

```
┌─────────────────────────────────────────────────────────────────┐
│                    Presentation Layer                           │
│           (Blazor Server — Components/Pages/*.razor)            │
│   Home  │  Signers  │  Templates  │  Sign                       │
└────────────────────────┬────────────────────────────────────────┘
                         │  DI-injected interfaces
┌────────────────────────▼────────────────────────────────────────┐
│                    Application Layer                            │
│        Interfaces/          │          DTOs/                    │
│   ISignerRepository         │   SignerDto                       │
│   ISigningTemplateRepository│   SigningTemplateDto              │
│   ICertificateService       │   AnchorLocationDto               │
│   IPdfService               │   CertificateInfoDto              │
│                             │   SigningResultDto                │
└────────────────────────┬────────────────────────────────────────┘
                         │  Implementations
┌────────────────────────▼────────────────────────────────────────┐
│                  Infrastructure Layer                           │
│   Data/                  │  Repositories/    │  Services/       │
│   AppDbContext            │  SignerRepository │  PdfService      │
│   EF Migrations           │  SigningTemplate  │  CertificateService│
│                           │  Repository       │                  │
└────────────────────────┬────────────────────────────────────────┘
                         │
┌────────────────────────▼────────────────────────────────────────┐
│                    Domain Layer                                 │
│              Entities/Signer.cs · SigningTemplate.cs            │
└─────────────────────────────────────────────────────────────────┘
```

### Request Flow — Sign a Document

```
Browser (Blazor Server)
    │
    │  Upload PDF + select template + checkbox options
    ▼
Sign.razor  ──► IPdfService.FindAnchorLocationsAsync()
                    │
                    │  Two-pass page scan
                    │  1. SimpleTextExtractionStrategy  (fast, per-page)
                    │  2. RegexBasedLocationExtractionStrategy (glyph bbox)
                    ▼
              AnchorLocationDto  (page, X, Y adjusted above anchor)
                    │
    ◄───────────────┘ display anchor info card
    │
    │  HandleSign()
    ▼
Sign.razor  ──► IPdfService.ApplyDigitalSignatureAsync()
                    │
                    ├── LoadPkcs12()  ←  PKCS#12 store via BouncyCastle
                    │       └── ExtractCnFromCert()  (CN from Subject DN)
                    │
                    ├── PdfSigner.SetPageRect()  (anchor.X, anchor.Y, W, H)
                    ├── ConfigureCleanAppearance()
                    │       └── SignatureFieldAppearance.SetContent(text, image)
                    │
                    └── PdfSigner.SignDetached()
                            Algorithm : SHA-256
                            Format    : PKCS#7 CMS detached
                            TSA       : none (local timestamp)
                    │
                    ▼
              byte[]  ──►  JS downloadFile()  ──►  Browser saves PDF
```

---

## 3. Technology Stack

| Category | Technology | Version | Role |
|---|---|---|---|
| Runtime | .NET | 9.0 | Host platform |
| Web Framework | ASP.NET Core | 9.0 | HTTP pipeline, DI, middleware |
| UI | Blazor Server (Interactive) | 9.0 | Real-time server-rendered components |
| ORM | Entity Framework Core | 9.0.4 | Database access, migrations |
| Database Driver | EF Core SQL Server | 9.0.4 | SQL Server connectivity |
| Database | SQL Server 2022 (Docker) | 2022-latest | Persistent store |
| PDF Engine | iText | 8.0.5 | PDF reading, text extraction, signing |
| Crypto Adapter | itext.bouncy-castle-adapter | 8.0.5 | iText ↔ BouncyCastle bridge |
| Certificate Handling | BouncyCastle .NET | (bundled) | PKCS#12 store, key extraction |
| Logging | Microsoft.Extensions.Logging | 9.0 | Structured log output |
| Container | Docker | — | SQL Server host on macOS |

---

## 4. Project Structure

```
digisign-integration/
└── DigiSign/
    ├── DigiSign.csproj                  # Project file, NuGet references
    ├── Program.cs                       # App bootstrap, DI registration
    ├── Properties/
    │   └── launchSettings.json          # Dev profiles (http :5000, https :5001)
    │
    ├── Domain/
    │   └── Entities/
    │       ├── Signer.cs                # Certificate owner entity
    │       └── SigningTemplate.cs       # Reusable signature configuration
    │
    ├── Application/
    │   ├── DTOs/
    │   │   ├── AnchorLocationDto.cs     # PDF anchor bounding-box record
    │   │   ├── CertificateInfoDto.cs    # Certificate metadata read-model
    │   │   ├── SignerDto.cs             # Signer list/detail read-model
    │   │   ├── SigningResultDto.cs      # Signing operation result envelope
    │   │   └── SigningTemplateDto.cs    # Template list/detail read-model
    │   └── Interfaces/
    │       ├── ICertificateService.cs   # Certificate parsing contract
    │       ├── IPdfService.cs           # PDF signing contract
    │       ├── ISignerRepository.cs     # Signer persistence contract
    │       └── ISigningTemplateRepository.cs
    │
    ├── Infrastructure/
    │   ├── Data/
    │   │   ├── AppDbContext.cs          # EF Core DbContext + Fluent API
    │   │   └── Migrations/
    │   │       ├── 20260423141930_InitialCreate.cs
    │   │       ├── 20260424053924_AddSignerSignatureImage.cs
    │   │       └── AppDbContextModelSnapshot.cs
    │   ├── Repositories/
    │   │   ├── SignerRepository.cs      # EF Core signer CRUD
    │   │   └── SigningTemplateRepository.cs
    │   └── Services/
    │       ├── CertificateService.cs    # X.509 metadata extraction
    │       └── PdfService.cs            # Anchor detection + PDF signing
    │
    └── Components/
        ├── _Imports.razor               # Global using directives
        ├── App.razor                    # Root Blazor app component
        ├── Routes.razor                 # Route registration
        ├── Layout/
        │   └── MainLayout.razor         # Shell layout (nav sidebar)
        └── Pages/
            ├── Home.razor               # @page "/"    — Dashboard
            ├── Signers.razor            # @page "/signers" — Certificate management
            ├── Templates.razor          # @page "/templates" — Template management
            └── Sign.razor               # @page "/sign" — Document signing
```

---

## 5. Modules & Components

### 5.1 Pages

#### Home (`/`)
Landing dashboard. Provides navigation links and a summary of the system's purpose.

#### Signers (`/signers`)
Manages the registry of certificate holders.

| Feature | Detail |
|---|---|
| List | Table showing all active signers with name, email, certificate subject, expiry, and signature-image thumbnail |
| Add / Edit | Inline form (modal-style card) with full validation |
| Certificate upload | Accepts `.p12` and `.pfx` files; reads raw bytes into `CertificateData` |
| Password field | Show/hide toggle · Minimum 8 alphanumeric characters enforced client-side |
| Certificate parse | `CertificateService.ExtractMetadata()` called on every password change; surfaced error displayed inline |
| Signature image | PNG / JPEG upload (max 500 KB); stored as `varbinary(max)`; previewed inline as Base64 data URL |
| Soft delete | Sets `IsActive = false`; record remains in database |

#### Templates (`/templates`)
Binds a signer to a set of signing parameters.

| Feature | Detail |
|---|---|
| List | Table showing all active templates with name, anchor text, dimensions, and linked signer |
| Add / Edit | Inline form; signer selected from dropdown of active signers |
| Anchor text | Configurable placeholder string to locate in the target PDF (default `[[SIGN_HERE]]`) |
| Dimensions | `SignatureWidth` × `SignatureHeight` in PDF user units (points); defaults 200 × 80 |
| Soft delete | Sets `IsActive = false` |

#### Sign (`/sign`)
Applies a digital signature to an uploaded PDF.

| Feature | Detail |
|---|---|
| PDF upload | `InputFile` accepting `.pdf`; max 20 MB; held in memory as `byte[]` |
| Template selection | Dropdown of active templates (shows name, anchor, and signer) |
| Date stamp checkbox | Checked by default; when unchecked the `Date:` line is omitted from the visual block |
| Anchor info card | After detection: displays page number, X/Y coordinates of the anchor |
| Download | Signed PDF delivered via `JS.InvokeVoidAsync("downloadFile", …)` |

---

### 5.2 Services

#### `PdfService` — Anchor Detection & Signing

**Anchor detection (two-pass):**

```
Pass 1 — SimpleTextExtractionStrategy
  Cheap Unicode text dump of each page.
  If anchor string not in text → skip page (no content-stream replay).

Pass 2 — RegexBasedLocationExtractionStrategy
  Full content-stream replay for pages that passed Pass 1.
  Returns exact glyph bounding rectangles for each regex match.

Y adjustment:
  Returned Y = rect.GetY() + rect.GetHeight()
  → signature bottom-left = anchor text top-left
  → anchor label remains visible below the signature
```

**Signing flow:**
```
LoadPkcs12()
  Pkcs12StoreBuilder → finds first key alias
  Extracts: AsymmetricKeyParameter (RSA/ECDSA private key)
            IX509Certificate[] (full chain, leaf first)
            string CN (from SubjectDN via regex)

SignPdf()
  PdfReader + PdfSigner (StampingProperties)
  SetPageRect → anchor.X, anchor.Y (adjusted), width, height
  SetFieldName → "DigiSign_" + 13-char GUID fragment (unique per signing)
  ConfigureCleanAppearance()
    → SignatureFieldAppearance.SetContent(text [, ImageData])
    → signer.SetSignatureAppearance(appearance)
  SignDetached → SHA-256, CMS, no TSA
```

#### `CertificateService` — Certificate Validation

Wraps `X509CertificateLoader.LoadPkcs12()` (.NET 9 API) to safely extract certificate metadata without using the deprecated `X509Certificate2` byte-array constructor.

| Method | Description |
|---|---|
| `ExtractMetadata(pfxData, password)` | Returns `CertificateInfoDto` with Subject, Issuer, SerialNumber, NotBefore, NotAfter |
| `ValidateCertificate(pfxData, password)` | Checks expiry; returns validation result |

---

### 5.3 Repositories

Both repositories follow the same pattern: scoped EF Core queries filtered by `IsActive = true`, with a soft-delete implementation.

| Repository | Key methods |
|---|---|
| `SignerRepository` | `GetAllAsync` · `GetByIdAsync` · `AddAsync` · `UpdateAsync` · `SoftDeleteAsync` |
| `SigningTemplateRepository` | Same + `.Include(t => t.Signer)` on all queries (eager-loads certificate data needed at signing time) |

---

## 6. Database Schema

### Entity Relationship Diagram

```
┌──────────────────────────────────────────────┐
│                   Signers                    │
├──────────────────────────────────────────────┤
│ PK  Id                        int            │
│     Name                      nvarchar(200)  │
│     Email                     nvarchar(200)  │◄── UNIQUE INDEX
│     CertificateData           varbinary(max) │  ← raw .p12 bytes
│     CertificatePassword       nvarchar(500)  │
│     CertificateSubject        nvarchar(500)  │
│     CertificateIssuer         nvarchar(500)  │
│     CertificateSerialNumber   nvarchar(100)  │
│     CertificateNotBefore      datetime2      │
│     CertificateExpiry         datetime2      │
│     SignatureImage            varbinary(max) │  ← nullable
│     SignatureImageContentType nvarchar(50)   │  ← default ''
│     CreatedAt                 datetime2      │
│     IsActive                  bit            │  ← soft-delete flag
└─────────────────────┬────────────────────────┘
                      │  1
                      │
                      │  many (ON DELETE RESTRICT)
                      │
┌─────────────────────▼────────────────────────┐
│               SigningTemplates               │
├──────────────────────────────────────────────┤
│ PK  Id              int                      │
│     Name            nvarchar(200)            │
│     Description     nvarchar(1000)           │
│     AnchorText      nvarchar(100)            │  ← default '[[SIGN_HERE]]'
│     SignatureWidth  real                     │  ← default 200
│     SignatureHeight real                     │  ← default 80
│ FK  SignerId        int  → Signers.Id        │
│     CreatedAt       datetime2                │
│     IsActive        bit                      │  ← soft-delete flag
└──────────────────────────────────────────────┘
```

### Table: `Signers`

| Column | Type | Nullable | Default | Notes |
|---|---|---|---|---|
| `Id` | `int` | No | auto-increment | Primary key |
| `Name` | `nvarchar(200)` | No | — | Display name |
| `Email` | `nvarchar(200)` | No | — | Indexed for lookup |
| `CertificateData` | `varbinary(max)` | No | — | Raw `.p12` file bytes |
| `CertificatePassword` | `nvarchar(500)` | No | — | PKCS#12 password |
| `CertificateSubject` | `nvarchar(500)` | Yes | — | Parsed Subject DN |
| `CertificateIssuer` | `nvarchar(500)` | Yes | — | Parsed Issuer DN |
| `CertificateSerialNumber` | `nvarchar(100)` | Yes | — | Hex serial |
| `CertificateNotBefore` | `datetime2` | Yes | — | Validity start |
| `CertificateExpiry` | `datetime2` | Yes | — | Validity end |
| `SignatureImage` | `varbinary(max)` | Yes | `NULL` | Handwritten-signature image |
| `SignatureImageContentType` | `nvarchar(50)` | No | `''` | MIME type (`image/png`, `image/jpeg`) |
| `CreatedAt` | `datetime2` | No | — | Record creation timestamp |
| `IsActive` | `bit` | No | `1` | `0` = soft-deleted |

### Table: `SigningTemplates`

| Column | Type | Nullable | Default | Notes |
|---|---|---|---|---|
| `Id` | `int` | No | auto-increment | Primary key |
| `Name` | `nvarchar(200)` | No | — | Template display name |
| `Description` | `nvarchar(1000)` | Yes | — | Optional description |
| `AnchorText` | `nvarchar(100)` | No | `[[SIGN_HERE]]` | Keyword to locate in the PDF |
| `SignatureWidth` | `real` | No | `200` | PDF points (1 pt = 1/72 inch) |
| `SignatureHeight` | `real` | No | `80` | PDF points |
| `SignerId` | `int` | No | — | Foreign key → `Signers.Id` (RESTRICT) |
| `CreatedAt` | `datetime2` | No | — | Record creation timestamp |
| `IsActive` | `bit` | No | `1` | `0` = soft-deleted |

### EF Core Migrations

| Migration | Date | Changes |
|---|---|---|
| `InitialCreate` | 2026-04-23 | Creates `Signers` and `SigningTemplates` tables with all base columns |
| `AddSignerSignatureImage` | 2026-04-24 | Adds `SignatureImage` (`varbinary(max)`, nullable) and `SignatureImageContentType` (`nvarchar(50)`, default `''`) to `Signers` |

---

## 7. Signing Pipeline

### Visual Signature Block Layout

**With signature image:**
```
┌─────────────────────────────────────────────────────────┐
│                                                         │
│   [Handwritten Signature Image]  Digitally signed by    │
│                                  Juan Dela Cruz         │
│                                  Date: 2026.04.24       │
│                                  06:17:16 UTC           │
│                                                         │
└─────────────────────────────────────────────────────────┘
  [[SIGN_HERE]]   ← anchor label (below, not overlapped)
```

**Text only (no image):**
```
┌─────────────────────────────────────────────────────────┐
│   Digitally signed by Juan Dela Cruz                    │
│   Date: 2026.04.24 06:17:16 UTC                        │
└─────────────────────────────────────────────────────────┘
  [[SIGN_HERE]]
```

**Text only, date stamp unchecked:**
```
┌─────────────────────────────────────────────────────────┐
│   Digitally signed by Juan Dela Cruz                    │
└─────────────────────────────────────────────────────────┘
  [[SIGN_HERE]]
```

### Signature Technical Details

| Property | Value |
|---|---|
| Signature format | PKCS#7 CMS detached (`adbe.pkcs7.detached`) |
| Digest algorithm | SHA-256 |
| Signature algorithm | RSA or ECDSA (determined by the key in the .p12) |
| Timestamp authority | None (local clock timestamp only) |
| Field name | `DigiSign_<13-char GUID>` — unique per signing |
| Visual appearance API | `SignatureFieldAppearance.SetContent()` (iText 8 non-deprecated) |
| Signer name source | Certificate CN (Common Name) from Subject DN; `Signer.Name` as fallback |
| Reason / Location | Deliberately omitted from the visual block |

---

## 8. Interface Contracts

### `IPdfService`

```csharp
// Scans every PDF page for anchorText; returns bounding boxes adjusted above the anchor.
// Returns empty list when not found — never throws for missing anchor.
Task<IReadOnlyList<AnchorLocationDto>> FindAnchorLocationsAsync(
    byte[] pdfData, string anchorText);

// Locates first anchor occurrence and embeds a PKCS#7 CMS detached signature.
// Throws InvalidOperationException when anchor is absent.
Task<byte[]> ApplyDigitalSignatureAsync(
    byte[] pdfData,
    byte[] pfxData,
    string pfxPassword,
    string anchorText,
    float signatureWidth,
    float signatureHeight,
    string signerName,
    byte[]? signatureImage = null,
    bool includeDate = true);
```

### `ICertificateService`

```csharp
CertificateInfoDto ExtractMetadata(byte[] pfxData, string password);
bool ValidateCertificate(byte[] pfxData, string password);
```

### `ISignerRepository`

```csharp
Task<IEnumerable<Signer>> GetAllAsync();
Task<Signer?> GetByIdAsync(int id);
Task AddAsync(Signer signer);
Task UpdateAsync(Signer signer);
Task SoftDeleteAsync(int id);
```

### `ISigningTemplateRepository`

```csharp
Task<IEnumerable<SigningTemplate>> GetAllAsync();
Task<SigningTemplate?> GetByIdAsync(int id);
Task AddAsync(SigningTemplate template);
Task UpdateAsync(SigningTemplate template);
Task SoftDeleteAsync(int id);
```

---

## 9. Data Transfer Objects

| DTO | Properties | Purpose |
|---|---|---|
| `AnchorLocationDto` | `PageNumber, X, Y, Width, Height` | Carries anchor bounding-box from detection to UI and signing engine |
| `CertificateInfoDto` | `Subject, Issuer, SerialNumber, NotBefore, NotAfter` + computed `IsValid`, `DaysUntilExpiry` | Read-model for displaying certificate metadata on the Signers page |
| `SignerDto` | `Id, Name, Email, CertificateSubject, CertificateIssuer, CertificateExpiry, IsActive` + computed `IsCertificateExpired` | Projection used in Signers list (avoids loading binary cert data) |
| `SigningTemplateDto` | `Id, Name, Description, AnchorText, SignatureWidth, SignatureHeight, SignerId, SignerName, IsActive` | Projection for Templates list |
| `SigningResultDto` | `Success, Message, SignedPdfData, FileName, AnchorLocations` | Optional result envelope for future API-layer use |

---

## 10. Running the Application

### Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 9.0 | `dotnet --version` |
| Docker Desktop | Latest | Hosts SQL Server 2022 |
| EF Core CLI | Any | `dotnet tool install -g dotnet-ef` |

### Start SQL Server

```bash
# First run — create the container
docker run -e "ACCEPT_EULA=Y" -e "SA_PASSWORD=YourStrong@Passw0rd" \
  -p 1433:1433 --name digisign-sql -d \
  mcr.microsoft.com/mssql/server:2022-latest

# Subsequent runs
docker start digisign-sql
```

### Apply Migrations

```bash
cd DigiSign

# macOS — dotnet-ef needs DOTNET_ROOT
DOTNET_ROOT=/usr/local/share/dotnet \
  /Users/$USER/.dotnet/tools/dotnet-ef database update

# Windows / Linux
dotnet ef database update
```

### Run the Application

```bash
cd DigiSign
ASPNETCORE_ENVIRONMENT=Development dotnet run
```

Open **http://localhost:5000** in your browser.

> On macOS, use the full dotnet path if `dotnet` is not on PATH:  
> `ASPNETCORE_ENVIRONMENT=Development /usr/local/share/dotnet/dotnet run`

### Typical Workflow

```
1. Signers page  →  Add signer
   - Upload .p12 / .pfx certificate file
   - Enter the certificate password (min 8 alphanumeric)
   - Optionally upload a handwritten-signature image (PNG/JPEG, max 500 KB)
   - Save

2. Templates page  →  Add template
   - Name the template
   - Set the anchor text that appears in your PDF (e.g. [[SIGN_HERE]])
   - Set signature field dimensions (width × height in points)
   - Link to a signer
   - Save

3. Sign page  →  Apply signature
   - Upload the PDF document
   - Select the signing template
   - Optionally uncheck "Include date stamp"
   - Click Apply Signature
   - Download the signed PDF
```

---

## NuGet Package Reference

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer"
                    Version="9.0.4" />
  <PackageReference Include="Microsoft.EntityFrameworkCore.Tools"
                    Version="9.0.4">
    <PrivateAssets>all</PrivateAssets>
    <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
  </PackageReference>
  <PackageReference Include="itext"
                    Version="8.0.5" />
  <PackageReference Include="itext.bouncy-castle-adapter"
                    Version="8.0.5" />
</ItemGroup>
```

---

*Generated 2026-04-24 — DigiSign prototype v1.0*
