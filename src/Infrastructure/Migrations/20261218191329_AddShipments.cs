using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261218191329_AddShipments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateSequence(
            name: "ShipmentNumbers",
            startValue: 1001L);

        migrationBuilder.AddColumn<Guid>(
            name: "ShipmentId",
            table: "LogisticUnits",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Shipments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<long>(type: "bigint", nullable: false),
                FromCompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FromLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ToCompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ToLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                PalletCount = table.Column<int>(type: "int", nullable: false),
                CartonCount = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ShippedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shipments", x => x.Id);
                table.CheckConstraint("CK_Shipments_Counts", "[PalletCount] >= 0 AND [CartonCount] >= 0");
                table.CheckConstraint("CK_Shipments_OtherLocation", "[FromLocationId] <> [ToLocationId]");
                table.ForeignKey(
                    name: "FK_Shipments_Companies_FromCompanyId",
                    column: x => x.FromCompanyId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Shipments_Companies_ToCompanyId",
                    column: x => x.ToCompanyId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Shipments_Locations_FromLocationId",
                    column: x => x.FromLocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Shipments_Locations_ToLocationId",
                    column: x => x.ToLocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ShipmentUnits",
            columns: table => new
            {
                ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AddedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShipmentUnits", x => new { x.ShipmentId, x.UnitId });
                table.ForeignKey(
                    name: "FK_ShipmentUnits_LogisticUnits_UnitId",
                    column: x => x.UnitId,
                    principalTable: "LogisticUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShipmentUnits_Shipments_ShipmentId",
                    column: x => x.ShipmentId,
                    principalTable: "Shipments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_ShipmentId",
            table: "LogisticUnits",
            column: "ShipmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_FromCompanyId_Status",
            table: "Shipments",
            columns: new[] { "FromCompanyId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_FromLocationId",
            table: "Shipments",
            column: "FromLocationId");

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_Number",
            table: "Shipments",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_ToCompanyId_Status",
            table: "Shipments",
            columns: new[] { "ToCompanyId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_ToLocationId",
            table: "Shipments",
            column: "ToLocationId");

        migrationBuilder.CreateIndex(
            name: "IX_ShipmentUnits_UnitId",
            table: "ShipmentUnits",
            column: "UnitId",
            unique: true,
            filter: "[IsActive] = 1");

        migrationBuilder.AddForeignKey(
            name: "FK_LogisticUnits_Shipments_ShipmentId",
            table: "LogisticUnits",
            column: "ShipmentId",
            principalTable: "Shipments",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_LogisticUnits_Shipments_ShipmentId",
            table: "LogisticUnits");

        migrationBuilder.DropTable(
            name: "ShipmentUnits");

        migrationBuilder.DropTable(
            name: "Shipments");

        migrationBuilder.DropIndex(
            name: "IX_LogisticUnits_ShipmentId",
            table: "LogisticUnits");

        migrationBuilder.DropColumn(
            name: "ShipmentId",
            table: "LogisticUnits");

        migrationBuilder.DropSequence(
            name: "ShipmentNumbers");
    }
}
