using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Dialogs;

public sealed partial class ReceivablePaymentDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly string? _presetNotrans;
    private readonly List<ReceivableRow> _rows = [];
    private readonly List<FilterOption> _banks = [];
    private bool _banksLoaded;

    private sealed class ReceivableRow
    {
        public string Notrans { get; set; } = string.Empty;
        public string TglTrans { get; set; } = string.Empty;
        public int SetoranKe { get; set; }
        public string TglJthTempo { get; set; } = string.Empty;
        public bool IsOverdue { get; set; }
        public decimal JmlTagihan { get; set; }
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

    public ReceivablePaymentDialog(
        IKasirApiClient apiClient,
        IEnumerable<FilterOption> customers,
        string kasirName,
        string? presetCustomerCode = null,
        string? presetNotrans = null)
    {
        _apiClient = apiClient;
        _presetNotrans = string.IsNullOrWhiteSpace(presetNotrans) ? null : presetNotrans.Trim();
        InitializeComponent();

        KasirBox.Text = kasirName;
        TglBayarPicker.Date = DateTimeOffset.Now;

        var custList = customers.Where(c => !string.IsNullOrWhiteSpace(c.Kode)).ToList();
        CustomerCombo.ItemsSource = custList;
        CustomerCombo.SelectedItem = custList.FirstOrDefault(c => string.Equals(c.Kode, presetCustomerCode, StringComparison.OrdinalIgnoreCase)) ?? custList.FirstOrDefault();

        PrimaryButtonClick += OnSaveClick;
        SecondaryButtonClick += OnResetClick;
        Loaded += async (_, _) =>
        {
            await EnsureBanksLoadedAsync();
            await LoadReceivablesAsync();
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
    }

    private void CaraBayarCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CashHintText is null || NonCashPanel is null) return;
        var mode = (CaraBayarCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tunai";
        CashHintText.Visibility = mode == "Tunai" ? Visibility.Visible : Visibility.Collapsed;
        NonCashPanel.Visibility = mode != "Tunai" ? Visibility.Visible : Visibility.Collapsed;
        if (CashGroupCombo is not null)
            CashGroupCombo.SelectedIndex = mode == "Tunai" ? 0 : 1;
    }

    private async void CustomerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        await LoadReceivablesAsync();
    }

    private async Task LoadReceivablesAsync()
    {
        ErrorBar.IsOpen = false;
        _rows.Clear();
        RowsPanel.Children.Clear();

        if (CustomerCombo.SelectedItem is not FilterOption cust || string.IsNullOrWhiteSpace(cust.Kode))
        {
            RecalcTotals();
            return;
        }

        var res = await _apiClient.GetReceivablesByCustomerAsync(cust.Kode);
        if (!res.Success || res.Data is null)
        {
            ErrorBar.Message = res.Error ?? "Gagal memuat daftar piutang pelanggan.";
            ErrorBar.IsOpen = true;
            RecalcTotals();
            return;
        }

        var today = DateTime.Today;
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS", "");
            if (string.IsNullOrWhiteSpace(no)) continue;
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

            _rows.Add(new ReceivableRow
            {
                Notrans = no,
                TglTrans = tgl,
                SetoranKe = ke,
                TglJthTempo = jth,
                IsOverdue = isOverdue,
                JmlTagihan = jml,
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
                Text = "Tidak ada piutang / cicilan yang belum lunas untuk pelanggan ini.",
                Opacity = 0.7,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 24, 0, 0)
            });
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];

            var potBox = new NumberBox { Minimum = 0, Value = (double)row.Potongan, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            var dendaBox = new NumberBox { Minimum = 0, Value = (double)row.Denda, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            var payBox = new NumberBox { Minimum = 0, Maximum = (double)row.MaxBayar, Value = (double)row.Bayar, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };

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

            potBox.ValueChanged += (_, _) => { row.Potongan = double.IsNaN(potBox.Value) ? 0m : Math.Max(0m, (decimal)potBox.Value); RefreshMax(); };
            dendaBox.ValueChanged += (_, _) => { row.Denda = double.IsNaN(dendaBox.Value) ? 0m : Math.Max(0m, (decimal)dendaBox.Value); RefreshMax(); };
            payBox.ValueChanged += (_, _) => { if (syncing) return; row.Bayar = double.IsNaN(payBox.Value) ? 0m : Math.Clamp((decimal)payBox.Value, 0m, row.MaxBayar); RecalcTotals(); };

            row.PotBox = potBox;
            row.DendaBox = dendaBox;
            row.PayBox = payBox;

            var fullBtn = new Button { Content = "Lunas", Padding = new Thickness(7, 3, 7, 3), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
            fullBtn.Click += (_, _) =>
            {
                row.Bayar = row.MaxBayar;
                payBox.Value = (double)row.Bayar;
                RecalcTotals();
            };

            var grid = new Grid { ColumnSpacing = 6, Padding = new Thickness(8, 5, 8, 5) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });

            void Add(UIElement el, int col) { Grid.SetColumn((FrameworkElement)el, col); grid.Children.Add(el); }

            Add(new TextBlock { Text = (i + 1).ToString(), VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5, Opacity = 0.7 }, 0);
            var noStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            noStack.Children.Add(new TextBlock { Text = row.Notrans, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            noStack.Children.Add(new TextBlock { Text = row.TglTrans, FontSize = 10, Opacity = 0.65 });
            Add(noStack, 1);
            Add(new TextBlock { Text = $"#{row.SetoranKe}", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 11.5 }, 2);

            var dueStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            dueStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(row.TglJthTempo) ? "-" : row.TglJthTempo,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = row.IsOverdue ? new SolidColorBrush(Colors.IndianRed) : null
            });
            if (row.IsOverdue)
                dueStack.Children.Add(new TextBlock { Text = "Lewat Tempo", FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Colors.IndianRed) });
            Add(dueStack, 3);

            Add(new TextBlock { Text = $"Rp {row.Kekurangan.ToString("N0", IdCulture)}", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, 4);
            Add(potBox, 5);
            Add(dendaBox, 6);
            Add(payBox, 7);
            Add(fullBtn, 8);

            var border = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(40, 128, 128, 128)),
                Child = grid
            };
            RowsPanel.Children.Add(border);
        }
    }

    private void AllocateFifo_Click(object sender, RoutedEventArgs e)
    {
        decimal budget = double.IsNaN(FifoAmountBox.Value) ? 0m : Math.Max(0m, (decimal)FifoAmountBox.Value);
        if (budget <= 0m) return;
        foreach (var r in _rows)
        {
            decimal take = Math.Min(budget, r.MaxBayar);
            r.Bayar = take;
            if (r.PayBox is not null) r.PayBox.Value = (double)take;
            budget -= take;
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
        foreach (var r in _rows)
        {
            r.Potongan = 0m;
            r.Denda = 0m;
            r.Bayar = 0m;
            if (r.PotBox is not null) r.PotBox.Value = 0;
            if (r.DendaBox is not null) r.DendaBox.Value = 0;
            if (r.PayBox is not null) { r.PayBox.Maximum = (double)r.MaxBayar; r.PayBox.Value = 0; }
        }
        RecalcTotals();
    }

    private void RecalcTotals()
    {
        decimal totPiutang = _rows.Sum(r => r.Kekurangan);
        decimal totPot = _rows.Sum(r => r.Potongan);
        decimal totDenda = _rows.Sum(r => r.Denda);
        decimal totBayar = _rows.Sum(r => r.Bayar);
        decimal sisa = Math.Max(0m, (totPiutang + totDenda) - (totBayar + totPot));

        TotalPiutangText.Text = $"Rp {totPiutang.ToString("N0", IdCulture)}";
        TotalAdjText.Text = $"Rp {totPot.ToString("N0", IdCulture)} / Rp {totDenda.ToString("N0", IdCulture)}";
        TotalBayarText.Text = $"Rp {totBayar.ToString("N0", IdCulture)}";
        SisaPiutangText.Text = $"Rp {sisa.ToString("N0", IdCulture)}";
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
            string? kodeBank = cara != "Tunai" ? (BankCombo.SelectedItem as FilterOption)?.Kode : null;
            string? noRef = cara != "Tunai" && !string.IsNullOrWhiteSpace(NoRefBox.Text) ? NoRefBox.Text.Trim() : null;
            var tglBayar = (TglBayarPicker.Date?.DateTime ?? DateTime.Today).Date;
            var note = CatatanBox.Text?.Trim();
            var autoCash = AutoCashCheck.IsChecked == true;
            var cashGroup = (CashGroupCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? (cara == "Tunai" ? "Kantor" : "Bank");

            var req = new BatchReceivablePayRequestDto
            {
                AutoPostToCashBook = autoCash,
                CashBookGroup = cashGroup,
                Items = toPay.Select(r => new BatchReceivablePayItemDto
                {
                    Notrans = r.Notrans,
                    SetoranKe = r.SetoranKe,
                    JmlBayar = r.Bayar,
                    Potongan = r.Potongan,
                    Denda = r.Denda,
                    CaraBayar = cara,
                    TglBayar = tglBayar,
                    KodeBank = kodeBank,
                    NoRef = noRef,
                    Keterangan = string.IsNullOrWhiteSpace(note) ? null : note
                }).ToList()
            };

            var res = await _apiClient.BatchPayReceivablesAsync(req);
            if (!res.Success)
            {
                ErrorBar.Message = res.Error ?? "Gagal menyimpan pembayaran piutang.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }

            LastPaidNotrans = toPay[0].Notrans;
            ResultMessage = $"Pembayaran {toPay.Count} cicilan/nota via {cara} (Rp {toPay.Sum(x => x.Bayar):N0}) berhasil disimpan.";
            SavedSuccessfully = true;
        }
        finally
        {
            def.Complete();
        }
    }
}

