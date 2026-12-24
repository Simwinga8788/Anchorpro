using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Models
{
    public class PlanningOverviewMetricsDto
    {
        public int AwaitingPlanningCount { get; set; }
        public int ReadyForProductionCount { get; set; }
        public int InProgressCount { get; set; }
        public int AwaitingPartsCount { get; set; }
        public int AwaitingApprovalCount { get; set; }
        public int AwaitingQcOrReworkCount { get; set; }
        public int OverdueCount { get; set; }
        public int CompletedInPeriodCount { get; set; }
        public decimal TotalBacklogHours { get; set; }
        public int ActiveConflictsCount { get; set; }
    }

    public class PlanningConflictDto
    {
        public string Code { get; set; } = string.Empty; // TECHNICIAN_OVERLAP | BAY_CAPACITY_EXCEEDED | MATERIAL_NOT_READY | SAFETY_GATE_UNMET | TECHNICIAN_OVERBOOKED
        public string Severity { get; set; } = "warning"; // critical | warning
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int? JobCardId { get; set; }
        public string? JobNumber { get; set; }
        public int? RelatedJobCardId { get; set; }
        public string? TechnicianId { get; set; }
        public int? WorkshopBayId { get; set; }
    }

    public class PlannedJobDto
    {
        public int Id { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int EquipmentId { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public string? FleetNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? JobTypeName { get; set; }
        public int Status { get; set; }
        public int Priority { get; set; }
        public JobProductionStage ProductionStage { get; set; }
        public MaterialReadinessStatus MaterialReadiness { get; set; }
        public bool RequiresSafetyPermit { get; set; }
        public bool SafetyGateCleared { get; set; }
        public int? WorkshopBayId { get; set; }
        public string? WorkshopBayCode { get; set; }
        public string? WorkshopBayName { get; set; }
        public string? AssignedTechnicianId { get; set; }
        public string? AssignedTechnicianName { get; set; }
        public List<string> CrewNames { get; set; } = new();
        public DateTime? ScheduledStartDate { get; set; }
        public DateTime? ScheduledEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public DateTime? RequiredCompletionDate { get; set; }
        public decimal EstimatedLaborHours { get; set; }
        public decimal ActualLoggedHours { get; set; }
        public int TotalTasks { get; set; }
        public int CompletedTasks { get; set; }
        public int ProgressPercent { get; set; }
        public bool IsOverdue { get; set; }
        public double? StartVarianceHours { get; set; } // ActualStart - ScheduledStart (+ = started late)
        public double? EndVarianceHours { get; set; }   // ActualEnd - ScheduledEnd (+ = finished late)
        public List<string> ConflictCodes { get; set; } = new();
    }

    public class BayCapacityRowDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BayType { get; set; } = string.Empty;
        public int CapacityUnits { get; set; }
        public int ActiveJobsCount { get; set; }
        public decimal ScheduledHoursInWindow { get; set; }
        public bool HasCapacityConflict { get; set; }
        public List<PlannedJobDto> AssignedJobs { get; set; } = new();
    }

    public class TechnicianSkillDto
    {
        public int Id { get; set; }
        public string TechnicianId { get; set; } = string.Empty;
        public string TechnicianName { get; set; } = string.Empty;
        public string SkillName { get; set; } = string.Empty;
        public int ProficiencyLevel { get; set; }
        public string? CertificationNumber { get; set; }
        public DateTime? CertificationExpiryDate { get; set; }
    }

    public class TechnicianCapacityRowDto
    {
        public string TechnicianId { get; set; } = string.Empty;
        public string TechnicianName { get; set; } = string.Empty;
        public string? EmployeeNumber { get; set; }
        public string ShiftName { get; set; } = "Day Shift";
        public string WorkingDaysCsv { get; set; } = "Mon,Tue,Wed,Thu,Fri";
        public string StartTime { get; set; } = "07:30";
        public string EndTime { get; set; } = "16:30";
        public decimal DailyCapacityHours { get; set; } = 8m;
        public decimal WindowCapacityHours { get; set; }
        public decimal ScheduledHours { get; set; }
        public decimal UtilizationPercent { get; set; }
        public bool IsOvercommitted { get; set; }
        public int ActiveJobsCount { get; set; }
        public List<TechnicianSkillDto> Skills { get; set; } = new();
        public List<PlannedJobDto> AssignedJobs { get; set; } = new();
    }

    public class ProductionPlanningOverviewDto
    {
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public PlanningOverviewMetricsDto Metrics { get; set; } = new();
        public List<PlanningConflictDto> Conflicts { get; set; } = new();
        public List<PlannedJobDto> Jobs { get; set; } = new();
        public List<BayCapacityRowDto> Bays { get; set; } = new();
        public List<TechnicianCapacityRowDto> Technicians { get; set; } = new();
    }

    public class ScheduleRevisionDto
    {
        public int Id { get; set; }
        public int JobCardId { get; set; }
        public DateTime? PreviousStart { get; set; }
        public DateTime? PreviousEnd { get; set; }
        public DateTime? NewStart { get; set; }
        public DateTime? NewEnd { get; set; }
        public int? PreviousBayId { get; set; }
        public int? NewBayId { get; set; }
        public string? PreviousTechnicianName { get; set; }
        public string? NewTechnicianName { get; set; }
        public string? Reason { get; set; }
        public string? RevisedBy { get; set; }
        public DateTime RevisedAt { get; set; }
    }

    // ── Requests ──────────────────────────────────────────────────────────────

    public class RescheduleJobRequest
    {
        public DateTime? ScheduledStartDate { get; set; }
        public DateTime? ScheduledEndDate { get; set; }
        public int? WorkshopBayId { get; set; }
        public string? AssignedTechnicianId { get; set; }
        public decimal? EstimatedLaborHours { get; set; }
        public string? Reason { get; set; }
    }

    public class UpsertTechnicianSkillRequest
    {
        public string TechnicianId { get; set; } = string.Empty;
        public string SkillName { get; set; } = string.Empty;
        public int ProficiencyLevel { get; set; } = 2;
        public string? CertificationNumber { get; set; }
        public DateTime? CertificationExpiryDate { get; set; }
    }

    public class UpsertWorkShiftRequest
    {
        public string TechnicianId { get; set; } = string.Empty;
        public string ShiftName { get; set; } = "Day Shift";
        public string WorkingDaysCsv { get; set; } = "Mon,Tue,Wed,Thu,Fri";
        public string StartTime { get; set; } = "07:30";
        public string EndTime { get; set; } = "16:30";
        public decimal DailyCapacityHours { get; set; } = 8m;
    }
}
