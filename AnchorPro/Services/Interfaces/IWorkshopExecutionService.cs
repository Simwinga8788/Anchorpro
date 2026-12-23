using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IWorkshopExecutionService
    {
        // Workshop Bays (Phase 2 + Phase 4 Foundation)
        Task<List<WorkshopBayDto>> GetWorkshopBaysAsync();
        Task<WorkshopBayDto> CreateWorkshopBayAsync(UpsertWorkshopBayRequest req, string userId);
        Task<WorkshopBayDto> UpdateWorkshopBayAsync(int id, UpsertWorkshopBayRequest req, string userId);
        Task<List<WorkshopBayDto>> SeedStandardBaysAsync(string userId);

        // Job Execution 360 Overview (Intake, WBS, Crew, Materials, Safety Gate, QC & 4-Stage Release)
        Task<JobExecutionOverviewDto?> GetJobExecutionOverviewAsync(int jobCardId);
        Task<JobExecutionOverviewDto> UpdateJobIntakeScopeAsync(int jobCardId, UpdateJobIntakeScopeRequest req, string userId);

        // Multi-Technician Crew Allocation
        Task<JobCardTechnicianDto> AssignCrewTechnicianAsync(int jobCardId, AssignCrewTechnicianRequest req, string userId);
        Task RemoveCrewTechnicianAsync(int jobCardId, int crewEntryId);

        // WBS Task Dependency & Planned-vs-Actual Management
        Task<JobTask> UpdateTaskWbsAsync(int taskId, UpdateTaskWbsRequest req, string userId);
        Task ValidateTaskDependencyCanCompleteAsync(ApplicationDbContext context, JobTask task);

        // Material Reservations, Returns & Readiness Recalculation
        Task<MaterialReadinessSummaryDto> ReservePartForJobAsync(int jobCardPartId, string userId);
        Task<MaterialReadinessSummaryDto> ReleasePartReservationAsync(int jobCardPartId, string userId);
        Task<MaterialReadinessSummaryDto> ReturnPartFromJobAsync(int jobCardPartId, int quantityToReturn, string userId);
        Task RecalculateMaterialReadinessAsync(ApplicationDbContext context, int jobCardId);

        // Safety Gate Validation Hook (called before moving JobCard to InProgress)
        Task ValidateSafetyGateForStartAsync(ApplicationDbContext context, JobCard job);

        // 4-Stage QC, Rework & Equipment Release Workflow
        Task EnsureReleaseDraftOnWorkCompletedAsync(ApplicationDbContext context, JobCard job, string userId);
        Task<QualityInspectionDto> RecordQualityInspectionAsync(int jobCardId, CreateQualityInspectionRequest req, string userId, IList<string> userRoles);
        Task<QualityInspectionDto> SignOffQualityInspectionAsync(int inspectionId, string userId);
        Task<ReworkRecordDto> CreateReworkRecordAsync(int jobCardId, CreateReworkRequest req, string userId);
        Task<ReworkRecordDto> ResolveReworkRecordAsync(int reworkId, ResolveReworkRequest req, string userId);
        Task<EquipmentReleaseDto> ClearCommercialReleaseAsync(int jobCardId, ClearCommercialReleaseRequest req, string userId);
        Task<EquipmentReleaseDto> ReleaseEquipmentAsync(int jobCardId, ReleaseEquipmentRequest req, string userId);
    }
}
