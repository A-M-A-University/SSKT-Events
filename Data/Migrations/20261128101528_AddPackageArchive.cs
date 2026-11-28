using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSKT_Events.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPackageArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "EventPackages",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "EventPackages");
        }
    }
}
