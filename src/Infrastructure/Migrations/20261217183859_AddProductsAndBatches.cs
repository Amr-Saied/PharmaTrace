using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261217183859_AddProductsAndBatches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ManufacturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                HasBatches = table.Column<bool>(type: "bit", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
                table.ForeignKey(
                    name: "FK_Products_Companies_ManufacturerId",
                    column: x => x.ManufacturerId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Batches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatchNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                PlannedQuantity = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Batches", x => x.Id);
                table.CheckConstraint("CK_Batches_PlannedQuantity", "[PlannedQuantity] BETWEEN 1 AND 100000");
                table.ForeignKey(
                    name: "FK_Batches_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Batches_ProductId_BatchNumber",
            table: "Batches",
            columns: new[] { "ProductId", "BatchNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_Gtin",
            table: "Products",
            column: "Gtin",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_ManufacturerId",
            table: "Products",
            column: "ManufacturerId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Batches");

        migrationBuilder.DropTable(
            name: "Products");
    }
}
