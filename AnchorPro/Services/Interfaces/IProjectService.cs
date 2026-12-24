using System.Collections.Generic;
using System.Threading.Tasks;
using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IProjectAggregationService
    {
        Task<ProjectPortfolioResponseDto> GetPortfolioAsync(string? statusFilter = null, int? customerId = null, string? search = null);
        Task<List<ProjectLookupDto>> GetLookupAsync();
        Task<ProjectDossierDto> GetProjectDossierAsync(int projectId);
        Task<byte[]> ExportProjectCsvAsync(int projectId);
        Task<byte[]> ExportProjectExcelAsync(int projectId);
    }

    public interface IProjectService
    {
        Task<ProjectDossierDto> CreateProjectAsync(CreateProjectRequest req, string userId);
        Task<ProjectDossierDto> UpdateProjectAsync(int projectId, UpdateProjectRequest req, string userId);
        Task<ProjectDossierDto> BaselineProjectAsync(int projectId, BaselineProjectRequest req, string userId);
        Task<ProjectDossierDto> UpdateEtcForecastAsync(int projectId, UpdateEtcForecastRequest req, string userId);

        Task<ProjectPhaseDto> CreatePhaseAsync(int projectId, UpsertProjectPhaseRequest req, string userId);
        Task<ProjectPhaseDto> UpdatePhaseAsync(int phaseId, UpsertProjectPhaseRequest req, string userId);

        Task<WorkPackageSummaryDto> CreateWorkPackageAsync(int projectId, UpsertWorkPackageRequest req, string userId);
        Task<WorkPackageSummaryDto> UpdateWorkPackageAsync(int workPackageId, UpsertWorkPackageRequest req, string userId);

        Task<ProjectMilestoneDto> CreateMilestoneAsync(int projectId, UpsertMilestoneRequest req, string userId);
        Task<ProjectMilestoneDto> UpdateMilestoneAsync(int milestoneId, UpsertMilestoneRequest req, string userId);
        Task<ProjectMilestoneDto> VerifyMilestoneAsync(int milestoneId, VerifyMilestoneRequest req, string userId);
        Task<ProjectInvoiceSummaryDto> GenerateMilestoneInvoiceAsync(int milestoneId, GenerateMilestoneInvoiceRequest req, string userId);

        Task<ProjectChangeRequestDto> CreateChangeRequestAsync(int projectId, CreateChangeRequestDto req, string userId);
        Task<ProjectChangeRequestDto> SubmitChangeRequestAsync(int changeRequestId, string userId);
        Task<ProjectChangeRequestDto> ApproveChangeRequestAsync(int changeRequestId, DecideChangeRequestDto req, string userId, bool callerIsAdmin);
        Task<ProjectChangeRequestDto> RejectChangeRequestAsync(int changeRequestId, DecideChangeRequestDto req, string userId);

        Task<ProjectHoldEventDto> HoldProjectAsync(int projectId, HoldProjectRequest req, string userId);
        Task<ProjectHoldEventDto> ResumeProjectAsync(int projectId, ResumeProjectRequest req, string userId);

        Task<ProjectRiskIssueDto> CreateRiskIssueAsync(int projectId, UpsertRiskIssueRequest req, string userId);
        Task<ProjectRiskIssueDto> UpdateRiskIssueAsync(int riskIssueId, UpsertRiskIssueRequest req, string userId);

        Task<ProjectDocumentDto> CreateDocumentAsync(int projectId, CreateProjectDocumentRequest req, string userId);
        Task<ProjectDocumentDto> ApproveDocumentAsync(int documentId, string userId);

        Task<ProjectExpenseItemDto> CreateCostAllocationAsync(int projectId, CreateCostAllocationRequest req, string userId);
        Task DeleteCostAllocationAsync(int allocationId, string userId);

        Task<ProjectCloseoutDto> ExecuteCloseoutAsync(int projectId, ExecuteProjectCloseoutRequest req, string userId);
    }
}
