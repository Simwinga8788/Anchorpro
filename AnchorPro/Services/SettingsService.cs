using System.Globalization;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services;

public class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<ApplicationDbContext> _factory;

    public SettingsService(IDbContextFactory<ApplicationDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<string> GetSettingAsync(string key, string defaultValue = "")
    {
        using var context = _factory.CreateDbContext();
        var setting = await context.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key);
        if (setting != null) return setting.Value;
        return !string.IsNullOrEmpty(defaultValue)
            ? defaultValue
            : TenantSettingsDefaults.GetDefault(key, "");
    }

    public async Task<T> GetSettingAsync<T>(string key, T defaultValue = default!)
    {
        var value = await GetSettingAsync(key);
        if (string.IsNullOrEmpty(value)) return defaultValue;

        try
        {
            return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }
        catch
        {
            return defaultValue;
        }
    }

    public async Task<Dictionary<string, string>> GetEffectiveTenantSettingsAsync(int? tenantIdOverride = null)
    {
        using var context = _factory.CreateDbContext();
        List<SystemSetting> rows;
        if (tenantIdOverride.HasValue)
        {
            context.IgnoreTenantFilter = true;
            rows = await context.SystemSettings
                .AsNoTracking()
                .Where(s => s.TenantId == tenantIdOverride.Value)
                .ToListAsync();
        }
        else
        {
            rows = await context.SystemSettings
                .AsNoTracking()
                .ToListAsync();
        }

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in TenantSettingsDefaults.OrganisationDefaults)
        {
            map[def.Key] = def.DefaultValue;
        }
        foreach (var row in rows)
        {
            map[row.Key] = row.Value;
        }
        return map;
    }

    public async Task SetSettingAsync(string key, string value, string description = "", string group = "General", string? changedByUserId = null)
    {
        var isSecret = TenantSettingsDefaults.IsSecretKey(key);
        var incoming = value ?? string.Empty;

        // Preserve stored secrets if client submits blank or masked sentinel
        if (isSecret && (string.IsNullOrWhiteSpace(incoming) || incoming == TenantSettingsDefaults.RedactedSentinel))
        {
            return;
        }

        TenantSettingsDefaults.ValidateSetting(key, incoming);

        using var context = _factory.CreateDbContext();
        var setting = await context.SystemSettings.FirstOrDefaultAsync(s => s.Key == key);
        var oldValue = setting?.Value;

        var effectiveDesc = !string.IsNullOrWhiteSpace(description)
            ? description
            : (TenantSettingsDefaults.DefinitionsByKey.TryGetValue(key, out var def) ? def.Description : "");
        var effectiveGroup = !string.IsNullOrWhiteSpace(group) && group != "General"
            ? group
            : (TenantSettingsDefaults.DefinitionsByKey.TryGetValue(key, out var defG) ? defG.Group : group);

        if (setting == null)
        {
            setting = new SystemSetting
            {
                Key = key,
                Value = incoming,
                Description = effectiveDesc,
                Group = effectiveGroup,
                TenantId = context.CurrentTenantId
            };
            context.SystemSettings.Add(setting);
        }
        else
        {
            if (setting.Value == incoming && string.IsNullOrWhiteSpace(description))
            {
                return; // No-op change
            }
            setting.Value = incoming;
            if (!string.IsNullOrEmpty(effectiveDesc)) setting.Description = effectiveDesc;
            if (!string.IsNullOrEmpty(effectiveGroup)) setting.Group = effectiveGroup;
        }

        // Audit every configuration change while strictly redacting secrets
        context.SystemAuditLogs.Add(new SystemAuditLog
        {
            TenantId = context.CurrentTenantId,
            Action = $"SettingUpdated:{key}",
            Module = effectiveGroup,
            ChangedBy = changedByUserId ?? "System",
            OldValue = isSecret ? (string.IsNullOrEmpty(oldValue) ? null : "[REDACTED]") : oldValue,
            NewValue = isSecret ? "[REDACTED]" : incoming,
            Timestamp = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = changedByUserId ?? "System"
        });

        await context.SaveChangesAsync();
    }

    public async Task<List<SystemSetting>> GetAllSettingsAsync()
    {
        using var context = _factory.CreateDbContext();
        return await context.SystemSettings.AsNoTracking().OrderBy(s => s.Group).ThenBy(s => s.Key).ToListAsync();
    }

    public async Task<List<SettingItemDto>> GetSafeTenantSettingsAsync()
    {
        var raw = await GetAllSettingsAsync();
        var merged = new Dictionary<string, SettingItemDto>(StringComparer.OrdinalIgnoreCase);

        // Start with documented provisioning defaults so frontend always sees canonical effective values
        foreach (var def in TenantSettingsDefaults.OrganisationDefaults)
        {
            merged[def.Key] = new SettingItemDto
            {
                Id = 0,
                Key = def.Key,
                Value = def.IsSecret ? string.Empty : def.DefaultValue,
                Description = def.Description,
                Group = def.Group,
                IsSecret = def.IsSecret,
                HasValue = !string.IsNullOrEmpty(def.DefaultValue)
            };
        }

        foreach (var s in raw)
        {
            var isSecret = TenantSettingsDefaults.IsSecretKey(s.Key);
            merged[s.Key] = new SettingItemDto
            {
                Id = s.Id,
                Key = s.Key,
                Value = isSecret ? string.Empty : s.Value,
                Description = s.Description,
                Group = s.Group,
                IsSecret = isSecret,
                HasValue = !string.IsNullOrEmpty(s.Value)
            };
        }

        return merged.Values.OrderBy(x => x.Group).ThenBy(x => x.Key).ToList();
    }

    public async Task SetGlobalSettingAsync(string key, string value, string description = "", string group = "Platform", string? changedByUserId = null)
    {
        var isSecret = TenantSettingsDefaults.IsSecretKey(key);
        var incoming = value ?? string.Empty;

        if (isSecret && (string.IsNullOrWhiteSpace(incoming) || incoming == TenantSettingsDefaults.RedactedSentinel))
        {
            return;
        }

        TenantSettingsDefaults.ValidateSetting(key, incoming);

        using var context = _factory.CreateDbContext();
        context.IgnoreTenantFilter = true;

        var setting = await context.SystemSettings.FirstOrDefaultAsync(s => s.Key == key && s.TenantId == null);
        var oldValue = setting?.Value;

        if (setting == null)
        {
            setting = new SystemSetting
            {
                Key = key,
                Value = incoming,
                Description = description,
                Group = string.IsNullOrWhiteSpace(group) ? "Platform" : group,
                TenantId = null
            };
            context.SystemSettings.Add(setting);
        }
        else
        {
            if (setting.Value == incoming && string.IsNullOrWhiteSpace(description))
            {
                return;
            }
            setting.Value = incoming;
            if (!string.IsNullOrEmpty(description)) setting.Description = description;
            if (!string.IsNullOrEmpty(group)) setting.Group = group;
        }

        context.SystemAuditLogs.Add(new SystemAuditLog
        {
            TenantId = null,
            Action = $"GlobalSettingUpdated:{key}",
            Module = string.IsNullOrWhiteSpace(group) ? "Platform" : group,
            ChangedBy = changedByUserId ?? "PlatformOwner",
            OldValue = isSecret ? (string.IsNullOrEmpty(oldValue) ? null : "[REDACTED]") : oldValue,
            NewValue = isSecret ? "[REDACTED]" : incoming,
            Timestamp = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = changedByUserId ?? "PlatformOwner"
        });

        await context.SaveChangesAsync();
    }

    public async Task<List<SystemSetting>> GetGlobalSettingsAsync()
    {
        using var context = _factory.CreateDbContext();
        context.IgnoreTenantFilter = true;
        return await context.SystemSettings
            .AsNoTracking()
            .Where(s => s.TenantId == null)
            .OrderBy(s => s.Group).ThenBy(s => s.Key)
            .ToListAsync();
    }

    public async Task<List<SettingItemDto>> GetSafeGlobalSettingsAsync()
    {
        var raw = await GetGlobalSettingsAsync();
        return raw.Select(s =>
        {
            var isSecret = TenantSettingsDefaults.IsSecretKey(s.Key);
            return new SettingItemDto
            {
                Id = s.Id,
                Key = s.Key,
                Value = isSecret ? string.Empty : s.Value,
                Description = s.Description,
                Group = s.Group,
                IsSecret = isSecret,
                HasValue = !string.IsNullOrEmpty(s.Value)
            };
        }).ToList();
    }

    public async Task<string> GetGlobalSettingAsync(string key, string defaultValue = "")
    {
        using var context = _factory.CreateDbContext();
        context.IgnoreTenantFilter = true;
        var setting = await context.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key && s.TenantId == null);
        return setting?.Value ?? defaultValue;
    }

    public async Task<T> GetGlobalSettingAsync<T>(string key, T defaultValue = default!)
    {
        var value = await GetGlobalSettingAsync(key);
        if (string.IsNullOrEmpty(value)) return defaultValue;
        try
        {
            return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }
        catch
        {
            return defaultValue;
        }
    }
}
