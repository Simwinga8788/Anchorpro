using AnchorPro.Data.Models;

namespace AnchorPro.Services.Interfaces
{
    public interface IBiReportingService
    {
        Task<GlobalSearchResponseDto> SearchAsync(string query, int maxPerGroup = 5);
        Task<BiSuiteReportDto> GetSuiteReportAsync(string suite, BiReportFilter filter);
        Task<byte[]> ExportSuiteCsvAsync(string suite, BiReportFilter filter);
    }
}
