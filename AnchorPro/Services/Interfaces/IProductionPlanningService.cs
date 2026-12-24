using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IProductionPlanningService
    {
        Task<ProductionPlanningOverviewDto> GetPlanningOverviewAsync(DateTime? windowStart, DateTime? windowEnd);
        Task<PlannedJobDto> RescheduleJobAsync(int jobCardId, RescheduleJobRequest req, string userId);
        Task<List<ScheduleRevisionDto>> GetJobScheduleRevisionsAsync(int jobCardId);

        Task<List<TechnicianSkillDto>> GetSkillsAsync();
        Task<TechnicianSkillDto> AddOrUpdateSkillAsync(UpsertTechnicianSkillRequest req, string userId);
        Task DeleteSkillAsync(int skillId, string userId);

        Task<TechnicianCapacityRowDto> UpsertShiftScheduleAsync(UpsertWorkShiftRequest req, string userId);
    }
}
