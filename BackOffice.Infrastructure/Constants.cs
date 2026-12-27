using System;
using System.IO;

namespace BackOffice.Infrastructure;

public static class Constants
{
    #region Program

    public const string AppId = "SIMPOSBackOffice";

    public const string AppDisplayName = "SIMPOS BackOffice";

    /// <summary>Hanya dipakai untuk migrasi otomatis satu arah dari versi template lama.</summary>
    public const string LegacyTemplateName = "WinUI3Template";

    #endregion

    #region Startup

    public const string StartupTaskId = "StartAppOnLoginTask";

    public const string StartupRegistryKey = AppDisplayName;

    public const string StartupLogonTaskName = $"{AppDisplayName} Startup";

    public const string StartupLogonTaskDesc = $"{AppDisplayName} Auto Startup";

    #endregion

    #region Resources

    public const string DefaultResourceFileName = "Resources";

    public static readonly string AppIconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Icon.ico");

    #endregion

    #region Settings & Logs

#if DEBUG
    public const string ApplicationDataFolder = "ApplicationData(Debug)";
#else
    public const string ApplicationDataFolder = "ApplicationData";
#endif

    public const string SettingsFolder = "Settings";

    public const string SettingsFile = "Settings.json";

    public const string LogsFolder = "Logs";

    #endregion
}
