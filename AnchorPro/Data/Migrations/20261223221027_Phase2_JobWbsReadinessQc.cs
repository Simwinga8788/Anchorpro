using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AnchorPro.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase2_JobWbsReadinessQc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActualStartDate",
                table: "JobTasks",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedTechnicianId",
                table: "JobTasks",
                type: "character varying(85)",
                maxLength: 85,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletionNotes",
                table: "JobTasks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DelayReason",
                table: "JobTasks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DependsOnTaskId",
                table: "JobTasks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PlannedEndDate",
                table: "JobTasks",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PlannedStartDate",
                table: "JobTasks",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequiredSkill",
                table: "JobTasks",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TaskStatus",
                table: "JobTasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CommercialClearance",
                table: "JobCards",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Diagnosis",
                table: "JobCards",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InitialInspectionNotes",
                table: "JobCards",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaterialReadiness",
                table: "JobCards",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ProductionStage",
                table: "JobCards",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RepairScope",
                table: "JobCards",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportedFault",
                table: "JobCards",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RequiredCompletionDate",
                table: "JobCards",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresSafetyPermit",
                table: "JobCards",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SupervisorId",
                table: "JobCards",
                type: "character varying(85)",
                maxLength: 85,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkshopBayId",
                table: "JobCards",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QuantityReserved",
                table: "JobCardParts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QuantityReturned",
                table: "JobCardParts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QuantityReserved",
                table: "InventoryItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EquipmentId",
                table: "DowntimeEntries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResponsibilityArea",
                table: "DowntimeEntries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "EquipmentReleases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobCardId = table.Column<int>(type: "integer", nullable: false),
                    EquipmentId = table.Column<int>(type: "integer", nullable: false),
                    GatePassNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    WorkCompletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    QualityApprovedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    QualityApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CommercialClearanceStatus = table.Column<int>(type: "integer", nullable: false),
                    CommercialClearedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CommercialClearedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ReleasedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ReceivedByCustomerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CustomerIdNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ReleaseMeterReading = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    ReleaseNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentReleases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentReleases_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentReleases_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobCardTechnicians",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobCardId = table.Column<int>(type: "integer", nullable: false),
                    TechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    RoleOnJob = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AllocatedHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobCardTechnicians", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobCardTechnicians_AspNetUsers_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobCardTechnicians_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QualityInspections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobCardId = table.Column<int>(type: "integer", nullable: false),
                    InspectorUserId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    InspectorName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    InspectionDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ChecklistJson = table.Column<string>(type: "text", nullable: true),
                    Result = table.Column<int>(type: "integer", nullable: false),
                    DefectsSummary = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    TestResultsNotes = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    SupervisorSignOffBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    SupervisorSignOffAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityInspections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QualityInspections_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkshopBays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BayType = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CapacityUnits = table.Column<int>(type: "integer", nullable: false),
                    EquipmentCapabilityNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkshopBays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReworkRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobCardId = table.Column<int>(type: "integer", nullable: false),
                    QualityInspectionId = table.Column<int>(type: "integer", nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    RootCause = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AssignedTechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    AdditionalHours = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    AdditionalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsResolved = table.Column<bool>(type: "boolean", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ResolvedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReworkRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReworkRecords_AspNetUsers_AssignedTechnicianId",
                        column: x => x.AssignedTechnicianId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ReworkRecords_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReworkRecords_QualityInspections_QualityInspectionId",
                        column: x => x.QualityInspectionId,
                        principalTable: "QualityInspections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobTasks_AssignedTechnicianId",
                table: "JobTasks",
                column: "AssignedTechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_JobTasks_DependsOnTaskId",
                table: "JobTasks",
                column: "DependsOnTaskId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobTasks_NotSelfDependency",
                table: "JobTasks",
                sql: "\"DependsOnTaskId\" IS NULL OR \"DependsOnTaskId\" <> \"Id\"");

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_SupervisorId",
                table: "JobCards",
                column: "SupervisorId");

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_Tenant_ProductionStage",
                table: "JobCards",
                columns: new[] { "TenantId", "ProductionStage" });

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_WorkshopBayId",
                table: "JobCards",
                column: "WorkshopBayId");

            migrationBuilder.CreateIndex(
                name: "IX_DowntimeEntries_EquipmentId",
                table: "DowntimeEntries",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentReleases_EquipmentId",
                table: "EquipmentReleases",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentReleases_JobCardId",
                table: "EquipmentReleases",
                column: "JobCardId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentReleases_Tenant_GatePass",
                table: "EquipmentReleases",
                columns: new[] { "TenantId", "GatePassNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobCardTechnicians_TechnicianId",
                table: "JobCardTechnicians",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "UX_JobCardTechnicians_Job_Tech",
                table: "JobCardTechnicians",
                columns: new[] { "JobCardId", "TechnicianId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualityInspections_JobCardId",
                table: "QualityInspections",
                column: "JobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityInspections_Tenant_Job_Date",
                table: "QualityInspections",
                columns: new[] { "TenantId", "JobCardId", "InspectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ReworkRecords_AssignedTechnicianId",
                table: "ReworkRecords",
                column: "AssignedTechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_ReworkRecords_JobCardId",
                table: "ReworkRecords",
                column: "JobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_ReworkRecords_QualityInspectionId",
                table: "ReworkRecords",
                column: "QualityInspectionId");

            migrationBuilder.CreateIndex(
                name: "UX_WorkshopBays_Tenant_Code",
                table: "WorkshopBays",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_DowntimeEntries_Equipment_EquipmentId",
                table: "DowntimeEntries",
                column: "EquipmentId",
                principalTable: "Equipment",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_AspNetUsers_SupervisorId",
                table: "JobCards",
                column: "SupervisorId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_WorkshopBays_WorkshopBayId",
                table: "JobCards",
                column: "WorkshopBayId",
                principalTable: "WorkshopBays",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_JobTasks_AspNetUsers_AssignedTechnicianId",
                table: "JobTasks",
                column: "AssignedTechnicianId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_JobTasks_JobTasks_DependsOnTaskId",
                table: "JobTasks",
                column: "DependsOnTaskId",
                principalTable: "JobTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DowntimeEntries_Equipment_EquipmentId",
                table: "DowntimeEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_AspNetUsers_SupervisorId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_WorkshopBays_WorkshopBayId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_JobTasks_AspNetUsers_AssignedTechnicianId",
                table: "JobTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_JobTasks_JobTasks_DependsOnTaskId",
                table: "JobTasks");

            migrationBuilder.DropTable(
                name: "EquipmentReleases");

            migrationBuilder.DropTable(
                name: "JobCardTechnicians");

            migrationBuilder.DropTable(
                name: "ReworkRecords");

            migrationBuilder.DropTable(
                name: "WorkshopBays");

            migrationBuilder.DropTable(
                name: "QualityInspections");

            migrationBuilder.DropIndex(
                name: "IX_JobTasks_AssignedTechnicianId",
                table: "JobTasks");

            migrationBuilder.DropIndex(
                name: "IX_JobTasks_DependsOnTaskId",
                table: "JobTasks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_JobTasks_NotSelfDependency",
                table: "JobTasks");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_SupervisorId",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_Tenant_ProductionStage",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_WorkshopBayId",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_DowntimeEntries_EquipmentId",
                table: "DowntimeEntries");

            migrationBuilder.DropColumn(
                name: "ActualStartDate",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "AssignedTechnicianId",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "CompletionNotes",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "DelayReason",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "DependsOnTaskId",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "PlannedEndDate",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "PlannedStartDate",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "RequiredSkill",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "TaskStatus",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "CommercialClearance",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "Diagnosis",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "InitialInspectionNotes",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "MaterialReadiness",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "ProductionStage",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "RepairScope",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "ReportedFault",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "RequiredCompletionDate",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "RequiresSafetyPermit",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "SupervisorId",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "WorkshopBayId",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "QuantityReserved",
                table: "JobCardParts");

            migrationBuilder.DropColumn(
                name: "QuantityReturned",
                table: "JobCardParts");

            migrationBuilder.DropColumn(
                name: "QuantityReserved",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "EquipmentId",
                table: "DowntimeEntries");

            migrationBuilder.DropColumn(
                name: "ResponsibilityArea",
                table: "DowntimeEntries");
        }
    }
}
