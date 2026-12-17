using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261217211918_AddBoxResults : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CheckedAt",
            table: "Boxes",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Boxes_BatchId_Status",
            table: "Boxes",
            columns: new[] { "BatchId", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Boxes_BatchId_Status",
            table: "Boxes");

        migrationBuilder.DropColumn(
            name: "CheckedAt",
            table: "Boxes");
    }
}
