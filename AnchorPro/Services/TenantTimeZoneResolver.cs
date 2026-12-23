using AnchorPro.Data;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class TenantTimeZoneResolver : ITimeZoneResolver
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;

        private static readonly Dictionary<string, string> CommonAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Central African Time"] = "Africa/Lusaka",
            ["CAT"] = "Africa/Lusaka",
            ["South Africa Standard Time"] = "Africa/Johannesburg",
            ["SAST"] = "Africa/Johannesburg",
            ["East Africa Time"] = "Africa/Nairobi",
            ["EAT"] = "Africa/Nairobi",
            ["West Africa Time"] = "Africa/Lagos",
            ["WAT"] = "Africa/Lagos",
            ["GMT"] = "UTC",
            ["UTC"] = "UTC",
        };

        public TenantTimeZoneResolver(IDbContextFactory<ApplicationDbContext> factory)
        {
            _factory = factory;
        }

        public async Task<(TimeZoneInfo TimeZone, string TimeZoneId)> GetTenantTimeZoneAsync(int? tenantId)
        {
            using var context = _factory.CreateDbContext();
            context.IgnoreTenantFilter = true;

            var tzSetting = await context.SystemSettings
                .AsNoTracking()
                .Where(s => s.TenantId == tenantId && (s.Key == "Op.Timezone" || s.Key == "Org.Timezone"))
                .ToListAsync();

            var raw = tzSetting.FirstOrDefault(s => s.Key == "Op.Timezone")?.Value
                ?? tzSetting.FirstOrDefault(s => s.Key == "Org.Timezone")?.Value;

            if (string.IsNullOrWhiteSpace(raw))
                return (TimeZoneInfo.Utc, "UTC");

            var candidate = raw.Trim();
            if (CommonAliases.TryGetValue(candidate, out var mapped))
                candidate = mapped;

            if (TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out var tz))
                return (tz, candidate);

            // Windows fallback mapping for key African/common IANA zones
            var winFallback = candidate switch
            {
                "Africa/Lusaka" or "Africa/Johannesburg" => "South Africa Standard Time",
                "Africa/Nairobi" => "E. Africa Standard Time",
                "Africa/Lagos" => "W. Central Africa Standard Time",
                "Europe/London" => "GMT Standard Time",
                "America/New_York" => "Eastern Standard Time",
                _ => null
            };
            if (winFallback != null && TimeZoneInfo.TryFindSystemTimeZoneById(winFallback, out var wtz))
                return (wtz, candidate);

            return (TimeZoneInfo.Utc, "UTC");
        }

        public DateOnly ToLocalDate(DateTime utcDateTime, TimeZoneInfo timeZone)
        {
            var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
            var local = TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
            return DateOnly.FromDateTime(local);
        }
    }
}
