using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigiSign.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSignerSignatureImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "SignatureImage",
                table: "Signers",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SignatureImageContentType",
                table: "Signers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SignatureImage",
                table: "Signers");

            migrationBuilder.DropColumn(
                name: "SignatureImageContentType",
                table: "Signers");
        }
    }
}
