using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public partial class PurchaseLineVm : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private bool _isSyncing;
    private readonly Action? _onChanged;

    [ObservableProperty] private int _index;
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _satuan = "PCS";
    [ObservableProperty] private decimal _stokAkhir;
    [ObservableProperty] private decimal _hrgBeliLama;
    [ObservableProperty] private decimal _qty = 1m;
    [ObservableProperty] private decimal _hrgBeli;
    [ObservableProperty] private decimal _markupPercent;
    [ObservableProperty] private decimal _hrgJual;
    [ObservableProperty] private decimal _discPercent;
    [ObservableProperty] private DateTimeOffset? _expDate;

    public List<PriceLevelDto> Levels { get; set; } = [];
    public List<PriceTierDto> Tiers { get; set; } = [];

    public decimal DiskonNominal => Math.Round(Math.Max(0m, Qty * HrgBeli) * Math.Clamp(DiscPercent, 0m, 100m) / 100m, 0);
    public decimal SubTotal => Math.Max(0m, (Qty * HrgBeli) - DiskonNominal);
    public bool IsMarginNegative => HrgJual > 0m && HrgJual < HrgBeli;
    public string SubTotalText => $"Rp {SubTotal.ToString("N0", IdCulture)}";
    public string StokText => StokAkhir.ToString(StokAkhir % 1 == 0 ? "N0" : "N2", IdCulture);
    public string IndexText => Index.ToString();

    public double QtyDouble
    {
        get => (double)Qty;
        set { if (!double.IsNaN(value)) Qty = Math.Max(0.01m, (decimal)value); }
    }

    public double HrgBeliDouble
    {
        get => (double)HrgBeli;
        set { if (!double.IsNaN(value)) HrgBeli = Math.Max(0m, (decimal)value); }
    }

    public double MarkupDouble
    {
        get => (double)MarkupPercent;
        set { if (!double.IsNaN(value)) MarkupPercent = (decimal)value; }
    }

    public double HrgJualDouble
    {
        get => (double)HrgJual;
        set { if (!double.IsNaN(value)) HrgJual = Math.Max(0m, (decimal)value); }
    }

    public double DiscPercentDouble
    {
        get => (double)DiscPercent;
        set { if (!double.IsNaN(value)) DiscPercent = Math.Clamp((decimal)value, 0m, 100m); }
    }

    public PurchaseLineVm(Action? onChanged = null)
    {
        _onChanged = onChanged;
    }

    public void InitializePrices(decimal hrgBeli, decimal hrgJual)
    {
        _isSyncing = true;
        try
        {
            HrgBeli = Math.Max(0m, hrgBeli);
            HrgJual = Math.Max(0m, hrgJual);
            MarkupPercent = HrgBeli > 0m && HrgJual > 0m
                ? Math.Round((HrgJual - HrgBeli) / HrgBeli * 100m, 2)
                : 0m;
        }
        finally { _isSyncing = false; }
        NotifyDerived();
    }

    partial void OnQtyChanged(decimal value)
    {
        OnPropertyChanged(nameof(QtyDouble));
        NotifyDerived();
        _onChanged?.Invoke();
    }

    partial void OnHrgBeliChanged(decimal value)
    {
        OnPropertyChanged(nameof(HrgBeliDouble));
        if (!_isSyncing)
        {
            _isSyncing = true;
            try
            {
                if (MarkupPercent != 0m && value > 0m)
                    HrgJual = Math.Round(value * (1m + MarkupPercent / 100m), 0);
            }
            finally { _isSyncing = false; }
            OnPropertyChanged(nameof(HrgJualDouble));
        }
        NotifyDerived();
        _onChanged?.Invoke();
    }

    partial void OnMarkupPercentChanged(decimal value)
    {
        OnPropertyChanged(nameof(MarkupDouble));
        if (!_isSyncing)
        {
            _isSyncing = true;
            try
            {
                if (HrgBeli > 0m)
                    HrgJual = Math.Round(HrgBeli * (1m + value / 100m), 0);
            }
            finally { _isSyncing = false; }
            OnPropertyChanged(nameof(HrgJualDouble));
        }
        NotifyDerived();
        _onChanged?.Invoke();
    }

    partial void OnHrgJualChanged(decimal value)
    {
        OnPropertyChanged(nameof(HrgJualDouble));
        if (!_isSyncing)
        {
            _isSyncing = true;
            try
            {
                MarkupPercent = HrgBeli > 0m
                    ? Math.Round((value - HrgBeli) / HrgBeli * 100m, 2)
                    : 0m;
            }
            finally { _isSyncing = false; }
            OnPropertyChanged(nameof(MarkupDouble));
        }
        NotifyDerived();
        _onChanged?.Invoke();
    }

    partial void OnDiscPercentChanged(decimal value)
    {
        OnPropertyChanged(nameof(DiscPercentDouble));
        NotifyDerived();
        _onChanged?.Invoke();
    }

    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(IndexText));
    partial void OnStokAkhirChanged(decimal value) => OnPropertyChanged(nameof(StokText));

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(DiskonNominal));
        OnPropertyChanged(nameof(SubTotal));
        OnPropertyChanged(nameof(SubTotalText));
        OnPropertyChanged(nameof(IsMarginNegative));
    }
}

