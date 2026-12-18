using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class MasterPage : Page
{
    public MasterPageViewModel ViewModel { get; }

    public MasterPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<MasterPageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (MasterSelector.SelectedItem is null || MasterSelector.SelectedItem.Visibility != Visibility.Visible)
            {
                var firstVisible = MasterSelector.Items.FirstOrDefault(i => i.Visibility == Visibility.Visible);
                if (firstVisible is not null)
                    MasterSelector.SelectedItem = firstVisible;
            }
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void MasterSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private void Header_SearchSubmitted(object? sender, EventArgs e)
    {
        ViewModel.CurrentPage = 1;
        _ = ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private void ItemFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ViewModel.IsBusy) return;
        if (sender is ComboBox cb && cb.SelectedValue is null) return;
        ViewModel.CurrentPage = 1;
        _ = ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private void IncludeInactiveToggle_Click(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || ViewModel.IsBusy) return;
        ViewModel.CurrentPage = 1;
        _ = ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private void EmployeeModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EmployeeModeCombo.SelectedItem is ComboBoxItem item && item.Tag is string mode)
            ViewModel.IsKaryawanMode = mode == "employees";
    }

    private void RefEntityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RefEntityCombo.SelectedItem is ComboBoxItem item && item.Tag is string entity)
            ViewModel.SelectedRefEntity = entity;
    }

    private void ItemsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ItemDto item)
            ViewModel.OpenEditItemDetail(item);
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        switch (ViewModel.SelectedTabIndex)
        {
            case 0: ViewModel.OpenNewItemDetail(); break;
            case 1: await ShowSupplierDialogAsync(null); break;
            case 2: await ShowCustomerDialogAsync(null); break;
            case 3:
                if (ViewModel.IsKaryawanMode) await ShowEmployeeDialogAsync(null);
                else await ShowServiceDialogAsync(null);
                break;
            case 4: await ShowReferenceDialogAsync(null); break;
        }
    }

    private async void PricingDetail_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.EditKode)) return;

        var lv1 = new NumberBox { Header = "Harga Level 1", Value = ViewModel.EditHrgJual };
        var lv2 = new NumberBox { Header = "Harga Level 2", Value = 0 };
        var t1Min = new NumberBox { Header = "Grosir 1 Min Qty", Value = 0 };
        var t1Max = new NumberBox { Header = "Grosir 1 Max Qty", Value = 0 };
        var t1Hrg = new NumberBox { Header = "Harga Grosir 1", Value = 0 };
        var unitKode = new TextBox { Header = "Tambah Satuan (mis. DUS)", PlaceholderText = "Kode satuan" };
        var unitKonv = new NumberBox { Header = "Isi Konversi", Value = 1, Minimum = 1 };
        var unitHrg = new NumberBox { Header = "Harga Per Satuan", Value = 0 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(lv1);
        panel.Children.Add(lv2);
        panel.Children.Add(t1Min);
        panel.Children.Add(t1Max);
        panel.Children.Add(t1Hrg);
        panel.Children.Add(new MenuFlyoutSeparator());
        panel.Children.Add(unitKode);
        panel.Children.Add(unitKonv);
        panel.Children.Add(unitHrg);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Harga & Satuan: {ViewModel.EditNama}",
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.SaveItemPricingAsync(ViewModel.EditKode, new ItemPricingRequest
            {
                LevelHrg1 = (decimal)lv1.Value,
                LevelHrg2 = (decimal)lv2.Value,
                HrgTingkat1Min = (decimal)t1Min.Value,
                HrgTingkat1Max = (decimal)t1Max.Value,
                HrgTingkat1 = (decimal)t1Hrg.Value
            });

            if (!string.IsNullOrWhiteSpace(unitKode.Text))
            {
                await ViewModel.AddItemUnitAsync(ViewModel.EditKode, new UnitConversionRequest
                {
                    KodeSatuan = unitKode.Text.Trim(),
                    JmlKonversi = (int)unitKonv.Value,
                    HrgPersatuan = (decimal)unitHrg.Value
                });
            }
        }
    }

    private async void UploadImageDetail_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.EditKode)) return;

        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.MainWindow.WindowHandle);

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
            await ViewModel.UploadItemImageAsync(ViewModel.EditKode, file.Path);
    }

    private async void DeleteDetail_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.EditKode)) return;
        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Hapus Produk",
            Content = $"Hapus atau nonaktifkan {ViewModel.EditNama} ({ViewModel.EditKode})?",
            PrimaryButtonText = "Hapus",
            CloseButtonText = "Batal"
        };
        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.DeleteItemAsync(ViewModel.EditKode);
    }

    private async void EditGeneric_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not MasterRowModel row) return;
        switch (ViewModel.SelectedTabIndex)
        {
            case 1: await ShowSupplierDialogAsync(row); break;
            case 2: await ShowCustomerDialogAsync(row); break;
            case 3:
                if (ViewModel.IsKaryawanMode) await ShowEmployeeDialogAsync(row);
                else await ShowServiceDialogAsync(row);
                break;
            case 4: await ShowReferenceDialogAsync(row); break;
        }
    }

    private async void DeleteGeneric_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not MasterRowModel row) return;
        string? endpoint = ViewModel.SelectedTabIndex switch
        {
            1 => $"/api/master/suppliers/{Uri.EscapeDataString(row.Kode)}",
            2 => $"/api/master/customers/{Uri.EscapeDataString(row.Kode)}",
            _ => null
        };
        if (endpoint is null) return;

        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Konfirmasi Hapus",
            Content = $"Hapus / nonaktifkan {row.Nama} ({row.Kode})?",
            PrimaryButtonText = "Hapus",
            CloseButtonText = "Batal"
        };
        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.DeleteGenericAsync(endpoint, row.Nama);
    }

    private async Task ShowSupplierDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Pemasok", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Pemasok", Text = row?.Nama ?? string.Empty };
        var alamat = new TextBox { Header = "Alamat", Text = row?.Raw?.GetString("ALAMAT", "") ?? string.Empty };
        var kota = new TextBox { Header = "Kota", Text = row?.Raw?.GetString("KOTA", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(alamat); panel.Children.Add(kota); panel.Children.Add(noHp);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Pemasok" : "Ubah Pemasok", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/suppliers", new { kodePemasok = kode.Text.Trim(), namaPemasok = nama.Text.Trim(), alamat = alamat.Text.Trim(), kota = kota.Text.Trim(), noHp = noHp.Text.Trim() }, "Pemasok");
    }

    private async Task ShowCustomerDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Pelanggan", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Pelanggan", Text = row?.Nama ?? string.Empty };
        var alamat = new TextBox { Header = "Alamat", Text = row?.Raw?.GetString("ALAMAT", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };
        var plevel = new NumberBox { Header = "Level Harga (1-5)", Value = row?.Raw?.GetInt("PLEVEL") ?? 1, Minimum = 1, Maximum = 5 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(alamat); panel.Children.Add(noHp); panel.Children.Add(plevel);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Pelanggan" : "Ubah Pelanggan", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/customers", new { kodePelanggan = kode.Text.Trim(), namaPelanggan = nama.Text.Trim(), alamat = alamat.Text.Trim(), noHp = noHp.Text.Trim(), plevel = (int)plevel.Value }, "Pelanggan");
    }

    private async Task ShowEmployeeDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Karyawan", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Karyawan", Text = row?.Nama ?? string.Empty };
        var jabatan = new TextBox { Header = "Jabatan", Text = row?.Raw?.GetString("JABATAN", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(jabatan); panel.Children.Add(noHp);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Karyawan" : "Ubah Karyawan", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/employees", new { kodeKaryawan = kode.Text.Trim(), namaKaryawan = nama.Text.Trim(), jabatan = jabatan.Text.Trim(), noHp = noHp.Text.Trim() }, "Karyawan");
    }

    private async Task ShowServiceDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Jasa", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Jasa", Text = row?.Nama ?? string.Empty };
        var biaya = new NumberBox { Header = "Biaya", Value = (double)(row?.Raw?.GetDecimal("BIAYA") ?? 0) };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(biaya);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Jasa" : "Ubah Jasa", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/services", new { kodeService = kode.Text.Trim(), namaService = nama.Text.Trim(), biaya = (decimal)biaya.Value }, "Jasa");
    }

    private async Task ShowReferenceDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama", Text = row?.Nama ?? string.Empty };
        var divisi = new TextBox { Header = "Kode Divisi", Text = row?.Raw?.GetString("KODE_DIVISI", "") ?? string.Empty };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama);
        if (ViewModel.SelectedRefEntity == "groups") panel.Children.Add(divisi);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Referensi" : "Ubah Referensi", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            object payload = ViewModel.SelectedRefEntity switch
            {
                "divisions" => new { kodeDivisi = kode.Text.Trim(), namaDivisi = nama.Text.Trim() },
                "groups" => new { kodeKelompok = kode.Text.Trim(), namaKelompok = nama.Text.Trim(), kodeDivisi = divisi.Text.Trim() },
                "units" => new { kodeSatuan = kode.Text.Trim(), namaSatuan = nama.Text.Trim() },
                "warehouses" => new { kodeGudang = kode.Text.Trim(), namaGudang = nama.Text.Trim() },
                "racks" => new { kodeRak = kode.Text.Trim(), namaRak = nama.Text.Trim() },
                "banks" => new { kodeBank = kode.Text.Trim(), namaBank = nama.Text.Trim() },
                _ => new { kodeCabang = kode.Text.Trim(), namaCabang = nama.Text.Trim() }
            };
            await ViewModel.SaveGenericAsync($"/api/master/{ViewModel.SelectedRefEntity}", payload, "Referensi");
        }
    }
}
