namespace DigiSign.Application.DTOs;

public record SigningResultDto(
    bool Success,
    string Message,
    byte[]? SignedPdfData,
    string? FileName,
    IReadOnlyList<AnchorLocationDto> AnchorLocations);
