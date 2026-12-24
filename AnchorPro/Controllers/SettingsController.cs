using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Controllers
{
    /// <summary>
    /// Tenant and global system settings management.
    /// Secrets (SMTP passwords, webhook secrets, tokens) are NEVER exposed in GET responses.
    /// All mutations are validated and recorded in SystemAuditLogs.
    /// </summary>
    [Route("api/settings")]
    [ApiController]
    [Authorize]
    public class SettingsController : ControllerBase
    {
        private readonly ISettingsService _settingsService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public SettingsController(
            ISettingsService settingsService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _settingsService = settingsService;
            _context = context;
            _userManager = userManager;
        }

        private string CurrentUserId()
            => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "API_User";

        // ── TENANT SETTINGS ───────────────────────────────────────────────────

        /// <summary>
        /// GET /api/settings — All settings for the current tenant (secrets strictly masked).
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<List<SettingItemDto>>> GetAll()
            => Ok(await _settingsService.GetSafeTenantSettingsAsync());

        /// <summary>
        /// GET /api/settings/org-profile — Current organisation profile (branding, logo, contact)
        /// combined with effective non-secret business defaults for any authenticated tenant user.
        /// </summary>
        [HttpGet("org-profile")]
        public async Task<ActionResult> GetOrgProfile()
        {
            var user = await _userManager.GetUserAsync(User);
            Tenant? tenant = null;
            if (user?.TenantId != null)
            {
                _context.IgnoreTenantFilter = true;
                tenant = await _context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == user.TenantId.Value);
            }

            var effective = await _settingsService.GetEffectiveTenantSettingsAsync(user?.TenantId);
            var safeMap = effective
                .Where(kv => !TenantSettingsDefaults.IsSecretKey(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);

            return Ok(new
            {
                tenantId = tenant?.Id ?? user?.TenantId,
                name = !string.IsNullOrWhiteSpace(tenant?.Name)
                    ? tenant.Name
                    : (safeMap.TryGetValue("Org.Name", out var n) && !string.IsNullOrWhiteSpace(n) ? n : "Anchor Pro"),
                logoUrl = tenant?.LogoUrl ?? string.Empty,
                address = tenant?.Address ?? string.Empty,
                contactEmail = tenant?.ContactEmail ?? string.Empty,
                contactPhone = tenant?.ContactPhone ?? string.Empty,
                currency = safeMap.GetValueOrDefault("Org.Currency", "ZMW"),
                defaultTaxRate = TenantSettingsDefaults.GetDecimal(safeMap, "Fin.DefaultTaxRate"),
                defaultPaymentTermsDays = TenantSettingsDefaults.GetInt(safeMap, "Fin.DefaultPaymentTermsDays"),
                paymentTermsLabel = safeMap.GetValueOrDefault("Fin.PaymentTermsLabel", "Net 30"),
                bankTransferInstructions = safeMap.GetValueOrDefault("Fin.BankTransferInstructions", ""),
                defaultQuoteValidityDays = TenantSettingsDefaults.GetInt(safeMap, "Fin.DefaultQuoteValidityDays"),
                defaultLaborBillingRate = TenantSettingsDefaults.GetDecimal(safeMap, "Fin.DefaultLaborBillingRate"),
                defaultPartsMarkupPercent = TenantSettingsDefaults.GetDecimal(safeMap, "Fin.DefaultPartsMarkupPercent"),
                defaultLaborMarkupPercent = TenantSettingsDefaults.GetDecimal(safeMap, "Fin.DefaultLaborMarkupPercent"),
                defaultEquipmentBurdenRate = TenantSettingsDefaults.GetDecimal(safeMap, "Fin.DefaultEquipmentBurdenRate"),
                autoInvoiceOnQuoteAccept = TenantSettingsDefaults.GetBool(safeMap, "Fin.AutoInvoiceOnQuoteAccept"),
                timezone = safeMap.GetValueOrDefault("Op.Timezone", "Africa/Lusaka"),
                dateFormat = safeMap.GetValueOrDefault("Op.DateFormat", "DD/MM/YYYY"),
            });
        }

        /// <summary>
        /// GET /api/settings/{key} — Get a single setting by key (secrets strictly masked).
        /// </summary>
        [HttpGet("{key}")]
        public async Task<ActionResult> GetByKey(string key)
        {
            var raw = await _settingsService.GetSettingAsync(key);
            var isSecret = TenantSettingsDefaults.IsSecretKey(key);
            return Ok(new
            {
                key,
                value = isSecret ? string.Empty : raw,
                isSecret,
                hasValue = !string.IsNullOrEmpty(raw)
            });
        }

        /// <summary>
        /// PUT /api/settings/{key} — Validate, persist, and audit a tenant-level setting.
        /// </summary>
        [HttpPut("{key}")]
        [Authorize(Roles = "Admin,PlatformOwner")]
        public async Task<ActionResult> Upsert(string key, [FromBody] UpsertSettingRequest req)
        {
            try
            {
                await _settingsService.SetSettingAsync(key, req.Value, req.Description, req.Group, CurrentUserId());
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// PUT /api/settings/my-tenant — Update current tenant's profile (Logo, Name, Address, Contact)
        /// and keep Org.Name setting synchronized.
        /// </summary>
        [HttpPut("my-tenant")]
        [Authorize(Roles = "Admin")]
        public async Task<ActionResult> UpdateMyTenant([FromBody] UpdateMyTenantRequest req)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || !user.TenantId.HasValue) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Name))
                return BadRequest(new { message = "Organisation name is required." });

            _context.IgnoreTenantFilter = true;
            var tenant = await _context.Tenants.FindAsync(user.TenantId.Value);
            if (tenant == null) return NotFound();

            var prevName = tenant.Name;
            tenant.Name = req.Name.Trim();
            tenant.LogoUrl = req.LogoUrl;
            tenant.Address = req.Address;
            tenant.ContactEmail = req.ContactEmail;
            tenant.ContactPhone = req.ContactPhone;
            tenant.UpdatedAt = DateTime.UtcNow;
            tenant.UpdatedBy = user.Id;

            _context.SystemAuditLogs.Add(new SystemAuditLog
            {
                TenantId = tenant.Id,
                Action = "OrganisationProfileUpdated",
                Module = "Org",
                ChangedBy = user.Id,
                OldValue = prevName,
                NewValue = tenant.Name,
                Timestamp = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.Id
            });

            await _context.SaveChangesAsync();
            await _settingsService.SetSettingAsync("Org.Name", tenant.Name, "Organisation display name", "Org", user.Id);
            return Ok(tenant);
        }

        // ── GLOBAL / PLATFORM SETTINGS ────────────────────────────────────────

        /// <summary>
        /// GET /api/settings/global — All platform-level settings (PlatformOwner only, secrets masked).
        /// </summary>
        [HttpGet("global")]
        [Authorize(Policy = "PlatformOwner")]
        public async Task<ActionResult<List<SettingItemDto>>> GetGlobal()
            => Ok(await _settingsService.GetSafeGlobalSettingsAsync());

        /// <summary>
        /// GET /api/settings/global/{key} — PlatformOwner only, secrets masked.
        /// </summary>
        [HttpGet("global/{key}")]
        [Authorize(Policy = "PlatformOwner")]
        public async Task<ActionResult> GetGlobalByKey(string key)
        {
            var raw = await _settingsService.GetGlobalSettingAsync(key);
            var isSecret = TenantSettingsDefaults.IsSecretKey(key);
            return Ok(new
            {
                key,
                value = isSecret ? string.Empty : raw,
                isSecret,
                hasValue = !string.IsNullOrEmpty(raw)
            });
        }

        /// <summary>
        /// PUT /api/settings/global/{key} — Validate, persist, and audit a platform-level setting.
        /// </summary>
        [HttpPut("global/{key}")]
        [Authorize(Policy = "PlatformOwner")]
        public async Task<ActionResult> UpsertGlobal(string key, [FromBody] UpsertSettingRequest req)
        {
            try
            {
                await _settingsService.SetGlobalSettingAsync(key, req.Value, req.Description, req.Group, CurrentUserId());
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }

    // ── Request DTOs ──────────────────────────────────────────────────────────

    public class UpsertSettingRequest
    {
        public string Value { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Group { get; set; } = "General";
    }

    public class UpdateMyTenantRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string? Address { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }
    }
}
