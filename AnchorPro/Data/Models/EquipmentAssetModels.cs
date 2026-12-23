using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Models
{
    public class EquipmentRegistryItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? FleetNumber { get; set; }
        public EquipmentCategory Category { get; set; }
        public string SerialNumber { get; set; } = string.Empty;
        public string? ModelNumber { get; set; }
        public string? Manufacturer { get; set; }
        public string? RegistrationNumber { get; set; }
        public int? YearOfManufacture { get; set; }
        public string? Location { get; set; }
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public EquipmentStatus Status { get; set; }
        public decimal HourlyRate { get; set; }
        public decimal CurrentOperatingHours { get; set; }
        public decimal LatestRawMeterReading { get; set; }
        public decimal MeterOffsetHours { get; set; }
        public DateTime? LastMeterReadingDate { get; set; }
        public string MeterUnit { get; set; } = "Hours";
        public decimal? ScheduledHoursPerDay { get; set; }
        public DateTime? DecommissionedAt { get; set; }
        public string? DecommissionReason { get; set; }
        public string? Notes { get; set; }

        // Computed operational rollups
        public int PmOverdueCount { get; set; }
        public int PmDueSoonCount { get; set; }
        public int PmActivePlansCount { get; set; }
        public string PmStatus { get; set; } = "None"; // Overdue | DueSoon | OnTrack | None
        public int ActiveJobsCount { get; set; }
        public int ComponentCount { get; set; }
        public decimal LifetimeFinalizedSpend { get; set; }
        public decimal OpenWipCost { get; set; }
    }

    public class EquipmentDossierDto
    {
        public EquipmentRegistryItemDto Equipment { get; set; } = new();
        public string Period { get; set; } = "90d";
        public DateTime PeriodStartUtc { get; set; }
        public DateTime PeriodEndUtc { get; set; }
        public string TenantTimezone { get; set; } = "UTC";
        public EquipmentDossierKpisDto Kpis { get; set; } = new();
        public List<EquipmentComponentDto> Components { get; set; } = new();
        public List<MaintenancePlanDto> MaintenancePlans { get; set; } = new();
        public List<MeterReadingDto> RecentMeterReadings { get; set; } = new();
        public List<DossierJobSummaryDto> RecentJobCards { get; set; } = new();
        public List<DossierDowntimeDto> RecentDowntimeEntries { get; set; } = new();
    }

    public class EquipmentDossierKpisDto
    {
        // Availability
        public decimal CalendarAvailabilityPercent { get; set; }
        public decimal? ScheduledAvailabilityPercent { get; set; }
        public decimal? ScheduledHoursPerDay { get; set; }
        public string ScheduledAvailabilityCaption { get; set; } = string.Empty;
        public decimal RecordedDowntimeHours { get; set; }
        public decimal CalendarPeriodHours { get; set; }
        public string DowntimeCoverageMode { get; set; } = "TaskScopedDowntimeOnly";
        public string? DowntimeCompletenessWarning { get; set; }

        // Expenditure (6 mutually exclusive finalized buckets)
        public ExpenditureBreakdownDto FinalizedExpenditure { get; set; } = new();
        public decimal WipAccruedCost { get; set; }
        public decimal LifetimeFinalizedExpenditure { get; set; }
        public decimal? CostPerOperatingHour { get; set; }

        // Reliability (Structured JobType.Category)
        public int BreakdownCount { get; set; }
        public decimal? MttrElapsedHours { get; set; }
        public int MttrSampleSize { get; set; }
        public decimal? MeanLabourHoursPerRepair { get; set; }

        // Operational counts
        public int ActiveJobCardsCount { get; set; }
        public int CompletedJobCardsInPeriod { get; set; }
        public int PmTotalPlans { get; set; }
        public int PmOverdueCount { get; set; }
        public int PmDueSoonCount { get; set; }
        public int PmOnTrackCount { get; set; }
        public int ComponentsTotal { get; set; }
        public int ComponentsNeedsAttention { get; set; }
    }

    public class ExpenditureBreakdownDto
    {
        public decimal LaborCost { get; set; }
        public decimal PartsCost { get; set; }
        public decimal DirectPurchaseCost { get; set; }
        public decimal SubcontractingCost { get; set; }
        public decimal JobLinkedExpenses { get; set; }
        public decimal StandaloneComponentCost { get; set; }
        public decimal Total { get; set; }
    }

    public class ComponentUnitDto
    {
        public int Id { get; set; }
        public string? PartNumber { get; set; }
        public string? SerialNumber { get; set; }
        public string? Manufacturer { get; set; }
        public string? Model { get; set; }
        public ComponentUnitCondition Condition { get; set; }
        public decimal HoursAtLastInstall { get; set; }
        public int RebuildCount { get; set; }
        public string? Notes { get; set; }
    }

    public class EquipmentComponentDto
    {
        public int Id { get; set; }
        public int EquipmentId { get; set; }
        public int? ParentComponentId { get; set; }
        public string? ParentComponentName { get; set; }
        public ComponentSystemType SystemType { get; set; }
        public string? PositionCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal? ExpectedLifeHours { get; set; }
        public int? CurrentUnitId { get; set; }
        public ComponentUnitDto? CurrentUnit { get; set; }
        public DateTime? InstalledDate { get; set; }
        public decimal InstalledAtEquipmentHours { get; set; }
        public decimal UnitAccumulatedHours { get; set; }
        public decimal? LifeUsedPercent { get; set; }
        public ComponentPositionStatus Status { get; set; }
        public string? Notes { get; set; }
        public int HistoryCount { get; set; }
        public int ChildCount { get; set; }
    }

    public class ComponentHistoryRecordDto
    {
        public int Id { get; set; }
        public int EquipmentComponentId { get; set; }
        public string ComponentName { get; set; } = string.Empty;
        public string? PositionCode { get; set; }
        public int EquipmentId { get; set; }
        public int? ComponentUnitId { get; set; }
        public string? UnitSerialNumber { get; set; }
        public int? ReplacedByComponentUnitId { get; set; }
        public string? ReplacedByUnitSerialNumber { get; set; }
        public ComponentEventType EventType { get; set; }
        public DateTime EventDate { get; set; }
        public decimal EquipmentHoursAtEvent { get; set; }
        public decimal UnitHoursAtEvent { get; set; }
        public decimal Cost { get; set; }
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public string? PerformedBy { get; set; }
        public string Summary { get; set; } = string.Empty;
        public string? Findings { get; set; }
    }

    public class MeterReadingDto
    {
        public int Id { get; set; }
        public int EquipmentId { get; set; }
        public decimal RawMeterReading { get; set; }
        public decimal AppliedMeterOffsetHours { get; set; }
        public decimal CumulativeEquipmentHours { get; set; }
        public decimal PreviousCumulativeHours { get; set; }
        public decimal DeltaHours { get; set; }
        public DateTime RecordedAt { get; set; }
        public string RecordedByUserId { get; set; } = string.Empty;
        public string RecordedByName { get; set; } = string.Empty;
        public MeterReadingSource Source { get; set; }
        public bool IsBackdated { get; set; }
        public bool IsMeterResetOrRollover { get; set; }
        public bool IsSuperseded { get; set; }
        public int? CorrectsReadingId { get; set; }
        public string? OverrideReason { get; set; }
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public string? Notes { get; set; }
    }

    public class ChecklistTemplateItemDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Instructions { get; set; }
        public int EstimatedMinutes { get; set; } = 30;
    }

    public class MaintenancePlanDto
    {
        public int Id { get; set; }
        public int EquipmentId { get; set; }
        public int? EquipmentComponentId { get; set; }
        public string? ComponentName { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public MaintenanceTriggerType TriggerType { get; set; }
        public decimal? IntervalHours { get; set; }
        public int? IntervalDays { get; set; }
        public decimal WarningThresholdHours { get; set; }
        public int WarningThresholdDays { get; set; }
        public int CycleNumber { get; set; }
        public decimal? LastServicedHours { get; set; }
        public PmBaselineBasis LastServiceHoursBasis { get; set; }
        public DateTime? LastServicedDate { get; set; }
        public decimal? NextDueHours { get; set; }
        public DateTime? NextDueDate { get; set; }
        public int? DefaultJobTypeId { get; set; }
        public string? DefaultJobTypeName { get; set; }
        public JobPriority DefaultPriority { get; set; }
        public decimal EstimatedLaborHours { get; set; }
        public List<ChecklistTemplateItemDto> ChecklistItems { get; set; } = new();
        public int? ActiveJobCardId { get; set; }
        public string? ActiveJobNumber { get; set; }
        public JobStatus? ActiveJobStatus { get; set; }
        public int? LastCompletedJobCardId { get; set; }
        public string? LastCompletedJobNumber { get; set; }
        public bool IsActive { get; set; }

        // Computed evaluation
        public string ComputedStatus { get; set; } = "OnTrack"; // Overdue | DueToday | DueSoon | OnTrack | Paused | ActiveJobOpen
        public decimal? RemainingHours { get; set; }
        public int? RemainingDays { get; set; }
        public string DueSummary { get; set; } = string.Empty;
    }

    public class DossierJobSummaryDto
    {
        public int Id { get; set; }
        public string? JobNumber { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? JobTypeName { get; set; }
        public JobTypeCategory JobTypeCategory { get; set; }
        public JobStatus Status { get; set; }
        public JobPriority Priority { get; set; }
        public string? AssignedTechnicianName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public decimal? ElapsedRepairHours { get; set; }
        public decimal LoggedLabourHours { get; set; }
        public decimal TotalCost { get; set; }
    }

    public class DossierDowntimeDto
    {
        public int Id { get; set; }
        public int JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public string? TaskName { get; set; }
        public string CategoryName { get; set; } = "Uncategorized";
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public int DurationMinutes { get; set; }
        public string? Notes { get; set; }
    }

    // ── Request Models ────────────────────────────────────────────────────────

    public class DecommissionEquipmentRequest
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class RecordMeterReadingRequest
    {
        public decimal RawMeterReading { get; set; }
        public DateTime? RecordedAt { get; set; }
        public MeterReadingSource Source { get; set; } = MeterReadingSource.ManualEntry;
        public string? Notes { get; set; }
        public bool IsBackdated { get; set; } = false;
        public bool IsMeterReplacement { get; set; } = false;
        public decimal? ActualCumulativeHoursAtReplacement { get; set; }
        public bool IsMeterRollover { get; set; } = false;
        public decimal? RolloverMaxValue { get; set; }
        public int? CorrectsReadingId { get; set; }
        public string? OverrideReason { get; set; }
        public bool ConfirmAnomaly { get; set; } = false;
        public int? JobCardId { get; set; }
    }

    public class InitialUnitInput
    {
        public string? PartNumber { get; set; }
        public string? SerialNumber { get; set; }
        public string? Manufacturer { get; set; }
        public string? Model { get; set; }
        public ComponentUnitCondition Condition { get; set; } = ComponentUnitCondition.InService;
        public decimal HoursAtLastInstall { get; set; } = 0m;
        public int RebuildCount { get; set; } = 0;
        public string? Notes { get; set; }
    }

    public class CreateComponentRequest
    {
        public int? ParentComponentId { get; set; }
        public ComponentSystemType SystemType { get; set; } = ComponentSystemType.Other;
        public string? PositionCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal? ExpectedLifeHours { get; set; }
        public DateTime? InstalledDate { get; set; }
        public decimal? InstalledAtEquipmentHours { get; set; }
        public ComponentPositionStatus Status { get; set; } = ComponentPositionStatus.Active;
        public string? Notes { get; set; }
        public InitialUnitInput? InitialUnit { get; set; }
    }

    public class UpdateComponentRequest
    {
        public int? ParentComponentId { get; set; }
        public ComponentSystemType SystemType { get; set; }
        public string? PositionCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal? ExpectedLifeHours { get; set; }
        public ComponentPositionStatus Status { get; set; }
        public string? Notes { get; set; }
    }

    public class ReplaceComponentUnitRequest
    {
        public ComponentUnitCondition RemovedUnitCondition { get; set; } = ComponentUnitCondition.RemovedForRebuild;
        public DateTime? EventDate { get; set; }
        public decimal? EquipmentHoursAtEvent { get; set; }
        public decimal Cost { get; set; } = 0m;
        public int? JobCardId { get; set; }
        public string? PerformedBy { get; set; }
        public string Summary { get; set; } = string.Empty;
        public string? Findings { get; set; }
        public int? ExistingUnitId { get; set; }
        public InitialUnitInput? NewUnit { get; set; }
    }

    public class LogComponentHistoryRequest
    {
        public ComponentEventType EventType { get; set; } = ComponentEventType.Inspected;
        public DateTime? EventDate { get; set; }
        public decimal? EquipmentHoursAtEvent { get; set; }
        public decimal Cost { get; set; } = 0m;
        public int? JobCardId { get; set; }
        public string? PerformedBy { get; set; }
        public string Summary { get; set; } = string.Empty;
        public string? Findings { get; set; }
        public ComponentPositionStatus? NewPositionStatus { get; set; }
        public bool IncrementRebuildCount { get; set; } = false;
    }

    public class UpsertMaintenancePlanRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? EquipmentComponentId { get; set; }
        public MaintenanceTriggerType TriggerType { get; set; } = MaintenanceTriggerType.OperatingHours;
        public decimal? IntervalHours { get; set; }
        public int? IntervalDays { get; set; }
        public decimal WarningThresholdHours { get; set; } = 50m;
        public int WarningThresholdDays { get; set; } = 7;
        public decimal? LastServicedHours { get; set; }
        public DateTime? LastServicedDate { get; set; }
        public decimal? NextDueHours { get; set; }
        public DateTime? NextDueDate { get; set; }
        public int? DefaultJobTypeId { get; set; }
        public JobPriority DefaultPriority { get; set; } = JobPriority.Normal;
        public decimal EstimatedLaborHours { get; set; } = 4m;
        public List<ChecklistTemplateItemDto>? ChecklistItems { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class UpdateJobTypeRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public JobTypeCategory Category { get; set; } = JobTypeCategory.General;
    }

    // ── Domain Exceptions for Clean HTTP Status Mapping ───────────────────────

    public class ConflictDomainException : Exception
    {
        public object? Details { get; }
        public ConflictDomainException(string message, object? details = null) : base(message)
        {
            Details = details;
        }
    }

    public class UnprocessableDomainException : Exception
    {
        public string Code { get; }
        public object? Details { get; }
        public UnprocessableDomainException(string message, string code = "UNPROCESSABLE", object? details = null) : base(message)
        {
            Code = code;
            Details = details;
        }
    }

    public class ForbiddenDomainException : Exception
    {
        public ForbiddenDomainException(string message) : base(message) { }
    }
}
