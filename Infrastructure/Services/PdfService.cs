using System.Text.RegularExpressions;
using DigiSign.Application.DTOs;
using DigiSign.Application.Interfaces;
using iText.Bouncycastle.Crypto;
using iText.Bouncycastle.X509;
using iText.Commons.Bouncycastle.Cert;
using iText.Forms.Form.Element;
using iText.IO.Image;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using iText.Signatures;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Pkcs;

namespace DigiSign.Infrastructure.Services;

/// <summary>
/// Implements PDF digital-signature operations for the DigiSign system.
/// </summary>
/// <remarks>
/// <para>
/// <b>Signing pipeline overview</b>
/// <list type="number">
///   <item>
///     <description>
///       <see cref="FindAnchorLocationsAsync"/> scans every page of the PDF for a
///       caller-supplied anchor string (e.g. <c>[[SIGN_HERE]]</c>) and returns the
///       PDF-coordinate bounding boxes of every occurrence.
///     </description>
///   </item>
///   <item>
///     <description>
///       <see cref="ApplyDigitalSignatureAsync"/> takes the first anchor location,
///       loads the PKCS#12 certificate, positions the signature field immediately
///       above the anchor label, and writes a PKCS#7 CMS detached signature.
///     </description>
///   </item>
/// </list>
/// </para>
/// <para>
/// <b>Library dependencies</b>
/// <list type="bullet">
///   <item><description>
///     <b>iText 8.0.5</b> — PDF reading, text extraction, signature field placement,
///     and the <see cref="SignatureFieldAppearance"/> visual appearance API.
///   </description></item>
///   <item><description>
///     <b>Bouncy Castle (.NET)</b> — PKCS#12 store loading, private-key extraction,
///     and X.509 certificate-chain construction required by iText's signing engine.
///   </description></item>
/// </list>
/// </para>
/// </remarks>
public class PdfService(ILogger<PdfService> logger) : IPdfService
{
    // ─── Public Interface ─────────────────────────────────────────────────────

    /// <summary>
    /// Scans every page of <paramref name="pdfData"/> for <paramref name="anchorText"/>
    /// and returns the PDF-coordinate position of each match, adjusted so a signature
    /// field placed at the returned <c>Y</c> sits <em>above</em> the anchor label.
    /// </summary>
    /// <param name="pdfData">Raw bytes of the source PDF document.</param>
    /// <param name="anchorText">
    ///   Literal string to locate (e.g. <c>[[SIGN_HERE]]</c>).
    ///   Matching is case-insensitive.
    /// </param>
    /// <returns>
    ///   A read-only list of <see cref="AnchorLocationDto"/> records — one per
    ///   occurrence found. Returns an empty list when the text is absent; never
    ///   throws for a missing anchor.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Two-pass detection strategy</b>
    /// </para>
    /// <para>
    /// A cheap first pass with <c>SimpleTextExtractionStrategy</c> determines whether
    /// the anchor string is present on a given page at all. Only pages that contain the
    /// text proceed to the expensive second pass with
    /// <c>RegexBasedLocationExtractionStrategy</c>, which replays the page's content
    /// stream to obtain exact glyph bounding boxes. This avoids the full content-stream
    /// replay on pages that don't have the anchor.
    /// </para>
    /// <para>
    /// <b>Y-coordinate adjustment</b>
    /// </para>
    /// <para>
    /// PDF coordinates place the origin at the page's bottom-left; Y increases upward.
    /// <c>RegexBasedLocationExtractionStrategy</c> returns the glyph's bounding box,
    /// so <c>rect.GetY()</c> is the <em>bottom</em> of the anchor text and
    /// <c>rect.GetY() + rect.GetHeight()</c> is its <em>top</em>. The returned
    /// <c>Y</c> is set to this top edge so that a signature field placed at
    /// <c>(X, Y)</c> has its lower-left corner flush with the top of the anchor
    /// label — the label remains visible below the signature.
    /// </para>
    /// <para>
    /// The heavy iText work (PDF parsing, content-stream processing) is offloaded to
    /// <c>Task.Run</c> because it is CPU-bound and would otherwise block the Blazor
    /// Server render thread.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<AnchorLocationDto>> FindAnchorLocationsAsync(
        byte[] pdfData, string anchorText)
    {
        var locations = new List<AnchorLocationDto>();

        await Task.Run(() =>
        {
            using var ms     = new MemoryStream(pdfData);
            using var reader = new PdfReader(ms);
            using var doc    = new PdfDocument(reader);

            for (int page = 1; page <= doc.GetNumberOfPages(); page++)
            {
                // Pass 1 — fast plain-text check; skip pages without the anchor.
                var strategy = new SimpleTextExtractionStrategy();
                var content  = PdfTextExtractor.GetTextFromPage(doc.GetPage(page), strategy);

                if (!content.Contains(anchorText, StringComparison.OrdinalIgnoreCase))
                    continue;

                // Pass 2 — precise glyph-level bounding box via regex content replay.
                var locationStrategy = new RegexBasedLocationExtractionStrategy(
                    Regex.Escape(anchorText));
                var processor = new PdfCanvasProcessor(locationStrategy);
                processor.ProcessPageContent(doc.GetPage(page));

                foreach (var result in locationStrategy.GetResultantLocations())
                {
                    var rect = result.GetRectangle();

                    // Shift Y up by the anchor text's glyph height so the signature block
                    // sits above the anchor label rather than overlapping it.
                    locations.Add(new AnchorLocationDto(
                        PageNumber: page,
                        X:          rect.GetX(),
                        Y:          rect.GetY() + rect.GetHeight(),
                        Width:       200f,
                        Height:      80f));
                }
            }
        });

        return locations;
    }

    /// <summary>
    /// Embeds a PKCS#7 CMS detached digital signature into <paramref name="pdfData"/>
    /// and returns the signed PDF bytes.
    /// </summary>
    /// <param name="pdfData">Raw bytes of the unsigned source PDF.</param>
    /// <param name="pfxData">Raw bytes of the PKCS#12 (.p12 / .pfx) certificate file.</param>
    /// <param name="pfxPassword">Password protecting the PKCS#12 store.</param>
    /// <param name="anchorText">
    ///   Anchor string in the document that marks the signature placement area.
    ///   Must be present; otherwise an <see cref="InvalidOperationException"/> is thrown.
    /// </param>
    /// <param name="signatureWidth">Width of the signature field in PDF user units (points).</param>
    /// <param name="signatureHeight">Height of the signature field in PDF user units (points).</param>
    /// <param name="signerName">
    ///   Fallback display name used only when the certificate carries no Common Name (CN).
    ///   In practice the CN extracted from the certificate always takes precedence.
    /// </param>
    /// <param name="signatureImage">
    ///   Optional raw bytes (PNG or JPEG) of the handwritten signature image.
    ///   When provided, the visual block renders the image beside the description text.
    ///   When <see langword="null"/> or empty, a text-only block is rendered.
    /// </param>
    /// <param name="includeDate">
    ///   <see langword="true"/> (default) to include a <c>Date: yyyy.MM.dd HH:mm:ss UTC</c>
    ///   line in the visual block; <see langword="false"/> to omit it.
    /// </param>
    /// <returns>Raw bytes of the signed PDF document.</returns>
    /// <exception cref="InvalidOperationException">
    ///   Thrown when <paramref name="anchorText"/> cannot be found anywhere in the document.
    /// </exception>
    /// <remarks>
    /// Only the <em>first</em> occurrence of the anchor text is signed. The signing
    /// work is offloaded to <c>Task.Run</c> because iText's PDF stamping is CPU-bound.
    /// </remarks>
    public async Task<byte[]> ApplyDigitalSignatureAsync(
        byte[] pdfData,
        byte[] pfxData,
        string pfxPassword,
        string anchorText,
        float signatureWidth,
        float signatureHeight,
        string signerName,
        byte[]? signatureImage = null,
        bool includeDate = true)
    {
        var locations = await FindAnchorLocationsAsync(pdfData, anchorText);

        if (locations.Count == 0)
            throw new InvalidOperationException(
                $"Anchor text '{anchorText}' was not found in the PDF document.");

        var anchor = locations[0];
        logger.LogInformation(
            "Signing at page {Page} X={X} Y={Y} Signer={Name} IncludeDate={IncludeDate}",
            anchor.PageNumber, anchor.X, anchor.Y, signerName, includeDate);

        return await Task.Run(() =>
            SignPdf(pdfData, pfxData, pfxPassword, anchor,
                    signatureWidth, signatureHeight, signerName, signatureImage, includeDate));
    }

    // ─── Private Implementation ───────────────────────────────────────────────

    /// <summary>
    /// Core signing routine — synchronous, intended to run on a thread-pool thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Signature type:</b> PKCS#7 CMS <em>detached</em> (<c>adbe.pkcs7.detached</c>).
    /// The signature bytes are stored separately from the signed byte range inside the
    /// PDF, which is the format required for PDF digital signatures and expected by
    /// Adobe Acrobat and compliant readers.
    /// </para>
    /// <para>
    /// <b>Digest algorithm:</b> SHA-256 (<see cref="DigestAlgorithms.SHA256"/>).
    /// </para>
    /// <para>
    /// <b>No timestamp authority (TSA):</b> <c>tsaClient</c> is <see langword="null"/>,
    /// so the signature carries the local signing time only. For long-term validity
    /// a TSA should be configured in the future.
    /// </para>
    /// <para>
    /// <b>Field name:</b> Prefixed with <c>DigiSign_</c> followed by the first
    /// 13 characters of a random GUID (no hyphens). This ensures uniqueness when
    /// multiple signers sign the same document sequentially.
    /// </para>
    /// <para>
    /// <b>Display name:</b> The CN extracted from the certificate takes precedence
    /// over the stored <paramref name="signerName"/> so the visual block always
    /// reflects the identity encoded in the cryptographic credential.
    /// </para>
    /// </remarks>
    private static byte[] SignPdf(
        byte[] pdfData,
        byte[] pfxData,
        string pfxPassword,
        AnchorLocationDto anchor,
        float width,
        float height,
        string signerName,
        byte[]? signatureImage,
        bool includeDate)
    {
        var (privateKey, chain, certCn) = LoadPkcs12(pfxData, pfxPassword);

        // Certificate CN takes precedence; fall back to stored name if cert has none.
        var nameToDisplay = string.IsNullOrWhiteSpace(certCn) ? signerName : certCn;

        using var inputMs  = new MemoryStream(pdfData);
        using var outputMs = new MemoryStream();

        var reader = new PdfReader(inputMs);
        var signer = new PdfSigner(reader, outputMs, new StampingProperties());

        // Reason and Location are deliberately omitted — they must not appear in
        // the visual signature block per DICT PNPKI presentation requirements.
        signer.SetPageNumber(anchor.PageNumber);
        signer.SetPageRect(new Rectangle(anchor.X, anchor.Y, width, height));
        signer.SetFieldName($"DigiSign_{Guid.NewGuid():N}"[..20]);

        ConfigureCleanAppearance(signer, nameToDisplay, signatureImage, includeDate);

        var externalSignature = new PrivateKeySignature(
            new PrivateKeyBC(privateKey), DigestAlgorithms.SHA256);

        signer.SignDetached(
            externalDigest:    new BouncyCastleDigest(),
            externalSignature: externalSignature,
            chain:             chain,
            crlList:           null,
            ocspClient:        null,
            tsaClient:         null,
            estimatedSize:     0,
            sigtype:           PdfSigner.CryptoStandard.CMS);

        return outputMs.ToArray();
    }

    /// <summary>
    /// Configures the visual appearance of the signature field using iText 8's
    /// non-deprecated <see cref="SignatureFieldAppearance"/> API.
    /// </summary>
    /// <param name="signer">The <see cref="PdfSigner"/> whose appearance is being configured.</param>
    /// <param name="signerName">Display name to embed in the description text.</param>
    /// <param name="signatureImage">
    ///   Optional handwritten-signature image bytes (PNG or JPEG).
    ///   When present, the field renders as description text on the left and the
    ///   image on the right inside the signature rectangle.
    ///   When absent, the field renders as text only.
    /// </param>
    /// <param name="includeDate">
    ///   When <see langword="true"/>, the date line is appended to the description text.
    /// </param>
    /// <remarks>
    /// <para>
    /// <b>Why not the deprecated <c>PdfSignatureAppearance</c> setters?</b>
    /// </para>
    /// <para>
    /// The older iText 8 deprecated path (<c>SetSignatureGraphic</c> +
    /// <c>SetRenderingMode(GRAPHIC_AND_DESCRIPTION)</c>) silently discards the image
    /// in iText 8.0.x because the deprecated rendering pipeline is no longer invoked
    /// by the new signing engine. The non-deprecated
    /// <see cref="SignatureFieldAppearance.SetContent(string, ImageData)"/>
    /// overload is the correct replacement and renders reliably.
    /// </para>
    /// <para>
    /// <b>Auto-generated fields suppressed:</b> Because we supply a fully custom
    /// description string, iText's automatic <em>Reason</em>, <em>Location</em>, and
    /// <em>Date</em> lines are never injected — only what
    /// <see cref="BuildSignatureText"/> produces appears in the visual block.
    /// </para>
    /// </remarks>
    private static void ConfigureCleanAppearance(
        PdfSigner signer, string signerName, byte[]? signatureImage, bool includeDate)
    {
        var text            = BuildSignatureText(signerName, includeDate);
        var fieldAppearance = new SignatureFieldAppearance(signer.GetFieldName());

        if (signatureImage is { Length: > 0 })
            // SetContent(string description, ImageData image):
            //   description text is rendered on the left side of the signature rect;
            //   the image is rendered on the right side.
            fieldAppearance.SetContent(text, ImageDataFactory.Create(signatureImage));
        else
            fieldAppearance.SetContent(text);

        signer.SetSignatureAppearance(fieldAppearance);
    }

    /// <summary>
    /// Builds the plain-text description string embedded in the signature's visual block.
    /// </summary>
    /// <param name="signerName">Display name (usually the certificate CN).</param>
    /// <param name="includeDate">
    ///   When <see langword="true"/>, appends a UTC timestamp line formatted as
    ///   <c>yyyy.MM.dd HH:mm:ss UTC</c> — the format recommended by ISO 8601 /
    ///   DICT PNPKI visual presentation guidelines.
    ///   When <see langword="false"/>, only the "Digitally signed by" line is returned.
    /// </param>
    /// <returns>
    ///   A newline-delimited string that iText renders verbatim in the signature field.
    /// </returns>
    private static string BuildSignatureText(string signerName, bool includeDate)
    {
        if (!includeDate)
            return $"Digitally signed by {signerName}";

        var timestamp = DateTime.UtcNow.ToString("yyyy.MM.dd HH:mm:ss 'UTC'");
        return $"Digitally signed by {signerName}\nDate: {timestamp}";
    }

    /// <summary>
    /// Loads a PKCS#12 store from raw bytes and extracts the private key,
    /// the full certificate chain, and the leaf certificate's Common Name.
    /// </summary>
    /// <param name="pfxData">Raw bytes of the .p12 / .pfx file.</param>
    /// <param name="password">Password protecting the PKCS#12 store.</param>
    /// <returns>
    ///   A tuple of:
    ///   <list type="bullet">
    ///     <item><description>
    ///       <c>AsymmetricKeyParameter</c> — the signer's RSA / ECDSA private key.
    ///     </description></item>
    ///     <item><description>
    ///       <c>IX509Certificate[]</c> — the full certificate chain wrapped in iText's
    ///       BouncyCastle adapter, ordered from leaf (index 0) to root.
    ///     </description></item>
    ///     <item><description>
    ///       <c>string</c> — the Common Name extracted from the leaf certificate's
    ///       Subject DN, or <see cref="string.Empty"/> when absent.
    ///     </description></item>
    ///   </list>
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Why Bouncy Castle's <c>Pkcs12Store</c> instead of <c>X509Certificate2</c>?</b>
    /// </para>
    /// <para>
    /// <c>X509Certificate2</c> with <c>X509KeyStorageFlags.EphemeralKeySet</c> is not
    /// supported on macOS (throws <see cref="PlatformNotSupportedException"/>). Using
    /// Bouncy Castle's <c>Pkcs12StoreBuilder</c> is platform-agnostic and directly
    /// produces the <c>AsymmetricKeyParameter</c> and <c>IX509Certificate[]</c> types
    /// required by iText's signing API — no conversion overhead.
    /// </para>
    /// <para>
    /// The method iterates the store's aliases to find the first entry that holds a
    /// private key (<c>IsKeyEntry</c>). PNPKI .p12 files typically contain exactly
    /// one key entry.
    /// </para>
    /// </remarks>
    private static (Org.BouncyCastle.Crypto.AsymmetricKeyParameter, IX509Certificate[], string) LoadPkcs12(
        byte[] pfxData, string password)
    {
        var store = new Pkcs12StoreBuilder().Build();
        store.Load(new MemoryStream(pfxData), password.ToCharArray());

        string alias = store.Aliases
            .Cast<string>()
            .First(a => store.IsKeyEntry(a));

        var privateKey  = store.GetKey(alias).Key;
        var certEntries = store.GetCertificateChain(alias);

        // Wrap each BouncyCastle X509Certificate in iText's adapter so the chain
        // can be passed directly to PdfSigner.SignDetached.
        var chain = certEntries
            .Select(c => (IX509Certificate)new X509CertificateBC(c.Certificate))
            .ToArray();

        var cn = ExtractCnFromCert(certEntries[0].Certificate);
        return (privateKey, chain, cn);
    }

    /// <summary>
    /// Extracts the Common Name (CN) attribute from a certificate's Subject
    /// Distinguished Name using a regex on the DN string representation.
    /// </summary>
    /// <param name="cert">The leaf certificate from the PKCS#12 chain.</param>
    /// <returns>
    ///   The CN value (e.g. <c>"Juan Dela Cruz"</c>), or <see cref="string.Empty"/>
    ///   when the Subject DN contains no CN attribute.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Why regex instead of <c>X509Name.GetValueList</c>?</b>
    /// </para>
    /// <para>
    /// BouncyCastle's <c>GetValueList(DerObjectIdentifier)</c> returns a non-generic
    /// <c>IList</c> whose element type varies across library versions (sometimes
    /// <c>string</c>, sometimes a <c>DerUtf8String</c> wrapper). Parsing the string
    /// representation returned by <c>SubjectDN.ToString()</c> — which is always a
    /// human-readable RFC 2253 / LDAP DN string — is simpler and version-stable.
    /// </para>
    /// <para>
    /// The pattern <c>(?:^|,\s*)CN=([^,]+)</c> matches:
    /// <list type="bullet">
    ///   <item><description>
    ///     <c>CN=Juan Dela Cruz, O=DICT, C=PH</c> — CN at the start of the DN.
    ///   </description></item>
    ///   <item><description>
    ///     <c>O=DICT, CN=Juan Dela Cruz, C=PH</c> — CN in the middle of the DN.
    ///   </description></item>
    /// </list>
    /// </para>
    /// </remarks>
    private static string ExtractCnFromCert(Org.BouncyCastle.X509.X509Certificate cert)
    {
        var dn    = cert.SubjectDN.ToString();
        var match = Regex.Match(dn, @"(?:^|,\s*)CN=([^,]+)");
        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }
}
