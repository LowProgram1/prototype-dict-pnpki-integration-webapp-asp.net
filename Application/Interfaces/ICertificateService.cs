using DigiSign.Application.DTOs;

namespace DigiSign.Application.Interfaces;

public interface ICertificateService
{
    /// <summary>Extracts Subject, Issuer, SerialNumber, and validity dates from a PFX byte array.</summary>
    CertificateInfoDto ExtractMetadata(byte[] pfxData, string password);

    /// <summary>Returns true when the certificate chain is trusted and the certificate has not expired.</summary>
    bool ValidateCertificate(byte[] pfxData, string password);
}
