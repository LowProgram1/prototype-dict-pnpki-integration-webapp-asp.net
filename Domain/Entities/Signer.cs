namespace DigiSign.Domain.Entities;

public class Signer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public byte[] CertificateData { get; set; } = [];
    public string CertificatePassword { get; set; } = string.Empty;
    public string CertificateSubject { get; set; } = string.Empty;
    public string CertificateIssuer { get; set; } = string.Empty;
    public string CertificateSerialNumber { get; set; } = string.Empty;
    public DateTime CertificateNotBefore { get; set; }
    public DateTime CertificateExpiry { get; set; }
    public byte[]? SignatureImage { get; set; }
    public string SignatureImageContentType { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    public ICollection<SigningTemplate> SigningTemplates { get; set; } = [];
}
