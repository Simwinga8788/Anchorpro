using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IOperationalAdvisoryService
    {
        /// <summary>
        /// Strictly read-only operational intelligence report surfacing bottlenecks, scheduling conflicts,
        /// alternative schedule recommendations, completion forecasts, technician overload, recurring equipment failures,
        /// cost variance alerts, commercial risks, and an executive 5-question workshop brief.
        /// Never mutates database state.
        /// </summary>
        Task<OperationalAdvisoryReportDto> GetOperationalAdvisoriesAsync(int windowDays = 30);
    }
}
