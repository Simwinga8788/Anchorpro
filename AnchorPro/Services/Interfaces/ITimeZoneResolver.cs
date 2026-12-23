namespace AnchorPro.Services.Interfaces
{
    public interface ITimeZoneResolver
    {
        Task<(TimeZoneInfo TimeZone, string TimeZoneId)> GetTenantTimeZoneAsync(int? tenantId);
        DateOnly ToLocalDate(DateTime utcDateTime, TimeZoneInfo timeZone);
    }
}
