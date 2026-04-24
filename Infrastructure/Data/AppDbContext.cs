using DigiSign.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DigiSign.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Signer> Signers => Set<Signer>();
    public DbSet<SigningTemplate> SigningTemplates => Set<SigningTemplate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Signer>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.Email)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.CertificateData)
                  .IsRequired()
                  .HasColumnType("varbinary(max)");

            entity.Property(e => e.CertificatePassword)
                  .IsRequired()
                  .HasMaxLength(500);

            entity.Property(e => e.CertificateSubject)
                  .HasMaxLength(500);

            entity.Property(e => e.CertificateIssuer)
                  .HasMaxLength(500);

            entity.Property(e => e.CertificateSerialNumber)
                  .HasMaxLength(100);

            entity.Property(e => e.SignatureImage)
                  .HasColumnType("varbinary(max)")
                  .IsRequired(false);

            entity.Property(e => e.SignatureImageContentType)
                  .HasMaxLength(50)
                  .HasDefaultValue(string.Empty);

            entity.HasMany(e => e.SigningTemplates)
                  .WithOne(t => t.Signer)
                  .HasForeignKey(t => t.SignerId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.Email);
        });

        modelBuilder.Entity<SigningTemplate>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.Description)
                  .HasMaxLength(1000);

            entity.Property(e => e.AnchorText)
                  .IsRequired()
                  .HasMaxLength(100)
                  .HasDefaultValue("[[SIGN_HERE]]");

            entity.Property(e => e.SignatureWidth)
                  .HasDefaultValue(200f);

            entity.Property(e => e.SignatureHeight)
                  .HasDefaultValue(80f);
        });
    }
}
