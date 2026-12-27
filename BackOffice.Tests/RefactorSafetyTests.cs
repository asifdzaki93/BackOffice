using System.Text.Json;
using System.Text.RegularExpressions;
using BackOffice.Core.Contracts.Services;
using BackOffice.Core.Helpers;
using BackOffice.Core.Services;
using BackOffice.Infrastructure.Models;
using BackOffice.Infrastructure.Services;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace BackOffice.Tests;

public sealed class RefactorSafetyTests : IDisposable
{
    private readonly string _tempDir;

    public RefactorSafetyTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "BackOfficeTests_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void LocalSettingsHelper_MigratesLegacySettingsNonDestructively()
    {
        var legacyRoot = Path.Combine(_tempDir, "Roaming", "WinUI3Template", "ApplicationData");
        var legacyFile = Path.Combine(legacyRoot, "Settings", "Settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyFile)!);
        File.WriteAllText(legacyFile, """{"KasirApiServerUrl":"http://192.168.1.10:5050"}""");

        var targetRoot = Path.Combine(_tempDir, "Local", "SIMPOSBackOffice", "ApplicationData");
        bool migrated = LocalSettingsHelper.TryMigrateLegacySettings(legacyRoot, targetRoot);

        Assert.True(migrated);
        Assert.True(File.Exists(legacyFile)); // file lama tetap aman
        var targetFile = Path.Combine(targetRoot, "Settings", "Settings.json");
        Assert.True(File.Exists(targetFile));
        Assert.Contains("192.168.1.10:5050", File.ReadAllText(targetFile));

        // Panggilan kedua tidak menimpa
        Assert.False(LocalSettingsHelper.TryMigrateLegacySettings(legacyRoot, targetRoot));
    }

    [Fact]
    public void DialogService_MapsThreeButtonResultsCorrectly()
    {
        Assert.Equal(WidgetDialogResult.Left, DialogService.MapThreeButtonResult(ContentDialogResult.Primary));
        Assert.Equal(WidgetDialogResult.Center, DialogService.MapThreeButtonResult(ContentDialogResult.Secondary));
        Assert.Equal(WidgetDialogResult.Right, DialogService.MapThreeButtonResult(ContentDialogResult.None));

        Assert.Equal(WidgetDialogResult.Left, DialogService.MapTwoButtonResult(ContentDialogResult.Primary));
        Assert.Equal(WidgetDialogResult.Right, DialogService.MapTwoButtonResult(ContentDialogResult.Secondary));
        Assert.Equal(WidgetDialogResult.Unknown, DialogService.MapTwoButtonResult(ContentDialogResult.None));
    }

    [Fact]
    public void BackOfficeJsonContext_RoundTripsBarcodePrinterSettings()
    {
        var orig = new BarcodePrinterSettings
        {
            StoreName = "TOKO SIMPOS",
            PriceTagProfile = new BarcodeLabelProfile
            {
                PrinterName = "Xprinter XP-365B",
                Preset = "roll_2c_35x22",
                PaperMode = "roll",
                LabelWidthMm = 35f,
                LabelHeightMm = 22f,
                Columns = 2
            }
        };

        var json = JsonSerializer.Serialize(orig, BackOfficeJsonContext.Default.BarcodePrinterSettings);
        var loaded = JsonSerializer.Deserialize(json, BackOfficeJsonContext.Default.BarcodePrinterSettings);

        Assert.NotNull(loaded);
        Assert.Equal("TOKO SIMPOS", loaded.StoreName);
        Assert.Equal("Xprinter XP-365B", loaded.PriceTagProfile.PrinterName);
        Assert.Equal("roll_2c_35x22", loaded.PriceTagProfile.Preset);
        Assert.Equal(2, loaded.PriceTagProfile.Columns);
    }

    [Fact]
    public void FileService_DisposesCleanly()
    {
        using var fs = new FileService();
        var data = new Dictionary<string, string> { ["k"] = "v" };
        var path = fs.SaveAsync(_tempDir, "test.json", data, true).GetAwaiter().GetResult();
        Assert.NotNull(path);
        var read = fs.Read<Dictionary<string, string>>(_tempDir, "test.json");
        Assert.Equal("v", read?["k"]);
    }

    [Fact]
    public void NavShellPage_NavigateToKeys_AllUseBackOfficeNamespace()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var navPath = Path.Combine(repoRoot, "BackOffice", "Views", "Pages", "NavShellPage.xaml");
        if (!File.Exists(navPath))
            navPath = @"d:\Program Files (x86)\Software Kasir\BackOffice\BackOffice\Views\Pages\NavShellPage.xaml";

        Assert.True(File.Exists(navPath), $"NavShellPage.xaml not found at {navPath}");
        var xaml = File.ReadAllText(navPath);
        var matches = Regex.Matches(xaml, @"NavigateTo=""([^""]+)""");
        Assert.True(matches.Count >= 9, $"Expected at least 9 NavigateTo keys, got {matches.Count}");
        foreach (Match m in matches)
        {
            string key = m.Groups[1].Value;
            Assert.StartsWith("BackOffice.ViewModels.Pages.", key);
            Assert.DoesNotContain("WinUI3Template", key);
        }
    }
}

