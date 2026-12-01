using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CargoTrack.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryCodeHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryCode",
                table: "Cargos");

            migrationBuilder.AddColumn<int>(
                name: "DeliveryCodeFailedAttempts",
                table: "Cargos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryCodeHash",
                table: "Cargos",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryCodeFailedAttempts",
                table: "Cargos");

            migrationBuilder.DropColumn(
                name: "DeliveryCodeHash",
                table: "Cargos");

            migrationBuilder.AddColumn<string>(
                name: "DeliveryCode",
                table: "Cargos",
                type: "nvarchar(6)",
                maxLength: 6,
                nullable: true);
        }
    }
}
