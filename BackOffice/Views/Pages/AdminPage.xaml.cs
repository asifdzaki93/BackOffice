using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class AdminPage : Page
{
    public AdminPageViewModel ViewModel { get; }

    public AdminPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<AdminPageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportExcel_Click(object sender, RoutedEventArgs e) 
    {
        try { await SaveExcelExportAsync(templateOnly: false); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.ExportExcel_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DownloadExcelTemplate_Click(object sender, RoutedEventArgs e) 
    {
        try { await SaveExcelExportAsync(templateOnly: true); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.DownloadExcelTemplate_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task SaveExcelExportAsync(bool templateOnly)
    {
        var bytes = await ViewModel.DownloadExcelAsync(templateOnly);
        if (bytes is null) return;

        var ext = ViewModel.SelectedExcelFormat;
        var label = ext == "xls" ? "Excel 97-2003 (Kompatibel KASIR.exe)" : "Excel Workbook";
        var fileExt = ext == "xls" ? ".xls" : ".xlsx";
        var suggested = $"{(templateOnly ? "Template_SIMPOS" : "Export_Master_SIMPOS")}_{DateTime.Now:yyyyMMdd_HHmm}";

        var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
            .PickSaveFileAsync(suggested, label, fileExt);
        if (string.IsNullOrEmpty(path)) return;

        await File.WriteAllBytesAsync(path, bytes);
        ViewModel.StatusMessage = $"File Excel berhasil disimpan ke: {path}";
    }

    private async void PickExcelImportFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickOpenFileAsync(".xlsx", ".xls");
            if (!string.IsNullOrEmpty(path))
                ViewModel.SetSelectedImportFile(path);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal memilih file Excel: {ex.Message}";
        }
    }

    private async void PreviewExcelImport_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.RunExcelImportAsync(dryRun: true); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.PreviewExcelImport_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void CommitExcelImport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var preview = ViewModel.LastImportResult;
            if (preview is null) return;

            var stockNote = ViewModel.ImportUpdateStock
                ? "\n\nPERINGATAN: Opsi timpa stok berjalan AKTIF — stok barang lama akan diubah mengikuti kolom STOK OPNAME."
                : "\n\nStok berjalan barang lama aman (tidak ditimpa).";

            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Impor Data Excel",
                Content = $"Terapkan perubahan dari '{preview.FileName}' ke DATA.FDB?\n\n" +
                          $"• Data baru ditambahkan: {preview.TotalInserted}\n" +
                          $"• Data eksisting diperbarui: {preview.TotalUpdated}\n" +
                          $"• Baris dilewati: {preview.TotalSkipped}\n" +
                          $"• Error validasi: {preview.TotalErrors}" + stockNote,
                PrimaryButtonText = "Ya, Terapkan Impor",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };

            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
                await ViewModel.RunExcelImportAsync(dryRun: false);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.CommitExcelImport_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void AddUser_Click(object sender, RoutedEventArgs e) 
    {
        try { await ShowUserDialogAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.AddUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is AdminRowModel row && ViewModel.IsUsersTab)
                await ShowUserDialogAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.EditUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Nonaktifkan User",
                Content = $"Nonaktifkan akun {row.Col1}?",
                PrimaryButtonText = "Nonaktifkan",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
                await ViewModel.DeactivateUserAsync(row.Col1);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.DeleteUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void UserMenus_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
            var res = await ViewModel.GetUserMenusAsync(row.Col1);
            if (!res.Success || res.Data is null) return;

            var panel = new StackPanel { Spacing = 6 };
            var checks = new List<(string IdMenu, CheckBox Box)>();
            foreach (var m in res.Data)
            {
                var id = m.GetString("IDMENU");
                var label = $"{id} — {m.GetString("NAMA_MENU", m.GetString("KETERANGAN", id))}";
                var cb = new CheckBox { Content = label, IsChecked = m.GetInt("TAMPIL") == 1 };
                checks.Add((id, cb));
                panel.Children.Add(cb);
            }

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Hak Akses: {row.Col1}",
                Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
                PrimaryButtonText = "Simpan",
                CloseButtonText = "Batal"
            };

            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            {
                var list = checks.Select(c => new UserMenuPermissionItem
                {
                    IdMenu = c.IdMenu,
                    Tampil = c.Box.IsChecked == true ? 1 : 0
                }).ToList();
                await ViewModel.SaveUserMenusAsync(row.Col1, list);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.UserMenus_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowUserDialogAsync(AdminRowModel? row)
    {
        var usrId = new TextBox { Header = "ID User", Text = row?.Col1 ?? string.Empty, IsReadOnly = row is not null };
        var kodeKaryawan = new TextBox { Header = "Kode Karyawan", Text = row?.Raw?.GetString("KODE_KARYAWAN", "") ?? string.Empty };
        var nama = new TextBox { Header = "Nama", Text = row?.Col2 ?? string.Empty };
        var level = new ComboBox { Header = "Level", SelectedIndex = row?.Col3 == "Administrator" ? 0 : 1 };
        level.Items.Add("Administrator");
        level.Items.Add("Kasir");
        var pass = new PasswordBox { Header = "Kata Sandi API (Opsional)" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(usrId);
        panel.Children.Add(kodeKaryawan);
        panel.Children.Add(nama);
        panel.Children.Add(level);
        panel.Children.Add(pass);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = row is null ? "Tambah User" : "Ubah User",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(usrId.Text))
        {
            await ViewModel.SaveUserAsync(new UserCreateUpdateRequest
            {
                UsrId = usrId.Text.Trim(),
                KodeKaryawan = string.IsNullOrWhiteSpace(kodeKaryawan.Text) ? usrId.Text.Trim() : kodeKaryawan.Text.Trim(),
                NamaKaryawan = nama.Text.Trim(),
                UsrLevel = level.SelectedItem?.ToString() ?? "Kasir",
                Aktif = 1,
                ApiPassword = string.IsNullOrWhiteSpace(pass.Password) ? null : pass.Password
            });
        }
    }
}

