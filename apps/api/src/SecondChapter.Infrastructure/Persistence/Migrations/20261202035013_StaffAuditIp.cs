using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecondChapter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffAuditIp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log_ip",
                columns: table => new
                {
                    audit_id = table.Column<long>(type: "bigint", nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    masked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log_ip", x => x.audit_id);
                    table.ForeignKey(
                        name: "fk_audit_log_ip_audit_log_audit_id",
                        column: x => x.audit_id,
                        principalTable: "audit_log",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_ip_masked_at",
                table: "audit_log_ip",
                column: "masked_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log_ip");
        }
    }
}
