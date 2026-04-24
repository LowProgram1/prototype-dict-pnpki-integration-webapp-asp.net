using DigiSign.Application.DTOs;

namespace DigiSign.Application.Interfaces;

public interface IPdfService
{
    /// <summary>
    /// Scans every page for the anchor text and returns its bounding box coordinates.
    /// Returns an empty list when the anchor is not present in the document.
    /// </summary>
    Task<IReadOnlyList<AnchorLocationDto>> FindAnchorLocationsAsync(byte[] pdfData, string anchorText);

    /// <summary>
    /// Locates the first occurrence of <paramref name="anchorText"/> and embeds a
    /// PKCS#7 digital signature with a clean appearance:
    /// "Digitally signed by {signerName} / Date: {timestamp}".
    /// When <paramref name="signatureImage"/> is provided the visual block renders
    /// in GRAPHIC_AND_DESCRIPTION mode (image left, text right); otherwise DESCRIPTION-only.
    /// Reason and Location are intentionally excluded from the visual block.
    /// Set <paramref name="includeDate"/> to false to omit the timestamp line.
    /// </summary>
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
}
