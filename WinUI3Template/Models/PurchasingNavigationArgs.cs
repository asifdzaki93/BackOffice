namespace WinUI3Template.Models;

/// <summary>
/// Parameter navigasi deep-link menuju halaman Pembelian &amp; GRN
/// (mis. saat mengklik baris PO atau "Lihat Semua PO" di panel Pemasok).
/// </summary>
public sealed record PurchasingNavigationArgs(
    string? SupplierCode = null,
    string? NoTrans = null,
    bool ShowAllPeriod = true);

