using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecondChapter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Profiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "city_code",
                table: "member_profiles",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "community",
                table: "member_profiles",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "family_name",
                table: "member_profiles",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "languages",
                table: "member_profiles",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateTable(
                name: "chapter_cards",
                columns: table => new
                {
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    marital_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    children = table.Column<int>(type: "integer", nullable: true),
                    children_live_with = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    living_arrangement = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    obligations = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    relocation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    non_negotiables = table.Column<string[]>(type: "text[]", nullable: false),
                    one_line = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: true),
                    one_line_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    one_line_reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    one_line_appeal = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    rungs = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chapter_cards", x => x.member_id);
                    table.ForeignKey(
                        name: "fk_chapter_cards_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    clear_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    blurred_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    appeal_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_photos", x => x.id);
                    table.ForeignKey(
                        name: "fk_photos_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_city_code",
                table: "member_profiles",
                column: "city_code");

            migrationBuilder.CreateIndex(
                name: "ix_chapter_cards_one_line_status",
                table: "chapter_cards",
                column: "one_line_status");

            migrationBuilder.CreateIndex(
                name: "ix_photos_member_id_position",
                table: "photos",
                columns: new[] { "member_id", "position" });

            migrationBuilder.CreateIndex(
                name: "ix_photos_status_created_at",
                table: "photos",
                columns: new[] { "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chapter_cards");

            migrationBuilder.DropTable(
                name: "photos");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_city_code",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "city_code",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "community",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "family_name",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "languages",
                table: "member_profiles");
        }
    }
}
