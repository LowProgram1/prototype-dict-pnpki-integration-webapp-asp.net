namespace DigiSign.Application.DTOs;

public record SigningTemplateDto(
    int Id,
    string Name,
    string Description,
    string AnchorText,
    float SignatureWidth,
    float SignatureHeight,
    int SignerId,
    string SignerName,
    bool IsActive);
