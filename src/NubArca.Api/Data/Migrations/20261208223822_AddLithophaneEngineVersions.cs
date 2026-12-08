using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NubArca.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLithophaneEngineVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Every existing project, map and strip keeps engine 1, the
            // legacy engine: which algorithm drew it cannot be proven, so it
            // is never claimed to be a newer one. Published STLs are untouched;
            // their real size and triangle count are read from their own header
            // the first time they are listed.
            migrationBuilder.AddColumn<int>(
                name: "EngineVersion",
                table: "lithophane_strips",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AlterColumn<int>(
                name: "EngineVersion",
                table: "lithophane_projects",
                type: "integer",
                nullable: false,
                defaultValue: 1,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<long>(
                name: "ArtifactSizeBytes",
                table: "lithophane_projects",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ArtifactTriangleCount",
                table: "lithophane_projects",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PixelMapEngineVersion",
                table: "lithophane_projects",
                type: "integer",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EngineVersion",
                table: "lithophane_strips");

            migrationBuilder.DropColumn(
                name: "ArtifactSizeBytes",
                table: "lithophane_projects");

            migrationBuilder.DropColumn(
                name: "ArtifactTriangleCount",
                table: "lithophane_projects");

            migrationBuilder.DropColumn(
                name: "PixelMapEngineVersion",
                table: "lithophane_projects");

            migrationBuilder.AlterColumn<int>(
                name: "EngineVersion",
                table: "lithophane_projects",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 1);
        }
    }
}
