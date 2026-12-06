using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecondChapter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppleInAppPurchase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "store",
                table: "subscriptions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Razorpay");

            migrationBuilder.AddColumn<string>(
                name: "store",
                table: "payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Razorpay");

            migrationBuilder.AddColumn<string>(
                name: "store_environment",
                table: "payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_subscriptions_gateway_subscription_id",
                table: "subscriptions",
                column: "gateway_subscription_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_subscriptions_gateway_subscription_id",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "store",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "store",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "store_environment",
                table: "payments");
        }
    }
}
