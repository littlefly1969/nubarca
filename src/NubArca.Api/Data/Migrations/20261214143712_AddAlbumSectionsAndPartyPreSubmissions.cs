using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NubArca.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAlbumSectionsAndPartyPreSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPreSubmission",
                table: "party_upload_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "PartyInvitationGroupId",
                table: "party_upload_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreSubmissionCount",
                table: "party_participants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PreSubmissionCount",
                table: "party_invitation_groups",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxPreSubmissionsPerGuest",
                table: "party_album_links",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SlideshowSource",
                table: "party_album_links",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "mixed");

            migrationBuilder.AddColumn<string>(
                name: "SectionName",
                table: "album_transfer_items",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SectionId",
                table: "album_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "album_sections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AlbumId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NameKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SystemKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_album_sections", x => x.Id);
                    table.UniqueConstraint("ak_album_sections_album_id", x => new { x.AlbumId, x.Id });
                    table.ForeignKey(
                        name: "FK_album_sections_albums_AlbumId",
                        column: x => x.AlbumId,
                        principalTable: "albums",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_party_upload_items_invitation_group",
                table: "party_upload_items",
                column: "PartyInvitationGroupId");

            migrationBuilder.CreateIndex(
                name: "ix_album_items_album_section",
                table: "album_items",
                columns: new[] { "AlbumId", "SectionId" });

            migrationBuilder.CreateIndex(
                name: "ux_album_sections_album_name",
                table: "album_sections",
                columns: new[] { "AlbumId", "NameKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_album_sections_album_system_key",
                table: "album_sections",
                columns: new[] { "AlbumId", "SystemKey" },
                unique: true,
                filter: "\"SystemKey\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_album_items_album_sections",
                table: "album_items",
                columns: new[] { "AlbumId", "SectionId" },
                principalTable: "album_sections",
                principalColumns: new[] { "AlbumId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_album_items_album_sections",
                table: "album_items");

            migrationBuilder.DropTable(
                name: "album_sections");

            migrationBuilder.DropIndex(
                name: "ix_party_upload_items_invitation_group",
                table: "party_upload_items");

            migrationBuilder.DropIndex(
                name: "ix_album_items_album_section",
                table: "album_items");

            migrationBuilder.DropColumn(
                name: "IsPreSubmission",
                table: "party_upload_items");

            migrationBuilder.DropColumn(
                name: "PartyInvitationGroupId",
                table: "party_upload_items");

            migrationBuilder.DropColumn(
                name: "PreSubmissionCount",
                table: "party_participants");

            migrationBuilder.DropColumn(
                name: "PreSubmissionCount",
                table: "party_invitation_groups");

            migrationBuilder.DropColumn(
                name: "MaxPreSubmissionsPerGuest",
                table: "party_album_links");

            migrationBuilder.DropColumn(
                name: "SlideshowSource",
                table: "party_album_links");

            migrationBuilder.DropColumn(
                name: "SectionName",
                table: "album_transfer_items");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "album_items");
        }
    }
}
