using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class Project : BaseEntity
    {
        [Required]
        [MaxLength(30)]
        public string ProjectCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(160)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2500)]
        public string? Description { get; set; }

        [MaxLength(4000)]
        public string? ScopeStatement { get; set; }

        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? ContractId { get; set; }
        public Contract? Contract { get; set; }

        [MaxLength(85)]
        public string? ProjectManagerId { get; set; }
        public ApplicationUser? ProjectManager { get; set; }

        public ProjectStatus Status { get; set; } = ProjectStatus.Draft;
        public ProjectProgressMethod ProgressMethod { get; set; } = ProjectProgressMethod.PlannedHoursWeighted;

        // Immutable Original Approved Baseline Dates (locked on Baseline 0; never overwritten)
        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }

        // Current Working Schedule / Forecast Dates
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }

        // Immutable Original Budget (frozen upon Baseline 0)
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudget { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ContractValue { get; set; }

        public bool IsBaselined { get; set; } = false;
        public int CurrentBaselineNumber { get; set; } = 0;

        // Optional Bottom-Up PM Estimate-To-Complete override
        [Column(TypeName = "decimal(18,2)")]
        public decimal? ManualEstimateToComplete { get; set; }

        [MaxLength(1000)]
        public string? EtcOverrideNotes { get; set; }

        // Navigation
        public ICollection<ProjectPhase> Phases { get; set; } = new List<ProjectPhase>();
        public ICollection<WorkPackage> WorkPackages { get; set; } = new List<WorkPackage>();
        public ICollection<ProjectMilestone> Milestones { get; set; } = new List<ProjectMilestone>();
        public ICollection<ProjectBaseline> Baselines { get; set; } = new List<ProjectBaseline>();
        public ICollection<ProjectChangeRequest> ChangeRequests { get; set; } = new List<ProjectChangeRequest>();
        public ICollection<ProjectHoldEvent> HoldEvents { get; set; } = new List<ProjectHoldEvent>();
        public ICollection<ProjectRiskIssue> RisksAndIssues { get; set; } = new List<ProjectRiskIssue>();
        public ICollection<ProjectDocument> Documents { get; set; } = new List<ProjectDocument>();
        public ProjectCloseout? Closeout { get; set; }
    }

    public class ProjectPhase : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        [Required]
        [MaxLength(20)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [MaxLength(140)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        public int Sequence { get; set; } = 1;

        public int? DependsOnPhaseId { get; set; }
        public ProjectPhase? DependsOnPhase { get; set; }

        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudget { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal RevisedBudget { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? WeightPercent { get; set; }

        public ProjectPhaseStatus Status { get; set; } = ProjectPhaseStatus.NotStarted;

        public ICollection<WorkPackage> WorkPackages { get; set; } = new List<WorkPackage>();
    }

    public class WorkPackage : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int ProjectPhaseId { get; set; }
        public ProjectPhase? ProjectPhase { get; set; }

        public int? ParentWorkPackageId { get; set; }
        public WorkPackage? ParentWorkPackage { get; set; }
        public ICollection<WorkPackage> ChildWorkPackages { get; set; } = new List<WorkPackage>();

        [Required]
        [MaxLength(30)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [MaxLength(160)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [MaxLength(1000)]
        public string? DeliverableSummary { get; set; }

        [MaxLength(85)]
        public string? OwnerId { get; set; }
        public ApplicationUser? Owner { get; set; }

        public int? DependsOnWorkPackageId { get; set; }
        public WorkPackage? DependsOnWorkPackage { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal PlannedHours { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? WeightPercent { get; set; }

        // Original Baseline Budget Buckets (immutable once project baselined)
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudgetLabour { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudgetMaterials { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudgetSubcontracting { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalBudgetExpenses { get; set; }

        // Revised Budget Buckets (updated only via approved Change Requests after Baseline 0)
        [Column(TypeName = "decimal(18,2)")]
        public decimal RevisedBudgetLabour { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal RevisedBudgetMaterials { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal RevisedBudgetSubcontracting { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal RevisedBudgetExpenses { get; set; }

        [NotMapped]
        public decimal OriginalTotalBudget => OriginalBudgetLabour + OriginalBudgetMaterials + OriginalBudgetSubcontracting + OriginalBudgetExpenses;

        [NotMapped]
        public decimal RevisedTotalBudget => RevisedBudgetLabour + RevisedBudgetMaterials + RevisedBudgetSubcontracting + RevisedBudgetExpenses;

        public DateTime? BaselineStartDate { get; set; }
        public DateTime? BaselineEndDate { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? ManualPercentComplete { get; set; }

        public WorkPackageStatus Status { get; set; } = WorkPackageStatus.NotStarted;
    }
}
