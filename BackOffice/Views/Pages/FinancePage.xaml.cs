using System.Globalization;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using BackOffice.Contracts.Services;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Views.Pages;

public sealed partial class FinancePage : Page
{
    private static readonly string[] JenisNeracaOptions =
    [
        "",
        "BIAYA OPERASIONAL",
        "BIAYA UMUM DAN ADMINISTRASI",
        "BIAYA LANGSUNG",
        "Biaya Gaji, Upah dan Lain-Lain",
        "PENDAPATAN NON OPERASIONAL",
        "PENDAPATAN dan MODAL"
    ];

    public FinancePageViewModel ViewModel { get; }

    public FinancePage()
    {
        ViewModel = Ioc.Default.GetRequiredService<FinancePageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private void SelectTab(int index)
    {
        foreach (var item in FinanceTabs.Items)
        {
            if (item.Tag is string t && t == index.ToString())
            {
                FinanceTabs.SelectedItem = item;
                break;
            }
        }
        ViewModel.SelectedTabIndex = index;
    }

    private void KpiCash_Click(object sender, RoutedEventArgs e) => SelectTab(0);
    private void KpiPayables_Click(object sender, RoutedEventArgs e) => SelectTab(2);
    private void KpiReceivables_Click(object sender, RoutedEventArgs e) => SelectTab(3);
    private void KpiGiroShift_Click(object sender, RoutedEventArgs e) => SelectTab(ViewModel.CanGiro ? 4 : 1);

    private void PettyJenisCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PettyJenisCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            ViewModel.PettyJenisFilter = tag;
    }

    private void DepositStatusCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DepositStatusCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            ViewModel.DepositStatusFilter = tag;
    }

    private void PayableFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PayableFilterCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            ViewModel.PayableFilter = tag;
    }

    private void ReceivableFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReceivableFilterCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            ViewModel.ReceivableFilter = tag;
    }

    private void GiroFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GiroFilterCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            ViewModel.GiroFilter = tag;
    }

    private async void DateFilter_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (ViewModel.IsPettyCashTab || ViewModel.IsDepositsTab)
            await ViewModel.LoadTabOnlyAsync();
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void PrimaryAction_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (ViewModel.SelectedTabIndex)
            {
                case 0: await ShowPettyCashDialogAsync(null); break;
                case 1: await ShowDepositDialogAsync(); break;
                case 2: await ShowDebtPaymentDialogAsync(null, null); break;
                case 3: await ShowReceivablePaymentDialogAsync(null, null); break;
                case 4: await ShowGiroDialogAsync(null); break;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "FinancePage.PrimaryAction_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void OpenShift_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var saldoBox = new NumberBox { Header = "Modal / Saldo Awal Laci (Rp)", Value = 0, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            var catBox = new TextBox { Header = "Catatan Shift (Opsional)", PlaceholderText = "Mis: Shift Pagi" };
            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(saldoBox);
            panel.Children.Add(catBox);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Buka Shift Kasir Baru",
                Content = panel,
                PrimaryButtonText = "Buka Shift",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Primary
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            {
                decimal awal = double.IsNaN(saldoBox.Value) ? 0m : Math.Max(0m, (decimal)saldoBox.Value);
                await ViewModel.OpenShiftAsync(awal, catBox.Text?.Trim());
            }
        }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void Transfer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dari = new ComboBox { Header = "Dari Kelompok Kas", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ViewModel.CashGroups, SelectedIndex = 0 };
            var ke = new ComboBox { Header = "Ke Kelompok Kas", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ViewModel.CashGroups, SelectedIndex = ViewModel.CashGroups.Count > 1 ? 1 : 0 };
            var nominal = new NumberBox { Header = "Nominal Mutasi (Rp)", Value = 0, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            var tgl = new CalendarDatePicker { Header = "Tanggal Mutasi", Date = DateTimeOffset.Now, HorizontalAlignment = HorizontalAlignment.Stretch };
            var ket = new TextBox { Header = "Keterangan", Text = "Mutasi Kas" };

            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(dari);
            panel.Children.Add(ke);
            panel.Children.Add(nominal);
            panel.Children.Add(tgl);
            panel.Children.Add(ket);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Mutasi Kas Antar Kelompok",
                Content = panel,
                PrimaryButtonText = "Proses Mutasi",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Primary
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            {
                var from = dari.SelectedItem?.ToString() ?? "Kantor";
                var to = ke.SelectedItem?.ToString() ?? "Bank";
                var nom = double.IsNaN(nominal.Value) ? 0m : (decimal)nominal.Value;
                if (nom <= 0m) { ViewModel.ErrorMessage = "Nominal mutasi harus lebih besar dari 0."; return; }
                if (from.Equals(to, StringComparison.OrdinalIgnoreCase)) { ViewModel.ErrorMessage = "Kelompok asal dan tujuan tidak boleh sama."; return; }

                await ViewModel.TransferCashAsync(new CashTransferRequestDto
                {
                    FromKelompok = from,
                    ToKelompok = to,
                    Nominal = nom,
                    Tgl = tgl.Date?.DateTime.Date ?? DateTime.Today,
                    Keterangan = string.IsNullOrWhiteSpace(ket.Text) ? $"Mutasi Kas {from} -> {to}" : ket.Text.Trim()
                });
            }
        }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async Task ShowPettyCashDialogAsync(FinanceRowModel? editRow)
    {
        bool isEdit = editRow is not null;
        var raw = editRow?.Raw;

        var kelBox = new ComboBox { Header = "Kelompok Kas", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ViewModel.CashGroups };
        kelBox.SelectedItem = isEdit ? (raw?.GetString("KELOMPOK", ViewModel.PettyGroup) ?? ViewModel.PettyGroup) : ViewModel.PettyGroup;

        var jenis = new ComboBox { Header = "Jenis Transaksi", HorizontalAlignment = HorizontalAlignment.Stretch };
        jenis.Items.Add("Masuk");
        jenis.Items.Add("Keluar");
        jenis.SelectedIndex = isEdit && (raw?.GetString("JENIS", "") ?? "").Equals("Keluar", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        decimal initNom = isEdit ? Math.Abs(editRow!.SortAmount1) : 0m;
        var nominal = new NumberBox { Header = "Nominal (Rp)", Value = (double)initNom, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
        var tgl = new CalendarDatePicker { Header = "Tanggal", HorizontalAlignment = HorizontalAlignment.Stretch, Date = editRow?.SortDate is DateTime d ? new DateTimeOffset(d) : DateTimeOffset.Now };
        var inv = new TextBox { Header = "No. Invoice / Bukti (Opsional)", Text = raw?.GetString("NOINVOICE", "") ?? "" };
        var jb = new TextBox { Header = "Kategori / Jenis Biaya (Opsional)", PlaceholderText = "Mis: Listrik, Gaji, ATK, Lain-lain", Text = raw?.GetString("JENIS_BIAYA", "") ?? "" };
        var jn = new ComboBox { Header = "Klasifikasi Neraca (Laba Rugi)", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = JenisNeracaOptions };
        string curJn = raw?.GetString("JENISNERACA", "") ?? "";
        jn.SelectedItem = JenisNeracaOptions.FirstOrDefault(x => x.Equals(curJn, StringComparison.OrdinalIgnoreCase)) ?? "";
        var ket = new TextBox { Header = "Keterangan *", Text = raw?.GetString("KETERANGAN", "") ?? "" };
        var alasan = new TextBox { Header = "Alasan Perubahan (Wajib untuk Audit Log) *", PlaceholderText = "Mis: Salah input nominal" };

        var panel = new StackPanel { Spacing = 8, MinWidth = 420 };
        panel.Children.Add(kelBox);
        panel.Children.Add(jenis);
        panel.Children.Add(nominal);
        panel.Children.Add(tgl);
        panel.Children.Add(inv);
        panel.Children.Add(jb);
        panel.Children.Add(jn);
        panel.Children.Add(ket);
        if (isEdit) panel.Children.Add(alasan);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = isEdit ? $"Ubah Transaksi Kas ({editRow!.RefCode})" : $"Catat Buku Kas ({ViewModel.PettyGroup})",
            Content = new ScrollViewer { Content = panel, MaxHeight = 520 },
            PrimaryButtonText = isEdit ? "Simpan Perubahan" : "Simpan",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            decimal nom = double.IsNaN(nominal.Value) ? 0m : (decimal)nominal.Value;
            if (nom <= 0m || string.IsNullOrWhiteSpace(ket.Text))
            {
                ViewModel.ErrorMessage = "Nominal (> 0) dan Keterangan wajib diisi.";
                return;
            }
            if (isEdit)
            {
                if (string.IsNullOrWhiteSpace(alasan.Text))
                {
                    ViewModel.ErrorMessage = "Alasan perubahan wajib diisi untuk audit log.";
                    return;
                }
                await ViewModel.UpdatePettyCashAsync(editRow!.Tid, new PettyCashUpdateRequestDto
                {
                    Kelompok = kelBox.SelectedItem?.ToString() ?? ViewModel.PettyGroup,
                    Jenis = jenis.SelectedItem?.ToString() ?? "Masuk",
                    Nominal = nom,
                    Tgl = tgl.Date?.DateTime.Date ?? DateTime.Today,
                    NoInvoice = inv.Text?.Trim(),
                    JenisBiaya = jb.Text?.Trim(),
                    JenisNeraca = jn.SelectedItem?.ToString(),
                    Keterangan = ket.Text.Trim(),
                    Alasan = alasan.Text.Trim()
                });
            }
            else
            {
                await ViewModel.SavePettyCashAsync(new PettyCashRequest
                {
                    Kelompok = kelBox.SelectedItem?.ToString() ?? ViewModel.PettyGroup,
                    Jenis = jenis.SelectedItem?.ToString() ?? "Masuk",
                    Nominal = nom,
                    Tgl = tgl.Date?.DateTime.Date ?? DateTime.Today,
                    NoInvoice = inv.Text?.Trim(),
                    JenisBiaya = jb.Text?.Trim(),
                    JenisNeraca = jn.SelectedItem?.ToString(),
                    Keterangan = ket.Text.Trim()
                });
            }
        }
    }

    private async void EditPetty_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { Tid: > 0 } row)
            await ShowPettyCashDialogAsync(row);
    }

    private async void DeletePetty_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { Tid: > 0 } row) return;
        var alasanBox = new TextBox { Header = "Alasan Penghapusan (Wajib untuk Audit Log) *", PlaceholderText = "Mis: Entri ganda / batal transaksi" };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = $"Hapus transaksi {row.RefCode} ({row.Col4})? Saldo buku kas akan dihitung ulang otomatis.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(alasanBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Konfirmasi Hapus Transaksi Kas",
            Content = panel,
            PrimaryButtonText = "Hapus",
            CloseButtonText = "Batal"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            if (string.IsNullOrWhiteSpace(alasanBox.Text))
            {
                ViewModel.ErrorMessage = "Alasan penghapusan wajib diisi.";
                return;
            }
            await ViewModel.DeletePettyCashAsync(row.Tid, alasanBox.Text.Trim());
        }
    }

    private async Task ShowDepositDialogAsync()
    {
        var api = Ioc.Default.GetRequiredService<IKasirApiClient>();
        string? activeNotrans = null;
        decimal saldoAwal = 0m, transTunai = 0m, serverKeluar = 0m;

        var activeRes = await api.GetActiveDepositAsync();
        if (activeRes.Success && activeRes.Data is not null)
        {
            activeNotrans = activeRes.Data.GetString("NOTRANS", activeRes.Data.GetString("notrans", ""));
            if (!string.IsNullOrWhiteSpace(activeNotrans) && activeNotrans != "-")
            {
                var sumRes = await api.GetDepositSummaryAsync(activeNotrans);
                if (sumRes.Success && sumRes.Data is { } sd)
                {
                    saldoAwal = sd.GetDecimal("saldoAwal");
                    if (saldoAwal == 0m) saldoAwal = sd.GetDecimal("SALDO_AWAL");
                    // Fix field mismatch: backend returns expectedTunai
                    transTunai = sd.GetDecimal("expectedTunai");
                    if (transTunai == 0m) transTunai = sd.GetDecimal("totalTunai");
                    if (transTunai == 0m) transTunai = sd.GetDecimal("TOTAL_TUNAI");
                    serverKeluar = sd.GetDecimal("totalKeluar");
                    if (serverKeluar == 0m) serverKeluar = sd.GetDecimal("TOTAL_KELUAR");
                }
            }
            else activeNotrans = null;
        }

        var dialog = new FinanceDepositDialog(activeNotrans, saldoAwal, transTunai, serverKeluar);
        if (await Ioc.Default.GetRequiredService<IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 760) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
        {
            if (await ViewModel.SaveDepositAsync(dialog.ResultRequest) && !string.IsNullOrWhiteSpace(activeNotrans))
                await OpenDepositPdfAsync(activeNotrans);
        }
    }

    private async Task ShowDebtPaymentDialogAsync(string? supplierCode, string? notrans)
    {
        var suppliers = await ViewModel.LoadSuppliersAsync();
        var dialog = new DebtPaymentDialog(Ioc.Default.GetRequiredService<IKasirApiClient>(), suppliers, ViewModel.CurrentKasirName, supplierCode, notrans);
        await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog, 1140);
        if (dialog.SavedSuccessfully)
        {
            ViewModel.StatusMessage = dialog.ResultMessage ?? "Pembayaran hutang berhasil disimpan.";
            await ViewModel.LoadAsync();
        }
    }

    private async Task ShowReceivablePaymentDialogAsync(string? customerCode, string? notrans)
    {
        var customers = await ViewModel.LoadCustomersAsync();
        var dialog = new ReceivablePaymentDialog(Ioc.Default.GetRequiredService<IKasirApiClient>(), customers, ViewModel.CurrentKasirName, customerCode, notrans);
        await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog, 1140);
        if (dialog.SavedSuccessfully)
        {
            ViewModel.StatusMessage = dialog.ResultMessage ?? "Pembayaran piutang berhasil disimpan.";
            await ViewModel.LoadAsync();
        }
    }

    private async void DetailPay_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { } row) return;
        if (ViewModel.IsPayablesTab) await ShowDebtPaymentDialogAsync(row.PartyCode, row.RefCode);
        else if (ViewModel.IsReceivablesTab) await ShowReceivablePaymentDialogAsync(row.PartyCode, row.RefCode);
    }

    private async void PayArInstallment_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { } row) return;
        await ShowReceivablePaymentDialogAsync(row.PartyCode, row.RefCode);
    }

    private async void PayApInstallment_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { } row) return;
        await ShowDebtPaymentDialogAsync(row.PartyCode, row.RefCode);
    }

    private async void DetailPdf_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow?.RefCode is not { Length: > 0 } no) return;
        if (ViewModel.IsDepositsTab) await OpenDepositPdfAsync(no);
        else if (ViewModel.IsPayablesTab) await OpenPayablePdfAsync(no);
        else if (ViewModel.IsReceivablesTab) await OpenReceivablePdfAsync(no);
    }

    private async Task ShowGiroDialogAsync(FinanceRowModel? editRow)
    {
        bool isEdit = editRow is not null;
        var raw = editRow?.Raw;
        var noBgBox = new TextBox { Header = "No. Bilyet Giro *", Text = editRow?.RefCode ?? "", IsReadOnly = isEdit };
        var nomBox = new NumberBox { Header = "Nominal BG (Rp) *", Value = (double)(editRow?.SortAmount1 ?? 0m), Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
        var jtPicker = new CalendarDatePicker { Header = "Tanggal Jatuh Tempo", HorizontalAlignment = HorizontalAlignment.Stretch, Date = editRow?.SortDate is DateTime d ? new DateTimeOffset(d) : DateTimeOffset.Now.AddDays(30) };
        var refBox = new TextBox { Header = "No. Referensi / Faktur", Text = raw?.GetString("NOREF", "") ?? "" };
        var ketBox = new TextBox { Header = "Keterangan", Text = raw?.GetString("KETERANGAN", "") ?? "" };

        var panel = new StackPanel { Spacing = 8, MinWidth = 380 };
        panel.Children.Add(noBgBox);
        panel.Children.Add(nomBox);
        panel.Children.Add(jtPicker);
        panel.Children.Add(refBox);
        panel.Children.Add(ketBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = isEdit ? $"Ubah Bilyet Giro ({editRow!.RefCode})" : "Tambah Bilyet Giro Baru",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            decimal nom = double.IsNaN(nomBox.Value) ? 0m : (decimal)nomBox.Value;
            if (string.IsNullOrWhiteSpace(noBgBox.Text) || nom <= 0m)
            {
                ViewModel.ErrorMessage = "No. Bilyet Giro dan Nominal (> 0) wajib diisi.";
                return;
            }
            var jt = (jtPicker.Date?.DateTime ?? DateTime.Today.AddDays(30)).Date;
            if (isEdit)
                await ViewModel.UpdateGiroAsync(editRow!.RefCode!, nom, jt, refBox.Text?.Trim(), ketBox.Text?.Trim());
            else
                await ViewModel.SaveGiroAsync(new GiroRequest { NoBg = noBgBox.Text.Trim(), JmlBg = nom, JatuhTempo = jt, NoRef = refBox.Text?.Trim(), Keterangan = ketBox.Text?.Trim() });
        }
    }

    private async void EditGiro_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { RefCode.Length: > 0 } row)
            await ShowGiroDialogAsync(row);
    }

    private async void ClearGiro_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { RefCode.Length: > 0 } row) return;
        var tglBox = new CalendarDatePicker { Header = "Tanggal Pencairan", Date = DateTimeOffset.Now, HorizontalAlignment = HorizontalAlignment.Stretch };
        var autoCheck = new CheckBox { Content = "Catat otomatis sebagai Kas Keluar di Buku Kas", IsChecked = true };
        var grpCombo = new ComboBox { Header = "Kelompok Kas", ItemsSource = ViewModel.CashGroups, SelectedItem = ViewModel.CashGroups.FirstOrDefault(g => g.Equals("Bank", StringComparison.OrdinalIgnoreCase)) ?? "Bank", HorizontalAlignment = HorizontalAlignment.Stretch };
        var catBox = new TextBox { Header = "Catatan Pencairan (Opsional)" };

        var panel = new StackPanel { Spacing = 8, MinWidth = 380 };
        panel.Children.Add(new TextBlock { Text = $"Cairkan Bilyet Giro {row.RefCode} senilai {row.Col4}?", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(tglBox);
        panel.Children.Add(autoCheck);
        panel.Children.Add(grpCombo);
        panel.Children.Add(catBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Konfirmasi Pencairan Bilyet Giro",
            Content = panel,
            PrimaryButtonText = "Cairkan Sekarang",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            await ViewModel.ClearGiroAsync(row.RefCode, new GiroClearRequestDto
            {
                TglCair = tglBox.Date?.DateTime.Date ?? DateTime.Today,
                AutoPostToCashBook = autoCheck.IsChecked == true,
                CashBookGroup = grpCombo.SelectedItem?.ToString() ?? "Bank",
                Catatan = catBox.Text?.Trim()
            });
        }
    }

    private async void DeleteGiro_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is not { RefCode.Length: > 0 } row) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Hapus Bilyet Giro",
            Content = $"Yakin menghapus Bilyet Giro {row.RefCode} ({row.Col4})?",
            PrimaryButtonText = "Hapus",
            CloseButtonText = "Batal"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            await ViewModel.DeleteGiroAsync(row.RefCode);
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary, SuggestedFileName = $"Keuangan_Tab{ViewModel.SelectedTabIndex}_{DateTime.Now:yyyyMMdd}" };
            picker.FileTypeChoices.Add("CSV", [".csv"]);
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            await global::Windows.Storage.FileIO.WriteTextAsync(file, ViewModel.BuildCurrentTabCsv());
            ViewModel.StatusMessage = $"Berhasil diekspor ke {file.Name}.";
        }
        catch (Exception ex) { ViewModel.ErrorMessage = $"Gagal ekspor CSV: {ex.Message}"; }
    }

    private async Task OpenDepositPdfAsync(string notrans)
    {
        var pdf = await Ioc.Default.GetRequiredService<IKasirApiClient>().DownloadDepositPdfAsync(notrans);
        OpenPdfResult(pdf, $"Setoran · {notrans}", $"Setoran_{notrans}.pdf", $"setoran:{notrans}", "Gagal mengunduh PDF bukti setoran kasir.");
    }

    private async Task OpenPayablePdfAsync(string notrans)
    {
        var pdf = await Ioc.Default.GetRequiredService<IKasirApiClient>().DownloadBytesAsync($"/api/purchasing/payables/{Uri.EscapeDataString(notrans)}/receipt-pdf");
        OpenPdfResult(pdf, $"Kartu Hutang · {notrans}", $"KartuHutang_{notrans}.pdf", $"hutang:{notrans}", "Gagal mengunduh PDF kartu hutang.");
    }

    private async Task OpenReceivablePdfAsync(string notrans)
    {
        var pdf = await Ioc.Default.GetRequiredService<IKasirApiClient>().DownloadReceivableReceiptPdfAsync(notrans);
        OpenPdfResult(pdf, $"Kartu Piutang · {notrans}", $"KartuPiutang_{notrans}.pdf", $"piutang:{notrans}", "Gagal mengunduh PDF kartu piutang.");
    }

    private void OpenPdfResult(ApiResponse<byte[]> pdf, string title, string fileName, string docKey, string fallbackErr)
    {
        if (pdf.Success && pdf.Data is { Length: > 0 })
        {
            Ioc.Default.GetRequiredService<IPdfViewerService>()
                .OpenPdfBytes(pdf.Data, title, fileName, PdfPrintProfile.DocumentA4, docKey);
        }
        else
        {
            ViewModel.ErrorMessage = pdf.Error ?? fallbackErr;
        }
    }
}
