using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnchorPro.Data;
using AnchorPro.Data.Entities;

namespace AnchorPro.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _db;

        public AuthController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager, ApplicationDbContext db)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
        }

        /// <summary>
        /// Returns the currently authenticated user's profile and roles.
        /// Used by the React frontend to determine what to show.
        /// </summary>
        [HttpGet("me")]
        [Authorize]
        public async Task<ActionResult<UserProfileDto>> GetMe()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var roles = await _userManager.GetRolesAsync(user);
            var isPlatformOwner = !user.TenantId.HasValue && roles.Contains("Admin");

            var allowedRoutes = await GetUserAllowedRoutesAsync(user.TenantId, roles.ToList());

            return Ok(new UserProfileDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Roles = roles.ToList(),
                TenantId = user.TenantId,
                IsPlatformOwner = isPlatformOwner,
                AllowedRoutes = allowedRoutes
            });
        }

        /// <summary>
        /// Login endpoint for the React frontend (cookie-based, same as Blazor).
        /// </summary>
        [HttpPost("login")]
        public async Task<ActionResult> Login([FromBody] LoginRequest request)
        {
            ApplicationUser? user = null;
            var identifier = request.ManNumber?.Trim() ?? string.Empty;

            if (identifier.Contains('@'))
            {
                user = await _userManager.FindByEmailAsync(identifier);
                if (user == null)
                    user = await _db.Users.FirstOrDefaultAsync(u => u.EmployeeNumber == identifier);
            }
            else
            {
                user = await _db.Users.FirstOrDefaultAsync(u => u.EmployeeNumber == identifier);
                if (user == null)
                    user = await _userManager.FindByEmailAsync(identifier);
            }

            if (user == null) return Unauthorized(new { message = "Invalid credentials" });

            var result = await _signInManager.PasswordSignInAsync(user, request.Password, true, lockoutOnFailure: true);
            if (!result.Succeeded)
                return Unauthorized(new { message = result.IsLockedOut ? "Account locked" : "Invalid credentials" });

            var roles = await _userManager.GetRolesAsync(user);
            var isPlatformOwner = !user.TenantId.HasValue && roles.Contains("Admin");

            var allowedRoutes = await GetUserAllowedRoutesAsync(user.TenantId, roles.ToList());

            return Ok(new UserProfileDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Roles = roles.ToList(),
                TenantId = user.TenantId,
                IsPlatformOwner = isPlatformOwner,
                AllowedRoutes = allowedRoutes
            });
        }

        private async Task<List<string>> GetUserAllowedRoutesAsync(int? tenantId, List<string> roles)
        {
            var allowedRoutes = new HashSet<string>();

            if (tenantId == null) return allowedRoutes.ToList();

            foreach (var role in roles)
            {
                var perm = await _db.TenantRolePermissions
                    .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.RoleName == role);

                if (perm != null)
                {
                    var routes = System.Text.Json.JsonSerializer.Deserialize<List<string>>(perm.AllowedRoutesJson) ?? new List<string>();
                    foreach (var r in routes) allowedRoutes.Add(r);
                }
                else
                {
                    // Fallback defaults
                    var defaultRoutes = role switch
                    {
                        "Admin" => new List<string> {
                            "/dashboard", "/dashboard/performance", "/dashboard/intelligence", "/dashboard/finance", "/dashboard/projects", "/dashboard/jobs",
                            "/dashboard/planning", "/dashboard/time-tracking", "/dashboard/assets", "/dashboard/inventory",
                            "/dashboard/procurement", "/dashboard/team", "/dashboard/hr", "/dashboard/reports",
                            "/dashboard/safety", "/dashboard/contracts", "/dashboard/roles", "/dashboard/settings",
                            "/dashboard/customers", "/dashboard/tools", "/dashboard/my-tools", "/dashboard/downtime",
                            "/dashboard/invoices", "/dashboard/my-jobs",
                            "/dashboard/projects:create_edit", "/dashboard/projects:baseline_approve",
                            "/dashboard/projects:approve_change_request", "/dashboard/projects:hold_resume",
                            "/dashboard/projects:view_financials", "/dashboard/projects:closeout",
                            "/dashboard/hr:view_contracts", "/dashboard/hr:view_payroll", "/dashboard/hr:view_user_management",
                            "/dashboard/hr:view_department_assets", "/dashboard/hr:view_department_procurement", "/dashboard/hr:view_department_financials",
                            "/dashboard/jobs:create", "/dashboard/jobs:edit", "/dashboard/jobs:assign_technicians",
                            "/dashboard/jobs:log_hours", "/dashboard/jobs:log_parts", "/dashboard/jobs:upload_photos",
                            "/dashboard/jobs:close_job", "/dashboard/jobs:delete",
                            "/dashboard/procurement:create_requisitions", "/dashboard/procurement:approve_reject",
                            "/dashboard/procurement:create_orders", "/dashboard/procurement:receive_goods",
                            "/dashboard/finance:record_expense", "/dashboard/finance:record_payment"
                        },
                        "HR" => new List<string> { "/dashboard", "/dashboard/performance", "/dashboard/intelligence", "/dashboard/finance", "/dashboard/projects", "/dashboard/jobs", "/dashboard/planning", "/dashboard/time-tracking", "/dashboard/assets", "/dashboard/inventory", "/dashboard/procurement", "/dashboard/team", "/dashboard/hr", "/dashboard/reports", "/dashboard/safety", "/dashboard/contracts", "/dashboard/customers", "/dashboard/my-tools", "/dashboard/downtime", "/dashboard/invoices", "/dashboard/my-jobs" },
                        "Planner" => new List<string> { "/dashboard", "/dashboard/performance", "/dashboard/projects", "/dashboard/projects:create_edit", "/dashboard/jobs", "/dashboard/planning", "/dashboard/time-tracking", "/dashboard/assets", "/dashboard/inventory", "/dashboard/procurement", "/dashboard/reports", "/dashboard/safety", "/dashboard/roles", "/dashboard/customers", "/dashboard/tools", "/dashboard/my-tools", "/dashboard/downtime", "/dashboard/my-jobs" },
                        "Supervisor" => new List<string> { "/dashboard", "/dashboard/performance", "/dashboard/projects", "/dashboard/projects:create_edit", "/dashboard/projects:hold_resume", "/dashboard/projects:view_financials", "/dashboard/projects:closeout", "/dashboard/jobs", "/dashboard/planning", "/dashboard/time-tracking", "/dashboard/assets", "/dashboard/inventory", "/dashboard/procurement", "/dashboard/reports", "/dashboard/safety", "/dashboard/roles", "/dashboard/customers", "/dashboard/tools", "/dashboard/my-tools", "/dashboard/downtime", "/dashboard/my-jobs" },
                        "Technician" => new List<string> { "/dashboard/jobs", "/dashboard/procurement", "/dashboard/safety", "/dashboard/my-tools", "/dashboard/my-jobs" },
                        "Purchasing" => new List<string> { "/dashboard/procurement" },
                        "Storeman" => new List<string> { "/dashboard/inventory", "/dashboard/procurement", "/dashboard/my-tools" },
                        "Finance" => new List<string> { "/dashboard", "/dashboard/finance", "/dashboard/projects", "/dashboard/projects:baseline_approve", "/dashboard/projects:approve_change_request", "/dashboard/projects:view_financials", "/dashboard/procurement", "/dashboard/invoices", "/dashboard/contracts", "/dashboard/reports" },
                        _ => new List<string>()
                    };
                    foreach (var r in defaultRoutes) allowedRoutes.Add(r);
                }
            }

            return allowedRoutes.ToList();
        }

        /// <summary>
        /// Logout endpoint.
        /// </summary>
        [HttpPost("logout")]
        [Authorize]
        public async Task<ActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return Ok();
        }

        /// <summary>
        /// POST /api/auth/forgot-password
        /// Generates a password reset token and returns it in the response.
        /// In production wire this to send an email via IEmailService instead.
        /// Body: { "email": "user@example.com" }
        /// </summary>
        [HttpPost("forgot-password")]
        public async Task<ActionResult> ForgotPassword([FromBody] ForgotPasswordRequest req)
        {
            // Always return OK to avoid user enumeration attacks
            var user = await _userManager.FindByEmailAsync(req.Email);
            if (user == null) return Ok(new { message = "If that email exists, a reset link has been sent." });

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            // TODO: Replace with IEmailService.SendPasswordResetAsync(user.Email, token)
            // For now, return token directly (development only)
            return Ok(new
            {
                message = "Password reset token generated. Use POST /api/auth/reset-password with this token.",
                email = user.Email,
                resetToken = token   // REMOVE in production — send via email instead
            });
        }

        /// <summary>
        /// POST /api/auth/reset-password
        /// Resets a user's password using a token from forgot-password.
        /// Body: { "email": "user@example.com", "token": "...", "newPassword": "NewPass!123" }
        /// </summary>
        [HttpPost("reset-password")]
        public async Task<ActionResult> ResetPassword([FromBody] ResetPasswordRequest req)
        {
            var user = await _userManager.FindByEmailAsync(req.Email);
            if (user == null) return BadRequest(new { message = "Invalid request." });

            var result = await _userManager.ResetPasswordAsync(user, req.Token, req.NewPassword);
            if (!result.Succeeded)
                return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

            return Ok(new { message = "Password reset successfully. You may now log in." });
        }

        /// <summary>
        /// POST /api/auth/register
        /// Creates a new tenant + admin user. Used by the self-service registration page
        /// and by platform owners creating new tenants.
        /// </summary>
        [HttpPost("register")]
        public async Task<ActionResult> Register([FromBody] RegisterRequest req)
        {
            // Check email not already taken
            if (await _userManager.FindByEmailAsync(req.Email) != null)
                return Conflict(new { message = "An account with that email already exists." });

            // Create tenant
            _db.IgnoreTenantFilter = true;
            var tenant = new Tenant
            {
                Name         = req.CompanyName,
                ContactEmail = req.Email,
                IsActive     = true,
            };
            _db.Set<Tenant>().Add(tenant);
            await _db.SaveChangesAsync();

            // Create admin user linked to the tenant
            var user = new ApplicationUser
            {
                UserName          = req.Email,
                Email             = req.Email,
                FirstName         = req.FirstName,
                LastName          = req.LastName,
                TenantId          = tenant.Id,
                EmailConfirmed    = true, // skip email confirmation for self-service
            };

            var createResult = await _userManager.CreateAsync(user, req.Password);
            if (!createResult.Succeeded)
            {
                _db.Set<Tenant>().Remove(tenant);
                await _db.SaveChangesAsync();
                return BadRequest(new { errors = createResult.Errors.Select(e => e.Description) });
            }

            await _userManager.AddToRoleAsync(user, "Admin");

            // Update tenant owner
            tenant.OwnerId = user.Id;

            // Provision Trial Subscription using platform-configured trial period (Platform.TrialDays)
            var trialSetting = await _db.SystemSettings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TenantId == null && s.Key == "Platform.TrialDays");
            int trialDays = int.TryParse(trialSetting?.Value, out var parsedTrial) && parsedTrial > 0 ? parsedTrial : 14;

            var plan = req.PlanId.HasValue
                ? await _db.SubscriptionPlans.FindAsync(req.PlanId.Value)
                : await _db.SubscriptionPlans.Where(p => p.IsActive).OrderByDescending(p => p.MaxEquipment).FirstOrDefaultAsync();

            if (plan != null)
            {
                _db.TenantSubscriptions.Add(new TenantSubscription
                {
                    TenantId = tenant.Id,
                    SubscriptionPlanId = plan.Id,
                    Status = "Trial",
                    IsTrial = true,
                    AutoRenew = false,
                    GracePeriodDays = 7,
                    StartDate = DateTime.UtcNow,
                    TrialEndDate = DateTime.UtcNow.AddDays(trialDays),
                    NextBillingDate = DateTime.UtcNow.AddDays(trialDays),
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.Id
                });
            }

            // Provision explicit documented organisation settings defaults in DB (no silent fallbacks)
            await AnchorPro.Services.TenantSettingsDefaults.SeedTenantDefaultsAsync(
                _db, tenant.Id, tenant.Name, req.Timezone, user.Id);

            // Seed starter JobTypes & DowntimeCategories for the new tenant
            _db.JobTypes.AddRange(
                new JobType { TenantId = tenant.Id, Name = "Preventive Maintenance", Description = "Scheduled servicing & inspection", Category = AnchorPro.Data.Enums.JobTypeCategory.PreventiveMaintenance, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id },
                new JobType { TenantId = tenant.Id, Name = "Breakdown Repair", Description = "Unplanned mechanical or electrical repair", Category = AnchorPro.Data.Enums.JobTypeCategory.BreakdownRepair, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id },
                new JobType { TenantId = tenant.Id, Name = "Component Overhaul", Description = "Major engine, transmission, or hydraulic rebuild", Category = AnchorPro.Data.Enums.JobTypeCategory.ComponentOverhaul, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id }
            );
            _db.DowntimeCategories.AddRange(
                new DowntimeCategory { TenantId = tenant.Id, Name = "Mechanical Breakdown", IsPaidTime = false, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id },
                new DowntimeCategory { TenantId = tenant.Id, Name = "Waiting for Parts", IsPaidTime = false, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id },
                new DowntimeCategory { TenantId = tenant.Id, Name = "Scheduled Service", IsPaidTime = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.Id }
            );

            await _db.SaveChangesAsync();

            return Ok(new { message = "Account created successfully.", tenantId = tenant.Id });
        }
    }

    public record LoginRequest(string ManNumber, string Password);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Email, string Token, string NewPassword);
    public record RegisterRequest(string CompanyName, string Email, string Password, string FirstName, string LastName, string? Industry = null, string? Size = null, string? Timezone = null, int? PlanId = null);

    public class UserProfileDto
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public List<string> Roles { get; set; } = [];
        public int? TenantId { get; set; }
        public bool IsPlatformOwner { get; set; }
        public List<string> AllowedRoutes { get; set; } = new List<string>();
    }
}
