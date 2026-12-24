using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class EquipmentService : IEquipmentService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ISubscriptionService _subscriptionService;

        public EquipmentService(
            IDbContextFactory<ApplicationDbContext> factory,
            ISubscriptionService subscriptionService)
        {
            _factory = factory;
            _subscriptionService = subscriptionService;
        }

        public async Task<List<Equipment>> GetAllEquipmentAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.Equipment
                .Include(e => e.Department)
                .Include(e => e.Customer)
                .OrderByDescending(e => e.CreatedAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Equipment?> GetEquipmentByIdAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            return await context.Equipment
                .Include(e => e.Department)
                .Include(e => e.Customer)
                .Include(e => e.JobCards)
                    .ThenInclude(j => j.JobType)
                .Include(e => e.JobCards)
                    .ThenInclude(j => j.AssignedTechnician)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        private static async Task ValidateEquipmentReferencesAsync(ApplicationDbContext context, Equipment equipment, int? tenantId, int? excludeId = null)
        {
            if (equipment.ScheduledHoursPerDay.HasValue && (equipment.ScheduledHoursPerDay.Value <= 0m || equipment.ScheduledHoursPerDay.Value > 24m))
                throw new ArgumentException("ScheduledHoursPerDay must be greater than 0 and at most 24.");

            if (equipment.YearOfManufacture.HasValue && (equipment.YearOfManufacture.Value < 1950 || equipment.YearOfManufacture.Value > 2100))
                throw new ArgumentException("YearOfManufacture must be between 1950 and 2100.");

            if (equipment.DepartmentId.HasValue)
            {
                var dept = await context.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == equipment.DepartmentId.Value);
                if (dept == null || (tenantId.HasValue && dept.TenantId != tenantId))
                    throw new ArgumentException("Selected department does not belong to this tenant.");
            }

            if (equipment.CustomerId.HasValue)
            {
                var cust = await context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == equipment.CustomerId.Value);
                if (cust == null || (tenantId.HasValue && cust.TenantId != tenantId))
                    throw new ArgumentException("Selected customer owner does not belong to this tenant.");
            }

            if (!string.IsNullOrWhiteSpace(equipment.FleetNumber))
            {
                equipment.FleetNumber = equipment.FleetNumber.Trim().ToUpperInvariant();
                var dupFleet = await context.Equipment.AsNoTracking()
                    .AnyAsync(e => e.TenantId == tenantId && e.FleetNumber == equipment.FleetNumber && (!excludeId.HasValue || e.Id != excludeId.Value));
                if (dupFleet)
                    throw new ConflictDomainException($"Fleet number '{equipment.FleetNumber}' is already assigned to another asset.");
            }
            else
            {
                equipment.FleetNumber = null;
            }
        }

        public async Task CreateEquipmentAsync(Equipment equipment, string userId)
        {
            using var context = _factory.CreateDbContext();

            // Resolve tenant from user first so limits are checked against the true tenant
            var user = await context.Users.FindAsync(userId);
            var tenantId = user?.TenantId ?? context.CurrentTenantId;

            // Check subscription limits scoped to this tenant (exclude decommissioned assets from active cap)
            var currentCount = tenantId.HasValue
                ? await context.Equipment.CountAsync(e => e.TenantId == tenantId && e.Status != EquipmentStatus.Decommissioned)
                : await context.Equipment.CountAsync(e => e.Status != EquipmentStatus.Decommissioned);
            var canAdd = await _subscriptionService.CheckLimitAsync("equipment", currentCount, tenantId);

            if (!canAdd)
            {
                var plan = await _subscriptionService.GetCurrentPlanAsync(tenantId);
                var maxMsg = plan != null ? $"{plan.MaxEquipment}" : "0 (no active subscription)";
                throw new InvalidOperationException(
                    $"Equipment limit reached. Your current plan allows {maxMsg} equipment. Upgrade your subscription to add more.");
            }

            await ValidateEquipmentReferencesAsync(context, equipment, tenantId);

            if (string.IsNullOrWhiteSpace(equipment.MeterUnit))
                equipment.MeterUnit = "Hours";
            if (equipment.CurrentOperatingHours < 0m) equipment.CurrentOperatingHours = 0m;
            if (equipment.CurrentOperatingHours > 0m && equipment.LatestRawMeterReading == 0m)
                equipment.LatestRawMeterReading = equipment.CurrentOperatingHours;

            // Set Audit Fields
            equipment.TenantId = tenantId;
            equipment.CreatedAt = DateTime.UtcNow;
            equipment.CreatedBy = userId;

            context.Equipment.Add(equipment);
            await context.SaveChangesAsync();

            // If created with an initial operating hour baseline, record an initial audited reading
            if (equipment.CurrentOperatingHours > 0m)
            {
                var recorderName = user != null ? $"{user.FirstName} {user.LastName}".Trim() : "System";
                if (string.IsNullOrWhiteSpace(recorderName)) recorderName = user?.Email ?? userId;
                var nowUtc = DateTime.UtcNow;
                equipment.LastMeterReadingDate = nowUtc;
                context.EquipmentMeterReadings.Add(new EquipmentMeterReading
                {
                    TenantId = tenantId,
                    EquipmentId = equipment.Id,
                    RawMeterReading = equipment.LatestRawMeterReading,
                    AppliedMeterOffsetHours = 0m,
                    CumulativeEquipmentHours = equipment.CurrentOperatingHours,
                    PreviousCumulativeHours = 0m,
                    DeltaHours = equipment.CurrentOperatingHours,
                    RecordedAt = nowUtc,
                    RecordedByUserId = userId,
                    RecordedByName = recorderName,
                    Source = MeterReadingSource.ManualEntry,
                    Notes = "Initial operating hours recorded at asset registration",
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                });
                await context.SaveChangesAsync();
            }
        }

        public async Task UpdateEquipmentAsync(Equipment equipment, string userId)
        {
            using var context = _factory.CreateDbContext();

            var existing = await context.Equipment.FindAsync(equipment.Id);
            if (existing == null) return;

            var tenantId = existing.TenantId ?? context.CurrentTenantId;
            await ValidateEquipmentReferencesAsync(context, equipment, tenantId, excludeId: existing.Id);

            existing.Name = equipment.Name;
            existing.FleetNumber = equipment.FleetNumber;
            existing.Category = equipment.Category;
            existing.SerialNumber = equipment.SerialNumber;
            existing.ModelNumber = equipment.ModelNumber;
            existing.Manufacturer = equipment.Manufacturer;
            existing.RegistrationNumber = equipment.RegistrationNumber;
            existing.YearOfManufacture = equipment.YearOfManufacture;
            existing.Location = equipment.Location;
            existing.DepartmentId = equipment.DepartmentId;
            existing.CustomerId = equipment.CustomerId;
            if (equipment.Status != EquipmentStatus.Decommissioned && existing.Status != EquipmentStatus.Decommissioned)
            {
                existing.Status = equipment.Status;
            }
            if (equipment.HourlyRate >= 0m) existing.HourlyRate = equipment.HourlyRate;
            if (!string.IsNullOrWhiteSpace(equipment.MeterUnit)) existing.MeterUnit = equipment.MeterUnit.Trim();
            existing.ScheduledHoursPerDay = equipment.ScheduledHoursPerDay;
            existing.Notes = equipment.Notes;

            // Operating hours are NOT silently overwritten via PUT — they are managed via audited meter readings.
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = userId;

            await context.SaveChangesAsync();
        }

        public async Task DeleteEquipmentAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            var equipment = await context.Equipment.FindAsync(id);
            if (equipment == null) return;

            // Protect historical records from deletion — require decommissioning when history exists
            bool hasHistory =
                await context.JobCards.AnyAsync(j => j.EquipmentId == id) ||
                await context.EquipmentComponents.AnyAsync(c => c.EquipmentId == id) ||
                await context.ComponentHistoryRecords.AnyAsync(h => h.EquipmentId == id) ||
                await context.EquipmentMeterReadings.AnyAsync(r => r.EquipmentId == id) ||
                await context.MaintenancePlans.AnyAsync(p => p.EquipmentId == id);

            if (hasHistory)
            {
                throw new ConflictDomainException(
                    "Equipment has recorded operational history (job cards, components, meter readings, or maintenance plans) and cannot be permanently deleted. Use Decommission instead to preserve audit lineage.");
            }

            context.Equipment.Remove(equipment);
            await context.SaveChangesAsync();
        }

        public async Task<List<JobCard>> GetEquipmentHistoryAsync(int equipmentId)
        {
            using var context = _factory.CreateDbContext();
            return await context.JobCards
                .Include(j => j.JobType)
                .Include(j => j.AssignedTechnician)
                .Where(j => j.EquipmentId == equipmentId && (j.Status == Data.Enums.JobStatus.Completed || j.Status == Data.Enums.JobStatus.Cancelled))
                .OrderByDescending(j => j.ActualEndDate ?? j.UpdatedAt ?? j.CreatedAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<string> ImportEquipmentFromCsvAsync(string csvContent, string userId)
        {
            using var context = _factory.CreateDbContext();
            var user = await context.Users.FindAsync(userId);
            var tenantId = user?.TenantId;

            // Load existing departments for lookup
            var existingDepartments = await context.Departments.Where(d => d.TenantId == tenantId).ToListAsync();

            var lines = csvContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            if (lines.Length <= 1)
            {
                throw new ArgumentException("CSV content is empty or contains only a header.");
            }

            var firstLine = lines[0];
            if (firstLine.StartsWith("\uFEFF"))
            {
                firstLine = firstLine.Substring(1);
            }

            char separator = ',';
            if (firstLine.Count(c => c == ';') > firstLine.Count(c => c == ','))
            {
                separator = ';';
            }

            var headers = ParseCsvLine(firstLine, separator);
            int nameIdx = -1, serialIdx = -1, modelIdx = -1, manufIdx = -1, locIdx = -1, rateIdx = -1, deptIdx = -1;

            for (int i = 0; i < headers.Count; i++)
            {
                var h = headers[i].ToLower().Trim();
                if (h.Contains("name")) nameIdx = i;
                else if (h.Contains("serial") || h == "sn") serialIdx = i;
                else if (h.Contains("model")) modelIdx = i;
                else if (h.Contains("manuf")) manufIdx = i;
                else if (h.Contains("loc")) locIdx = i;
                else if (h.Contains("rate") || h.Contains("hourly")) rateIdx = i;
                else if (h.Contains("dept") || h.Contains("depart")) deptIdx = i;
            }

            if (nameIdx == -1)
            {
                throw new ArgumentException("CSV must contain a 'Name' column.");
            }

            int successCount = 0;
            int deptCreated = 0;

            // Find current equipment count to generate sequential serial numbers
            var currentCount = await context.Equipment.CountAsync(e => e.TenantId == tenantId);
            int nextSerialNum = currentCount + 1001;

            for (int r = 1; r < lines.Length; r++)
            {
                var line = lines[r];
                if (string.IsNullOrWhiteSpace(line)) continue;

                var values = ParseCsvLine(line, separator);
                if (values.Count == 0) continue;

                string GetValue(int idx) => idx >= 0 && idx < values.Count ? values[idx] : string.Empty;

                var name = GetValue(nameIdx);
                if (string.IsNullOrWhiteSpace(name)) continue;

                // Skip example rows (case-insensitive checks)
                if (name.Contains("[Example", StringComparison.OrdinalIgnoreCase) || 
                    name.Contains("[Describe", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("example", StringComparison.OrdinalIgnoreCase)) 
                    continue;

                // Also check the index/first column for "example"
                if (values.Count > 0 && values[0].Contains("example", StringComparison.OrdinalIgnoreCase))
                    continue;

                var serial = GetValue(serialIdx).Trim();
                if (serial.Contains("leave blank", StringComparison.OrdinalIgnoreCase) || (serial.StartsWith("[") && serial.EndsWith("]")))
                {
                    serial = string.Empty;
                }

                if (string.IsNullOrWhiteSpace(serial))
                {
                    serial = $"SN-AUTO-{nextSerialNum++}";
                }

                // Resolve Department
                int? deptId = null;
                var deptName = GetValue(deptIdx);
                if (!string.IsNullOrWhiteSpace(deptName))
                {
                    var dept = existingDepartments.FirstOrDefault(d => d.Name.Equals(deptName, StringComparison.OrdinalIgnoreCase));
                    if (dept == null)
                    {
                        dept = new Department { Name = deptName, TenantId = tenantId, CreatedAt = DateTime.UtcNow, CreatedBy = userId };
                        context.Departments.Add(dept);
                        await context.SaveChangesAsync(); // Save to get ID
                        existingDepartments.Add(dept);
                        deptCreated++;
                    }
                    deptId = dept.Id;
                }

                var defaultBurdenSetting = await context.SystemSettings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Key == "Fin.DefaultEquipmentBurdenRate");
                decimal hourlyRate = decimal.TryParse(defaultBurdenSetting?.Value, out var configuredBurden) && configuredBurden >= 0
                    ? configuredBurden
                    : decimal.Parse(TenantSettingsDefaults.GetDefault("Fin.DefaultEquipmentBurdenRate", "150.0"));
                var rateStr = GetValue(rateIdx);
                if (!string.IsNullOrWhiteSpace(rateStr) && decimal.TryParse(rateStr, out var parsedRate))
                {
                    hourlyRate = parsedRate;
                }

                var equipment = new Equipment
                {
                    TenantId = tenantId,
                    Name = name,
                    SerialNumber = serial,
                    ModelNumber = GetValue(modelIdx),
                    Manufacturer = GetValue(manufIdx),
                    Location = GetValue(locIdx),
                    HourlyRate = hourlyRate,
                    DepartmentId = deptId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };

                context.Equipment.Add(equipment);
                successCount++;
            }

            await context.SaveChangesAsync();
            return $"Successfully imported {successCount} equipment items. (Auto-created {deptCreated} departments).";
        }

        private static List<string> ParseCsvLine(string line, char separator = ',')
        {
            var result = new List<string>();
            var current = new System.Text.StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '\"')
                    {
                        current.Append('\"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == separator && !inQuotes)
                {
                    result.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            result.Add(current.ToString().Trim());
            return result;
        }
    }
}
