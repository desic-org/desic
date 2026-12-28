using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Desic.Infrastructure.Data.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "app");

            migrationBuilder.EnsureSchema(
                name: "ref");

            migrationBuilder.CreateTable(
                name: "EntityTypes",
                schema: "ref",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Iso3166Countries",
                schema: "ref",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsBeingSeeded = table.Column<bool>(type: "bit", nullable: false),
                    IsoId = table.Column<int>(type: "int", nullable: false),
                    Alpha2 = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    Alpha3 = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Iso3166Countries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Iso3166Countries_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Iso3166Countries_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Iso3166Countries_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Labels",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Labels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Labels_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Labels_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Labels_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "People",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DisplayNameSource = table.Column<int>(type: "int", nullable: false),
                    GivenName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    GivenNameSource = table.Column<int>(type: "int", nullable: false),
                    FamilyName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    FamilyNameSource = table.Column<int>(type: "int", nullable: false),
                    Locale = table.Column<string>(type: "nvarchar(35)", maxLength: 35, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    LocaleSource = table.Column<int>(type: "int", nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    TimeZoneSource = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_People", x => x.Id);
                    table.ForeignKey(
                        name: "FK_People_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_People_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_People_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Processes",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    Message = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Processes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Processes_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Processes_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Processes_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS_KS_WS_SC"),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Roles_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Roles_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Roles_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SystemStatuses",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemStatuses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SystemStatuses_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SystemStatuses_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    Value = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tags_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tags_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tags_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "IanaTimeZones",
                schema: "ref",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsBeingSeeded = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CountryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Comments = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IanaTimeZones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IanaTimeZones_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_IanaTimeZones_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_IanaTimeZones_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_IanaTimeZones_Iso3166Countries_CountryId",
                        column: x => x.CountryId,
                        principalSchema: "ref",
                        principalTable: "Iso3166Countries",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "EmailAddresses",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Address = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmailAddresses_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmailAddresses_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmailAddresses_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmailAddresses_People_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "app",
                        principalTable: "People",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PhoneNumbers",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhoneNumbers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhoneNumbers_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhoneNumbers_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhoneNumbers_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhoneNumbers_People_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "app",
                        principalTable: "People",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Username = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS_KS_WS_SC"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Users_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Users_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Users_People_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "app",
                        principalTable: "People",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RolePermissions_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RolePermissions_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "app",
                        principalTable: "Roles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserAppearances",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Theme = table.Column<int>(type: "int", nullable: false),
                    MainColor = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAppearances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserAppearances_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserIdentities",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Issuer = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Subject = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ProfileHash = table.Column<string>(type: "nvarchar(44)", maxLength: 44, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ProfileTokenIssuedOn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserIdentities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserIdentities_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserIdentities_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserListPreferences",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    List = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    PageSize = table.Column<int>(type: "int", nullable: true),
                    AddedColumns = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HiddenColumns = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserListPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserListPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserPermissions",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPermissions_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserPermissions_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserPermissions_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserRoles",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    CreatedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    ModifiedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CS_AS_KS_WS_SC"),
                    DeletedByTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserRoles_EntityTypes_CreatedByTypeId",
                        column: x => x.CreatedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRoles_EntityTypes_DeletedByTypeId",
                        column: x => x.DeletedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRoles_EntityTypes_ModifiedByTypeId",
                        column: x => x.ModifiedByTypeId,
                        principalSchema: "ref",
                        principalTable: "EntityTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "app",
                        principalTable: "Roles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "app",
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_CreatedById",
                schema: "app",
                table: "EmailAddresses",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_CreatedByTypeId",
                schema: "app",
                table: "EmailAddresses",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_CreatedOn",
                schema: "app",
                table: "EmailAddresses",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_DeletedById",
                schema: "app",
                table: "EmailAddresses",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_DeletedByTypeId",
                schema: "app",
                table: "EmailAddresses",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_DeletedOn",
                schema: "app",
                table: "EmailAddresses",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_ModifiedById",
                schema: "app",
                table: "EmailAddresses",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_ModifiedByTypeId",
                schema: "app",
                table: "EmailAddresses",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_ModifiedOn",
                schema: "app",
                table: "EmailAddresses",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_EmailAddresses_PersonId",
                schema: "app",
                table: "EmailAddresses",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityTypes_Key",
                schema: "ref",
                table: "EntityTypes",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityTypes_Name",
                schema: "ref",
                table: "EntityTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_CountryId",
                schema: "ref",
                table: "IanaTimeZones",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_CreatedById",
                schema: "ref",
                table: "IanaTimeZones",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_CreatedByTypeId",
                schema: "ref",
                table: "IanaTimeZones",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_CreatedOn",
                schema: "ref",
                table: "IanaTimeZones",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_DeletedById",
                schema: "ref",
                table: "IanaTimeZones",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_DeletedByTypeId",
                schema: "ref",
                table: "IanaTimeZones",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_DeletedOn",
                schema: "ref",
                table: "IanaTimeZones",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_IsBeingSeeded",
                schema: "ref",
                table: "IanaTimeZones",
                column: "IsBeingSeeded");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_ModifiedById",
                schema: "ref",
                table: "IanaTimeZones",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_ModifiedByTypeId",
                schema: "ref",
                table: "IanaTimeZones",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_ModifiedOn",
                schema: "ref",
                table: "IanaTimeZones",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_IanaTimeZones_Name",
                schema: "ref",
                table: "IanaTimeZones",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_Alpha2",
                schema: "ref",
                table: "Iso3166Countries",
                column: "Alpha2");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_Alpha3",
                schema: "ref",
                table: "Iso3166Countries",
                column: "Alpha3");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_CreatedById",
                schema: "ref",
                table: "Iso3166Countries",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_CreatedByTypeId",
                schema: "ref",
                table: "Iso3166Countries",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_CreatedOn",
                schema: "ref",
                table: "Iso3166Countries",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_DeletedById",
                schema: "ref",
                table: "Iso3166Countries",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_DeletedByTypeId",
                schema: "ref",
                table: "Iso3166Countries",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_DeletedOn",
                schema: "ref",
                table: "Iso3166Countries",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_IsBeingSeeded",
                schema: "ref",
                table: "Iso3166Countries",
                column: "IsBeingSeeded");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_IsoId",
                schema: "ref",
                table: "Iso3166Countries",
                column: "IsoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_ModifiedById",
                schema: "ref",
                table: "Iso3166Countries",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_ModifiedByTypeId",
                schema: "ref",
                table: "Iso3166Countries",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_ModifiedOn",
                schema: "ref",
                table: "Iso3166Countries",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Iso3166Countries_Name",
                schema: "ref",
                table: "Iso3166Countries",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_CreatedById",
                schema: "app",
                table: "Labels",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_CreatedByTypeId",
                schema: "app",
                table: "Labels",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_CreatedOn",
                schema: "app",
                table: "Labels",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_DeletedById",
                schema: "app",
                table: "Labels",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_DeletedByTypeId",
                schema: "app",
                table: "Labels",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_DeletedOn",
                schema: "app",
                table: "Labels",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_ModifiedById",
                schema: "app",
                table: "Labels",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_ModifiedByTypeId",
                schema: "app",
                table: "Labels",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_ModifiedOn",
                schema: "app",
                table: "Labels",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Labels_Name",
                schema: "app",
                table: "Labels",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_People_CreatedById",
                schema: "app",
                table: "People",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_People_CreatedByTypeId",
                schema: "app",
                table: "People",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_People_CreatedOn",
                schema: "app",
                table: "People",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_People_DeletedById",
                schema: "app",
                table: "People",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_People_DeletedByTypeId",
                schema: "app",
                table: "People",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_People_DeletedOn",
                schema: "app",
                table: "People",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_People_DisplayName",
                schema: "app",
                table: "People",
                column: "DisplayName");

            migrationBuilder.CreateIndex(
                name: "IX_People_FamilyName",
                schema: "app",
                table: "People",
                column: "FamilyName");

            migrationBuilder.CreateIndex(
                name: "IX_People_GivenName",
                schema: "app",
                table: "People",
                column: "GivenName");

            migrationBuilder.CreateIndex(
                name: "IX_People_ModifiedById",
                schema: "app",
                table: "People",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_People_ModifiedByTypeId",
                schema: "app",
                table: "People",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_People_ModifiedOn",
                schema: "app",
                table: "People",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_CreatedById",
                schema: "app",
                table: "PhoneNumbers",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_CreatedByTypeId",
                schema: "app",
                table: "PhoneNumbers",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_CreatedOn",
                schema: "app",
                table: "PhoneNumbers",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_DeletedById",
                schema: "app",
                table: "PhoneNumbers",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_DeletedByTypeId",
                schema: "app",
                table: "PhoneNumbers",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_DeletedOn",
                schema: "app",
                table: "PhoneNumbers",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_ModifiedById",
                schema: "app",
                table: "PhoneNumbers",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_ModifiedByTypeId",
                schema: "app",
                table: "PhoneNumbers",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_ModifiedOn",
                schema: "app",
                table: "PhoneNumbers",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_PhoneNumbers_PersonId",
                schema: "app",
                table: "PhoneNumbers",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_CompletedOn",
                schema: "app",
                table: "Processes",
                column: "CompletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_CreatedById",
                schema: "app",
                table: "Processes",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_CreatedByTypeId",
                schema: "app",
                table: "Processes",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_CreatedOn",
                schema: "app",
                table: "Processes",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_DeletedById",
                schema: "app",
                table: "Processes",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_DeletedByTypeId",
                schema: "app",
                table: "Processes",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_DeletedOn",
                schema: "app",
                table: "Processes",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_FailedOn",
                schema: "app",
                table: "Processes",
                column: "FailedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_ModifiedById",
                schema: "app",
                table: "Processes",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_ModifiedByTypeId",
                schema: "app",
                table: "Processes",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_ModifiedOn",
                schema: "app",
                table: "Processes",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_Name",
                schema: "app",
                table: "Processes",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Processes_StartedOn",
                schema: "app",
                table: "Processes",
                column: "StartedOn");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_CreatedById",
                schema: "app",
                table: "RolePermissions",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_CreatedByTypeId",
                schema: "app",
                table: "RolePermissions",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_CreatedOn",
                schema: "app",
                table: "RolePermissions",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_DeletedById",
                schema: "app",
                table: "RolePermissions",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_DeletedByTypeId",
                schema: "app",
                table: "RolePermissions",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_DeletedOn",
                schema: "app",
                table: "RolePermissions",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_ModifiedById",
                schema: "app",
                table: "RolePermissions",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_ModifiedByTypeId",
                schema: "app",
                table: "RolePermissions",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_ModifiedOn",
                schema: "app",
                table: "RolePermissions",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_Permission",
                schema: "app",
                table: "RolePermissions",
                columns: new[] { "RoleId", "Permission" },
                unique: true,
                filter: "[DeletedOn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedById",
                schema: "app",
                table: "Roles",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedByTypeId",
                schema: "app",
                table: "Roles",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedOn",
                schema: "app",
                table: "Roles",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_DeletedById",
                schema: "app",
                table: "Roles",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_DeletedByTypeId",
                schema: "app",
                table: "Roles",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_DeletedOn",
                schema: "app",
                table: "Roles",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_ModifiedById",
                schema: "app",
                table: "Roles",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_ModifiedByTypeId",
                schema: "app",
                table: "Roles",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_ModifiedOn",
                schema: "app",
                table: "Roles",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Name",
                schema: "app",
                table: "Roles",
                column: "Name",
                unique: true,
                filter: "[DeletedOn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_CreatedById",
                schema: "app",
                table: "SystemStatuses",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_CreatedByTypeId",
                schema: "app",
                table: "SystemStatuses",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_CreatedOn",
                schema: "app",
                table: "SystemStatuses",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_ModifiedById",
                schema: "app",
                table: "SystemStatuses",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_ModifiedByTypeId",
                schema: "app",
                table: "SystemStatuses",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemStatuses_ModifiedOn",
                schema: "app",
                table: "SystemStatuses",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_CreatedById",
                schema: "app",
                table: "Tags",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_CreatedByTypeId",
                schema: "app",
                table: "Tags",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_CreatedOn",
                schema: "app",
                table: "Tags",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_DeletedById",
                schema: "app",
                table: "Tags",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_DeletedByTypeId",
                schema: "app",
                table: "Tags",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_DeletedOn",
                schema: "app",
                table: "Tags",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_ModifiedById",
                schema: "app",
                table: "Tags",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_ModifiedByTypeId",
                schema: "app",
                table: "Tags",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_ModifiedOn",
                schema: "app",
                table: "Tags",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                schema: "app",
                table: "Tags",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Value",
                schema: "app",
                table: "Tags",
                column: "Value");

            migrationBuilder.CreateIndex(
                name: "IX_UserAppearances_UserId",
                schema: "app",
                table: "UserAppearances",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_CreatedById",
                schema: "app",
                table: "UserIdentities",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_CreatedByTypeId",
                schema: "app",
                table: "UserIdentities",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_CreatedOn",
                schema: "app",
                table: "UserIdentities",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_Issuer_Subject",
                schema: "app",
                table: "UserIdentities",
                columns: new[] { "Issuer", "Subject" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_UserId",
                schema: "app",
                table: "UserIdentities",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserListPreferences_UserId_List",
                schema: "app",
                table: "UserListPreferences",
                columns: new[] { "UserId", "List" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_CreatedById",
                schema: "app",
                table: "UserPermissions",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_CreatedByTypeId",
                schema: "app",
                table: "UserPermissions",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_CreatedOn",
                schema: "app",
                table: "UserPermissions",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_DeletedById",
                schema: "app",
                table: "UserPermissions",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_DeletedByTypeId",
                schema: "app",
                table: "UserPermissions",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_DeletedOn",
                schema: "app",
                table: "UserPermissions",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_ModifiedById",
                schema: "app",
                table: "UserPermissions",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_ModifiedByTypeId",
                schema: "app",
                table: "UserPermissions",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_ModifiedOn",
                schema: "app",
                table: "UserPermissions",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_UserId",
                schema: "app",
                table: "UserPermissions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_UserId_Permission",
                schema: "app",
                table: "UserPermissions",
                columns: new[] { "UserId", "Permission" },
                unique: true,
                filter: "[DeletedOn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_CreatedById",
                schema: "app",
                table: "UserRoles",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_CreatedByTypeId",
                schema: "app",
                table: "UserRoles",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_CreatedOn",
                schema: "app",
                table: "UserRoles",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_DeletedById",
                schema: "app",
                table: "UserRoles",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_DeletedByTypeId",
                schema: "app",
                table: "UserRoles",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_DeletedOn",
                schema: "app",
                table: "UserRoles",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_ModifiedById",
                schema: "app",
                table: "UserRoles",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_ModifiedByTypeId",
                schema: "app",
                table: "UserRoles",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_ModifiedOn",
                schema: "app",
                table: "UserRoles",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                schema: "app",
                table: "UserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_UserId",
                schema: "app",
                table: "UserRoles",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_UserId_RoleId",
                schema: "app",
                table: "UserRoles",
                columns: new[] { "UserId", "RoleId" },
                unique: true,
                filter: "[DeletedOn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedById",
                schema: "app",
                table: "Users",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedByTypeId",
                schema: "app",
                table: "Users",
                column: "CreatedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedOn",
                schema: "app",
                table: "Users",
                column: "CreatedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DeletedById",
                schema: "app",
                table: "Users",
                column: "DeletedById");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DeletedByTypeId",
                schema: "app",
                table: "Users",
                column: "DeletedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DeletedOn",
                schema: "app",
                table: "Users",
                column: "DeletedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Users_ModifiedById",
                schema: "app",
                table: "Users",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_Users_ModifiedByTypeId",
                schema: "app",
                table: "Users",
                column: "ModifiedByTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_ModifiedOn",
                schema: "app",
                table: "Users",
                column: "ModifiedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Users_PersonId",
                schema: "app",
                table: "Users",
                column: "PersonId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                schema: "app",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailAddresses",
                schema: "app");

            migrationBuilder.DropTable(
                name: "IanaTimeZones",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Labels",
                schema: "app");

            migrationBuilder.DropTable(
                name: "PhoneNumbers",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Processes",
                schema: "app");

            migrationBuilder.DropTable(
                name: "RolePermissions",
                schema: "app");

            migrationBuilder.DropTable(
                name: "SystemStatuses",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Tags",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserAppearances",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserIdentities",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserListPreferences",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserPermissions",
                schema: "app");

            migrationBuilder.DropTable(
                name: "UserRoles",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Iso3166Countries",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "Roles",
                schema: "app");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "app");

            migrationBuilder.DropTable(
                name: "People",
                schema: "app");

            migrationBuilder.DropTable(
                name: "EntityTypes",
                schema: "ref");
        }
    }
}
