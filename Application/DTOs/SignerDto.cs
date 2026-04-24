namespace DigiSign.Application.DTOs;

public record SignerDto(
    int Id,
    string Name,
    string Email,
    string CertificateSubject,
    string CertificateIssuer,
    DateTime CertificateExpiry,
    bool IsActive)
{
    public bool IsCertificateExpired => DateTime.UtcNow > CertificateExpiry;
}
