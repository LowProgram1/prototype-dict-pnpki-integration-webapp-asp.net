namespace DigiSign.Application.DTOs;

public record CertificateInfoDto(
    string Subject,
    string Issuer,
    string SerialNumber,
    DateTime NotBefore,
    DateTime NotAfter)
{
    public bool IsValid => DateTime.UtcNow >= NotBefore && DateTime.UtcNow <= NotAfter;
    public int DaysUntilExpiry => (int)(NotAfter - DateTime.UtcNow).TotalDays;
}
