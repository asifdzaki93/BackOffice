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
        ViewModel.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(AdminPageViewModel.CompanyLogoBytes))
                await RenderCompanyLogoAsync(ViewModel.CompanyLogoBytes);
        };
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

    private void RefEntityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        if ((sender as ComboBox)?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            ViewModel.SelectedRefEntity = tag;
    }

    private async void AddRef_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRefEntity == "services") await ShowServiceDialogAsync(null);
            else await ShowReferenceDialogAsync(null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void EditRef_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row) return;
        try
        {
            if (ViewModel.SelectedRefEntity == "services") await ShowServiceDialogAsync(row);
            else await ShowReferenceDialogAsync(row);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DeleteRef_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row) return;
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Hapus Referensi",
                Content = $"Hapus data referensi {row.Col1} — {row.Col2}?",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.DeleteReferenceAsync(row.Col1);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async Task ShowServiceDialogAsync(AdminRowModel? row)
    {
        var dialog = new BackOffice.Views.Dialogs.ServiceItemEditorDialog(row?.Col1, row?.Col2, row?.Raw?.GetDecimal("BIAYA") ?? 0, row is not null);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            await ViewModel.SaveReferenceAsync("/api/master/services", new { kodeService = dialog.CodeValue, namaService = dialog.NameValue, biaya = dialog.FeeValue }, "Jasa");
        }
    }

    private async Task ShowReferenceDialogAsync(AdminRowModel? row)
    {
        var dialog = new BackOffice.Views.Dialogs.SimpleLookupEditorDialog(
            row is null ? "Tambah Referensi" : "Ubah Referensi",
            "Kode",
            "Nama",
            row?.Col1,
            row?.Col2,
            isEdit: row is not null,
            extraLabel: ViewModel.SelectedRefEntity == "groups" ? "Kode Divisi" : null,
            initialExtra: row?.Raw?.GetString("KODE_DIVISI", ""));

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            object payload = ViewModel.SelectedRefEntity switch
            {
                "divisions" => new { kodeDivisi = dialog.CodeValue, namaDivisi = dialog.NameValue },
                "groups" => new { kodeKelompok = dialog.CodeValue, namaKelompok = dialog.NameValue, kodeDivisi = dialog.ExtraValue },
                "units" => new { kodeSatuan = dialog.CodeValue, namaSatuan = dialog.NameValue },
                "warehouses" => new { kodeGudang = dialog.CodeValue, namaGudang = dialog.NameValue },
                "racks" => new { kodeRak = dialog.CodeValue, namaRak = dialog.NameValue },
                "banks" => new { kodeBank = dialog.CodeValue, namaBank = dialog.NameValue },
                _ => new { kodeCabang = dialog.CodeValue, namaCabang = dialog.NameValue }
            };
            await ViewModel.SaveReferenceAsync($"/api/master/{ViewModel.SelectedRefEntity}", payload, "Referensi");
        }
    }

    private async void RunInventoryUtility_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Utility Inventori",
                Content = "Jalankan aksi pemeliharaan inventori yang dipilih pada database aktif? Perubahan akan dicatat di USR_LOG.",
                PrimaryButtonText = "Proses",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.RunInventoryUtilityAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void UploadLogo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>().PickOpenFileAsync(".png", ".jpg", ".jpeg", ".webp");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            var bytes = await File.ReadAllBytesAsync(path);
            await ViewModel.UploadCompanyLogoAsync(bytes, Path.GetFileName(path));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DeleteLogo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Hapus Logo Perusahaan",
                Content = "Hapus logo perusahaan saat ini? Seluruh PDF laporan akan kembali memakai monogram inisial toko.",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.DeleteCompanyLogoAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async Task RenderCompanyLogoAsync(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            CompanyLogoImage.Source = null;
            NoLogoHint.Visibility = Visibility.Visible;
            return;
        }
        try
        {
            using var stream = new global::Windows.Storage.Streams.InMemoryRandomAccessStream();
            await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(bytes));
            stream.Seek(0);
            var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            await bmp.SetSourceAsync(stream);
            CompanyLogoImage.Source = bmp;
            NoLogoHint.Visibility = Visibility.Collapsed;
        }
        catch
        {
            CompanyLogoImage.Source = null;
            NoLogoHint.Visibility = Visibility.Visible;
        }
    }
}

