using System;
using System.Collections.Generic;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Models
{
    // ═══════════════════════════════════════════════════════════════════════════
    // PORTFOLIO & OVERVIEW DTOs
    // ═══════════════════════════════════════════════════════════════════════════

    public class ProjectPortfolioResponseDto
    {
        public string Currency { get; set; } = "ZMW";
        public int TotalProjects { get; set; }
        public int ActiveProjects { get; set; }
        public int OnHoldProjects { get; set; }
        public int CompletedOrClosedProjects { get; set; }
        public int OverBudgetProjects { get; set; }
        public int DelayedProjects { get; set; }
        public decimal TotalOriginalBudget { get; set; }
        public decimal TotalRevisedBudget { get; set; }
        public decimal TotalCommittedCost { get; set; }
        public decimal TotalActualCost { get; set; }
        public decimal TotalExposure { get; set; }
        public decimal TotalInvoicedRevenue { get; set; }
        public decimal TotalCashReceived { get; set; }
        public List<ProjectListItemDto> Projects { get; set; } = new();
    }

    public class ProjectLookupDto
    {
        public int Id { get; set; }
        public string ProjectCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public ProjectStatus Status { get; set; }
        public List<WorkPackageLookupDto> WorkPackages { get; set; } = new();
    }

    public class WorkPackageLookupDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public WorkPackageStatus Status { get; set; }
    }

    public class ProjectListItemDto
    {
        public int Id { get; set; }
        public string ProjectCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int? ContractId { get; set; }
        public string? ContractNumber { get; set; }
        public string? ProjectManagerId { get; set; }
        public string? ProjectManagerName { get; set; }
        public ProjectStatus Status { get; set; }
        public ProjectProgressMethod ProgressMethod { get; set; }
        public bool IsBaselined { get; set; }
        public int CurrentBaselineNumber { get; set; }
        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public int? ScheduleVarianceDays { get; set; }
        public decimal OriginalBudget { get; set; }
        public decimal RevisedBudget { get; set; }
        public decimal ContractValue { get; set; }
        public decimal CommittedCost { get; set; }
        public decimal ActualCost { get; set; }
        public decimal TotalExposure { get; set; }
        public decimal RemainingBudget { get; set; }
        public decimal ForecastAtCompletion { get; set; }
        public decimal InvoicedRevenue { get; set; }
        public decimal CashReceived { get; set; }
        public decimal WeightedProgressPercent { get; set; }
        public int PhaseCount { get; set; }
        public int WorkPackageCount { get; set; }
        public int LinkedJobCardsCount { get; set; }
        public int OpenJobCardsCount { get; set; }
        public int OpenRisksIssuesCount { get; set; }
        public int CumulativeHoldDays { get; set; }
        public bool IsCurrentlyOnHold { get; set; }
        public bool IsOverBudget { get; set; }
        public bool IsDelayed { get; set; }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // PROJECT 360° DOSSIER DTOs
    // ═══════════════════════════════════════════════════════════════════════════

    public class ProjectDossierDto
    {
        public string Currency { get; set; } = "ZMW";
        public int Id { get; set; }
        public string ProjectCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ScopeStatement { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int? ContractId { get; set; }
        public string? ContractTitle { get; set; }
        public string? ContractNumber { get; set; }
        public string? ProjectManagerId { get; set; }
        public string? ProjectManagerName { get; set; }
        public ProjectStatus Status { get; set; }
        public ProjectProgressMethod ProgressMethod { get; set; }
        public bool IsBaselined { get; set; }
        public int CurrentBaselineNumber { get; set; }
        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public int? ScheduleVarianceDays { get; set; }
        public int CumulativeHoldDays { get; set; }
        public ProjectHoldEventDto? ActiveHold { get; set; }
        public decimal? ManualEstimateToComplete { get; set; }
        public string? EtcOverrideNotes { get; set; }

        public ProjectFinancialSummaryDto Financials { get; set; } = new();
        public ProjectProgressSummaryDto Progress { get; set; } = new();
        public List<ProjectPhaseDto> Phases { get; set; } = new();
        public List<WorkPackageSummaryDto> WorkPackages { get; set; } = new();
        public List<ProjectMilestoneDto> Milestones { get; set; } = new();
        public List<ProjectBaselineDto> Baselines { get; set; } = new();
        public List<ProjectChangeRequestDto> ChangeRequests { get; set; } = new();
        public List<ProjectHoldEventDto> HoldEvents { get; set; } = new();
        public List<ProjectRiskIssueDto> RisksAndIssues { get; set; } = new();
        public List<ProjectDocumentDto> Documents { get; set; } = new();
        public ProjectCloseoutDto? Closeout { get; set; }
        public ProjectCloseoutReadinessDto CloseoutReadiness { get; set; } = new();
        public List<ProjectJobCardLinkDto> JobCards { get; set; } = new();
        public List<ProjectProcurementLineDto> ProcurementLines { get; set; } = new();
        public List<ProjectExpenseItemDto> Expenses { get; set; } = new();
        public List<ProjectInvoiceSummaryDto> Invoices { get; set; } = new();
        public List<ProjectQuotationSummaryDto> Quotations { get; set; } = new();
    }

    public class ProjectFinancialSummaryDto
    {
        public decimal OriginalBudget { get; set; }
        public decimal ApprovedChangeOrderBudgetDelta { get; set; }
        public decimal RevisedBudget { get; set; }
        public decimal ContractValue { get; set; }

        // Committed (obligated, not yet received/issued)
        public decimal CommittedPoCost { get; set; }
        public decimal CommittedReservedStockCost { get; set; }
        public decimal TotalCommittedCost { get; set; }

        // Actual / Accrued (work performed or goods received)
        public decimal ActualLabourCost { get; set; }
        public decimal ActualMaterialsCost { get; set; }
        public decimal ActualDirectPurchaseCost { get; set; }
        public decimal ActualSubcontractingCost { get; set; }
        public decimal ActualDirectExpensesCost { get; set; }
        public decimal ActualAllocatedExpensesCost { get; set; }
        public decimal TotalActualCost { get; set; }
        public bool UsesEstimatedOpenJobLabourRate { get; set; }

        // Exposure, Remaining & Forecast
        public decimal TotalExposure { get; set; }
        public decimal RemainingBudget { get; set; }
        public decimal BudgetUtilizationPercent { get; set; }
        public decimal EarnedValue { get; set; }
        public decimal? CostPerformanceIndex { get; set; }
        public decimal EstimateToComplete { get; set; }
        public decimal ForecastAtCompletion { get; set; }
        public decimal VarianceAtCompletion { get; set; }
        public string ForecastMethod { get; set; } = "Budget-Remaining";

        // Revenue vs. Cash (Strictly Separated)
        public decimal GrossInvoicedRevenue { get; set; }
        public decimal CreditNotesIssued { get; set; }
        public decimal NetInvoicedRevenue { get; set; }
        public decimal CashReceived { get; set; }
        public decimal OutstandingReceivables { get; set; }
        public decimal CashDisbursed { get; set; }
        public decimal NetCashPosition { get; set; }
        public decimal AccrualGrossMargin { get; set; }
        public decimal AccrualGrossMarginPercent { get; set; }
    }

    public class ProjectProgressSummaryDto
    {
        public ProjectProgressMethod Method { get; set; }
        public string MethodLabel { get; set; } = string.Empty;
        public decimal WeightedProgressPercent { get; set; }
        public decimal TotalPlannedHours { get; set; }
        public decimal EarnedHours { get; set; }
        public decimal ActualLoggedHours { get; set; }
        public int CompletedWorkPackages { get; set; }
        public int ActiveWorkPackages { get; set; }
        public int CompletedMilestones { get; set; }
        public int TotalMilestones { get; set; }
        public List<string> DataQualityWarnings { get; set; } = new();
    }

    public class ProjectPhaseDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Sequence { get; set; }
        public int? DependsOnPhaseId { get; set; }
        public string? DependsOnPhaseCode { get; set; }
        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal OriginalBudget { get; set; }
        public decimal RevisedBudget { get; set; }
        public decimal CommittedCost { get; set; }
        public decimal ActualCost { get; set; }
        public decimal WeightedProgressPercent { get; set; }
        public decimal? WeightPercent { get; set; }
        public ProjectPhaseStatus Status { get; set; }
    }

    public class WorkPackageSummaryDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int ProjectPhaseId { get; set; }
        public string PhaseCode { get; set; } = string.Empty;
        public string PhaseName { get; set; } = string.Empty;
        public int? ParentWorkPackageId { get; set; }
        public string? ParentWorkPackageCode { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? DeliverableSummary { get; set; }
        public string? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public int? DependsOnWorkPackageId { get; set; }
        public string? DependsOnWorkPackageCode { get; set; }
        public decimal PlannedHours { get; set; }
        public decimal ActualLoggedHours { get; set; }
        public decimal? WeightPercent { get; set; }
        public decimal OriginalBudgetLabour { get; set; }
        public decimal OriginalBudgetMaterials { get; set; }
        public decimal OriginalBudgetSubcontracting { get; set; }
        public decimal OriginalBudgetExpenses { get; set; }
        public decimal OriginalTotalBudget { get; set; }
        public decimal RevisedBudgetLabour { get; set; }
        public decimal RevisedBudgetMaterials { get; set; }
        public decimal RevisedBudgetSubcontracting { get; set; }
        public decimal RevisedBudgetExpenses { get; set; }
        public decimal RevisedTotalBudget { get; set; }
        public decimal CommittedCost { get; set; }
        public decimal ActualLabourCost { get; set; }
        public decimal ActualMaterialsCost { get; set; }
        public decimal ActualSubcontractingCost { get; set; }
        public decimal ActualExpensesCost { get; set; }
        public decimal ActualTotalCost { get; set; }
        public decimal RemainingBudget { get; set; }
        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal? ManualPercentComplete { get; set; }
        public decimal CalculatedProgressPercent { get; set; }
        public string ProgressBasis { get; set; } = "Tasks";
        public WorkPackageStatus Status { get; set; }
        public int LinkedJobCardsCount { get; set; }
    }

    public class ProjectMilestoneDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int? ProjectPhaseId { get; set; }
        public string? PhaseCode { get; set; }
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public string MilestoneCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? DeliverableDescription { get; set; }
        public int Sequence { get; set; }
        public DateTime? BaselineDate { get; set; }
        public DateTime PlannedDate { get; set; }
        public DateTime? ActualDate { get; set; }
        public int? VarianceDays { get; set; }
        public MilestoneStatus Status { get; set; }
        public bool IsBillable { get; set; }
        public decimal? BillingAmount { get; set; }
        public decimal? BillingPercent { get; set; }
        public int? LinkedInvoiceId { get; set; }
        public string? LinkedInvoiceNumber { get; set; }
        public string? VerifiedByName { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public string? AcceptanceNotes { get; set; }
    }

    public class ProjectBaselineDto
    {
        public int Id { get; set; }
        public int BaselineNumber { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public int? ChangeRequestId { get; set; }
        public string? ChangeNumber { get; set; }
        public string ApprovedByName { get; set; } = string.Empty;
        public DateTime ApprovedAt { get; set; }
        public decimal TotalBudget { get; set; }
        public decimal TotalPlannedHours { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
    }

    public class ProjectChangeRequestDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public string ChangeNumber { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public ChangeRequestType ChangeType { get; set; }
        public decimal LabourBudgetDelta { get; set; }
        public decimal MaterialsBudgetDelta { get; set; }
        public decimal SubcontractingBudgetDelta { get; set; }
        public decimal ExpensesBudgetDelta { get; set; }
        public decimal TotalCostImpact { get; set; }
        public int ScheduleImpactDays { get; set; }
        public decimal RevenueImpact { get; set; }
        public int? LinkedQuotationId { get; set; }
        public string? LinkedQuotationNumber { get; set; }
        public ChangeRequestStatus Status { get; set; }
        public string RequestedByName { get; set; } = string.Empty;
        public string RequestedById { get; set; } = string.Empty;
        public string? ApprovedByName { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ClientReference { get; set; }
        public string? ApprovalNotes { get; set; }
        public bool CreatesNewBaseline { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProjectHoldEventDto
    {
        public int Id { get; set; }
        public HoldInitiator InitiatedBy { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTime HeldAt { get; set; }
        public string HeldByName { get; set; } = string.Empty;
        public int CascadeJobCardsHeld { get; set; }
        public DateTime? ResumedAt { get; set; }
        public string? ResumedByName { get; set; }
        public string? ResumeNotes { get; set; }
        public int ScheduleShiftDaysApplied { get; set; }
        public int DurationDays { get; set; }
    }

    public class ProjectRiskIssueDto
    {
        public int Id { get; set; }
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public string Code { get; set; } = string.Empty;
        public RiskIssueType RecordType { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public RiskProbability Probability { get; set; }
        public RiskImpact Impact { get; set; }
        public int SeverityScore { get; set; }
        public string? MitigationPlan { get; set; }
        public string? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public DateTime? DueDate { get; set; }
        public RiskIssueStatus Status { get; set; }
        public decimal? CostExposureEstimate { get; set; }
        public int? ScheduleExposureDays { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProjectDocumentDto
    {
        public int Id { get; set; }
        public int? ProjectPhaseId { get; set; }
        public int? WorkPackageId { get; set; }
        public int? MilestoneId { get; set; }
        public int? ChangeRequestId { get; set; }
        public ProjectDocumentCategory Category { get; set; }
        public string? DocumentCode { get; set; }
        public string Title { get; set; } = string.Empty;
        public int VersionNumber { get; set; }
        public int? SupersedesDocumentId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public ProjectDocumentApprovalStatus ApprovalStatus { get; set; }
        public string? ApprovedByName { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProjectCloseoutDto
    {
        public int Id { get; set; }
        public bool AllWorkPackagesClosed { get; set; }
        public bool AllJobCardsClosedOrDispositioned { get; set; }
        public bool OpenCommitmentsReconciled { get; set; }
        public bool CriticalIssuesResolved { get; set; }
        public bool FinalInvoicingCompleted { get; set; }
        public bool HandoverDocumentsDelivered { get; set; }
        public string? PunchListNotes { get; set; }
        public string? LessonsLearned { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? ClientSignOffName { get; set; }
        public DateTime? ClientSignOffDate { get; set; }
        public string? InternalApprovedByName { get; set; }
        public DateTime? ClosedAt { get; set; }
    }

    public class ProjectCloseoutReadinessDto
    {
        public int OpenWorkPackagesCount { get; set; }
        public int OpenJobCardsCount { get; set; }
        public decimal OpenCommittedAmount { get; set; }
        public int OpenCriticalIssuesCount { get; set; }
        public int ApprovedHandoverDocsCount { get; set; }
        public decimal OutstandingReceivables { get; set; }
        public bool ReadyForCloseout { get; set; }
        public List<string> BlockingItems { get; set; } = new();
    }

    public class ProjectJobCardLinkDto
    {
        public int Id { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public int? EquipmentId { get; set; }
        public string? EquipmentName { get; set; }
        public JobStatus Status { get; set; }
        public JobPriority Priority { get; set; }
        public DateTime? ScheduledStartDate { get; set; }
        public DateTime? ScheduledEndDate { get; set; }
        public decimal EstimatedLaborHours { get; set; }
        public decimal LoggedHours { get; set; }
        public decimal AccruedCost { get; set; }
        public decimal CommittedCost { get; set; }
        public int CompletedTasks { get; set; }
        public int TotalTasks { get; set; }
    }

    public class ProjectProcurementLineDto
    {
        public int PurchaseOrderId { get; set; }
        public string PoNumber { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string PoType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public string Description { get; set; } = string.Empty;
        public int QuantityOrdered { get; set; }
        public int QuantityReceived { get; set; }
        public decimal UnitCost { get; set; }
        public decimal CommittedAmount { get; set; }
        public decimal AccruedAmount { get; set; }
    }

    public class ProjectExpenseItemDto
    {
        public int ExpenseId { get; set; }
        public int? AllocationId { get; set; }
        public string AttributionType { get; set; } = "Direct"; // Direct | JobLinked | SplitAllocation
        public DateTime ExpenseDate { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int? WorkPackageId { get; set; }
        public string? WorkPackageCode { get; set; }
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public decimal FullExpenseAmount { get; set; }
        public decimal AttributedAmount { get; set; }
        public decimal AllocationPercent { get; set; } = 100m;
    }

    public class ProjectInvoiceSummaryDto
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public DateTime? DueDate { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Total { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal CreditApplied { get; set; }
        public decimal Balance { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public int? ProjectMilestoneId { get; set; }
        public string? MilestoneCode { get; set; }
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
    }

    public class ProjectQuotationSummaryDto
    {
        public int Id { get; set; }
        public string QuotationNumber { get; set; } = string.Empty;
        public int VersionNumber { get; set; }
        public DateTime QuoteDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = string.Empty;
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // COMMAND / WRITE REQUEST DTOs
    // ═══════════════════════════════════════════════════════════════════════════

    public class CreateProjectRequest
    {
        public string? ProjectCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ScopeStatement { get; set; }
        public int CustomerId { get; set; }
        public int? ContractId { get; set; }
        public string? ProjectManagerId { get; set; }
        public ProjectProgressMethod ProgressMethod { get; set; } = ProjectProgressMethod.PlannedHoursWeighted;
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; } // Optional for in-flight projects already started prior to system onboarding
        public decimal OriginalBudget { get; set; }
        public decimal ContractValue { get; set; }
    }

    public class UpdateProjectRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ScopeStatement { get; set; }
        public int? ContractId { get; set; }
        public string? ProjectManagerId { get; set; }
        public ProjectProgressMethod ProgressMethod { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal? OriginalBudget { get; set; } // Allowed only before Baseline 0
        public decimal? ContractValue { get; set; }
        public ProjectStatus? Status { get; set; }
    }

    public class BaselineProjectRequest
    {
        public string? Name { get; set; }
        public string? Reason { get; set; }
    }

    public class UpdateEtcForecastRequest
    {
        public decimal? ManualEstimateToComplete { get; set; }
        public string? EtcOverrideNotes { get; set; }
    }

    public class UpsertProjectPhaseRequest
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Sequence { get; set; } = 1;
        public int? DependsOnPhaseId { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal OriginalBudget { get; set; }
        public decimal? WeightPercent { get; set; }
        public ProjectPhaseStatus Status { get; set; } = ProjectPhaseStatus.NotStarted;
    }

    public class UpsertWorkPackageRequest
    {
        public int ProjectPhaseId { get; set; }
        public int? ParentWorkPackageId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? DeliverableSummary { get; set; }
        public string? OwnerId { get; set; }
        public int? DependsOnWorkPackageId { get; set; }
        public decimal PlannedHours { get; set; }
        public decimal? WeightPercent { get; set; }
        public decimal BudgetLabour { get; set; }
        public decimal BudgetMaterials { get; set; }
        public decimal BudgetSubcontracting { get; set; }
        public decimal BudgetExpenses { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal? ManualPercentComplete { get; set; }
        public WorkPackageStatus Status { get; set; } = WorkPackageStatus.NotStarted;
    }

    public class UpsertMilestoneRequest
    {
        public int? ProjectPhaseId { get; set; }
        public int? WorkPackageId { get; set; }
        public string MilestoneCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? DeliverableDescription { get; set; }
        public int Sequence { get; set; } = 1;
        public DateTime PlannedDate { get; set; }
        public bool IsBillable { get; set; }
        public decimal? BillingAmount { get; set; }
        public decimal? BillingPercent { get; set; }
        public MilestoneStatus Status { get; set; } = MilestoneStatus.Pending;
    }

    public class VerifyMilestoneRequest
    {
        public DateTime? ActualDate { get; set; }
        public string? AcceptanceNotes { get; set; }
    }

    public class GenerateMilestoneInvoiceRequest
    {
        public decimal? CustomSubtotal { get; set; }
        public string? Notes { get; set; }
    }

    public class CreateChangeRequestDto
    {
        public int? WorkPackageId { get; set; }
        public string? ChangeNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public ChangeRequestType ChangeType { get; set; } = ChangeRequestType.Combined;
        public decimal LabourBudgetDelta { get; set; }
        public decimal MaterialsBudgetDelta { get; set; }
        public decimal SubcontractingBudgetDelta { get; set; }
        public decimal ExpensesBudgetDelta { get; set; }
        public int ScheduleImpactDays { get; set; }
        public decimal RevenueImpact { get; set; }
        public int? LinkedQuotationId { get; set; }
        public string? ClientReference { get; set; }
        public bool CreatesNewBaseline { get; set; } = true;
    }

    public class DecideChangeRequestDto
    {
        public string? Notes { get; set; }
    }

    public class HoldProjectRequest
    {
        public HoldInitiator InitiatedBy { get; set; } = HoldInitiator.Client;
        public string Reason { get; set; } = string.Empty;
        public bool CascadeHoldActiveJobCards { get; set; } = true;
    }

    public class ResumeProjectRequest
    {
        public string? ResumeNotes { get; set; }
        public bool ShiftPlannedScheduleByHoldDays { get; set; } = true;
        public int? CustomShiftDays { get; set; }
        public bool ResumeHeldJobCards { get; set; } = true;
    }

    public class UpsertRiskIssueRequest
    {
        public int? WorkPackageId { get; set; }
        public string? Code { get; set; }
        public RiskIssueType RecordType { get; set; } = RiskIssueType.Risk;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public RiskProbability Probability { get; set; } = RiskProbability.Medium;
        public RiskImpact Impact { get; set; } = RiskImpact.Medium;
        public string? MitigationPlan { get; set; }
        public string? OwnerId { get; set; }
        public DateTime? DueDate { get; set; }
        public RiskIssueStatus Status { get; set; } = RiskIssueStatus.Open;
        public decimal? CostExposureEstimate { get; set; }
        public int? ScheduleExposureDays { get; set; }
    }

    public class CreateProjectDocumentRequest
    {
        public int? ProjectPhaseId { get; set; }
        public int? WorkPackageId { get; set; }
        public int? MilestoneId { get; set; }
        public int? ChangeRequestId { get; set; }
        public ProjectDocumentCategory Category { get; set; } = ProjectDocumentCategory.Other;
        public string? DocumentCode { get; set; }
        public string Title { get; set; } = string.Empty;
        public int? SupersedesDocumentId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/octet-stream";
        public long FileSizeBytes { get; set; }
    }

    public class CreateCostAllocationRequest
    {
        public int ExpenseId { get; set; }
        public int? WorkPackageId { get; set; }
        public decimal AllocatedAmount { get; set; }
        public decimal AllocationPercent { get; set; }
        public string? Notes { get; set; }
    }

    public class ExecuteProjectCloseoutRequest
    {
        public bool OpenCommitmentsReconciled { get; set; }
        public bool FinalInvoicingCompleted { get; set; }
        public bool HandoverDocumentsDelivered { get; set; }
        public bool OverrideOpenItemsWithJustification { get; set; }
        public string? PunchListNotes { get; set; }
        public string? LessonsLearned { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? ClientSignOffName { get; set; }
        public DateTime? ClientSignOffDate { get; set; }
    }
}
