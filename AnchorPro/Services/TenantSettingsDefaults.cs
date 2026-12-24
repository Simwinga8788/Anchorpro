using System.Globalization;
using System.Text.RegularExpressions;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public record SettingDefinition(string Key, string DefaultValue, string Group, string Description, bool IsSecret = false);

    /// <summary>
    /// Authoritative registry of configurable organisation business settings, provisioning defaults,
    /// secret classification, and backend validation rules.
    /// Technical constants (e.g. EF query limits, HTTP headers, password hash params) do NOT belong here.
    /// </summary>
    public static class TenantSettingsDefaults
    {
        public const string RedactedSentinel = "__REDACTED__";

        public static readonly IReadOnlyList<SettingDefinition> OrganisationDefaults = new List<SettingDefinition>
        {
            // Organisation & Branding
            new("Org.Currency",                  "ZMW",           "Org",                 "Base currency code used across quotations, invoices, job costing, and exports"),
            new("Org.JobNumberPrefix",           "",              "Numbering",           "Optional prefix prepended to auto-generated Job Card numbers (e.g. WO-)"),
            new("Org.JobNumberStartingSequence", "1000",          "Numbering",           "Minimum starting sequence for auto-generated Job Card numbers"),
            new("Org.InvoiceNumberPrefix",       "INV",           "Numbering",           "Prefix used for generated invoice numbers"),
            new("Org.QuotationNumberPrefix",     "QTN",           "Numbering",           "Prefix used for generated quotation numbers"),

            // Financial & Commercial
            new("Fin.DefaultTaxRate",            "16.0",          "Financial & Markups", "Default VAT / tax percentage applied to new quotations and invoices"),
            new("Fin.DefaultPaymentTermsDays",   "30",            "Financial & Markups", "Default due-date window in days for customer invoices and vendor bills"),
            new("Fin.PaymentTermsLabel",         "Net 30",        "Financial & Markups", "Human-readable payment terms printed on invoices and quotations"),
            new("Fin.BankTransferInstructions",  "",              "Financial & Markups", "Optional bank transfer / remittance instructions printed on customer invoices"),
            new("Fin.DefaultQuoteValidityDays",  "30",            "Financial & Markups", "Default validity window in days for newly created quotations"),
            new("Fin.AutoInvoiceOnQuoteAccept",  "false",         "Financial & Markups", "Automatically generate a full invoice immediately upon quotation acceptance (legacy workflow)"),
            new("Fin.DefaultLaborBillingRate",   "400.0",         "Financial & Markups", "Default hourly workshop labour billing rate"),
            new("Fin.DefaultPartsMarkupPercent", "20.0",          "Financial & Markups", "Default parts markup percentage for quotations and unquoted job completions"),
            new("Fin.DefaultLaborMarkupPercent", "10.0",          "Financial & Markups", "Default labour markup percentage for quotations"),
            new("Fin.DefaultEquipmentBurdenRate","150.0",         "Financial & Markups", "Default hourly equipment downtime/burden rate applied to imported assets"),

            // Maintenance & Operations
            new("Maint.DefaultWarningHours",     "50",            "Operational",         "Default operating-hour advance warning threshold for new PM plans"),
            new("Maint.DefaultWarningDays",      "7",             "Operational",         "Default calendar-day advance warning threshold for new PM plans"),
            new("Op.DefaultPmJobTypeId",         "",              "Operational",         "Deterministic default Job Type ID for auto-generated Preventive Maintenance Job Cards"),
            new("Op.DefaultSlaHours",            "24",            "Operational",         "Default turnaround SLA in hours for standard jobs"),
            new("Op.CriticalSlaHours",           "4",             "Operational",         "Turnaround SLA in hours for critical priority jobs"),
            new("Op.OverdueWarningHours",        "8",             "Operational",         "Advance warning hours before a job breaches SLA"),
            new("Op.LowStockThreshold",          "10",            "Operational",         "Low inventory warning threshold"),
            new("Op.MaxJobsPerTechnician",       "5",             "Operational",         "Soft maximum concurrent jobs per technician"),
            new("Op.Timezone",                   "Africa/Lusaka", "Operational",         "Organisation IANA timezone for schedules and calendar PM due dates"),
            new("Op.DateFormat",                 "DD/MM/YYYY",    "Operational",         "Preferred display date format"),
            new("Op.WorkingDaysStart",           "07:00",         "Operational",         "Workshop standard shift start time"),
            new("Op.WorkingDaysEnd",             "17:00",         "Operational",         "Workshop standard shift end time"),
            new("Op.AutoAssignEnabled",          "false",         "Operational",         "Auto-assign new job cards to least-loaded technician"),
            new("Op.RequireSafetyPermit",        "true",          "Operational",         "Require active safety permit before work starts on hazardous jobs"),
            new("Op.AllowTechnicianCloseJob",    "false",         "Operational",         "Allow technicians to directly mark job cards completed"),
            new("Op.MinGrossMarginWarningPercent","15",           "Operational",         "Advisory warning threshold (%) for low gross margin on completed jobs"),
            new("Op.CostOverrunWarningPercent",  "90",            "Operational",         "Advisory warning threshold (% of accepted quote subtotal) for job cost overruns"),
            new("Op.TechOverloadWarningPercent", "85",            "Operational",         "Advisory warning threshold (%) for high technician scheduled capacity"),

            // Notifications
            new("Notify.EmailRecipients",        "",              "Notifications",       "Comma-separated email addresses receiving operational digests and alerts"),
            new("Notify.JobCreated",             "true",          "Notifications",       "Notify when a new job card is created"),
            new("Notify.JobCompleted",           "true",          "Notifications",       "Notify supervisors when a job card is completed"),
            new("Notify.JobOverdue",             "true",          "Notifications",       "Notify when a job card breaches its SLA deadline"),
            new("Notify.LowStock",               "false",         "Notifications",       "Notify when inventory drops below low-stock threshold"),
            new("Notify.TechnicianAssigned",     "true",          "Notifications",       "Notify technician when assigned to a job card"),
            new("Notify.WeeklySummary",          "true",          "Notifications",       "Send weekly workshop executive digest"),
            new("Notify.CriticalAsset",          "true",          "Notifications",       "Alert immediately when a critical equipment fault occurs"),
        };

        public static readonly IReadOnlyDictionary<string, SettingDefinition> DefinitionsByKey =
            OrganisationDefaults.ToDictionary(d => d.Key, StringComparer.OrdinalIgnoreCase);

        public static bool IsSecretKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            var k = key.Trim();
            return k.Contains("Pass", StringComparison.OrdinalIgnoreCase)
                || k.Contains("Secret", StringComparison.OrdinalIgnoreCase)
                || k.Contains("ApiKey", StringComparison.OrdinalIgnoreCase)
                || k.Contains("PrivateKey", StringComparison.OrdinalIgnoreCase)
                || k.Contains("Token", StringComparison.OrdinalIgnoreCase);
        }

        public static string GetDefault(string key, string explicitFallback = "")
            => DefinitionsByKey.TryGetValue(key, out var def) ? def.DefaultValue : explicitFallback;

        public static decimal GetDecimal(IReadOnlyDictionary<string, string> settings, string key)
        {
            if (settings.TryGetValue(key, out var raw) &&
                decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }
            var def = GetDefault(key, "0");
            return decimal.TryParse(def, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
        }

        public static int GetInt(IReadOnlyDictionary<string, string> settings, string key)
        {
            if (settings.TryGetValue(key, out var raw) && int.TryParse(raw, out var parsed))
                return parsed;
            var def = GetDefault(key, "0");
            return int.TryParse(def, out var d) ? d : 0;
        }

        public static bool GetBool(IReadOnlyDictionary<string, string> settings, string key)
        {
            if (settings.TryGetValue(key, out var raw) && bool.TryParse(raw, out var parsed))
                return parsed;
            var def = GetDefault(key, "false");
            return bool.TryParse(def, out var d) && d;
        }

        public static void ValidateSetting(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Setting key is required.");

            var trimmed = value?.Trim() ?? string.Empty;

            switch (key)
            {
                case "Org.Currency":
                case "Platform.Currency":
                    if (!Regex.IsMatch(trimmed, "^[A-Z]{3}$"))
                        throw new ArgumentException("Currency must be a valid 3-letter ISO code (e.g. ZMW, USD, ZAR, GBP, EUR).");
                    break;

                case "Org.JobNumberPrefix":
                case "Org.InvoiceNumberPrefix":
                case "Org.QuotationNumberPrefix":
                    if (trimmed.Length > 12)
                        throw new ArgumentException($"{key} cannot exceed 12 characters.");
                    break;

                case "Org.JobNumberStartingSequence":
                    if (!int.TryParse(trimmed, out var startSeq) || startSeq < 1 || startSeq > 9_000_000)
                        throw new ArgumentException("Job number starting sequence must be an integer between 1 and 9,000,000.");
                    break;

                case "Fin.DefaultTaxRate":
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var tax) || tax < 0m || tax > 100m)
                        throw new ArgumentException("Tax / VAT rate must be a percentage between 0 and 100.");
                    break;

                case "Fin.DefaultPaymentTermsDays":
                case "Fin.DefaultQuoteValidityDays":
                case "Platform.TrialDays":
                    if (!int.TryParse(trimmed, out var days) || days < 1 || days > 365)
                        throw new ArgumentException($"{key} must be a whole number of days between 1 and 365.");
                    break;

                case "Fin.DefaultLaborBillingRate":
                case "Fin.DefaultEquipmentBurdenRate":
                case "Fin.DefaultPartsMarkupPercent":
                case "Fin.DefaultLaborMarkupPercent":
                case "Maint.DefaultWarningHours":
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var dec) || dec < 0m || dec > 1_000_000m)
                        throw new ArgumentException($"{key} must be a non-negative number.");
                    break;

                case "Maint.DefaultWarningDays":
                case "Op.LowStockThreshold":
                case "Op.OverdueWarningHours":
                    if (!int.TryParse(trimmed, out var nonNeg) || nonNeg < 0 || nonNeg > 3650)
                        throw new ArgumentException($"{key} must be a non-negative whole number.");
                    break;

                case "Op.DefaultSlaHours":
                case "Op.CriticalSlaHours":
                case "Op.MaxJobsPerTechnician":
                    if (!int.TryParse(trimmed, out var posInt) || posInt < 1 || posInt > 3650)
                        throw new ArgumentException($"{key} must be a whole number greater than 0.");
                    break;

                case "Op.MinGrossMarginWarningPercent":
                case "Op.TechOverloadWarningPercent":
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var pct) || pct < 0m || pct > 200m)
                        throw new ArgumentException($"{key} must be a percentage between 0 and 200.");
                    break;

                case "Op.CostOverrunWarningPercent":
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var overrun) || overrun < 10m || overrun > 500m)
                        throw new ArgumentException("Cost overrun warning percentage must be between 10% and 500%.");
                    break;

                case "Smtp_Port":
                case "Email.SmtpPort":
                    if (!string.IsNullOrEmpty(trimmed) && (!int.TryParse(trimmed, out var port) || port < 1 || port > 65535))
                        throw new ArgumentException("SMTP port must be between 1 and 65535.");
                    break;
            }
        }

        /// <summary>
        /// Idempotently seeds documented organisation setting defaults during tenant provisioning.
        /// </summary>
        public static async Task SeedTenantDefaultsAsync(
            ApplicationDbContext db,
            int tenantId,
            string? organisationName,
            string? timezone,
            string userId)
        {
            var existingKeys = await db.SystemSettings
                .IgnoreQueryFilters()
                .Where(s => s.TenantId == tenantId)
                .Select(s => s.Key)
                .ToListAsync();

            var existingSet = new HashSet<string>(existingKeys, StringComparer.OrdinalIgnoreCase);
            var now = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(organisationName) && !existingSet.Contains("Org.Name"))
            {
                db.SystemSettings.Add(new SystemSetting
                {
                    TenantId = tenantId,
                    Key = "Org.Name",
                    Value = organisationName.Trim(),
                    Group = "Org",
                    Description = "Organisation display name"
                });
            }

            foreach (var def in OrganisationDefaults)
            {
                if (existingSet.Contains(def.Key)) continue;
                var val = def.Key == "Op.Timezone" && !string.IsNullOrWhiteSpace(timezone)
                    ? timezone.Trim()
                    : def.DefaultValue;

                db.SystemSettings.Add(new SystemSetting
                {
                    TenantId = tenantId,
                    Key = def.Key,
                    Value = val,
                    Group = def.Group,
                    Description = def.Description
                });
            }
        }
    }
}
