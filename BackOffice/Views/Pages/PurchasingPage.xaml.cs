using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Views.Pages;

public sealed partial class PurchasingPage : Page
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public PurchasingPageViewModel ViewModel { get; }

    public PurchasingPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PurchasingPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(PurchasingPageViewModel.SelectedCount) or nameof(PurchasingPageViewModel.Rows))
                SyncSelectAllState();
        };
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await ViewModel.ApplyPendingNavigationIfAnyAsync())
                await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private void Header_SearchSubmitted(object? sender, EventArgs e) => _ = ViewModel.LoadCommand.ExecuteAsync(null);
    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
    private async void JumpToRef_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.JumpToRefPurchaseAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.JumpToRef_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (e.ClickedItem is PurchasingRowModel row)
                await ViewModel.OpenDetailAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.RowsList_ItemClick failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintPurchasePdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNomor)) return;
            var path = await ViewModel.DownloadPurchasePdfAsync(ViewModel.DetailNomor);
            if (!string.IsNullOrWhiteSpace(path)) PrinterPrintHelper.OpenPdf(path);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PrintPurchasePdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (ViewModel.SelectedTabIndex)
            {
                case 0: await ShowPurchaseDialogAsync(); break;
                case 2: await ShowReturnDialogAsync(); break;
                case 3: await ShowGiroDialogAsync(); break;
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.Add_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ReceivePoDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            var gudang = new ComboBox { Header = "Gudang Tujuan", ItemsSource = ViewModel.Warehouses, SelectedIndex = 0, DisplayMemberPath = "Nama", HorizontalAlignment = HorizontalAlignment.Stretch };
            var noFaktur = new TextBox { Header = "No. Faktur Supplier (opsional)" };
            var caraBayar = new ComboBox { Header = "Cara Bayar", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            caraBayar.Items.Add("Tunai");
            caraBayar.Items.Add("Kredit");
            caraBayar.Items.Add("Transfer");
            var potongan = new NumberBox { Header = "Potongan (Rp)", Minimum = 0, Value = 0 };
            var biayaLain = new NumberBox { Header = "Biaya Lain (Rp)", Minimum = 0, Value = 0 };
            var jmlBayar = new NumberBox { Header = "Jumlah Dibayar (Rp, opsional)", Minimum = 0, Value = 0 };
            var catatan = new TextBox { Header = "Catatan Penerimaan" };
            var panel = new StackPanel { Spacing = 8, Children = { gudang, noFaktur, caraBayar, potongan, biayaLain, jmlBayar, catatan } };
            var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = $"Terima PO: {row.Nomor}", Content = panel, PrimaryButtonText = "Terima Barang", CloseButtonText = "Batal" };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog, 460) == ContentDialogResult.Primary)
            {
                var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
                var res = await api.ReceiveOrderWithBodyAsync(row.Nomor, new ReceiveOrderRequest
                {
                    KodeGudang = (gudang.SelectedItem as FilterOption)?.Kode ?? "GD01",
                    NoFaktur = string.IsNullOrWhiteSpace(noFaktur.Text) ? null : noFaktur.Text.Trim(),
                    CaraBayar = caraBayar.SelectedItem?.ToString(),
                    Potongan = double.IsNaN(potongan.Value) || potongan.Value <= 0 ? null : (decimal)potongan.Value,
                    BiayaLain = double.IsNaN(biayaLain.Value) || biayaLain.Value <= 0 ? null : (decimal)biayaLain.Value,
                    JmlBayar = double.IsNaN(jmlBayar.Value) || jmlBayar.Value <= 0 ? null : (decimal)jmlBayar.Value,
                    Catatan = string.IsNullOrWhiteSpace(catatan.Text) ? null : catatan.Text.Trim()
                });
                if (!res.Success) ViewModel.ErrorMessage = res.Error ?? "Gagal menerima PO.";
                else
                {
                    ViewModel.StatusMessage = $"PO {row.Nomor} berhasil diterima.";
                    await ViewModel.LoadCommand.ExecuteAsync(null);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ReceivePoDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeletePoDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus PO Menunggu", $"Yakin menghapus PO {row.Nomor} (belum diterima ke stok)?", 1, "Hapus PO")) return;
            await ViewModel.DeletePendingOrderAsync(row.Nomor);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.DeletePoDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteGiroDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus Bilyet Giro", $"Yakin menghapus Bilyet Giro {row.Nomor}?", 1, "Hapus Giro")) return;
            await ViewModel.DeleteGiroAsync(row.Nomor);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.DeleteGiroDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditGiroDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            var jmlBox = new NumberBox { Header = "Nominal Giro (Rp)", Minimum = 0, Value = (double)row.Raw.GetDecimal("JML_BG") };
            var jtPicker = new CalendarDatePicker { Header = "Tanggal Jatuh Tempo", HorizontalAlignment = HorizontalAlignment.Stretch };
            if (DateTime.TryParse(row.Tanggal, out var dt)) jtPicker.Date = new DateTimeOffset(dt);
            var refBox = new TextBox { Header = "No. Referensi", Text = row.Pihak };
            var ketBox = new TextBox { Header = "Keterangan / Status (Cair/Tolak/Pending)", Text = row.Info };
            var panel = new StackPanel { Spacing = 8, Children = { jmlBox, jtPicker, refBox, ketBox } };

            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Edit Bilyet Giro — {row.Nomor}", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                await ViewModel.UpdateGiroAsync(
                    row.Nomor,
                    double.IsNaN(jmlBox.Value) ? null : (decimal)jmlBox.Value,
                    jtPicker.Date?.Date,
                    refBox.Text?.Trim(),
                    ketBox.Text?.Trim());
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.EditGiroDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void SettleConsignmentDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            string kdPemasok = row.Raw.GetString("KODE_PEMASOK");
            if (string.IsNullOrWhiteSpace(kdPemasok)) kdPemasok = row.Pihak;

            var nomBox = new NumberBox { Header = "Nominal Settlement (Rp)", Minimum = 1, Value = (double)(row.Raw.GetDecimal("STOK_KELUAR") * row.Raw.GetDecimal("HRG_BELI")) };
            var kasBox = new ComboBox { Header = "Kelompok Kas", HorizontalAlignment = HorizontalAlignment.Stretch };
            kasBox.Items.Add("Kantor"); kasBox.Items.Add("Bank"); kasBox.SelectedIndex = 0;
            var ketBox = new TextBox { Header = "Keterangan", PlaceholderText = $"Settlement konsinyasi {row.Nomor}" };
            var panel = new StackPanel { Spacing = 8, Children = { nomBox, kasBox, ketBox } };

            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Settlement Konsinyasi — {kdPemasok}", Content = panel, PrimaryButtonText = "Catat Settlement", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                decimal nom = double.IsNaN(nomBox.Value) ? 0m : (decimal)nomBox.Value;
                await ViewModel.SettleConsignmentAsync(kdPemasok, nom, kasBox.SelectedItem?.ToString() ?? "Kantor", ketBox.Text?.Trim());
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.SettleConsignmentDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ReturnPurchase_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var items = ViewModel.CurrentReturnableItems;
            if (items.Count == 0) { ViewModel.ErrorMessage = "Tidak ada barang yang dapat diretur pada transaksi ini."; return; }
            var list = new StackPanel { Spacing = 8 };
            var controls = new List<(PurchaseReturnableItem Item, CheckBox Chk, NumberBox Qty)>();
            foreach (var it in items)
            {
                var chk = new CheckBox { Content = $"{it.NamaBarang} (maks {it.MaxQty:N0} {it.Satuan})", VerticalAlignment = VerticalAlignment.Center };
                var qty = new NumberBox { Width = 96, Minimum = 1, Maximum = (double)it.MaxQty, Value = 1 };
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(chk);
                Grid.SetColumn(qty, 1);
                row.Children.Add(qty);
                list.Children.Add(row);
                controls.Add((it, chk, qty));
            }
            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Retur Pembelian — {ViewModel.DetailNomor}", Content = new ScrollViewer { MaxHeight = 380, Content = list }, PrimaryButtonText = "Simpan Retur", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                var reqItems = controls.Where(c => c.Chk.IsChecked == true)
                    .Select(c => new QtyItemRequest { KodeBarang = c.Item.KodeBarang, Qty = Math.Clamp((decimal)(double.IsNaN(c.Qty.Value) ? 1 : c.Qty.Value), 1, c.Item.MaxQty) })
                    .ToList();
                if (reqItems.Count == 0) return;
                var wh = ViewModel.Warehouses.FirstOrDefault()?.Kode ?? "GD01";
                await ViewModel.CreateReturnAsync(new PurchaseReturnRequest { NoRefPembelian = ViewModel.DetailNomor, KodeGudang = wh, Items = reqItems });
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ReturnPurchase_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PayDebtDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            var ke = new NumberBox { Header = "Cicilan Ke", Value = 1, Minimum = 1 };
            var bayar = new NumberBox { Header = "Jumlah Bayar", Value = (double)row.Raw.GetDecimal("JML_SALDO") };
            var ket = new TextBox { Header = "Keterangan", PlaceholderText = "Opsional" };
            var panel = new StackPanel { Spacing = 8, Children = { ke, bayar, ket } };

            var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = $"Bayar Hutang: {row.Nomor}", Content = panel, PrimaryButtonText = "Bayar", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            {
                await ViewModel.PayPayableAsync(row.Nomor, new InstallmentPayRequest { SetoranKe = (int)ke.Value, JmlBayar = (decimal)bayar.Value, Keterangan = ket.Text.Trim() });
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PayDebtDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BatchPaySupplier_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.EnsureSuppliersLoadedAsync();
            var supList = ViewModel.Suppliers.Where(s => !string.IsNullOrEmpty(s.Kode)).ToList();
            if (supList.Count == 0) return;

            var supCombo = new ComboBox { Header = "Pilih Pemasok", ItemsSource = supList, DisplayMemberPath = "Nama", HorizontalAlignment = HorizontalAlignment.Stretch };
            var rowsPanel = new StackPanel { Spacing = 6 };
            var totalText = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = "Pilih pemasok untuk memuat hutang belum lunas." };
            var selectedItems = new List<(string Notrans, int Ke, CheckBox Chk, NumberBox Amt)>();

            supCombo.SelectionChanged += async (_, _) =>
            {
                rowsPanel.Children.Clear();
                selectedItems.Clear();
                if (supCombo.SelectedItem is not FilterOption sup) return;
                var res = await ViewModel.ApiClient.GetRowsAsync($"/api/purchasing/payables/by-supplier/{Uri.EscapeDataString(sup.Kode)}");
                if (!res.Success || res.Data is null || res.Data.Count == 0)
                {
                    totalText.Text = "Tidak ada cicilan hutang belum lunas untuk pemasok ini.";
                    return;
                }
                decimal sum = 0;
                foreach (var r in res.Data)
                {
                    var no = r.GetString("NOTRANS");
                    int ke = r.GetInt("SETORANKE");
                    var kurang = r.GetDecimal("KEKURANGAN");
                    var jth = r.GetString("TGLSETOR").Split('T')[0];
                    sum += kurang;
                    var chk = new CheckBox { Content = $"{no} · Ke-{ke} (Jth {jth})", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
                    var amt = new NumberBox { Width = 125, Minimum = 0, Value = (double)kurang };
                    var g = new Grid { ColumnSpacing = 8 };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.Children.Add(chk);
                    Grid.SetColumn(amt, 1);
                    g.Children.Add(amt);
                    rowsPanel.Children.Add(g);
                    selectedItems.Add((no, ke, chk, amt));
                }
                totalText.Text = $"Total Kekurangan: Rp {sum.ToString("N0", IdCulture)} ({res.Data.Count} cicilan)";
            };

            var body = new StackPanel { Spacing = 10, MinWidth = 460, Children = { supCombo, totalText, new ScrollViewer { MaxHeight = 320, Content = rowsPanel } } };
            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = "Pelunasan Hutang Multi-Faktur", Content = body, PrimaryButtonText = "Bayar Terpilih", CloseButtonText = "Tutup" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                var payload = selectedItems.Where(x => x.Chk.IsChecked == true && !double.IsNaN(x.Amt.Value) && x.Amt.Value > 0)
                    .Select(x => new { notrans = x.Notrans, setoranKe = x.Ke, jmlBayar = (decimal)x.Amt.Value, potongan = 0m, keterangan = "Pelunasan multi-faktur" })
                    .ToList();
                if (payload.Count == 0) return;
                var res = await ViewModel.ApiClient.PostAsync("/api/purchasing/payables/batch-pay", new { items = payload });
                if (res.Success) { ViewModel.StatusMessage = $"{payload.Count} cicilan hutang berhasil dibayar (USR_LOG)."; await ViewModel.LoadAsync(); }
                else ViewModel.ErrorMessage = res.Error ?? "Gagal memproses pelunasan.";
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BatchPaySupplier_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowPurchaseDialogAsync()
    {
        await ViewModel.EnsureSuppliersLoadedAsync();
        var supList = ViewModel.Suppliers.Where(s => !string.IsNullOrEmpty(s.Kode)).ToList();
        var isPo = new CheckBox { Content = "Simpan sebagai Purchase Order (PO Menunggu)", IsChecked = true };
        var pemasok = new ComboBox { Header = "Pemasok", ItemsSource = supList, DisplayMemberPath = "Nama", HorizontalAlignment = HorizontalAlignment.Stretch };
        if (supList.Count > 0) pemasok.SelectedIndex = 0;
        var gudang = new ComboBox { Header = "Gudang", ItemsSource = ViewModel.Warehouses, DisplayMemberPath = "Nama", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var caraBayar = new ComboBox { Header = "Cara Bayar", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        caraBayar.Items.Add("Tunai"); caraBayar.Items.Add("Kredit"); caraBayar.Items.Add("Transfer");

        var itemsPanel = new StackPanel { Spacing = 6 };
        var itemLines = new List<(string Kode, string Nama, NumberBox Qty, NumberBox Hrg, StackPanel Row)>();
        var totalLbl = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = "Total: Rp 0" };

        void Recalc()
        {
            decimal t = 0;
            foreach (var l in itemLines)
                t += (decimal)(double.IsNaN(l.Qty.Value) ? 0 : l.Qty.Value) * (decimal)(double.IsNaN(l.Hrg.Value) ? 0 : l.Hrg.Value);
            totalLbl.Text = $"Total ({itemLines.Count} item): Rp {t.ToString("N0", IdCulture)}";
        }

        void AddItemRow(string kode, string nama, decimal qty, decimal hrg)
        {
            var qBox = new NumberBox { Width = 78, Minimum = 1, Value = (double)Math.Max(1, qty) };
            var hBox = new NumberBox { Width = 110, Minimum = 0, Value = (double)Math.Max(0, hrg) };
            qBox.ValueChanged += (_, _) => Recalc();
            hBox.ValueChanged += (_, _) => Recalc();
            var del = new Button
            {
                Content = new FontIcon
                {
                    Glyph = "\uE711",
                    FontSize = 12,
                    FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as Microsoft.UI.Xaml.Media.FontFamily
                },
                Padding = new Thickness(6, 4, 6, 4)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(new TextBlock { Width = 160, VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Text = $"{kode} · {nama}", TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(qBox); row.Children.Add(hBox); row.Children.Add(del);
            var entry = (kode, nama, qBox, hBox, row);
            del.Click += (_, _) => { itemLines.Remove(entry); itemsPanel.Children.Remove(row); Recalc(); };
            itemLines.Add(entry);
            itemsPanel.Children.Add(row);
            Recalc();
        }

        var addKode = new TextBox { PlaceholderText = "Kode / PLU barang...", Width = 160 };
        var addBtn = new Button { Content = "+ Item" };
        addBtn.Click += async (_, _) =>
        {
            var k = addKode.Text.Trim();
            if (string.IsNullOrEmpty(k)) return;
            var scan = await ViewModel.ApiClient.ScanItemAsync(k);
            if (scan.Success && scan.Data is not null)
                AddItemRow(scan.Data.KodeBarang, scan.Data.NamaBarang, 1, scan.Data.HrgBeli);
            else
                AddItemRow(k, k, 1, 0);
            addKode.Text = string.Empty;
        };

        var minStockBtn = new Button { Content = "Cari Stok Minimum" };
        minStockBtn.Click += async (_, _) =>
        {
            var supKode = (pemasok.SelectedItem as FilterOption)?.Kode ?? "";
            var ep = string.IsNullOrEmpty(supKode) ? "/api/purchasing/low-stock-suggestions" : $"/api/purchasing/low-stock-suggestions?supplier={Uri.EscapeDataString(supKode)}";
            var res = await ViewModel.ApiClient.GetRowsAsync(ep);
            if (!res.Success || res.Data is null) return;
            foreach (var r in res.Data.Take(40))
            {
                var kd = r.GetString("KODE_BARANG");
                if (itemLines.Any(x => string.Equals(x.Kode, kd, StringComparison.OrdinalIgnoreCase))) continue;
                AddItemRow(kd, r.GetString("NAMA_BARANG"), r.GetDecimal("SUGGEST_QTY"), r.GetDecimal("HRG_BELI"));
            }
        };

        var addBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { addKode, addBtn, minStockBtn } };
        var topGrid = new Grid { ColumnSpacing = 8 };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.Children.Add(pemasok);
        Grid.SetColumn(gudang, 1);
        topGrid.Children.Add(gudang);

        var body = new StackPanel { Spacing = 8, MinWidth = 490, Children = { isPo, topGrid, caraBayar, addBar, new ScrollViewer { MaxHeight = 260, Content = itemsPanel }, totalLbl } };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Buat PO / Penerimaan Barang Baru", Content = body, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && itemLines.Count > 0 && pemasok.SelectedItem is FilterOption sp)
        {
            var bayar = caraBayar.SelectedItem?.ToString() ?? "Tunai";
            var reqItems = itemLines.Select(l => new PurchaseItemRequest
            {
                KodeBarang = l.Kode,
                Qty = (decimal)(double.IsNaN(l.Qty.Value) ? 1 : l.Qty.Value),
                HargaBeli = (decimal)(double.IsNaN(l.Hrg.Value) ? 0 : l.Hrg.Value)
            }).ToList();
            var total = reqItems.Sum(x => x.Qty * x.HargaBeli);
            await ViewModel.CreatePurchaseAsync(new CreatePurchaseRequest
            {
                IsOrderOnly = isPo.IsChecked == true,
                KodePemasok = sp.Kode,
                KodeGudang = (gudang.SelectedItem as FilterOption)?.Kode ?? "GD01",
                CaraBayar = bayar,
                JmlBayar = bayar == "Tunai" ? total : 0,
                JmlCicilan = bayar == "Kredit" ? 1 : 0,
                Items = reqItems
            });
        }
    }

    private async Task ShowReturnDialogAsync()
    {
        var refNo = new TextBox { Header = "No. Pembelian Asal", PlaceholderText = "TB..." };
        var gudang = new ComboBox { Header = "Gudang", ItemsSource = ViewModel.Warehouses, DisplayMemberPath = "Nama", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var kodeBrg = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty Retur", Value = 1, Minimum = 1 };
        var panel = new StackPanel { Spacing = 8, Children = { refNo, gudang, kodeBrg, qty } };

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Retur Pembelian", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(refNo.Text) && !string.IsNullOrWhiteSpace(kodeBrg.Text))
        {
            await ViewModel.CreateReturnAsync(new PurchaseReturnRequest
            {
                NoRefPembelian = refNo.Text.Trim(),
                KodeGudang = (gudang.SelectedItem as FilterOption)?.Kode ?? "GD01",
                Items = [new QtyItemRequest { KodeBarang = kodeBrg.Text.Trim(), Qty = (decimal)qty.Value }]
            });
        }
    }

    private async Task ShowGiroDialogAsync()
    {
        var noBg = new TextBox { Header = "Nomor Giro / Cek" };
        var jml = new NumberBox { Header = "Nominal", Value = 0 };
        var noRef = new TextBox { Header = "No. Referensi (Opsional)" };
        var ket = new TextBox { Header = "Keterangan" };
        var panel = new StackPanel { Spacing = 8, Children = { noBg, jml, noRef, ket } };

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Catat Bilyet Giro / Cek", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(noBg.Text))
            await ViewModel.CreateGiroAsync(new GiroRequest { NoBg = noBg.Text.Trim(), JmlBg = (decimal)jml.Value, NoRef = noRef.Text.Trim(), Keterangan = ket.Text.Trim() });
    }

    // Multi-Select & Bulk Actions
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is PurchasingRowModel r) chk.IsChecked = ViewModel.IsRowSelected(r.Nomor);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is PurchasingRowModel r) ViewModel.SetRowSelected(r, chk.IsChecked == true);
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetAllLoadedSelected(SelectAllChk.IsChecked == true);
        RefreshRowCheckboxes();
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearSelection();
        RefreshRowCheckboxes();
    }

    private void SyncSelectAllState()
    {
        if (ViewModel.Rows is null || ViewModel.Rows.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = ViewModel.Rows.Count(r => ViewModel.IsRowSelected(r.Nomor));
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == ViewModel.Rows.Count ? true : null;
    }

    private void RefreshRowCheckboxes()
    {
        foreach (var item in RowsList.Items)
            if (RowsList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb && cb.Tag is PurchasingRowModel r)
                cb.IsChecked = ViewModel.IsRowSelected(r.Nomor);
    }

    private static CheckBox? FindCheckBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var c = VisualTreeHelper.GetChild(parent, i);
            if (c is CheckBox cb) return cb;
            var f = FindCheckBox(c);
            if (f is not null) return f;
        }
        return null;
    }

    private async void BulkReceivePo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedCount == 0) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Terima PO Massal (GRN)", $"Terima semua PO Menunggu di antara {ViewModel.SelectedCount:N0} transaksi terpilih ke gudang utama?", ViewModel.SelectedCount, "Terima PO")) return;
            var wh = ViewModel.Warehouses.FirstOrDefault()?.Kode ?? "GD01";
            await ViewModel.BulkReceiveSelectedOrdersAsync(wh);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BulkReceivePo_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkDeletePo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedCount == 0) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus PO Menunggu Massal", $"Hapus PO Menunggu di antara {ViewModel.SelectedCount:N0} transaksi terpilih? Pembelian yang sudah diterima tidak akan disentuh.", ViewModel.SelectedCount, "Hapus PO")) return;
            await ViewModel.BulkDeleteSelectedPendingOrdersAsync();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BulkDeletePo_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await ViewModel.ExportSelectedCsvAsync();
            if (!string.IsNullOrWhiteSpace(path)) ViewModel.StatusMessage = $"CSV disimpan: {path}";
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ExportCsv_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}
