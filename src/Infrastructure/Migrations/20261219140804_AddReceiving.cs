using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261219140804_AddReceiving : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ArrivedAt",
            table: "ShipmentUnits",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ArrivedCartonCount",
            table: "Shipments",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ArrivedPalletCount",
            table: "Shipments",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReceivedAt",
            table: "Shipments",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyKeys",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Key = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Target = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotencyKeys", x => new { x.UserId, x.Key });
                table.ForeignKey(
                    name: "FK_IdempotencyKeys_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Notices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                HappenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notices", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notices_Companies_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Notices_Shipments_ShipmentId",
                    column: x => x.ShipmentId,
                    principalTable: "Shipments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Queue = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ShipmentExtras",
            columns: table => new
            {
                ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sscc = table.Column<string>(type: "char(18)", unicode: false, fixedLength: true, maxLength: 18, nullable: false),
                ScannedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShipmentExtras", x => new { x.ShipmentId, x.Sscc });
                table.ForeignKey(
                    name: "FK_ShipmentExtras_Shipments_ShipmentId",
                    column: x => x.ShipmentId,
                    principalTable: "Shipments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShipmentExtras_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "CK_Shipments_Arrived",
            table: "Shipments",
            sql: "[ArrivedPalletCount] BETWEEN 0 AND [PalletCount] AND [ArrivedCartonCount] BETWEEN 0 AND [CartonCount]");

        migrationBuilder.CreateIndex(
            name: "IX_Notices_CompanyId_HappenedAt",
            table: "Notices",
            columns: new[] { "CompanyId", "HappenedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Notices_ShipmentId",
            table: "Notices",
            column: "ShipmentId");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_CreatedAt",
            table: "OutboxMessages",
            column: "CreatedAt",
            filter: "[SentAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ShipmentExtras_UserId",
            table: "ShipmentExtras",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IdempotencyKeys");

        migrationBuilder.DropTable(
            name: "Notices");

        migrationBuilder.DropTable(
            name: "OutboxMessages");

        migrationBuilder.DropTable(
            name: "ShipmentExtras");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Shipments_Arrived",
            table: "Shipments");

        migrationBuilder.DropColumn(
            name: "ArrivedAt",
            table: "ShipmentUnits");

        migrationBuilder.DropColumn(
            name: "ArrivedCartonCount",
            table: "Shipments");

        migrationBuilder.DropColumn(
            name: "ArrivedPalletCount",
            table: "Shipments");

        migrationBuilder.DropColumn(
            name: "ReceivedAt",
            table: "Shipments");
    }
}
