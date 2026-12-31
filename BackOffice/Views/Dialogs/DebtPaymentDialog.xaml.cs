using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Infrastructure.Api;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Dialogs;

public sealed partial class DebtPaymentDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly string? _presetNotrans;
    private readonly List<DebtRow> _rows = [];
    private readonly List<FilterOption> _banks = [];
    private bool _banksLoaded;

    private sealed class DebtRow
    {
        public string Notrans { get; set; } = string.Empty;
        public string NoFaktur { get; set; } = string.Empty;
        public string TglTrans { get; set; } = string.Empty;
        public int SetoranKe { get; set; }
        public string TglJthTempo { get; set; } = string.Empty;
        public bool IsOverdue { get; set; }
        public decimal JmlHutang { get; set; }
        public decimal Terbayar { get; set; }
        public decimal Kekurangan { get; set; }
        public decimal Potongan { get; set; }
        public decimal Denda { get; set; }
        public decimal Bayar { get; set; }
        public decimal MaxBayar => Math.Max(0m, Kekurangan + Denda - Potongan);
        public NumberBox? PotBox { get; set; }
        public NumberBox? DendaBox { get; set; }
        public NumberBox? PayBox { get; set; }
    }

    public bool SavedSuccessfully { get; private set; }
    public string? ResultMessage { get; private set; }
    public string? LastPaidNotrans { get; private set; }

    public DebtPaymentDialog(
        IKasirApiClient apiClient,
        IEnumerable<FilterOption> suppliers,
        string kasirName,
        string? presetSupplierCode = null,
        string? presetNotrans = null)
    {
        _apiClient = apiClient;
        _presetNotrans = string.IsNullOrWhiteSpace(presetNotrans) ? null : presetNotrans.Trim();
        InitializeComponent();

        KasirBox.Text = kasirName;
        TglBayarPicker.Date = DateTimeOffset.Now;
        TglBgPicker.Date = DateTimeOffset.Now.AddDays(30);

        var supList = suppliers.Where(s => !string.IsNullOrWhiteSpace(s.Kode)).ToList();
        SupplierCombo.ItemsSource = supList;
        SupplierCombo.SelectedItem = supList.FirstOrDefault(s => string.Equals(s.Kode, presetSupplierCode, StringComparison.OrdinalIgnoreCase)) ?? supList.FirstOrDefault();

        PrimaryButtonClick += OnSaveClick;
        SecondaryButtonClick += OnResetClick;
        Loaded += async (_, _) =>
        {
            await EnsureBanksLoadedAsync();
            await LoadPayablesAsync();
        };
    }

    private async Task EnsureBanksLoadedAsync()
    {
        if (_banksLoaded) return;
        _banksLoaded = true;
        _banks.Clear();
        var res = await _apiClient.GetRowsAsync("/api/master/banks");
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                var kd = r.GetString("KODE_BANK", r.GetString("kodeBank", ""));
                if (string.IsNullOrWhiteSpace(kd)) continue;
                var nm = r.GetString("NAMA_BANK", r.GetString("namaBank", kd));
                _banks.Add(new FilterOption(kd, nm));
            }
        }
        if (_banks.Count == 0)
            _banks.Add(new FilterOption("BCA", "BCA"));
        BankCombo.ItemsSource = _banks;
        BankCombo.SelectedIndex = 0;
        GiroBankCombo.ItemsSource = _banks;
        GiroBankCombo.SelectedIndex = 0;
    }

    private void CaraBayarCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CashHintText is null || NonCashPanel is null || GiroPanel is null) return;
        var mode = (CaraBayarCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tunai";
        CashHintText.Visibility = mode == "Tunai" ? Visibility.Visible : Visibility.Collapsed;
        NonCashPanel.Visibility = mode == "Transfer" ? Visibility.Visible : Visibility.Collapsed;
        GiroPanel.Visibility = mode == "Giro" ? Visibility.Visible : Visibility.Collapsed;

        if (AutoCashCheck is not null && CashGroupCombo is not null)
        {
            if (mode == "Giro")
            {
                AutoCashCheck.IsChecked = false;
                AutoCashCheck.IsEnabled = false;
                CashGroupCombo.IsEnabled = false;
            }
            else
            {
                AutoCashCheck.IsEnabled = true;
                CashGroupCombo.IsEnabled = true;
                CashGroupCombo.SelectedIndex = mode == "Transfer" ? 1 : 0;
            }
        }
    }

    private async void SupplierCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        await LoadPayablesAsync();
    }

    private async Task LoadPayablesAsync()
    {
        ErrorBar.IsOpen = false;
        _rows.Clear();
        RowsPanel.Children.Clear();

        if (SupplierCombo.SelectedItem is not FilterOption sup || string.IsNullOrWhiteSpace(sup.Kode))
        {
            RecalcTotals();
            return;
        }

        var res = await _apiClient.GetRowsAsync($"/api/purchasing/payables/by-supplier/{Uri.EscapeDataString(sup.Kode)}");
        if (!res.Success || res.Data is null)
        {
            ErrorBar.Message = res.Error ?? "Gagal memuat daftar hutang pemasok.";
            ErrorBar.IsOpen = true;
            RecalcTotals();
            return;
        }

        var today = DateTime.Today;
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS", "");
            if (string.IsNullOrWhiteSpace(no)) continue;
            var noFak = r.GetString("NOFAKTUR", "");
            var tgl = r.GetString("TGL_TRANS", "").Split('T')[0];
            var jth = r.GetString("TGLSETOR", "").Split('T')[0];
            var ke = r.GetInt("SETORANKE");
            var jml = r.GetDecimal("JMLBAYAR");
            var terbayar = r.GetDecimal("JMLTERBAYAR");
            var potLama = r.GetDecimal("POTONGAN");
            var dendaLama = r.GetDecimal("DENDA");
            var kurang = r.GetDecimal("KEKURANGAN");
            if (kurang <= 0m) kurang = Math.Max(0m, (jml + dendaLama) - (terbayar + potLama));
            if (kurang <= 0m) continue;

            bool isOverdue = DateTime.TryParse(jth, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtJth) && dtJth.Date < today;
            bool presetMatch = _presetNotrans is not null && string.Equals(no, _presetNotrans, StringComparison.OrdinalIgnoreCase);

            _rows.Add(new DebtRow
            {
                Notrans = no,
                NoFaktur = string.Equals(noFak, no, StringComparison.OrdinalIgnoreCase) ? string.Empty : noFak,
                TglTrans = tgl,
                SetoranKe = ke,
                TglJthTempo = jth,
                IsOverdue = isOverdue,
                JmlHutang = jml,
                Terbayar = terbayar,
                Kekurangan = kurang,
                Bayar = presetMatch ? kurang : 0m
            });
        }

        RebuildRows();
        RecalcTotals();
    }

    private void RebuildRows()
    {
        RowsPanel.Children.Clear();
        if (_rows.Count == 0)
        {
            RowsPanel.Children.Add(new TextBlock
            {
                Text = "Tidak ada hutang / cicilan yang belum lunas untuk pemasok ini.",
                Opacity = 0.7,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 24, 0, 0)
            });
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];

            var potBox = new NumberBox
            {
                Minimum = 0,
                Value = (double)row.Potongan,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden
            };
            var dendaBox = new NumberBox
            {
                Minimum = 0,
                Value = (double)row.Denda,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden
            };
            var payBox = new NumberBox
            {
                Minimum = 0,
                Maximum = (double)row.MaxBayar,
                Value = (double)row.Bayar,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden
            };

            bool syncing = false;
            void RefreshMax()
            {
                if (syncing) return;
                syncing = true;
                try
                {
                    payBox.Maximum = (double)row.MaxBayar;
                    if (row.Bayar > row.MaxBayar)
                    {
                        row.Bayar = row.MaxBayar;
                        payBox.Value = (double)row.Bayar;
                    }
                }
                finally { syncing = false; }
                RecalcTotals();
            }

            potBox.ValueChanged += (_, _) =>
            {
                row.Potongan = double.IsNaN(potBox.Value) ? 0m : Math.Max(0m, (decimal)potBox.Value);
                RefreshMax();
            };
            dendaBox.ValueChanged += (_, _) =>
            {
                row.Denda = double.IsNaN(dendaBox.Value) ? 0m : Math.Max(0m, (decimal)dendaBox.Value);
                RefreshMax();
            };
            payBox.ValueChanged += (_, _) =>
            {
                if (syncing) return;
                row.Bayar = double.IsNaN(payBox.Value) ? 0m : Math.Clamp((decimal)payBox.Value, 0m, row.MaxBayar);
                RecalcTotals();
            };

            row.PotBox = potBox;
            row.DendaBox = dendaBox;
            row.PayBox = payBox;

            var fullBtn = new Button { Content = "Lunas", Padding = new Thickness(7, 3, 7, 3), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
            fullBtn.Click += (_, _) =>
            {
                row.Bayar = row.MaxBayar;
                syncing = true;
                payBox.Value = (double)row.Bayar;
                syncing = false;
                RecalcTotals();
            };

            var grid = new Grid { ColumnSpacing = 6, Padding = new Thickness(8, 3, 8, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });

            grid.Children.Add(new TextBlock { Text = (i + 1).ToString(), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 });

            var refStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            refStack.Children.Add(new TextBlock { Text = row.Notrans, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrWhiteSpace(row.NoFaktur))
                refStack.Children.Add(new TextBlock { Text = $"Faktur: {row.NoFaktur}", FontSize = 10, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(refStack, 1);
            grid.Children.Add(refStack);

            var c2 = new TextBlock { Text = row.SetoranKe.ToString(), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c2, 2);
            grid.Children.Add(c2);

            var jthStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            jthStack.Children.Add(new TextBlock
            {
                Text = row.TglJthTempo,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = row.IsOverdue ? new SolidColorBrush(ColorHelper.FromArgb(255, 239, 83, 80)) : null,
                FontWeight = row.IsOverdue ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal
            });
            if (row.IsOverdue)
            {
                jthStack.Children.Add(new Border
                {
                    Padding = new Thickness(5, 0, 5, 1),
                    CornerRadius = new CornerRadius(4),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Background = new SolidColorBrush(ColorHelper.FromArgb(55, 239, 83, 80)),
                    Child = new TextBlock { Text = "Lewat Tempo", FontSize = 9, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 239, 83, 80)) }
                });
            }
            Grid.SetColumn(jthStack, 3);
            grid.Children.Add(jthStack);

            var c4 = new TextBlock { Text = $"Rp {row.Kekurangan.ToString("N0", IdCulture)}", FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c4, 4);
            grid.Children.Add(c4);

            Grid.SetColumn(potBox, 5);
            grid.Children.Add(potBox);
            Grid.SetColumn(dendaBox, 6);
            grid.Children.Add(dendaBox);
            Grid.SetColumn(payBox, 7);
            grid.Children.Add(payBox);
            Grid.SetColumn(fullBtn, 8);
            grid.Children.Add(fullBtn);

            RowsPanel.Children.Add(grid);
        }
    }

    private void AllocateFifo_Click(object sender, RoutedEventArgs e)
    {
        decimal budget = double.IsNaN(FifoAmountBox.Value) ? 0m : Math.Max(0m, (decimal)FifoAmountBox.Value);
        if (budget <= 0m) return;

        decimal remaining = budget;
        foreach (var r in _rows)
        {
            var alloc = Math.Min(remaining, r.MaxBayar);
            r.Bayar = alloc;
            if (r.PayBox is not null) r.PayBox.Value = (double)alloc;
            remaining = Math.Max(0m, remaining - alloc);
        }
        RecalcTotals();
    }

    private void PayAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows)
        {
            r.Bayar = r.MaxBayar;
            if (r.PayBox is not null) r.PayBox.Value = (double)r.Bayar;
        }
        RecalcTotals();
    }

    private void OnResetClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        FifoAmountBox.Value = 0;
        foreach (var r in _rows)
        {
            r.Potongan = 0m;
            r.Denda = 0m;
            r.Bayar = 0m;
            if (r.PotBox is not null) r.PotBox.Value = 0;
            if (r.DendaBox is not null) r.DendaBox.Value = 0;
            if (r.PayBox is not null)
            {
                r.PayBox.Maximum = (double)r.Kekurangan;
                r.PayBox.Value = 0;
            }
        }
        RecalcTotals();
    }

    private void RecalcTotals()
    {
        decimal totHutang = _rows.Sum(r => r.Kekurangan);
        decimal totPot = _rows.Sum(r => r.Potongan);
        decimal totDenda = _rows.Sum(r => r.Denda);
        decimal totBayar = _rows.Sum(r => r.Bayar);
        decimal sisa = Math.Max(0m, (totHutang + totDenda) - (totBayar + totPot));

        TotalHutangText.Text = $"Rp {totHutang.ToString("N0", IdCulture)}";
        TotalAdjText.Text = $"Rp {totPot.ToString("N0", IdCulture)} / Rp {totDenda.ToString("N0", IdCulture)}";
        TotalBayarText.Text = $"Rp {totBayar.ToString("N0", IdCulture)}";
        SisaHutangText.Text = $"Rp {sisa.ToString("N0", IdCulture)}";
    }

    private async void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var def = args.GetDeferral();
        try
        {
            ErrorBar.IsOpen = false;
            var toPay = _rows.Where(r => r.Bayar > 0m || r.Potongan > 0m).ToList();
            if (toPay.Count == 0)
            {
                ErrorBar.Message = "Isi minimal satu nominal pembayaran atau potongan > 0.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }

            var cara = (CaraBayarCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tunai";
            string? kodeBank = null;
            string? noRef = null;
            string? noBg = null;
            DateTime? tglBg = null;

            if (cara == "Transfer")
            {
                kodeBank = (BankCombo.SelectedItem as FilterOption)?.Kode;
                noRef = string.IsNullOrWhiteSpace(NoRefBox.Text) ? null : NoRefBox.Text.Trim();
            }
            else if (cara == "Giro")
            {
                kodeBank = (GiroBankCombo.SelectedItem as FilterOption)?.Kode;
                noBg = NoBgBox.Text?.Trim();
                tglBg = (TglBgPicker.Date?.DateTime ?? DateTime.Today.AddDays(30)).Date;
                if (string.IsNullOrWhiteSpace(noBg))
                {
                    ErrorBar.Message = "Nomor Bilyet Giro wajib diisi.";
                    ErrorBar.IsOpen = true;
                    args.Cancel = true;
                    return;
                }
            }

            var tglBayar = (TglBayarPicker.Date?.DateTime ?? DateTime.Today).Date;
            var note = CatatanBox.Text?.Trim();

            var autoCash = AutoCashCheck.IsChecked == true && cara != "Giro";
            var cashGroup = (CashGroupCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? (cara == "Transfer" ? "Bank" : "Kantor");

            var res = await _apiClient.PostAsync("/api/purchasing/payables/batch-pay", new
            {
                caraBayar = cara,
                tglBayar,
                kodeBank,
                noRef,
                noBg,
                tglBg,
                keterangan = note,
                autoPostToCashBook = autoCash,
                cashBookGroup = cashGroup,
                items = toPay.Select(r => new
                {
                    notrans = r.Notrans,
                    setoranKe = r.SetoranKe,
                    jmlBayar = r.Bayar,
                    potongan = r.Potongan,
                    denda = r.Denda,
                    keterangan = string.IsNullOrWhiteSpace(note) ? null : note
                }).ToList()
            });

            if (!res.Success)
            {
                ErrorBar.Message = res.Error ?? "Gagal menyimpan pembayaran hutang.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }

            LastPaidNotrans = toPay[0].Notrans;
            ResultMessage = $"Pembayaran {toPay.Count} cicilan/faktur via {cara} (Rp {toPay.Sum(x => x.Bayar):N0}) berhasil disimpan.";
            SavedSuccessfully = true;
        }
        finally
        {
            def.Complete();
        }
    }
}

