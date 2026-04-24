using System.Security.Cryptography.X509Certificates;
using DigiSign.Application.DTOs;
using DigiSign.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace DigiSign.Infrastructure.Services;

public class CertificateService(ILogger<CertificateService> logger) : ICertificateService
{
    public CertificateInfoDto ExtractMetadata(byte[] pfxData, string password)
    {
        using var cert = LoadCertificate(pfxData, password);

        return new CertificateInfoDto(
            Subject: cert.Subject,
            Issuer: cert.IssuerName.Name ?? cert.Issuer,
            SerialNumber: cert.SerialNumber ?? string.Empty,
            NotBefore: cert.NotBefore.ToUniversalTime(),
            NotAfter: cert.NotAfter.ToUniversalTime());
    }

    public bool ValidateCertificate(byte[] pfxData, string password)
    {
        try
        {
            using var cert = LoadCertificate(pfxData, password);
            var now = DateTime.UtcNow;
            return now >= cert.NotBefore.ToUniversalTime()
                && now <= cert.NotAfter.ToUniversalTime();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Certificate validation failed.");
            return false;
        }
    }

    private static X509Certificate2 LoadCertificate(byte[] pfxData, string password) =>
        X509CertificateLoader.LoadPkcs12(
            pfxData, password,
            X509KeyStorageFlags.Exportable);
}
