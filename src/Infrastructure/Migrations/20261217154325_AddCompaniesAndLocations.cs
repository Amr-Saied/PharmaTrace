using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaTrace.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261217154325_AddCompaniesAndLocations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CompanyId",
            table: "Users",
            type: "uniqueidentifier",
            nullable: true);

        // Users who already exist stay active. EF Core wrote "false", which would lock out the Admin.
        migrationBuilder.AddColumn<bool>(
            name: "IsActive",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "MustChangePassword",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Action = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HappenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditLogs_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Companies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Companies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Locations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Gln = table.Column<string>(type: "char(13)", unicode: false, fixedLength: true, maxLength: 13, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Locations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Locations_Companies_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Users_CompanyId",
            table: "Users",
            column: "CompanyId");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Users_OnlyAdminHasNoCompany",
            table: "Users",
            sql: "([Role] = 'Admin' AND [CompanyId] IS NULL) OR ([Role] <> 'Admin' AND [CompanyId] IS NOT NULL)");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_HappenedAt",
            table: "AuditLogs",
            column: "HappenedAt");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId",
            table: "AuditLogs",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Companies_Name",
            table: "Companies",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Locations_CompanyId",
            table: "Locations",
            column: "CompanyId");

        migrationBuilder.CreateIndex(
            name: "IX_Locations_Gln",
            table: "Locations",
            column: "Gln",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Users_Companies_CompanyId",
            table: "Users",
            column: "CompanyId",
            principalTable: "Companies",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Users_Companies_CompanyId",
            table: "Users");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "Locations");

        migrationBuilder.DropTable(
            name: "Companies");

        migrationBuilder.DropIndex(
            name: "IX_Users_CompanyId",
            table: "Users");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Users_OnlyAdminHasNoCompany",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "CompanyId",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "IsActive",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "MustChangePassword",
            table: "Users");
    }
}
