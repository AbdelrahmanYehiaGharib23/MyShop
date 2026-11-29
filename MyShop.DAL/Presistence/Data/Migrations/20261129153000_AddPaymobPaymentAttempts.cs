using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyShop.DAL.Presistence.Data.DbInitializer;

#nullable disable

namespace MyShop.DAL.Presistence.Data.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261129153000_AddPaymobPaymentAttempts")]
    public partial class AddPaymobPaymentAttempts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymobPaymentAttempts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    PaymobIntentionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PaymobOrderId = table.Column<long>(type: "bigint", nullable: false),
                    MerchantOrderId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    AmountCents = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymobPaymentAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymobPaymentAttempts_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymobPaymentAttempts_OrderId",
                table: "PaymobPaymentAttempts",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymobPaymentAttempts_PaymobIntentionId",
                table: "PaymobPaymentAttempts",
                column: "PaymobIntentionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymobPaymentAttempts_PaymobOrderId",
                table: "PaymobPaymentAttempts",
                column: "PaymobOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymobPaymentAttempts_MerchantOrderId",
                table: "PaymobPaymentAttempts",
                column: "MerchantOrderId",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PaymobPaymentAttempts");
        }
    }
}
