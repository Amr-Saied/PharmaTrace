using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261218145614_AddPallets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CartonCount",
            table: "LogisticUnits",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "ParentId",
            table: "LogisticUnits",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_ParentId",
            table: "LogisticUnits",
            column: "ParentId");

        migrationBuilder.AddCheckConstraint(
            name: "CK_LogisticUnits_CartonCount",
            table: "LogisticUnits",
            sql: "[CartonCount] >= 0 AND ([Type] = 'Pallet' OR [CartonCount] = 0)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_LogisticUnits_PalletOutside",
            table: "LogisticUnits",
            sql: "[Type] <> 'Pallet' OR [ParentId] IS NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_LogisticUnits_LogisticUnits_ParentId",
            table: "LogisticUnits",
            column: "ParentId",
            principalTable: "LogisticUnits",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_LogisticUnits_LogisticUnits_ParentId",
            table: "LogisticUnits");

        migrationBuilder.DropIndex(
            name: "IX_LogisticUnits_ParentId",
            table: "LogisticUnits");

        migrationBuilder.DropCheckConstraint(
            name: "CK_LogisticUnits_CartonCount",
            table: "LogisticUnits");

        migrationBuilder.DropCheckConstraint(
            name: "CK_LogisticUnits_PalletOutside",
            table: "LogisticUnits");

        migrationBuilder.DropColumn(
            name: "CartonCount",
            table: "LogisticUnits");

        migrationBuilder.DropColumn(
            name: "ParentId",
            table: "LogisticUnits");
    }
}
