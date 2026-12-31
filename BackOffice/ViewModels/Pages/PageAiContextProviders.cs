using System.Globalization;
using BackOffice.Contracts.ViewModels;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public partial class ReportsPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var hubName = SelectedHubOption?.Nama ?? "Beranda Analitik";
        var reportName = SelectedReportOption?.Nama ?? "Laporan & Analitik";
        var filters = new List<string>();
        if (IsDateFilterVisible)
            filters.Add($"{FromDate:yyyy-MM-dd} s/d {ToDate:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode))
            filters.Add($"Divisi: {SelectedDivisionOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode))
            filters.Add($"Kelompok: {SelectedGroupOption.Nama}");
        if (!string.IsNullOrWhiteSpace(ProductSearchQuery))
            filters.Add($"Cari: {ProductSearchQuery.Trim()}");
        if (!string.IsNullOrWhiteSpace(SortColumn))
            filters.Add($"Urut: {SortColumn} ({(SortDescending ? "DESC" : "ASC")})");

        var kpis = new List<string>();
        if (!string.IsNullOrWhiteSpace(Kpi1Title)) kpis.Add($"{Kpi1Title}: {Kpi1Value}");
        if (!string.IsNullOrWhiteSpace(Kpi2Title)) kpis.Add($"{Kpi2Title}: {Kpi2Value}");
        if (!string.IsNullOrWhiteSpace(Kpi3Title)) kpis.Add($"{Kpi3Title}: {Kpi3Value}");
        if (!string.IsNullOrWhiteSpace(Kpi4Title)) kpis.Add($"{Kpi4Title}: {Kpi4Value}");

        var expanded = Rows?.FirstOrDefault(r => r.IsExpanded);
        string? selectedSummary = null;
        if (expanded is not null)
        {
            var childPreview = string.Join(", ", expanded.ChildItems.Take(8).Select(c => $"{c.NamaBarang} ({c.QtySatuan} = {c.Subtotal})"));
            selectedSummary = $"{expanded.Col1} · {expanded.Col2} · {expanded.Col4}" +
                              (string.IsNullOrWhiteSpace(childPreview) ? "" : $" | Rincian: {childPreview}");
        }

        var rows = (Rows?.Take(15) ?? [])
            .Select(r => string.Join(" · ", new[] { r.Col1, r.Col2, r.Col3, r.Col4, r.Col5, r.Col6 }
                .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        var chip = IsDateFilterVisible
            ? $"{reportName} · {FromDate:dd MMM}–{ToDate:dd MMM}"
            : reportName;

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "reports",
                PageTitle = "Beranda Analitik",
                ActiveTab = $"{hubName} · {reportName}",
                ReportKey = SelectedReportKey,
                DateFrom = IsDateFilterVisible ? FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                DateTo = IsDateFilterVisible ? ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                DocumentRef = expanded?.IsExpandable == true ? expanded.RawKey : null,
                ActiveFilters = string.Join(" · ", filters),
                KpiSummary = kpis,
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: chip,
            SuggestedPrompts:
            [
                "Jelaskan insight utama dari laporan ini",
                "Produk atau kategori mana yang paling perlu diperhatikan?",
                "Berikan saran tindakan nyata dari data ini"
            ]);
    }
}

public partial class MasterPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var tab = SelectedTabIndex switch
        {
            0 => "Barang",
            1 => "Pemasok",
            2 => "Pelanggan",
            3 => "Karyawan",
            _ => "Referensi"
        };

        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            filters.Add($"Cari: {SearchQuery.Trim()}");
        if (!string.IsNullOrWhiteSpace(SelectedDivisiOption?.Kode))
            filters.Add($"Divisi: {SelectedDivisiOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SelectedKelompokOption?.Kode))
            filters.Add($"Kelompok: {SelectedKelompokOption.Nama}");

        string? selectedSummary = null;
        string chip = $"Master · {tab}";
        if (SelectedTabIndex == 0 && SelectedItem is not null)
        {
            var it = SelectedItem;
            var marginPct = it.HrgJual > 0 ? ((it.HrgJual - it.HrgBeli) / it.HrgJual) * 100m : 0m;
            selectedSummary = $"{it.KodeBarang} - {it.NamaBarang} | Stok: {it.StokAkhir:0.##} {it.Satuan} | Modal: Rp {it.HrgBeli:N0} | Jual: Rp {it.HrgJual:N0} | Margin: {marginPct:0.0}%";
            chip = $"Barang · {it.NamaBarang}";
        }

        // Jangan sertakan kontak/telepon/email
        var rows = Rows.Take(12)
            .Select(r => $"{r.Kode} · {r.Nama} · {r.Info1} · {r.Info2}".Trim(' ', '·'))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        IReadOnlyList<string> prompts = SelectedTabIndex == 0 && SelectedItem is not null
            ? [
                "Analisis margin dan kondisi stok item ini",
                "Cek apakah ada barang stok minus atau modal masih Rp 0",
                "Barang mana yang harga jualnya lebih rendah dari modal?"
            ]
            : [
                "Cek barang yang stoknya minus atau modalnya masih kosong",
                "Barang mana saja yang stoknya menipis untuk segera kulakan?",
                "Ringkas kondisi data pada daftar ini"
            ];

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "master",
                PageTitle = "Master Data",
                ActiveTab = tab,
                ActiveFilters = string.Join(" · ", filters),
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: chip,
            SuggestedPrompts: prompts);
    }
}

public partial class SalesPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var tab = SelectedTabIndex switch
        {
            0 => "Riwayat Jual",
            1 => "Retur Jual",
            2 => "Piutang & Cicilan",
            _ => "Penjualan"
        };

        var filters = new List<string> { $"{FromDate:yyyy-MM-dd} s/d {ToDate:yyyy-MM-dd}" };
        if (!string.IsNullOrWhiteSpace(SelectedCustomerOption?.Kode))
            filters.Add($"Pelanggan: {SelectedCustomerOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SelectedCashierOption?.Kode))
            filters.Add($"Kasir: {SelectedCashierOption.Nama}");
        if ((SelectedPaymentOption?.Kode ?? "all") != "all")
            filters.Add($"Metode: {SelectedPaymentOption!.Nama}");
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            filters.Add($"Cari: {SearchQuery.Trim()}");

        var kpis = new List<string>
        {
            $"Total Penjualan: {KpiTotalText}",
            $"Tunai: {KpiTunaiText}",
            $"Non-Tunai: {KpiNonTunaiText}",
            $"Piutang: {KpiPiutangText}"
        };

        string? selectedSummary = null;
        string chip = $"Penjualan · {tab}";
        if (SelectedRow is not null)
        {
            var itemsPreview = string.Join(", ", DetailItems.Take(5).Select(d => $"{d.Nama} ({d.QtyHarga})"));
            selectedSummary = $"{SelectedRow.Notrans} · {SelectedRow.Tanggal} · {SelectedRow.Pelanggan} · {SelectedRow.CaraBayar} · Total {SelectedRow.TotalText}" +
                              (string.IsNullOrWhiteSpace(itemsPreview) ? "" : $" | Item: {itemsPreview}");
            chip = $"Penjualan · {SelectedRow.Notrans}";
        }

        var rows = (Rows?.Take(12) ?? [])
            .Select(r => $"{r.Notrans} · {r.Tanggal} · {r.Pelanggan} · {r.CaraBayar} · {r.TotalText}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "sales",
                PageTitle = "Penjualan & Piutang",
                ActiveTab = tab,
                DateFrom = FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTo = ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DocumentRef = SelectedRow?.Notrans,
                DocumentType = SelectedRow is null ? null : (SelectedTabIndex == 1 ? "sale-return" : "receipt"),
                ActiveFilters = string.Join(" · ", filters),
                KpiSummary = kpis,
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: chip,
            SuggestedPrompts:
            [
                "Ringkas performa penjualan pada filter ini",
                "Analisis piutang pelanggan yang lewat jatuh tempo",
                SelectedRow is not null ? "Jelaskan detail transaksi yang sedang saya pilih" : "Produk apa saja yang paling laris periode ini?"
            ]);
    }
}

public partial class PurchasingPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        // Catatan: Bilyet Giro sengaja tidak ditonjolkan
        var tab = SelectedTabIndex switch
        {
            0 => "Pembelian & PO",
            1 => "Hutang & Cicilan",
            2 => "Retur Beli",
            4 => "Konsinyasi",
            _ => "Pembelian"
        };

        var filters = new List<string>();
        if (IsDateFilterVisible)
            filters.Add($"{FromDate:yyyy-MM-dd} s/d {ToDate:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(SelectedSupplierOption?.Kode))
            filters.Add($"Pemasok: {SelectedSupplierOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            filters.Add($"Cari: {SearchQuery.Trim()}");

        var kpis = new List<string>
        {
            $"PO Menunggu: {KpiPoCount}",
            $"Sudah Diterima: {KpiReceivedCount}",
            $"Total Pembelian: {KpiTotalBeli}",
            $"Total Hutang: {KpiTotalHutang}"
        };

        string? selectedSummary = null;
        string chip = $"Pembelian · {tab}";
        if (SelectedRow is not null)
        {
            var itemsPreview = string.Join(", ", DetailItems.Take(5).Select(d => $"{d.Nama} ({d.QtyHarga})"));
            selectedSummary = $"{SelectedRow.Nomor} · {SelectedRow.Tanggal} · {SelectedRow.Pihak} · {SelectedRow.StatusText} · {SelectedRow.TotalText}" +
                              (string.IsNullOrWhiteSpace(itemsPreview) ? "" : $" | Item: {itemsPreview}");
            chip = $"PO · {SelectedRow.Nomor}";
        }

        var rows = (Rows?.Take(12) ?? [])
            .Select(r => $"{r.Nomor} · {r.Tanggal} · {r.Pihak} · {r.StatusText} · {r.TotalText}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "purchasing",
                PageTitle = "Pembelian & GRN",
                ActiveTab = tab,
                DateFrom = IsDateFilterVisible ? FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                DateTo = IsDateFilterVisible ? ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                DocumentRef = SelectedRow?.Nomor,
                DocumentType = SelectedRow is null ? null : (SelectedTabIndex == 2 ? "purchase-return" : SelectedTabIndex == 4 ? "consignment" : "purchase"),
                ActiveFilters = string.Join(" · ", filters),
                KpiSummary = kpis,
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: chip,
            SuggestedPrompts:
            [
                "Evaluasi daftar pembelian & PO di halaman ini",
                "Cek hutang pemasok yang jatuh tempo",
                "Buatkan saran draf belanja PO untuk stok menipis"
            ]);
    }
}

public partial class InventoryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var tab = SelectedTabIndex switch
        {
            0 => "Stok Gudang",
            1 => "Kartu Stok",
            2 => "Mutasi Cabang",
            3 => "Promo",
            4 => "Voucher",
            _ => "Inventori"
        };

        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(WarehouseCode))
            filters.Add($"Gudang: {WarehouseCode}");
        if (!string.IsNullOrWhiteSpace(SearchOrCode))
            filters.Add($"Cari/Kode: {SearchOrCode.Trim()}");

        string? selectedSummary = SelectedRow is not null
            ? $"{SelectedRow.Col1} · {SelectedRow.Col2} · {SelectedRow.Col3} · {SelectedRow.Col4} · {SelectedRow.Col5}"
            : null;

        var rows = (Rows?.Take(12) ?? [])
            .Select(r => string.Join(" · ", new[] { r.Col1, r.Col2, r.Col3, r.Col4, r.Col5 }
                .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")))
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "inventory",
                PageTitle = "Inventori",
                ActiveTab = tab,
                ActiveFilters = string.Join(" · ", filters),
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: $"Inventori · {tab}",
            SuggestedPrompts:
            [
                "Cek barang yang stoknya kritis atau minus",
                "Analisis hasil stok opname terbaru",
                "Ringkas kondisi stok pada daftar ini"
            ]);
    }
}

public partial class FinancePageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var tab = SelectedTabIndex switch
        {
            0 => $"Buku Kas ({PettyGroup})",
            1 => "Setoran & Shift",
            2 => "Hutang (AP)",
            3 => "Piutang (AR)",
            4 => "Bilyet Giro",
            _ => "Keuangan"
        };

        var filters = new List<string>();
        if (StartDate is not null && EndDate is not null)
            filters.Add($"{StartDate.Value:yyyy-MM-dd} s/d {EndDate.Value:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            filters.Add($"Cari: {SearchQuery.Trim()}");

        var kpis = new List<string>
        {
            $"Posisi Kas Bersih: {KpiCashValue} ({KpiCashSub})",
            $"Hutang Pemasok (AP): {KpiPayableValue} ({KpiPayableSub})",
            $"Piutang Pelanggan (AR): {KpiReceivableValue} ({KpiReceivableSub})",
            $"Giro Aktif & Shift: {KpiGiroShiftValue} ({KpiGiroShiftSub})"
        };

        string? selectedSummary = null;
        string chip = $"Keuangan · {tab}";
        if (SelectedRow is not null)
        {
            selectedSummary = $"{SelectedRow.Col1} · {SelectedRow.Col2} · {SelectedRow.Col3} · {SelectedRow.Col4} · {SelectedRow.Col5}".Trim(' ', '·');
            if (!string.IsNullOrWhiteSpace(SelectedRow.RefCode))
                chip = $"Keuangan · {SelectedRow.RefCode}";
        }

        var rows = Rows.Take(12)
            .Select(r => string.Join(" · ", new[] { r.Col1, r.Col2, r.Col3, r.Col4, r.Col5 }
                .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")))
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "finance",
                PageTitle = "Keuangan",
                ActiveTab = tab,
                DateFrom = StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTo = EndDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DocumentRef = SelectedRow?.RefCode,
                ActiveFilters = string.Join(" · ", filters),
                KpiSummary = kpis,
                SelectedEntitySummary = selectedSummary,
                VisibleRowsSample = rows
            },
            ChipLabel: chip,
            SuggestedPrompts:
            [
                "Evaluasi kondisi arus kas, piutang, hutang & giro toko saat ini",
                "Mana piutang pelanggan & giro yang perlu diprioritaskan penagihannya?",
                "Diskusikan strategi menjaga likuiditas kas sebelum belanja PO baru"
            ]);
    }
}

public partial class PurchaseEntryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var rows = Lines.Take(15)
            .Select(l => $"{l.KodeBarang} · {l.NamaBarang} · {l.Qty:0.##} {l.Satuan} x Rp {l.HrgBeli.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "purchase-entry",
                PageTitle = "Input Pembelian",
                ActiveTab = ModeLabel,
                ActiveFilters = $"Pemasok: {SelectedSupplier?.Nama ?? "-"} · Gudang: {SelectedWarehouse?.Nama ?? "-"}",
                KpiSummary =
                [
                    $"Ringkasan: {TotalItemSummary}",
                    $"Grand Total: {GrandTotalText}",
                    $"Sisa: {SisaText}"
                ],
                VisibleRowsSample = rows
            },
            ChipLabel: $"Input PO · {Lines.Count} item",
            SuggestedPrompts:
            [
                "Ringkas draf pembelian yang sedang saya susun",
                "Apakah ada barang stok menipis lain yang perlu ditambahkan?",
                "Cek perubahan harga beli terbaru dari pemasok"
            ]);
    }
}

public partial class PdfReportsPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var reportName = SelectedReportOption?.Nama ?? "Laporan PDF";
        var filters = new List<string>();
        if (IsDateFilterVisible)
            filters.Add($"{FromDate:yyyy-MM-dd} s/d {ToDate:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode))
            filters.Add($"Divisi: {SelectedDivisionOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode))
            filters.Add($"Kelompok: {SelectedGroupOption.Nama}");
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            filters.Add($"Cari: {SearchQuery.Trim()}");
        if (IsProductSalesReport && IncludeZeroSales)
            filters.Add("Termasuk 0 terjual");

        var kpis = new List<string>();
        if (HasPdf)
        {
            kpis.Add($"Halaman: {Math.Max(1, PageCount)}");
            if (!string.IsNullOrWhiteSpace(PdfFileSizeText))
                kpis.Add($"Ukuran: {PdfFileSizeText}");
            if (!string.IsNullOrWhiteSpace(CurrentFileName))
                kpis.Add($"File: {CurrentFileName}");
        }

        var chip = IsDateFilterVisible
            ? $"PDF · {reportName} ({FromDate:dd MMM}–{ToDate:dd MMM})"
            : $"PDF · {reportName}";

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "pdf-reports",
                PageTitle = "Laporan PDF",
                ActiveTab = reportName,
                ReportKey = SelectedReportKey,
                DocumentType = "report-pdf",
                DateFrom = IsDateFilterVisible ? FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                DateTo = IsDateFilterVisible ? ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                ActiveFilters = string.Join(" · ", filters),
                KpiSummary = kpis
            },
            ChipLabel: chip,
            SuggestedPrompts:
            [
                "Jelaskan isi PDF laporan ini",
                "Apa temuan terpenting dari laporan ini?",
                "Beri saran tindakan berdasarkan laporan ini"
            ]);
    }
}

public partial class ConsignmentEntryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var id = CultureInfo.GetCultureInfo("id-ID");
        var rows = Lines.Take(15)
            .Select(l => $"{l.KodeBarang} · {l.NamaBarang} · {l.Qty:0.##} {l.Satuan} · Titip Rp {l.HrgBeli.ToString("N0", id)} · Jual Rp {l.HrgJual.ToString("N0", id)}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "consignment-entry",
                PageTitle = "Input Konsinyasi",
                ActiveTab = ModeLabel,
                ActiveFilters = $"Pemasok: {SelectedSupplier?.Nama ?? "-"} · Gudang: {SelectedWarehouse?.Nama ?? "-"}",
                KpiSummary = [$"Ringkasan: {TotalItemSummary}"],
                VisibleRowsSample = rows
            },
            ChipLabel: $"Konsinyasi · {Lines.Count} item",
            SuggestedPrompts:
            [
                "Bagaimana alur lengkap konsinyasi di aplikasi ini?",
                "Ringkas daftar barang titipan yang sedang saya input",
                "Bagaimana cara cetak ulang bukti KN/KR dan PDF konsinyasi?"
            ]);
    }
}

public partial class StockAdjustmentEntryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var rows = Lines.Take(12)
            .Select(l => $"{l.KodeBarang} · {l.NamaBarang} · Buku {l.StokBukuText} · Selisih {l.SelisihText}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "stock-opname",
                PageTitle = "Stok Opname",
                ActiveTab = "Form Opname Fullpage",
                ActiveFilters = $"Divisi: {SelectedDivision?.Nama ?? "Semua"} · Kelompok: {SelectedGroup?.Nama ?? "Semua"}",
                KpiSummary = [$"Baris Dimuat: {Lines.Count}"],
                VisibleRowsSample = rows
            },
            ChipLabel: $"Stok Opname · {Lines.Count} item",
            SuggestedPrompts:
            [
                "Jelaskan cara melakukan stok opname yang benar",
                "Analisis hasil stok opname terbaru dan selisihnya",
                "Cek barang dengan stok minus saat ini"
            ]);
    }
}

public partial class PurchaseReturnEntryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var rows = Lines.Take(12)
            .Select(l => $"{l.KodeBarang} · {l.NamaBarang} · Retur {l.QtyRetur:0.##}/{l.MaxQtyText} {l.Satuan}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "purchase-return",
                PageTitle = "Retur Pembelian",
                DocumentRef = string.IsNullOrWhiteSpace(RefNotrans) ? null : RefNotrans.Trim(),
                DocumentType = "purchase",
                ActiveFilters = $"Pemasok: {SupplierName} · Ref: {(string.IsNullOrWhiteSpace(RefNotrans) ? "-" : RefNotrans)}",
                KpiSummary = [$"Total Retur: {TotalReturText}", $"Item: {Lines.Count}"],
                VisibleRowsSample = rows
            },
            ChipLabel: string.IsNullOrWhiteSpace(RefNotrans) ? "Retur Pembelian" : $"Retur PO · {RefNotrans}",
            SuggestedPrompts:
            [
                "Bagaimana alur retur pembelian ke pemasok?",
                "Jelaskan transaksi pembelian asal yang sedang diretur",
                "Bagaimana cara cetak bukti retur pembelian PDF?"
            ]);
    }
}

public partial class SalesReturnEntryPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var rows = Lines.Take(12)
            .Select(l => $"{l.KodeBarang} · {l.NamaBarang} · Retur {l.QtyRetur:0.##}/{l.MaxQtyText} {l.Satuan}")
            .ToList();

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "sales-return",
                PageTitle = "Retur Penjualan",
                DocumentRef = string.IsNullOrWhiteSpace(RefNotrans) ? null : RefNotrans.Trim(),
                DocumentType = "receipt",
                ActiveFilters = $"Pelanggan: {CustomerName} · Ref: {(string.IsNullOrWhiteSpace(RefNotrans) ? "-" : RefNotrans)}",
                KpiSummary = [$"Total Nota Asal: {SaleTotalText}", $"Total Retur: {TotalReturText}"],
                VisibleRowsSample = rows
            },
            ChipLabel: string.IsNullOrWhiteSpace(RefNotrans) ? "Retur Penjualan" : $"Retur · {RefNotrans}",
            SuggestedPrompts:
            [
                "Bagaimana alur retur penjualan & tukar barang?",
                "Jelaskan detail struk penjualan yang sedang diretur",
                "Bagaimana cara cetak bukti retur jual PDF?"
            ]);
    }
}

public partial class AdminPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        var tab = SelectedTabIndex switch
        {
            0 => "User & Hak Akses",
            1 => "Pengaturan Toko & Logo",
            2 => "Audit Log",
            3 => "Periode & Backup",
            4 => "Ekspor & Impor Excel",
            5 => "Referensi Master",
            _ => "Utility"
        };

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "utility",
                PageTitle = "Utility & Pengaturan Toko",
                ActiveTab = tab,
                ActiveFilters = string.IsNullOrWhiteSpace(NamaPerusahaan) ? null : $"Toko: {NamaPerusahaan}"
            },
            ChipLabel: $"Utility · {tab}",
            SuggestedPrompts:
            [
                "Bagaimana cara upload logo perusahaan untuk header PDF?",
                "Bagaimana cara mengatur user & hak akses karyawan?",
                "Bagaimana cara backup database atau ekspor/impor Excel?"
            ]);
    }
}

public partial class SettingsPageViewModel : IAiPageContextProvider
{
    public AiPageContextSnapshot BuildAiPageContext()
    {
        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "settings",
                PageTitle = "Pengaturan Aplikasi & Printer",
                ActiveTab = "Printer, Tema & Bahasa"
            },
            ChipLabel: "Pengaturan & Printer",
            SuggestedPrompts:
            [
                "Bagaimana cara mengatur printer thermal 80mm, label barcode, dan A4?",
                "Bagaimana cara kerja Penampil PDF Multi-Tab dan cetak langsung?",
                "Apa saja shortcut keyboard penting di FrontDesk & BackOffice?"
            ]);
    }
}

