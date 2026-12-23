using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Models
{
    public class WorkshopBayDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BayType { get; set; } = "General Mechanical";
        public int CapacityUnits { get; set; } = 1;
        public string? EquipmentCapabilityNotes { get; set; }
        public bool IsActive { get; set; }
        public int ActiveJobsAssigned { get; set; }
    }

    public class UpsertWorkshopBayRequest
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BayType { get; set; } = "General Mechanical";
        public int CapacityUnits { get; set; } = 1;
        public string? EquipmentCapabilityNotes { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class JobCardTechnicianDto
    {
        public int Id { get; set; }
        public int JobCardId { get; set; }
        public string TechnicianId { get; set; } = string.Empty;
        public string TechnicianName { get; set; } = string.Empty;
        public string? EmployeeNumber { get; set; }
        public string RoleOnJob { get; set; } = "Technician";
        public decimal AllocatedHours { get; set; }
        public DateTime AssignedAt { get; set; }
    }

    public class MaterialReadinessLineDto
    {
        public int JobCardPartId { get; set; }
        public int InventoryItemId { get; set; }
        public string PartNumber { get; set; } = string.Empty;
        public string PartName { get; set; } = string.Empty;
        public int QuantityRequired { get; set; }
        public int QuantityReserved { get; set; }
        public int QuantityReturned { get; set; }
        public bool IsIssued { get; set; }
        public int StockOnHand { get; set; }
        public int StockAvailable { get; set; }
        public string LineStatus { get; set; } = "AwaitingStock"; // Issued | Reserved | InStock | Short
    }

    public class MaterialReadinessSummaryDto
    {
        public MaterialReadinessStatus Status { get; set; }
        public string StatusLabel { get; set; } = "Not Required";
        public int TotalLines { get; set; }
        public int IssuedLines { get; set; }
        public int ReservedLines { get; set; }
        public int ShortLines { get; set; }
        public int OpenRequisitionsCount { get; set; }
        public List<MaterialReadinessLineDto> Lines { get; set; } = new();
    }

    public class SafetyGateStatusDto
    {
        public bool IsRequired { get; set; }
        public bool HasActivePermit { get; set; }
        public int? PermitId { get; set; }
        public bool IsIsolated { get; set; }
        public bool IsLotoApplied { get; set; }
        public bool IsAreaSecure { get; set; }
        public bool IsPpeChecked { get; set; }
        public bool ToolboxTalkCompleted { get; set; }
        public bool AllChecksPassed { get; set; }
        public bool CanStartWork { get; set; }
        public string? BlockingReason { get; set; }
    }

    public class WbsTaskSummaryDto
    {
        public int TotalTasks { get; set; }
        public int CompletedTasks { get; set; }
        public int InProgressTasks { get; set; }
        public int BlockedTasks { get; set; }
        public int TotalPlannedMinutes { get; set; }
        public int TotalActualMinutes { get; set; }
        public int ProgressPercent { get; set; }
    }

    public class QcChecklistItemDto
    {
        public string Item { get; set; } = string.Empty;
        public bool Passed { get; set; }
        public string? Notes { get; set; }
    }

    public class QualityInspectionDto
    {
        public int Id { get; set; }
        public int JobCardId { get; set; }
        public string InspectorUserId { get; set; } = string.Empty;
        public string InspectorName { get; set; } = string.Empty;
        public DateTime InspectionDate { get; set; }
        public List<QcChecklistItemDto> ChecklistItems { get; set; } = new();
        public QualityInspectionResult Result { get; set; }
        public string? DefectsSummary { get; set; }
        public string? TestResultsNotes { get; set; }
        public string? SupervisorSignOffBy { get; set; }
        public DateTime? SupervisorSignOffAt { get; set; }
    }

    public class ReworkRecordDto
    {
        public int Id { get; set; }
        public int JobCardId { get; set; }
        public int? QualityInspectionId { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? RootCause { get; set; }
        public string? AssignedTechnicianId { get; set; }
        public string? AssignedTechnicianName { get; set; }
        public decimal AdditionalHours { get; set; }
        public decimal AdditionalCost { get; set; }
        public bool IsResolved { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public string? ResolvedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class EquipmentReleaseDto
    {
        public int? Id { get; set; }
        public int JobCardId { get; set; }
        public int EquipmentId { get; set; }
        public string? GatePassNumber { get; set; }
        public bool Stage1WorkCompleted { get; set; }
        public DateTime? WorkCompletedAt { get; set; }
        public bool Stage2QualityApproved { get; set; }
        public DateTime? QualityApprovedAt { get; set; }
        public string? QualityApprovedBy { get; set; }
        public int UnresolvedReworkCount { get; set; }
        public bool Stage3CommercialCleared { get; set; }
        public CommercialClearanceStatus CommercialClearanceStatus { get; set; }
        public DateTime? CommercialClearedAt { get; set; }
        public string? CommercialClearedBy { get; set; }
        public bool Stage4EquipmentReleased { get; set; }
        public DateTime? ReleasedAt { get; set; }
        public string? ReleasedBy { get; set; }
        public string? ReceivedByCustomerName { get; set; }
        public string? CustomerIdNumber { get; set; }
        public decimal? ReleaseMeterReading { get; set; }
        public string? ReleaseNotes { get; set; }
        public bool CanReleaseNow { get; set; }
        public string? ReleaseBlockingReason { get; set; }
    }

    public class JobExecutionOverviewDto
    {
        public int JobCardId { get; set; }
        public string? ReportedFault { get; set; }
        public string? InitialInspectionNotes { get; set; }
        public string? Diagnosis { get; set; }
        public string? RepairScope { get; set; }
        public string? SupervisorId { get; set; }
        public string? SupervisorName { get; set; }
        public DateTime? RequiredCompletionDate { get; set; }
        public int? WorkshopBayId { get; set; }
        public string? WorkshopBayCode { get; set; }
        public string? WorkshopBayName { get; set; }
        public JobProductionStage ProductionStage { get; set; }
        public bool RequiresSafetyPermit { get; set; }
        public CommercialClearanceStatus CommercialClearance { get; set; }
        public List<JobCardTechnicianDto> Crew { get; set; } = new();
        public MaterialReadinessSummaryDto MaterialReadiness { get; set; } = new();
        public SafetyGateStatusDto SafetyGate { get; set; } = new();
        public WbsTaskSummaryDto WbsSummary { get; set; } = new();
        public List<QualityInspectionDto> QualityInspections { get; set; } = new();
        public List<ReworkRecordDto> ReworkRecords { get; set; } = new();
        public EquipmentReleaseDto Release { get; set; } = new();
    }

    // ── Requests ──────────────────────────────────────────────────────────────

    public class UpdateJobIntakeScopeRequest
    {
        public string? ReportedFault { get; set; }
        public string? InitialInspectionNotes { get; set; }
        public string? Diagnosis { get; set; }
        public string? RepairScope { get; set; }
        public string? SupervisorId { get; set; }
        public DateTime? RequiredCompletionDate { get; set; }
        public int? WorkshopBayId { get; set; }
        public bool RequiresSafetyPermit { get; set; }
        public JobProductionStage? ProductionStage { get; set; }
    }

    public class AssignCrewTechnicianRequest
    {
        public string TechnicianId { get; set; } = string.Empty;
        public string RoleOnJob { get; set; } = "Technician";
        public decimal AllocatedHours { get; set; } = 0m;
    }

    public class UpdateTaskWbsRequest
    {
        public string? Name { get; set; }
        public string? Instructions { get; set; }
        public string? AssignedTechnicianId { get; set; }
        public string? RequiredSkill { get; set; }
        public int? DependsOnTaskId { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public int? EstimatedDurationMinutes { get; set; }
        public int? ActualDurationMinutes { get; set; }
        public JobTaskStatus? TaskStatus { get; set; }
        public string? CompletionNotes { get; set; }
        public string? DelayReason { get; set; }
    }

    public class ReturnPartRequest
    {
        public int QuantityToReturn { get; set; }
    }

    public class CreateQualityInspectionRequest
    {
        public List<QcChecklistItemDto>? ChecklistItems { get; set; }
        public QualityInspectionResult Result { get; set; } = QualityInspectionResult.Passed;
        public string? DefectsSummary { get; set; }
        public string? TestResultsNotes { get; set; }
        public bool SignOffNow { get; set; } = false;
    }

    public class CreateReworkRequest
    {
        public int? QualityInspectionId { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? RootCause { get; set; }
        public string? AssignedTechnicianId { get; set; }
        public decimal AdditionalHours { get; set; } = 0m;
        public decimal AdditionalCost { get; set; } = 0m;
    }

    public class ResolveReworkRequest
    {
        public decimal? AdditionalHours { get; set; }
        public decimal? AdditionalCost { get; set; }
    }

    public class ClearCommercialReleaseRequest
    {
        public CommercialClearanceStatus Status { get; set; } = CommercialClearanceStatus.Cleared;
        public string? Notes { get; set; }
    }

    public class ReleaseEquipmentRequest
    {
        public string ReceivedByCustomerName { get; set; } = string.Empty;
        public string? CustomerIdNumber { get; set; }
        public decimal? ReleaseMeterReading { get; set; }
        public string? ReleaseNotes { get; set; }
    }
}
