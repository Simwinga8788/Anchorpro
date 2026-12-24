using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AnchorPro.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase7_ProjectManagementIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_Equipment_EquipmentId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_JobCards_JobCardId",
                table: "Quotations");

            migrationBuilder.AlterColumn<int>(
                name: "JobCardId",
                table: "Quotations",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "Quotations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "PurchaseRequisitions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "PurchaseRequisitions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "PurchaseRequisitionItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "PurchaseRequisitionItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "PurchaseOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "PurchaseOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "PurchaseOrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "PurchaseOrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "EquipmentId",
                table: "JobCards",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "JobCards",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "JobCards",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "Invoices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectMilestoneId",
                table: "Invoices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "Expenses",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkPackageId",
                table: "Expenses",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(2500)", maxLength: 2500, nullable: true),
                    ScopeStatement = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CustomerId = table.Column<int>(type: "integer", nullable: false),
                    ContractId = table.Column<int>(type: "integer", nullable: true),
                    ProjectManagerId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ProgressMethod = table.Column<int>(type: "integer", nullable: false),
                    BaselineStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    BaselineEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    OriginalBudget = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ContractValue = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    IsBaselined = table.Column<bool>(type: "boolean", nullable: false),
                    CurrentBaselineNumber = table.Column<int>(type: "integer", nullable: false),
                    ManualEstimateToComplete = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    EtcOverrideNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Projects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Projects_AspNetUsers_ProjectManagerId",
                        column: x => x.ProjectManagerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Projects_Contracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "Contracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Projects_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectCloseouts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    AllWorkPackagesClosed = table.Column<bool>(type: "boolean", nullable: false),
                    AllJobCardsClosedOrDispositioned = table.Column<bool>(type: "boolean", nullable: false),
                    OpenCommitmentsReconciled = table.Column<bool>(type: "boolean", nullable: false),
                    CriticalIssuesResolved = table.Column<bool>(type: "boolean", nullable: false),
                    FinalInvoicingCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    HandoverDocumentsDelivered = table.Column<bool>(type: "boolean", nullable: false),
                    PunchListNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LessonsLearned = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    WarrantyStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    WarrantyEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ClientSignOffName = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: true),
                    ClientSignOffDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    InternalApprovedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectCloseouts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectCloseouts_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectHoldEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    InitiatedBy = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    HeldAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    HeldById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    CascadeJobCardsHeld = table.Column<int>(type: "integer", nullable: false),
                    ResumedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ResumedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    ResumeNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ScheduleShiftDaysApplied = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectHoldEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectHoldEvents_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectPhases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    DependsOnPhaseId = table.Column<int>(type: "integer", nullable: true),
                    BaselineStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    BaselineEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    OriginalBudget = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    RevisedBudget = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    WeightPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectPhases", x => x.Id);
                    table.CheckConstraint("CK_ProjectPhases_NotSelfDependency", "\"DependsOnPhaseId\" IS NULL OR \"DependsOnPhaseId\" <> \"Id\"");
                    table.ForeignKey(
                        name: "FK_ProjectPhases_ProjectPhases_DependsOnPhaseId",
                        column: x => x.DependsOnPhaseId,
                        principalTable: "ProjectPhases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectPhases_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    ProjectPhaseId = table.Column<int>(type: "integer", nullable: false),
                    ParentWorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DeliverableSummary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OwnerId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    DependsOnWorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    PlannedHours = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    WeightPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    OriginalBudgetLabour = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    OriginalBudgetMaterials = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    OriginalBudgetSubcontracting = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    OriginalBudgetExpenses = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    RevisedBudgetLabour = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    RevisedBudgetMaterials = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    RevisedBudgetSubcontracting = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    RevisedBudgetExpenses = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    BaselineStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    BaselineEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ActualEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ManualPercentComplete = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPackages", x => x.Id);
                    table.CheckConstraint("CK_WorkPackages_NotSelfDependency", "\"DependsOnWorkPackageId\" IS NULL OR \"DependsOnWorkPackageId\" <> \"Id\"");
                    table.CheckConstraint("CK_WorkPackages_NotSelfParent", "\"ParentWorkPackageId\" IS NULL OR \"ParentWorkPackageId\" <> \"Id\"");
                    table.ForeignKey(
                        name: "FK_WorkPackages_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WorkPackages_ProjectPhases_ProjectPhaseId",
                        column: x => x.ProjectPhaseId,
                        principalTable: "ProjectPhases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkPackages_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkPackages_WorkPackages_DependsOnWorkPackageId",
                        column: x => x.DependsOnWorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WorkPackages_WorkPackages_ParentWorkPackageId",
                        column: x => x.ParentWorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectChangeRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    WorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    ChangeNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Description = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    ChangeType = table.Column<int>(type: "integer", nullable: false),
                    LabourBudgetDelta = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    MaterialsBudgetDelta = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    SubcontractingBudgetDelta = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ExpensesBudgetDelta = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalCostImpact = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ScheduleImpactDays = table.Column<int>(type: "integer", nullable: false),
                    RevenueImpact = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    LinkedQuotationId = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RequestedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    ApprovedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ClientReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovalNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatesNewBaseline = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectChangeRequests_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectChangeRequests_Quotations_LinkedQuotationId",
                        column: x => x.LinkedQuotationId,
                        principalTable: "Quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectChangeRequests_WorkPackages_WorkPackageId",
                        column: x => x.WorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProjectCostAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExpenseId = table.Column<int>(type: "integer", nullable: false),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    WorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    AllocationPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectCostAllocations", x => x.Id);
                    table.CheckConstraint("CK_ProjectCostAllocations_ValidAmount", "\"AllocatedAmount\" > 0 AND \"AllocationPercent\" > 0 AND \"AllocationPercent\" <= 100");
                    table.ForeignKey(
                        name: "FK_ProjectCostAllocations_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectCostAllocations_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectCostAllocations_WorkPackages_WorkPackageId",
                        column: x => x.WorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProjectMilestones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    ProjectPhaseId = table.Column<int>(type: "integer", nullable: true),
                    WorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    MilestoneCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    DeliverableDescription = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    BaselineDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ActualDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IsBillable = table.Column<bool>(type: "boolean", nullable: false),
                    BillingAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    BillingPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    LinkedInvoiceId = table.Column<int>(type: "integer", nullable: true),
                    VerifiedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    AcceptanceNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectMilestones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectMilestones_Invoices_LinkedInvoiceId",
                        column: x => x.LinkedInvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectMilestones_ProjectPhases_ProjectPhaseId",
                        column: x => x.ProjectPhaseId,
                        principalTable: "ProjectPhases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectMilestones_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestones_WorkPackages_WorkPackageId",
                        column: x => x.WorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProjectRisksAndIssues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    WorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    Code = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    RecordType = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Probability = table.Column<int>(type: "integer", nullable: false),
                    Impact = table.Column<int>(type: "integer", nullable: false),
                    MitigationPlan = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OwnerId = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    DueDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CostExposureEstimate = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ScheduleExposureDays = table.Column<int>(type: "integer", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectRisksAndIssues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectRisksAndIssues_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectRisksAndIssues_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRisksAndIssues_WorkPackages_WorkPackageId",
                        column: x => x.WorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProjectBaselines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    BaselineNumber = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ChangeRequestId = table.Column<int>(type: "integer", nullable: true),
                    ApprovedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    TotalBudget = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalPlannedHours = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    PlannedStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    PlannedEndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBaselines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectBaselines_ProjectChangeRequests_ChangeRequestId",
                        column: x => x.ChangeRequestId,
                        principalTable: "ProjectChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectBaselines_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    ProjectPhaseId = table.Column<int>(type: "integer", nullable: true),
                    WorkPackageId = table.Column<int>(type: "integer", nullable: true),
                    MilestoneId = table.Column<int>(type: "integer", nullable: true),
                    ChangeRequestId = table.Column<int>(type: "integer", nullable: true),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    DocumentCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    SupersedesDocumentId = table.Column<int>(type: "integer", nullable: true),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    FilePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ApprovalStatus = table.Column<int>(type: "integer", nullable: false),
                    ApprovedById = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(85)", maxLength: 85, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_ProjectChangeRequests_ChangeRequestId",
                        column: x => x.ChangeRequestId,
                        principalTable: "ProjectChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_ProjectDocuments_SupersedesDocumentId",
                        column: x => x.SupersedesDocumentId,
                        principalTable: "ProjectDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_ProjectMilestones_MilestoneId",
                        column: x => x.MilestoneId,
                        principalTable: "ProjectMilestones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_ProjectPhases_ProjectPhaseId",
                        column: x => x.ProjectPhaseId,
                        principalTable: "ProjectPhases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectDocuments_WorkPackages_WorkPackageId",
                        column: x => x.WorkPackageId,
                        principalTable: "WorkPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_ProjectId",
                table: "Quotations",
                column: "ProjectId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Quotations_JobOrProject",
                table: "Quotations",
                sql: "\"JobCardId\" IS NOT NULL OR \"ProjectId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequisitions_ProjectId",
                table: "PurchaseRequisitions",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequisitions_WorkPackageId",
                table: "PurchaseRequisitions",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequisitionItems_ProjectId",
                table: "PurchaseRequisitionItems",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequisitionItems_WorkPackageId",
                table: "PurchaseRequisitionItems",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_ProjectId",
                table: "PurchaseOrders",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_Tenant_Project",
                table: "PurchaseOrders",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_WorkPackageId",
                table: "PurchaseOrders",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_ProjectId",
                table: "PurchaseOrderItems",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_WorkPackageId",
                table: "PurchaseOrderItems",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_ProjectId",
                table: "JobCards",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_Tenant_Project",
                table: "JobCards",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobCards_WorkPackageId",
                table: "JobCards",
                column: "WorkPackageId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobCards_EquipmentOrProject",
                table: "JobCards",
                sql: "\"EquipmentId\" IS NOT NULL OR \"ProjectId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ProjectId",
                table: "Invoices",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ProjectMilestoneId",
                table: "Invoices",
                column: "ProjectMilestoneId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Tenant_Project",
                table: "Invoices",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_ProjectId",
                table: "Expenses",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_Tenant_Project",
                table: "Expenses",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_WorkPackageId",
                table: "Expenses",
                column: "WorkPackageId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Expenses_SingleOwner",
                table: "Expenses",
                sql: "NOT (\"JobCardId\" IS NOT NULL AND \"ProjectId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBaselines_ChangeRequestId",
                table: "ProjectBaselines",
                column: "ChangeRequestId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectBaselines_Project_Number",
                table: "ProjectBaselines",
                columns: new[] { "ProjectId", "BaselineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectChangeRequests_LinkedQuotationId",
                table: "ProjectChangeRequests",
                column: "LinkedQuotationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectChangeRequests_WorkPackageId",
                table: "ProjectChangeRequests",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectChangeRequests_Project_Number",
                table: "ProjectChangeRequests",
                columns: new[] { "ProjectId", "ChangeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ProjectCloseouts_ProjectId",
                table: "ProjectCloseouts",
                column: "ProjectId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectCostAllocations_ExpenseId",
                table: "ProjectCostAllocations",
                column: "ExpenseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectCostAllocations_ProjectId",
                table: "ProjectCostAllocations",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectCostAllocations_Tenant_Project",
                table: "ProjectCostAllocations",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectCostAllocations_WorkPackageId",
                table: "ProjectCostAllocations",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_ChangeRequestId",
                table: "ProjectDocuments",
                column: "ChangeRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_MilestoneId",
                table: "ProjectDocuments",
                column: "MilestoneId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_ProjectId",
                table: "ProjectDocuments",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_ProjectPhaseId",
                table: "ProjectDocuments",
                column: "ProjectPhaseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_SupersedesDocumentId",
                table: "ProjectDocuments",
                column: "SupersedesDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDocuments_WorkPackageId",
                table: "ProjectDocuments",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectHoldEvents_OneActivePerProject",
                table: "ProjectHoldEvents",
                column: "ProjectId",
                unique: true,
                filter: "\"ResumedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestones_LinkedInvoiceId",
                table: "ProjectMilestones",
                column: "LinkedInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestones_ProjectPhaseId",
                table: "ProjectMilestones",
                column: "ProjectPhaseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestones_WorkPackageId",
                table: "ProjectMilestones",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectMilestones_Project_Code",
                table: "ProjectMilestones",
                columns: new[] { "ProjectId", "MilestoneCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectPhases_DependsOnPhaseId",
                table: "ProjectPhases",
                column: "DependsOnPhaseId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectPhases_Project_Code",
                table: "ProjectPhases",
                columns: new[] { "ProjectId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRisksAndIssues_OwnerId",
                table: "ProjectRisksAndIssues",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRisksAndIssues_WorkPackageId",
                table: "ProjectRisksAndIssues",
                column: "WorkPackageId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectRisksAndIssues_Project_Code",
                table: "ProjectRisksAndIssues",
                columns: new[] { "ProjectId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Projects_ContractId",
                table: "Projects",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_CustomerId",
                table: "Projects",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_ProjectManagerId",
                table: "Projects",
                column: "ProjectManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_Tenant_Status",
                table: "Projects",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Projects_Tenant_Code",
                table: "Projects",
                columns: new[] { "TenantId", "ProjectCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkPackages_DependsOnWorkPackageId",
                table: "WorkPackages",
                column: "DependsOnWorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkPackages_OwnerId",
                table: "WorkPackages",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkPackages_ParentWorkPackageId",
                table: "WorkPackages",
                column: "ParentWorkPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkPackages_ProjectPhaseId",
                table: "WorkPackages",
                column: "ProjectPhaseId");

            migrationBuilder.CreateIndex(
                name: "UX_WorkPackages_Project_Code",
                table: "WorkPackages",
                columns: new[] { "ProjectId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Projects_ProjectId",
                table: "Expenses",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_WorkPackages_WorkPackageId",
                table: "Expenses",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_ProjectMilestones_ProjectMilestoneId",
                table: "Invoices",
                column: "ProjectMilestoneId",
                principalTable: "ProjectMilestones",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Projects_ProjectId",
                table: "Invoices",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_Equipment_EquipmentId",
                table: "JobCards",
                column: "EquipmentId",
                principalTable: "Equipment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_Projects_ProjectId",
                table: "JobCards",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_WorkPackages_WorkPackageId",
                table: "JobCards",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderItems_Projects_ProjectId",
                table: "PurchaseOrderItems",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderItems_WorkPackages_WorkPackageId",
                table: "PurchaseOrderItems",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Projects_ProjectId",
                table: "PurchaseOrders",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_WorkPackages_WorkPackageId",
                table: "PurchaseOrders",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequisitionItems_Projects_ProjectId",
                table: "PurchaseRequisitionItems",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequisitionItems_WorkPackages_WorkPackageId",
                table: "PurchaseRequisitionItems",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequisitions_Projects_ProjectId",
                table: "PurchaseRequisitions",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequisitions_WorkPackages_WorkPackageId",
                table: "PurchaseRequisitions",
                column: "WorkPackageId",
                principalTable: "WorkPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_JobCards_JobCardId",
                table: "Quotations",
                column: "JobCardId",
                principalTable: "JobCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Projects_ProjectId",
                table: "Quotations",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Projects_ProjectId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_WorkPackages_WorkPackageId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_ProjectMilestones_ProjectMilestoneId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Projects_ProjectId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_Equipment_EquipmentId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_Projects_ProjectId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_JobCards_WorkPackages_WorkPackageId",
                table: "JobCards");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderItems_Projects_ProjectId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderItems_WorkPackages_WorkPackageId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Projects_ProjectId",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_WorkPackages_WorkPackageId",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequisitionItems_Projects_ProjectId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequisitionItems_WorkPackages_WorkPackageId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequisitions_Projects_ProjectId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequisitions_WorkPackages_WorkPackageId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_JobCards_JobCardId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Projects_ProjectId",
                table: "Quotations");

            migrationBuilder.DropTable(
                name: "ProjectBaselines");

            migrationBuilder.DropTable(
                name: "ProjectCloseouts");

            migrationBuilder.DropTable(
                name: "ProjectCostAllocations");

            migrationBuilder.DropTable(
                name: "ProjectDocuments");

            migrationBuilder.DropTable(
                name: "ProjectHoldEvents");

            migrationBuilder.DropTable(
                name: "ProjectRisksAndIssues");

            migrationBuilder.DropTable(
                name: "ProjectChangeRequests");

            migrationBuilder.DropTable(
                name: "ProjectMilestones");

            migrationBuilder.DropTable(
                name: "WorkPackages");

            migrationBuilder.DropTable(
                name: "ProjectPhases");

            migrationBuilder.DropTable(
                name: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_ProjectId",
                table: "Quotations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Quotations_JobOrProject",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequisitions_ProjectId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequisitions_WorkPackageId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequisitionItems_ProjectId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequisitionItems_WorkPackageId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_ProjectId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_Tenant_Project",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_WorkPackageId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderItems_ProjectId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderItems_WorkPackageId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_ProjectId",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_Tenant_Project",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_JobCards_WorkPackageId",
                table: "JobCards");

            migrationBuilder.DropCheckConstraint(
                name: "CK_JobCards_EquipmentOrProject",
                table: "JobCards");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ProjectId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ProjectMilestoneId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_Tenant_Project",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_ProjectId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_Tenant_Project",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_WorkPackageId",
                table: "Expenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Expenses_SingleOwner",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "PurchaseRequisitions");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "PurchaseRequisitionItems");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "PurchaseOrderItems");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "JobCards");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ProjectMilestoneId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "WorkPackageId",
                table: "Expenses");

            migrationBuilder.AlterColumn<int>(
                name: "JobCardId",
                table: "Quotations",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "EquipmentId",
                table: "JobCards",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_JobCards_Equipment_EquipmentId",
                table: "JobCards",
                column: "EquipmentId",
                principalTable: "Equipment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_JobCards_JobCardId",
                table: "Quotations",
                column: "JobCardId",
                principalTable: "JobCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
