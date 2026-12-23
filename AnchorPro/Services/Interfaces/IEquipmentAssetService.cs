using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IEquipmentAssetService
    {
        // Fleet Registry & 360 Dossier
        Task<List<EquipmentRegistryItemDto>> GetFleetRegistryAsync(bool includeDecommissioned = false);
        Task<EquipmentDossierDto?> GetEquipmentDossierAsync(int equipmentId, string period = "90d");

        // Decommission / Reactivate
        Task DecommissionEquipmentAsync(int equipmentId, string reason, string userId);
        Task ReactivateEquipmentAsync(int equipmentId, string userId);

        // Meter Reading Engine
        Task<List<MeterReadingDto>> GetMeterReadingsAsync(int equipmentId, int limit = 100);
        Task<MeterReadingDto> RecordMeterReadingAsync(int equipmentId, RecordMeterReadingRequest req, string userId, IList<string> userRoles);

        // Component Hierarchy & Physical Unit Lineage
        Task<List<EquipmentComponentDto>> GetComponentsAsync(int equipmentId);
        Task<EquipmentComponentDto> CreateComponentAsync(int equipmentId, CreateComponentRequest req, string userId);
        Task<EquipmentComponentDto> UpdateComponentAsync(int equipmentId, int componentId, UpdateComponentRequest req, string userId);
        Task<List<EquipmentComponentDto>> SeedStandardComponentsAsync(int equipmentId, string userId);
        Task<ComponentHistoryRecordDto> ReplaceComponentUnitAsync(int equipmentId, int componentId, ReplaceComponentUnitRequest req, string userId);
        Task<ComponentHistoryRecordDto> LogComponentHistoryAsync(int equipmentId, int componentId, LogComponentHistoryRequest req, string userId);
        Task<List<ComponentHistoryRecordDto>> GetComponentHistoryAsync(int equipmentId, int componentId);
        Task<List<ComponentHistoryRecordDto>> GetUnitHistoryAsync(int unitId);

        // Preventive Maintenance Engine
        Task<List<MaintenancePlanDto>> GetMaintenancePlansAsync(int equipmentId);
        Task<MaintenancePlanDto> CreateMaintenancePlanAsync(int equipmentId, UpsertMaintenancePlanRequest req, string userId);
        Task<MaintenancePlanDto> UpdateMaintenancePlanAsync(int equipmentId, int planId, UpsertMaintenancePlanRequest req, string userId);
        Task<MaintenancePlanDto> ToggleMaintenancePlanAsync(int equipmentId, int planId, bool isActive, string userId);
        Task DeleteMaintenancePlanAsync(int equipmentId, int planId);
        Task<JobCard> GenerateMaintenanceJobCardAsync(int planId, string userId);
        Task EvaluatePmAlertsForEquipmentAsync(int equipmentId);

        // JobCard lifecycle hook (PM completion & cancellation)
        Task HandleJobStatusTransitionForPmAsync(
            ApplicationDbContext context,
            JobCard job,
            JobStatus newStatus,
            string userId,
            decimal? completionMeterReading = null,
            bool confirmEstimatedBaseline = false);
    }
}
