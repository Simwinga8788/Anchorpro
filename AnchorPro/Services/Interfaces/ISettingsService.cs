using AnchorPro.Data.Entities;

namespace AnchorPro.Services.Interfaces;

public class SettingItemDto
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Group { get; set; } = "General";
    public bool IsSecret { get; set; }
    public bool HasValue { get; set; }
}

public interface ISettingsService
{
    Task<string> GetSettingAsync(string key, string defaultValue = "");
    Task<T> GetSettingAsync<T>(string key, T defaultValue = default!);
    Task SetSettingAsync(string key, string value, string description = "", string group = "General", string? changedByUserId = null);
    Task<List<SystemSetting>> GetAllSettingsAsync();
    Task<List<SettingItemDto>> GetSafeTenantSettingsAsync();
    Task<Dictionary<string, string>> GetEffectiveTenantSettingsAsync(int? tenantIdOverride = null);

    // Global / Platform Level
    Task SetGlobalSettingAsync(string key, string value, string description = "", string group = "General", string? changedByUserId = null);
    Task<List<SystemSetting>> GetGlobalSettingsAsync();
    Task<List<SettingItemDto>> GetSafeGlobalSettingsAsync();
    Task<string> GetGlobalSettingAsync(string key, string defaultValue = "");
    Task<T> GetGlobalSettingAsync<T>(string key, T defaultValue = default!);
}
