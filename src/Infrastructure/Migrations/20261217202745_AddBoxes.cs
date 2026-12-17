using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261217202745_AddBoxes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddUniqueConstraint(
            name: "AK_Batches_Id_ProductId",
            table: "Batches",
            columns: new[] { "Id", "ProductId" });

        migrationBuilder.CreateTable(
            name: "Boxes",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Serial = table.Column<string>(type: "char(12)", unicode: false, fixedLength: true, maxLength: 12, nullable: false),
                Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Boxes", x => x.Id);
                table.ForeignKey(
                    name: "FK_Boxes_Batches_BatchId_ProductId",
                    columns: x => new { x.BatchId, x.ProductId },
                    principalTable: "Batches",
                    principalColumns: new[] { "Id", "ProductId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Boxes_BatchId_ProductId",
            table: "Boxes",
            columns: new[] { "BatchId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_Boxes_ProductId_Serial",
            table: "Boxes",
            columns: new[] { "ProductId", "Serial" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Boxes");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_Batches_Id_ProductId",
            table: "Batches");
    }
}
