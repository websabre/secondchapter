using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecondChapter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountingRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payments_members_member_id",
                table: "payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "member_id",
                table: "payments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "detached_at",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_members_member_id",
                table: "payments",
                column: "member_id",
                principalTable: "members",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payments_members_member_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "detached_at",
                table: "payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "member_id",
                table: "payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_members_member_id",
                table: "payments",
                column: "member_id",
                principalTable: "members",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
