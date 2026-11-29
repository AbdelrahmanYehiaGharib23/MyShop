using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyShop.DAL.Presistence.Data.DbInitializer;

#nullable disable

namespace MyShop.DAL.Presistence.Data.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261129120000_AddOtpAttemptControls")]
    public partial class AddOtpAttemptControls : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "PasswordResetTokens",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenType",
                table: "PasswordResetTokens",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.Sql("UPDATE [PasswordResetTokens] SET [FailedAttempts] = 0, [TokenType] = N'LegacyInvalid', [IsUsed] = 1");
            migrationBuilder.Sql("UPDATE [AspNetUsers] SET [EmailConfirmed] = 0 WHERE [EmailConfirmed] = 1");

            migrationBuilder.AlterColumn<int>(
                name: "FailedAttempts",
                table: "PasswordResetTokens",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "TokenType",
                table: "PasswordResetTokens",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32,
                oldNullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "PasswordResetTokens");

            migrationBuilder.DropColumn(
                name: "TokenType",
                table: "PasswordResetTokens");
        }
    }
}
