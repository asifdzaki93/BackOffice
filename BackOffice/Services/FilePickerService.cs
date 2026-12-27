using Windows.Storage.Pickers;
using WinRT.Interop;

namespace BackOffice.Services;

public interface IFilePickerService
{
    Task<string?> PickOpenFileAsync(params string[] fileTypes);
    Task<string?> PickSaveFileAsync(string suggestedFileName, string fileTypeLabel, params string[] extensions);
}

/// <summary>
/// Layanan pemilih file native Windows terpusat dengan InitializeWithWindow otomatis untuk mode unpackaged WinUI 3.
/// </summary>
public sealed class FilePickerService : IFilePickerService
{
    public async Task<string?> PickOpenFileAsync(params string[] fileTypes)
    {
        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.List,
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        if (fileTypes.Length == 0)
            picker.FileTypeFilter.Add("*");
        else
            foreach (var ext in fileTypes)
                picker.FileTypeFilter.Add(ext.StartsWith('.') ? ext : $".{ext}");

        InitializeWithWindow.Initialize(picker, App.MainWindow.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public async Task<string?> PickSaveFileAsync(string suggestedFileName, string fileTypeLabel, params string[] extensions)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = suggestedFileName
        };
        var normalized = extensions.Select(e => e.StartsWith('.') ? e : $".{e}").ToList();
        picker.FileTypeChoices.Add(fileTypeLabel, normalized.Count > 0 ? normalized : [".pdf"]);

        InitializeWithWindow.Initialize(picker, App.MainWindow.WindowHandle);
        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }
}

