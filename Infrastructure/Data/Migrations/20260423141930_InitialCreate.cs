using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigiSign.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Signers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CertificateData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CertificatePassword = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CertificateSubject = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CertificateIssuer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CertificateSerialNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CertificateNotBefore = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CertificateExpiry = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Signers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SigningTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    AnchorText = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "[[SIGN_HERE]]"),
                    SignatureWidth = table.Column<float>(type: "real", nullable: false, defaultValue: 200f),
                    SignatureHeight = table.Column<float>(type: "real", nullable: false, defaultValue: 80f),
                    SignerId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SigningTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SigningTemplates_Signers_SignerId",
                        column: x => x.SignerId,
                        principalTable: "Signers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Signers_Email",
                table: "Signers",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_SigningTemplates_SignerId",
                table: "SigningTemplates",
                column: "SignerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SigningTemplates");

            migrationBuilder.DropTable(
                name: "Signers");
        }
    }
}
