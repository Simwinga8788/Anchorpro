using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services;

public class SubscriptionService : ISubscriptionService
{
    private readonly ApplicationDbContext _context;
    private readonly ICurrentTenantService _tenantService;

    public SubscriptionService(ApplicationDbContext context, ICurrentTenantService tenantService)
    {
        _context = context;
        _tenantService = tenantService;
    }

    private int? ResolveTenantId(int? tenantId) => tenantId ?? _tenantService.TenantId;

    public async Task<TenantSubscription?> GetCurrentSubscriptionAsync(int? tenantId = null)
    {
        var effectiveTenantId = ResolveTenantId(tenantId);
        if (!effectiveTenantId.HasValue) return null;

        return await _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.SubscriptionPlan)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(s => s.TenantId == effectiveTenantId.Value);
    }

    public async Task<SubscriptionPlan?> GetCurrentPlanAsync(int? tenantId = null)
    {
        var subscription = await GetCurrentSubscriptionAsync(tenantId);
        return subscription?.SubscriptionPlan;
    }

    public async Task<List<SubscriptionPlan>> GetAllPlansAsync()
    {
        return await _context.SubscriptionPlans
            .Where(p => p.IsActive)
            .OrderBy(p => p.MonthlyPrice)
            .ToListAsync();
    }

    public async Task<bool> UpgradeSubscriptionAsync(int tenantId, int newPlanId, string userId)
    {
        var newPlan = await _context.SubscriptionPlans.FindAsync(newPlanId);
        if (newPlan == null) return false;

        var subscription = await _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.SubscriptionPlan)
            .FirstOrDefaultAsync(s => s.TenantId == tenantId);

        var oldPlanName = subscription?.SubscriptionPlan?.Name ?? "None";

        if (subscription == null)
        {
            subscription = new TenantSubscription
            {
                TenantId = tenantId,
                SubscriptionPlanId = newPlanId,
                Status = "Active",
                IsTrial = false,
                AutoRenew = true,
                GracePeriodDays = 7,
                StartDate = DateTime.UtcNow,
                NextBillingDate = DateTime.UtcNow.AddMonths(1),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            _context.TenantSubscriptions.Add(subscription);
        }
        else
        {
            subscription.SubscriptionPlanId = newPlanId;
            subscription.Status = "Active";
            subscription.IsTrial = false;
            subscription.TrialEndDate = null;
            subscription.NextBillingDate = DateTime.UtcNow.AddMonths(1);
            subscription.UpdatedAt = DateTime.UtcNow;
            subscription.UpdatedBy = userId;
        }

        var auditLog = new SystemAuditLog
        {
            TenantId = tenantId,
            Action = "Subscription Upgrade",
            Module = "Billing",
            ChangedBy = userId,
            OldValue = oldPlanName,
            NewValue = newPlan.Name,
            Timestamp = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        _context.SystemAuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> IsFeatureEnabledAsync(string featureName, int? tenantId = null)
    {
        var effectiveTenantId = ResolveTenantId(tenantId);
        if (!effectiveTenantId.HasValue) return true; // Platform Owner

        var plan = await GetCurrentPlanAsync(effectiveTenantId);
        if (plan == null) return false;

        return featureName.ToLower() switch
        {
            "exports" => plan.AllowExports,
            "predictive" => plan.AllowPredictiveEngine,
            "mobile" => plan.AllowMobileAccess,
            _ => false
        };
    }

    public async Task<bool> CheckLimitAsync(string limitType, int currentCount, int? tenantId = null)
    {
        var effectiveTenantId = ResolveTenantId(tenantId);
        if (!effectiveTenantId.HasValue) return true; // Platform Owner

        var plan = await GetCurrentPlanAsync(effectiveTenantId);
        if (plan == null) return false;

        var limit = limitType.ToLower() switch
        {
            "technicians" => plan.MaxTechnicians,
            "equipment" => plan.MaxEquipment,
            "jobs" => plan.MaxActiveJobs,
            _ => int.MaxValue
        };

        return limit <= 0 || currentCount < limit;
    }

    public async Task<bool> IsTrialExpiredAsync(int? tenantId = null)
    {
        var subscription = await GetCurrentSubscriptionAsync(tenantId);
        if (subscription == null || !subscription.IsTrial) return false;

        return subscription.TrialEndDate.HasValue &&
               subscription.TrialEndDate.Value < DateTime.UtcNow;
    }

    public async Task<int> GetDaysRemainingAsync(int? tenantId = null)
    {
        var subscription = await GetCurrentSubscriptionAsync(tenantId);
        if (subscription == null) return 0;

        if (subscription.IsTrial && subscription.TrialEndDate.HasValue)
        {
            var remaining = (subscription.TrialEndDate.Value - DateTime.UtcNow).Days;
            return Math.Max(0, remaining);
        }

        if (subscription.NextBillingDate.HasValue)
        {
            var remaining = (subscription.NextBillingDate.Value - DateTime.UtcNow).Days;
            return Math.Max(0, remaining);
        }

        return 0;
    }

    public async Task<bool> UpdatePlanPriceAsync(int planId, decimal monthlyPrice)
    {
        var plan = await _context.SubscriptionPlans.FindAsync(planId);
        if (plan == null) return false;

        var oldPrice = plan.MonthlyPrice;
        plan.MonthlyPrice = monthlyPrice;
        plan.UpdatedAt = DateTime.UtcNow;

        var auditLog = new SystemAuditLog
        {
            Action = "Update Plan Price",
            Module = "Billing",
            ChangedBy = "PlatformOwner",
            OldValue = $"{oldPrice:N2}",
            NewValue = $"{monthlyPrice:N2}",
            Timestamp = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "PlatformOwner"
        };

        _context.SystemAuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        return true;
    }
}
