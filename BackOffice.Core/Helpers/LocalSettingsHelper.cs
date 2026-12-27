using System;
using System.IO;
using Windows.Storage;
using BackOffice.Infrastructure;
using BackOffice.Infrastructure.Helpers;

namespace BackOffice.Core.Helpers;

/// <summary>
/// Helpers lokasi data & log lokal BackOffice (%LocalAppData%\SIMPOSBackOffice\ApplicationData).
/// Otomatis memigrasikan Settings.json lama dari Roaming %AppData%\WinUI3Template secara non-destruktif.
/// </summary>
public class LocalSettingsHelper
{
    private static string applicationDataPath = string.Empty;
    public static string ApplicationDataPath => applicationDataPath;

    public static void Initialize(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            applicationDataPath = overridePath;
            return;
        }

        if (RuntimeHelper.IsMSIX)
        {
            applicationDataPath = ApplicationData.Current.LocalFolder.Path;
            return;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        applicationDataPath = Path.Combine(localAppData, Constants.AppId, Constants.ApplicationDataFolder);

        TryMigrateLegacySettings(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Constants.LegacyTemplateName,
                Constants.ApplicationDataFolder),
            applicationDataPath);
    }

    public static bool TryMigrateLegacySettings(string legacyRoot, string targetRoot)
    {
        try
        {
            var targetSettings = Path.Combine(targetRoot, Constants.SettingsFolder, Constants.SettingsFile);
            if (File.Exists(targetSettings))
                return false;

            var legacySettings = Path.Combine(legacyRoot, Constants.SettingsFolder, Constants.SettingsFile);
            if (!File.Exists(legacySettings))
                return false;

            var targetDir = Path.GetDirectoryName(targetSettings);
            if (!string.IsNullOrEmpty(targetDir))
                Directory.CreateDirectory(targetDir);

            File.Copy(legacySettings, targetSettings, overwrite: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string LogDirectory
    {
        get
        {
            var logDirectory = Path.Combine(ApplicationDataPath, Constants.LogsFolder);
            if (!Directory.Exists(logDirectory))
            {
                Directory.CreateDirectory(logDirectory);
            }
            return logDirectory;
        }
    }
}
