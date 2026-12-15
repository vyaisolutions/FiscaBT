using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FiscaBT.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddComisiones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Comisiones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    TotalFactura = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PorcentajeMdr = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MontoComision = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IvaComision = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NetoComercio = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FechaCalculo = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Comisiones", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Comisiones");
        }
    }
}
