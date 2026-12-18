using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261218120048_AddPacking : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateSequence(
            name: "SsccNumbers");

        migrationBuilder.AddColumn<int>(
            name: "BoxesPerCarton",
            table: "Products",
            type: "int",
            nullable: false,
            defaultValue: 50); // For the products that exist already.

        migrationBuilder.AddColumn<string>(
            name: "Gs1Prefix",
            table: "Companies",
            type: "varchar(10)",
            unicode: false,
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CartonId",
            table: "Boxes",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "LogisticUnits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sscc = table.Column<string>(type: "char(18)", unicode: false, fixedLength: true, maxLength: 18, nullable: false),
                Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Capacity = table.Column<int>(type: "int", nullable: true),
                BoxCount = table.Column<int>(type: "int", nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LogisticUnits", x => x.Id);
                table.CheckConstraint("CK_LogisticUnits_BoxCount", "[BoxCount] >= 0 AND [BoxCount] <= ISNULL([Capacity], 0)");
                table.ForeignKey(
                    name: "FK_LogisticUnits_Batches_BatchId",
                    column: x => x.BatchId,
                    principalTable: "Batches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LogisticUnits_Companies_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LogisticUnits_Locations_LocationId",
                    column: x => x.LocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TraceEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                HappenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                SavedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TraceEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_TraceEvents_Locations_LocationId",
                    column: x => x.LocationId,
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TraceEvents_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TraceEventItems",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BoxId = table.Column<long>(type: "bigint", nullable: true),
                UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ParentUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TraceEventItems", x => x.Id);
                table.CheckConstraint("CK_TraceEventItems_BoxOrUnit", "([BoxId] IS NULL AND [UnitId] IS NOT NULL) OR ([BoxId] IS NOT NULL AND [UnitId] IS NULL)");
                table.ForeignKey(
                    name: "FK_TraceEventItems_Boxes_BoxId",
                    column: x => x.BoxId,
                    principalTable: "Boxes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TraceEventItems_LogisticUnits_ParentUnitId",
                    column: x => x.ParentUnitId,
                    principalTable: "LogisticUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TraceEventItems_LogisticUnits_UnitId",
                    column: x => x.UnitId,
                    principalTable: "LogisticUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TraceEventItems_TraceEvents_EventId",
                    column: x => x.EventId,
                    principalTable: "TraceEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "CK_Products_BoxesPerCarton",
            table: "Products",
            sql: "[BoxesPerCarton] BETWEEN 1 AND 1000");

        migrationBuilder.CreateIndex(
            name: "IX_Companies_Gs1Prefix",
            table: "Companies",
            column: "Gs1Prefix",
            unique: true,
            filter: "[Gs1Prefix] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Boxes_CartonId",
            table: "Boxes",
            column: "CartonId");

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_BatchId",
            table: "LogisticUnits",
            column: "BatchId");

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_CompanyId_Status",
            table: "LogisticUnits",
            columns: new[] { "CompanyId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_LocationId",
            table: "LogisticUnits",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_LogisticUnits_Sscc",
            table: "LogisticUnits",
            column: "Sscc",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TraceEventItems_BoxId",
            table: "TraceEventItems",
            column: "BoxId");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEventItems_EventId",
            table: "TraceEventItems",
            column: "EventId");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEventItems_ParentUnitId",
            table: "TraceEventItems",
            column: "ParentUnitId");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEventItems_UnitId",
            table: "TraceEventItems",
            column: "UnitId");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEvents_HappenedAt",
            table: "TraceEvents",
            column: "HappenedAt");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEvents_LocationId",
            table: "TraceEvents",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_TraceEvents_UserId",
            table: "TraceEvents",
            column: "UserId");

        migrationBuilder.AddForeignKey(
            name: "FK_Boxes_LogisticUnits_CartonId",
            table: "Boxes",
            column: "CartonId",
            principalTable: "LogisticUnits",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        // Trace events are append-only. These triggers refuse every change and delete, from the app
        // and from anybody else. A mistake gets a new, correcting event instead.
        foreach (var (table, trigger) in new[]
        {
            ("TraceEvents", "TR_TraceEvents_AppendOnly"),
            ("TraceEventItems", "TR_TraceEventItems_AppendOnly"),
        })
        {
            migrationBuilder.Sql($"""
                CREATE TRIGGER [{trigger}] ON [{table}] INSTEAD OF UPDATE, DELETE AS
                BEGIN
                    THROW 50001, 'Trace events cannot change or be deleted. Add a correcting event.', 1;
                END
                """);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER [TR_TraceEventItems_AppendOnly]");
        migrationBuilder.Sql("DROP TRIGGER [TR_TraceEvents_AppendOnly]");

        migrationBuilder.DropForeignKey(
            name: "FK_Boxes_LogisticUnits_CartonId",
            table: "Boxes");

        migrationBuilder.DropTable(
            name: "TraceEventItems");

        migrationBuilder.DropTable(
            name: "LogisticUnits");

        migrationBuilder.DropTable(
            name: "TraceEvents");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Products_BoxesPerCarton",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Companies_Gs1Prefix",
            table: "Companies");

        migrationBuilder.DropIndex(
            name: "IX_Boxes_CartonId",
            table: "Boxes");

        migrationBuilder.DropColumn(
            name: "BoxesPerCarton",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "Gs1Prefix",
            table: "Companies");

        migrationBuilder.DropColumn(
            name: "CartonId",
            table: "Boxes");

        migrationBuilder.DropSequence(
            name: "SsccNumbers");
    }
}
