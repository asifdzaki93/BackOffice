using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Dialogs;

public sealed record BulkPricingDisplayRow(
    string KodeBarang,
    string NamaBarang,
    string HrgBeliText,
    string OldText,
    string NewText,
    string DeltaText,
    string MarginText,
    bool IsBelowCost);

public sealed record BulkPricingOption(string Label, string Tag);

public partial class BulkPricingDialogViewModel : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly List<string> _codes;

    public ObservableCollection<BulkPricingDisplayRow> Rows { get; } = [];
    public IReadOnlyList<BulkPricingOption> ModeOptions { get; } =
    [
        new("Naik / Turun % dari Hrg Jual", "pct_jual"),
        new("Naik / Turun Rp dari Hrg Jual", "rp_jual"),
        new("Hitung dari Hrg Beli + Markup %", "pct_beli"),
        new("Samakan Margin % dari Hrg Beli", "set_margin")
    ];

    public IReadOnlyList<BulkPricingOption> RoundingOptions { get; } =
    [
        new("Tanpa pembulatan", "0"),
        new("Terdekat Rp 100", "100"),
        new("Terdekat Rp 500", "500"),
        new("Terdekat Rp 1.000", "1000")
    ];

    [ObservableProperty] private string _subtitleText = string.Empty;
    [ObservableProperty] private int _selectedModeIndex;
    [ObservableProperty] private int _selectedRoundingIndex;
    [ObservableProperty] private double _formulaValue = 5;
    [ObservableProperty] private string _exampleText = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasWarning;
    [ObservableProperty] private string _warningTitle = string.Empty;
    [ObservableProperty] private string _warningMessage = string.Empty;
    [ObservableProperty] private string _statusText = "Klik Hitung Pratinjau untuk melihat simulasi perubahan harga.";
    [ObservableProperty] private bool _isPreviewReady;
    [ObservableProperty] private int _expectedConfirmCount;
    [ObservableProperty] private string _confirmCountText = string.Empty;
    [ObservableProperty] private string _confirmPlaceholder = "Ketik jumlah...";
    [ObservableProperty] private bool _canApply;

    public BulkOperationResultDto? AppliedResult { get; private set; }
    public bool IsNotBusy => !IsBusy;
    public event Action? Applied;

    public BulkPricingDialogViewModel(IKasirApiClient apiClient, List<string> codes)
    {
        _apiClient = apiClient;
        _codes = codes;
        SubtitleText = $"{codes.Count} barang dipilih · tidak mengubah Stok/HPP/Tgl Beli Akhir & tercatat di USR_LOG.";
        UpdateExample();
    }

    public string CurrentMode => ModeOptions[Math.Clamp(SelectedModeIndex, 0, ModeOptions.Count - 1)].Tag;
    public int CurrentRounding => int.TryParse(RoundingOptions[Math.Clamp(SelectedRoundingIndex, 0, RoundingOptions.Count - 1)].Tag, out var r) ? r : 0;
    public decimal CurrentValue => double.IsNaN(FormulaValue) ? 0m : (decimal)FormulaValue;

    partial void OnSelectedModeIndexChanged(int value) { ResetConfirmation(); UpdateExample(); }
    partial void OnSelectedRoundingIndexChanged(int value) { ResetConfirmation(); UpdateExample(); }
    partial void OnFormulaValueChanged(double value) { ResetConfirmation(); UpdateExample(); }
    partial void OnConfirmCountTextChanged(string value) => UpdateCanApply();
    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotBusy));
        UpdateCanApply();
    }

    private void UpdateCanApply()
    {
        CanApply = !IsBusy
            && IsPreviewReady
            && ExpectedConfirmCount > 0
            && string.Equals(ConfirmCountText?.Trim(), ExpectedConfirmCount.ToString(), StringComparison.Ordinal);
    }

    private void ResetConfirmation()
    {
        IsPreviewReady = false;
        ExpectedConfirmCount = 0;
        ConfirmCountText = string.Empty;
        CanApply = false;
    }

    public void UpdateExample()
    {
        const decimal sampleBeli = 8000m;
        const decimal sampleJual = 10000m;
        var val = CurrentValue;
        decimal raw = CurrentMode switch
        {
            "pct_jual" => sampleJual * (1m + val / 100m),
            "rp_jual" => sampleJual + val,
            "pct_beli" or "set_margin" => sampleBeli * (1m + val / 100m),
            _ => sampleJual
        };
        int round = CurrentRounding;
        if (raw < 0) raw = 0;
        decimal rounded = round > 0
            ? Math.Round(raw / round, MidpointRounding.AwayFromZero) * round
            : Math.Round(raw, 0, MidpointRounding.AwayFromZero);
        decimal delta = rounded - sampleJual;
        string sign = delta >= 0 ? "+" : "";
        ExampleText = $"Simulasi contoh (Hrg Beli Rp 8.000, Hrg Jual Rp 10.000) → Rp {rounded.ToString("N0", IdCulture)} ({sign}Rp {delta.ToString("N0", IdCulture)})";
    }

    [RelayCommand]
    public async Task PreviewAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "Menghitung pratinjau...";
        try
        {
            var res = await _apiClient.BulkUpdateItemPricingAsync(new BulkItemPricingRequest
            {
                Codes = _codes,
                Mode = CurrentMode,
                Value = CurrentValue,
                RoundingStep = CurrentRounding,
                PreviewOnly = true
            });

            if (!res.Success || res.Data?.Preview is null)
            {
                StatusText = res.Error ?? "Gagal menghitung pratinjau.";
                return;
            }

            Rows.Clear();
            int belowCost = 0;
            foreach (var p in res.Data.Preview)
            {
                if (p.IsBelowCost) belowCost++;
                string sign = p.DeltaRp >= 0 ? "+" : "";
                Rows.Add(new BulkPricingDisplayRow(
                    p.KodeBarang,
                    p.NamaBarang,
                    $"Rp {p.HrgBeli.ToString("N0", IdCulture)}",
                    $"Rp {p.OldHrgJual.ToString("N0", IdCulture)}",
                    $"Rp {p.NewHrgJual.ToString("N0", IdCulture)}",
                    $"{sign}Rp {p.DeltaRp.ToString("N0", IdCulture)}",
                    $"{p.NewMargin:0.#}%",
                    p.IsBelowCost));
            }

            if (belowCost > 0)
            {
                WarningTitle = $"Peringatan: {belowCost} barang akan dijual di bawah Harga Beli!";
                WarningMessage = "Baris bergaris bawah merah berisiko rugi. Periksa kembali nilai atau pembulatan sebelum menerapkan.";
                HasWarning = true;
            }
            else
            {
                HasWarning = false;
            }

            IsPreviewReady = Rows.Count > 0;
            ExpectedConfirmCount = Rows.Count;
            ConfirmCountText = string.Empty;
            ConfirmPlaceholder = $"Ketik {ExpectedConfirmCount}";
            StatusText = IsPreviewReady
                ? $"Pratinjau siap. Ketik {ExpectedConfirmCount} di kotak kanan untuk mengaktifkan Terapkan Perubahan."
                : "Tidak ada barang yang cocok untuk diubah.";
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BulkPricingDialogViewModel.PreviewAsync failed");
            StatusText = $"Gagal menghitung pratinjau: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task ApplyAsync()
    {
        if (IsBusy || !CanApply) return;
        IsBusy = true;
        StatusText = "Menyimpan perubahan harga & mencatat USR_LOG...";
        try
        {
            var res = await _apiClient.BulkUpdateItemPricingAsync(new BulkItemPricingRequest
            {
                Codes = _codes,
                Mode = CurrentMode,
                Value = CurrentValue,
                RoundingStep = CurrentRounding,
                PreviewOnly = false
            });
            if (!res.Success || res.Data is null)
            {
                StatusText = res.Error ?? "Gagal menyimpan perubahan harga.";
                return;
            }
            AppliedResult = res.Data;
            Applied?.Invoke();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BulkPricingDialogViewModel.ApplyAsync failed");
            StatusText = $"Gagal menyimpan perubahan harga: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
