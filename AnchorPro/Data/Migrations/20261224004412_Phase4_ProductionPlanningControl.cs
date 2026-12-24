using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AnchorPro.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase4_ProductionPlanningControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScheduleRevisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobCardId = table.Column<int>(type: "integer", nullable: false),
                    PreviousStart = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PreviousEnd = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    NewStart = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    NewEnd = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PreviousBayId = table.Column<int>(type: "integer", nullable: true),
                    NewBayId = table.Column<int>(type: "integer", nullable: true),
                    PreviousTechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    NewTechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RevisedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    RevisedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleRevisions_JobCards_JobCardId",
                        column: x => x.JobCardId,
                        principalTable: "JobCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianSkills",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    SkillName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ProficiencyLevel = table.Column<int>(type: "integer", nullable: false),
                    CertificationNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CertificationExpiryDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianSkills", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TechnicianSkills_AspNetUsers_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkShiftSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TechnicianId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    ShiftName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    WorkingDaysCsv = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    StartTime = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    EndTime = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    DailyCapacityHours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkShiftSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkShiftSchedules_AspNetUsers_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleRevisions_JobCardId",
                table: "ScheduleRevisions",
                column: "JobCardId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleRevisions_Tenant_Job_Date",
                table: "ScheduleRevisions",
                columns: new[] { "TenantId", "JobCardId", "RevisedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianSkills_TechnicianId",
                table: "TechnicianSkills",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnicianSkills_Tenant_Tech_Skill",
                table: "TechnicianSkills",
                columns: new[] { "TenantId", "TechnicianId", "SkillName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkShiftSchedules_TechnicianId",
                table: "WorkShiftSchedules",
                column: "TechnicianId");

            migrationBuilder.CreateIndex(
                name: "UX_WorkShiftSchedules_Tenant_Tech",
                table: "WorkShiftSchedules",
                columns: new[] { "TenantId", "TechnicianId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScheduleRevisions");

            migrationBuilder.DropTable(
                name: "TechnicianSkills");

            migrationBuilder.DropTable(
                name: "WorkShiftSchedules");
        }
    }
}
