// 📁 Helpers/AppSettings.cs
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace DIPLOM.Helpers;

/// <summary>
/// Простое хранилище настроек приложения (токен авторизации)
/// </summary>
public static class AppSettings
{
    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CafeApp");

    private static readonly string SettingsFile = Path.Combine(SettingsFolder, "settings.json");

    static AppSettings()
    {
        // Создаём папку, если не существует
        Directory.CreateDirectory(SettingsFolder);
    }

    /// <summary>
    /// Токен авторизации (сохраняется в файл)
    /// </summary>
    public static string? AuthToken
    {
        get
        {
            try
            {
                if (!File.Exists(SettingsFile)) return null;

                var json = File.ReadAllText(SettingsFile);
                var settings = JsonSerializer.Deserialize<SettingsData>(json);
                return settings?.AuthToken;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка чтения настроек: {ex.Message}");
                return null;
            }
        }
        set
        {
            try
            {
                var settings = new SettingsData { AuthToken = value };
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                File.WriteAllText(SettingsFile, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"💥 Ошибка сохранения настроек: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Очистить все настройки
    /// </summary>
    public static void Clear()
    {
        try
        {
            if (File.Exists(SettingsFile))
                File.Delete(SettingsFile);
        }
        catch { }
    }

    // Внутренний класс для сериализации
    private class SettingsData
    {
        public string? AuthToken { get; set; }
    }
}