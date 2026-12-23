using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AnchorPro.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase1_EquipmentAssetMaturity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "LogoUrl",
                table: "Tenants",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Category",
                table: "JobTypes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Category",
                table: "Equipment",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentOperatingHours",
                table: "Equipment",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "Equipment",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecommissionReason",
                table: "Equipment",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DecommissionedAt",
                table: "Equipment",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecommissionedBy",
                table: "Equipment",
                type: "character varying(85)",
                maxLength: 85,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FleetNumber",
                table: "Equipment",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastMeterReadingDate",
                table: "Equipment",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LatestRawMeterReading",
                table: "Equipment",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MeterOffsetHours",
                table: "Equipment",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MeterUnit",
                table: "Equipment",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Hours");

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Equipment",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationNumber",
                table: "Equipment",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ScheduledHoursPerDay",
                table: "Equipment",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Equipment",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "YearOfManufacture",
                table: "Equipment",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Equipment",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "ComponentUnits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PartNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    SerialNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Manufacturer = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Model = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Condition = table.Column<int>(type: "integer", nullable: false),
                    HoursAtLastInstall = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RebuildCount = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentUnits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentMeterReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EquipmentId = table.Column<int>(type: "integer", nullable: false),
                    RawMeterReading = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    AppliedMeterOffsetHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CumulativeEquipmentHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    PreviousCumulativeHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    DeltaHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    RecordedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    IsBackdated = table.Column<bool>(type: "boolean", nullable: false),
                    IsMeterResetOrRollover = table.Column<bool>(type: "boolean", nullable: false),
                    IsSuperseded = table.Column<bool>(type: "boolean", nullable: false),
                    CorrectsReadingId = table.Column<int>(type: "integer", nullable: true),
                    OverrideReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    JobCardId = table.Column<int>(type: "integer", nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentMeterReadings", x => x.Id);
                    table.CheckConstraint("CK_MeterReadings_NonNegative", "\"RawMeterReading\" >= 0 AND \"CumulativeEquipmentHours\" >= 0");
                    table.ForeignKey(
                        name: "FK_EquipmentMeterReadings_EquipmentMeterReadings_CorrectsReadi~",
                        column: x => x.CorrectsReadingId,
                        principalTable: "EquipmentMeterReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EquipmentMeterReadings_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentMeterReadings_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EquipmentId = table.Column<int>(type: "integer", nullable: false),
                    ParentComponentId = table.Column<int>(type: "integer", nullable: true),
                    SystemType = table.Column<int>(type: "integer", nullable: false),
                    PositionCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ExpectedLifeHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    CurrentUnitId = table.Column<int>(type: "integer", nullable: true),
                    InstalledDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    InstalledAtEquipmentHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentComponents", x => x.Id);
                    table.CheckConstraint("CK_EquipmentComponents_NotSelfParent", "\"ParentComponentId\" IS NULL OR \"ParentComponentId\" <> \"Id\"");
                    table.ForeignKey(
                        name: "FK_EquipmentComponents_ComponentUnits_CurrentUnitId",
                        column: x => x.CurrentUnitId,
                        principalTable: "ComponentUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EquipmentComponents_EquipmentComponents_ParentComponentId",
                        column: x => x.ParentComponentId,
                        principalTable: "EquipmentComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentComponents_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ComponentHistoryRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EquipmentComponentId = table.Column<int>(type: "integer", nullable: false),
                    EquipmentId = table.Column<int>(type: "integer", nullable: false),
                    ComponentUnitId = table.Column<int>(type: "integer", nullable: true),
                    ReplacedByComponentUnitId = table.Column<int>(type: "integer", nullable: true),
                    EventType = table.Column<int>(type: "integer", nullable: false),
                    EventDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EquipmentHoursAtEvent = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    UnitHoursAtEvent = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    JobCardId = table.Column<int>(type: "integer", nullable: true),
                    PerformedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Findings = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentHistoryRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComponentHistoryRecords_ComponentUnits_ComponentUnitId",
                        column: x => x.ComponentUnitId,
                        principalTable: "ComponentUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComponentHistoryRecords_ComponentUnits_ReplacedByComponentU~",
                        column: x => x.ReplacedByComponentUnitId,
                        principalTable: "ComponentUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ComponentHistoryRecords_EquipmentComponents_EquipmentCompon~",
                        column: x => x.EquipmentComponentId,
                        principalTable: "EquipmentComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComponentHistoryRecords_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComponentHistoryRecords_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MaintenancePlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EquipmentId = table.Column<int>(type: "integer", nullable: false),
                    EquipmentComponentId = table.Column<int>(type: "integer", nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TriggerType = table.Column<int>(type: "integer", nullable: false),
                    IntervalHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    IntervalDays = table.Column<int>(type: "integer", nullable: true),
                    WarningThresholdHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    WarningThresholdDays = table.Column<int>(type: "integer", nullable: false),
                    CycleNumber = table.Column<int>(type: "integer", nullable: false),
                    LastAlertedCycleNumber = table.Column<int>(type: "integer", nullable: true),
                    LastAlertedSeverity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    LastServicedHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    LastServiceHoursBasis = table.Column<int>(type: "integer", nullable: false),
                    LastServicedDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    NextDueHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    NextDueDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DefaultJobTypeId = table.Column<int>(type: "integer", nullable: true),
                    DefaultPriority = table.Column<int>(type: "integer", nullable: false),
                    EstimatedLaborHours = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ChecklistTemplateJson = table.Column<string>(type: "text", nullable: true),
                    ActiveJobCardId = table.Column<int>(type: "integer", nullable: true),
                    LastCompletedJobCardId = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenancePlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenancePlans_EquipmentComponents_EquipmentComponentId",
                        column: x => x.EquipmentComponentId,
                        principalTable: "EquipmentComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_MaintenancePlans_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenancePlans_JobCards_ActiveJobCardId",
                        column: x => x.ActiveJobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_MaintenancePlans_JobCards_LastCompletedJobCardId",
                        column: x => x.LastCompletedJobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_MaintenancePlans_JobTypes_DefaultJobTypeId",
                        column: x => x.DefaultJobTypeId,
                        principalTable: "JobTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_CustomerId",
                table: "Equipment",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Tenant_Status",
                table: "Equipment",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Equipment_Tenant_FleetNumber",
                table: "Equipment",
                columns: new[] { "TenantId", "FleetNumber" },
                unique: true,
                filter: "\"FleetNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistory_Tenant_Component_Date",
                table: "ComponentHistoryRecords",
                columns: new[] { "TenantId", "EquipmentComponentId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistory_Tenant_Equipment",
                table: "ComponentHistoryRecords",
                columns: new[] { "TenantId", "EquipmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistory_Tenant_Unit_Date",
                table: "ComponentHistoryRecords",
                columns: new[] { "TenantId", "ComponentUnitId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistoryRecords_ComponentUnitId",
                table: "ComponentHistoryRecords",
                column: "ComponentUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistoryRecords_EquipmentComponentId",
                table: "ComponentHistoryRecords",
                column: "EquipmentComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistoryRecords_EquipmentId",
                table: "ComponentHistoryRecords",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistoryRecords_JobCardId",
                table: "ComponentHistoryRecords",
                column: "JobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentHistoryRecords_ReplacedByComponentUnitId",
                table: "ComponentHistoryRecords",
                column: "ReplacedByComponentUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentUnits_Tenant_Serial",
                table: "ComponentUnits",
                columns: new[] { "TenantId", "SerialNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentComponents_EquipmentId",
                table: "EquipmentComponents",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentComponents_ParentComponentId",
                table: "EquipmentComponents",
                column: "ParentComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentComponents_Tenant_Equipment",
                table: "EquipmentComponents",
                columns: new[] { "TenantId", "EquipmentId" });

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentComponents_CurrentUnitId",
                table: "EquipmentComponents",
                column: "CurrentUnitId",
                unique: true,
                filter: "\"CurrentUnitId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentComponents_Tenant_Equip_PosCode",
                table: "EquipmentComponents",
                columns: new[] { "TenantId", "EquipmentId", "PositionCode" },
                unique: true,
                filter: "\"PositionCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMeterReadings_CorrectsReadingId",
                table: "EquipmentMeterReadings",
                column: "CorrectsReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMeterReadings_EquipmentId",
                table: "EquipmentMeterReadings",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMeterReadings_JobCardId",
                table: "EquipmentMeterReadings",
                column: "JobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_MeterReadings_Tenant_Equipment_RecordedAt",
                table: "EquipmentMeterReadings",
                columns: new[] { "TenantId", "EquipmentId", "RecordedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenancePlans_DefaultJobTypeId",
                table: "MaintenancePlans",
                column: "DefaultJobTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenancePlans_EquipmentComponentId",
                table: "MaintenancePlans",
                column: "EquipmentComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenancePlans_EquipmentId",
                table: "MaintenancePlans",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenancePlans_LastCompletedJobCardId",
                table: "MaintenancePlans",
                column: "LastCompletedJobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenancePlans_Tenant_Equipment_Active",
                table: "MaintenancePlans",
                columns: new[] { "TenantId", "EquipmentId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_MaintenancePlans_ActiveJobCardId",
                table: "MaintenancePlans",
                column: "ActiveJobCardId",
                unique: true,
                filter: "\"ActiveJobCardId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_Customers_CustomerId",
                table: "Equipment",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Amendment 7: Non-destructive backfill of JobTypes.Category from standard name patterns
            migrationBuilder.Sql(@"
                UPDATE ""JobTypes"" SET ""Category"" = 1
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%prevent%' OR LOWER(""Name"") LIKE '%pm%' OR LOWER(""Name"") LIKE '%routine%' OR LOWER(""Name"") LIKE '%scheduled service%');

                UPDATE ""JobTypes"" SET ""Category"" = 2
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%breakdown%' OR LOWER(""Name"") LIKE '%emergency%' OR LOWER(""Name"") LIKE '%urgent%');

                UPDATE ""JobTypes"" SET ""Category"" = 3
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%corrective%' OR LOWER(""Name"") LIKE '%repair%');

                UPDATE ""JobTypes"" SET ""Category"" = 4
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%inspect%' OR LOWER(""Name"") LIKE '%calibrat%' OR LOWER(""Name"") LIKE '%audit%');

                UPDATE ""JobTypes"" SET ""Category"" = 5
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%overhaul%' OR LOWER(""Name"") LIKE '%rebuild%' OR LOWER(""Name"") LIKE '%refurb%');

                UPDATE ""JobTypes"" SET ""Category"" = 6
                WHERE ""Category"" = 0 AND (LOWER(""Name"") LIKE '%fabricat%' OR LOWER(""Name"") LIKE '%weld%');

                UPDATE ""JobTypes"" SET ""Category"" = 7
                WHERE ""Category"" = 0 AND LOWER(""Name"") LIKE '%commission%';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_Customers_CustomerId",
                table: "Equipment");

            migrationBuilder.DropTable(
                name: "ComponentHistoryRecords");

            migrationBuilder.DropTable(
                name: "EquipmentMeterReadings");

            migrationBuilder.DropTable(
                name: "MaintenancePlans");

            migrationBuilder.DropTable(
                name: "EquipmentComponents");

            migrationBuilder.DropTable(
                name: "ComponentUnits");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_CustomerId",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_Tenant_Status",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "UX_Equipment_Tenant_FleetNumber",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "JobTypes");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CurrentOperatingHours",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "DecommissionReason",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "DecommissionedAt",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "DecommissionedBy",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "FleetNumber",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "LastMeterReadingDate",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "LatestRawMeterReading",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "MeterOffsetHours",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "MeterUnit",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "RegistrationNumber",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "ScheduledHoursPerDay",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "YearOfManufacture",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Equipment");

            migrationBuilder.AlterColumn<string>(
                name: "LogoUrl",
                table: "Tenants",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
