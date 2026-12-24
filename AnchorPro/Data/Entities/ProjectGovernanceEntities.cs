using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class ProjectMilestone : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? ProjectPhaseId { get; set; }
        public ProjectPhase? ProjectPhase { get; set; }

        public int? WorkPackageId { get; set; }
        public WorkPackage? WorkPackage { get; set; }

        [Required]
        [MaxLength(30)]
        public string MilestoneCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(160)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1500)]
        public string? DeliverableDescription { get; set; }

        public int Sequence { get; set; } = 1;

        public DateTime? BaselineDate { get; set; }
        public DateTime PlannedDate { get; set; }
        public DateTime? ActualDate { get; set; }

        public MilestoneStatus Status { get; set; } = MilestoneStatus.Pending;

        public bool IsBillable { get; set; } = false;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? BillingAmount { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? BillingPercent { get; set; }

        public int? LinkedInvoiceId { get; set; }
        public Invoice? LinkedInvoice { get; set; }

        [MaxLength(85)]
        public string? VerifiedById { get; set; }
        public DateTime? VerifiedAt { get; set; }

        [MaxLength(1000)]
        public string? AcceptanceNotes { get; set; }
    }

    public class ProjectBaseline : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        /// <summary>0 = Original Approved Baseline (immutable forever); 1..N = Approved Re-Baselines</summary>
        public int BaselineNumber { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Reason { get; set; }

        public int? ChangeRequestId { get; set; }
        public ProjectChangeRequest? ChangeRequest { get; set; }

        [Required]
        [MaxLength(85)]
        public string ApprovedById { get; set; } = string.Empty;
        public DateTime ApprovedAt { get; set; } = DateTime.UtcNow;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalBudget { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal TotalPlannedHours { get; set; }

        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }

        public string SnapshotJson { get; set; } = "{}";
    }

    public class ProjectChangeRequest : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? WorkPackageId { get; set; }
        public WorkPackage? WorkPackage { get; set; }

        [Required]
        [MaxLength(30)]
        public string ChangeNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(180)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(3000)]
        public string? Description { get; set; }

        public ChangeRequestType ChangeType { get; set; } = ChangeRequestType.Combined;

        [Column(TypeName = "decimal(18,2)")]
        public decimal LabourBudgetDelta { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal MaterialsBudgetDelta { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal SubcontractingBudgetDelta { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal ExpensesBudgetDelta { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCostImpact { get; set; }

        public int ScheduleImpactDays { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal RevenueImpact { get; set; }

        public int? LinkedQuotationId { get; set; }
        public Quotation? LinkedQuotation { get; set; }

        public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.Draft;

        [Required]
        [MaxLength(85)]
        public string RequestedById { get; set; } = string.Empty;

        [MaxLength(85)]
        public string? ApprovedById { get; set; }
        public DateTime? ApprovedAt { get; set; }

        [MaxLength(120)]
        public string? ClientReference { get; set; }

        [MaxLength(1000)]
        public string? ApprovalNotes { get; set; }

        public bool CreatesNewBaseline { get; set; } = false;
    }

    public class ProjectHoldEvent : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public HoldInitiator InitiatedBy { get; set; } = HoldInitiator.Client;

        [Required]
        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;

        public DateTime HeldAt { get; set; } = DateTime.UtcNow;

        [Required]
        [MaxLength(85)]
        public string HeldById { get; set; } = string.Empty;

        public int CascadeJobCardsHeld { get; set; } = 0;

        public DateTime? ResumedAt { get; set; }

        [MaxLength(85)]
        public string? ResumedById { get; set; }

        [MaxLength(1000)]
        public string? ResumeNotes { get; set; }

        public int ScheduleShiftDaysApplied { get; set; } = 0;
    }

    public class ProjectRiskIssue : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? WorkPackageId { get; set; }
        public WorkPackage? WorkPackage { get; set; }

        [Required]
        [MaxLength(25)]
        public string Code { get; set; } = string.Empty;

        public RiskIssueType RecordType { get; set; } = RiskIssueType.Risk;

        [Required]
        [MaxLength(180)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        public RiskProbability Probability { get; set; } = RiskProbability.Medium;
        public RiskImpact Impact { get; set; } = RiskImpact.Medium;

        public int SeverityScore => (int)Probability * (int)Impact;

        [MaxLength(2000)]
        public string? MitigationPlan { get; set; }

        [MaxLength(85)]
        public string? OwnerId { get; set; }
        public ApplicationUser? Owner { get; set; }

        public DateTime? DueDate { get; set; }
        public RiskIssueStatus Status { get; set; } = RiskIssueStatus.Open;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? CostExposureEstimate { get; set; }

        public int? ScheduleExposureDays { get; set; }
    }

    public class ProjectDocument : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? ProjectPhaseId { get; set; }
        public ProjectPhase? ProjectPhase { get; set; }

        public int? WorkPackageId { get; set; }
        public WorkPackage? WorkPackage { get; set; }

        public int? MilestoneId { get; set; }
        public ProjectMilestone? Milestone { get; set; }

        public int? ChangeRequestId { get; set; }
        public ProjectChangeRequest? ChangeRequest { get; set; }

        public ProjectDocumentCategory Category { get; set; } = ProjectDocumentCategory.Other;

        [MaxLength(40)]
        public string? DocumentCode { get; set; }

        [Required]
        [MaxLength(180)]
        public string Title { get; set; } = string.Empty;

        public int VersionNumber { get; set; } = 1;

        public int? SupersedesDocumentId { get; set; }
        public ProjectDocument? SupersedesDocument { get; set; }

        [Required]
        [MaxLength(255)]
        public string FileName { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string FilePath { get; set; } = string.Empty;

        [MaxLength(80)]
        public string ContentType { get; set; } = string.Empty;

        public long FileSizeBytes { get; set; }

        public ProjectDocumentApprovalStatus ApprovalStatus { get; set; } = ProjectDocumentApprovalStatus.Draft;

        [MaxLength(85)]
        public string? ApprovedById { get; set; }
        public DateTime? ApprovedAt { get; set; }
    }

    public class ProjectCloseout : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public bool AllWorkPackagesClosed { get; set; }
        public bool AllJobCardsClosedOrDispositioned { get; set; }
        public bool OpenCommitmentsReconciled { get; set; }
        public bool CriticalIssuesResolved { get; set; }
        public bool FinalInvoicingCompleted { get; set; }
        public bool HandoverDocumentsDelivered { get; set; }

        [MaxLength(2000)]
        public string? PunchListNotes { get; set; }

        [MaxLength(3000)]
        public string? LessonsLearned { get; set; }

        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }

        [MaxLength(140)]
        public string? ClientSignOffName { get; set; }
        public DateTime? ClientSignOffDate { get; set; }

        [MaxLength(85)]
        public string? InternalApprovedById { get; set; }
        public DateTime? ClosedAt { get; set; }
    }

    public class ProjectCostAllocation : BaseEntity
    {
        public int ExpenseId { get; set; }
        public Expense? Expense { get; set; }

        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? WorkPackageId { get; set; }
        public WorkPackage? WorkPackage { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AllocatedAmount { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal AllocationPercent { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}
