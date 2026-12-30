using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Helpers;

public sealed record ReceiptAppliedLine(
    string KodeBarang,
    string NamaBarang,
    string Satuan,
    decimal Qty,
    decimal HrgBeli,
    decimal HrgJual,
    decimal DiscountRp);

public sealed record ReceiptAppliedOutcome(
    bool Success,
    string? Error,
    string? KodePemasok,
    string? NamaPemasok,
    bool SupplierCreated,
    int CreatedGroupsCount,
    int CreatedItemsCount,
    string? InvoiceNumber,
    string CaraBayar,
    string? JatuhTempo,
    decimal DiscountTotal,
    decimal BiayaLain,
    decimal Bayar,
    List<ReceiptAppliedLine> Lines);

/// <summary>
/// Menjalankan EnsureReceiptMastersAsync (pemasok S0001+, kelompok baru unik,
/// dan produk PLU resmi Master Barang DDKKKSSSSS) serta menyiapkan baris pembelian.
/// </summary>
public static class ReceiptApplyHelper
{
    public static async Task<ReceiptAppliedOutcome> EnsureAndBuildLinesAsync(
        IKasirApiClient apiClient,
        ReceiptReviewResult review,
        bool markAsConsignment = false)
    {
        var newItemReqs = new List<EnsureReceiptNewItemRequestDto>();
        var itemMap = new List<(string TempId, ReceiptReviewItemChoice Choice)>();

        for (int i = 0; i < review.Items.Count; i++)
        {
            var ch = review.Items[i];
            var tempId = $"tmp_{i}";
            itemMap.Add((tempId, ch));
            if (ch.CreateNew)
            {
                newItemReqs.Add(new EnsureReceiptNewItemRequestDto
                {
                    TempId = tempId,
                    NamaBarang = ch.Source.RawName,
                    Barcode = ch.Source.Barcode,
                    Satuan = ch.Source.Unit,
                    HrgBeli = ch.UnitPrice,
                    KodeDivisi = ch.KodeDivisi,
                    KodeKelompok = ch.KodeKelompok,
                    CreateGroup = ch.CreateGroup,
                    NewGroupName = ch.NewGroupName,
                    Konsinyasi = markAsConsignment ? 1 : 0
                });
            }
        }

        string? resolvedSupKode = review.ExistingKodePemasok;
        string? resolvedSupNama = null;
        bool supCreated = false;
        int createdGroupsCount = 0;
        var createdMap = new Dictionary<string, EnsureReceiptCreatedItemDto>(StringComparer.OrdinalIgnoreCase);

        if (review.CreateNewSupplier || newItemReqs.Count > 0)
        {
            var ensureRes = await apiClient.EnsureReceiptMastersAsync(new EnsureReceiptMastersRequestDto
            {
                CreateSupplier = review.CreateNewSupplier,
                SupplierName = review.SupplierName,
                SupplierAddress = review.SupplierAddress,
                SupplierPhone = review.SupplierPhone,
                ExistingKodePemasok = review.ExistingKodePemasok,
                NewItems = newItemReqs
            });
            if (!ensureRes.Success || ensureRes.Data is null)
            {
                return new ReceiptAppliedOutcome(
                    false, ensureRes.Error ?? "Gagal membuat master pemasok/kelompok/produk baru.",
                    null, null, false, 0, 0,
                    review.InvoiceNumber, review.CaraBayar, review.JatuhTempo,
                    review.DiscountTotal, review.BiayaLain, review.Bayar, []);
            }

            resolvedSupKode = ensureRes.Data.KodePemasok ?? resolvedSupKode;
            resolvedSupNama = ensureRes.Data.NamaPemasok;
            supCreated = ensureRes.Data.SupplierCreated;
            createdGroupsCount = ensureRes.Data.CreatedGroups?.Count ?? 0;

            foreach (var ci in ensureRes.Data.CreatedItems)
                createdMap[ci.TempId] = ci;
        }

        var lines = new List<ReceiptAppliedLine>();
        foreach (var (tempId, ch) in itemMap)
        {
            string kd;
            string nm;
            string sat = string.IsNullOrWhiteSpace(ch.Source.Unit) ? "PCS" : ch.Source.Unit;
            decimal hj = ch.Source.CurrentHrgJual ?? Math.Round(ch.UnitPrice * 1.15m, 0);

            if (ch.CreateNew && createdMap.TryGetValue(tempId, out var created))
            {
                kd = created.KodeBarang;
                nm = created.NamaBarang;
                sat = created.Satuan;
                hj = created.HrgJual;
            }
            else
            {
                kd = ch.SelectedKodeBarang ?? string.Empty;
                var cand = ch.Source.Candidates?.FirstOrDefault(c => string.Equals(c.KodeBarang, kd, StringComparison.OrdinalIgnoreCase));
                nm = cand?.NamaBarang ?? ch.Source.MatchedNamaBarang ?? ch.Source.RawName;
                if (cand is not null)
                {
                    if (!string.IsNullOrWhiteSpace(cand.Satuan)) sat = cand.Satuan;
                    if (cand.HrgJual > 0m) hj = cand.HrgJual;
                }
            }
            if (string.IsNullOrWhiteSpace(kd)) continue;

            lines.Add(new ReceiptAppliedLine(
                KodeBarang: kd,
                NamaBarang: nm,
                Satuan: sat,
                Qty: ch.Qty > 0 ? ch.Qty : 1m,
                HrgBeli: ch.UnitPrice,
                HrgJual: hj,
                DiscountRp: ch.DiscountRp));
        }

        return new ReceiptAppliedOutcome(
            true, null, resolvedSupKode, resolvedSupNama, supCreated,
            createdGroupsCount, createdMap.Count,
            review.InvoiceNumber, review.CaraBayar, review.JatuhTempo,
            review.DiscountTotal, review.BiayaLain, review.Bayar, lines);
    }

    public static void ApplyToViewModel(PurchaseEntryPageViewModel vm, ReceiptAppliedOutcome outcome)
    {
        vm.IsOrderOnly = false;
        if (!string.IsNullOrWhiteSpace(outcome.KodePemasok))
        {
            if (outcome.SupplierCreated && !vm.Suppliers.Any(s => string.Equals(s.Kode, outcome.KodePemasok, StringComparison.OrdinalIgnoreCase)))
                vm.Suppliers.Add(new FilterOption(outcome.KodePemasok, outcome.NamaPemasok ?? outcome.KodePemasok));

            vm.SelectedSupplier = vm.Suppliers.FirstOrDefault(s => string.Equals(s.Kode, outcome.KodePemasok, StringComparison.OrdinalIgnoreCase))
                ?? vm.SelectedSupplier;
        }
        if (!string.IsNullOrWhiteSpace(outcome.InvoiceNumber))
            vm.NoFaktur = outcome.InvoiceNumber;
        vm.CaraBayar = string.IsNullOrWhiteSpace(outcome.CaraBayar) ? "Tunai" : outcome.CaraBayar;
        if (DateTime.TryParse(outcome.JatuhTempo, out var jth))
            vm.TglJatuhTempo = new DateTimeOffset(jth);

        vm.Potongan = outcome.DiscountTotal;
        vm.BiayaLain = outcome.BiayaLain;

        foreach (var l in outcome.Lines)
        {
            var line = vm.AddOrMergeItem(new ScannedItemDto
            {
                KodeBarang = l.KodeBarang,
                NamaBarang = l.NamaBarang,
                SatuanDasar = l.Satuan,
                HrgBeli = l.HrgBeli,
                HrgJualDasar = l.HrgJual
            }, l.Qty);

            var gross = line.Qty * line.HrgBeli;
            if (l.DiscountRp > 0m && gross > 0m)
                line.DiscPercent = Math.Clamp(Math.Round(l.DiscountRp / gross * 100m, 2), 0m, 100m);
        }

        if (outcome.Bayar > 0m)
            vm.Bayar = outcome.Bayar;
        vm.RecalcTotals();

        var extras = new List<string>();
        if (outcome.SupplierCreated) extras.Add($"1 pemasok baru ({outcome.KodePemasok})");
        if (outcome.CreatedGroupsCount > 0) extras.Add($"{outcome.CreatedGroupsCount} kelompok baru");
        if (outcome.CreatedItemsCount > 0) extras.Add($"{outcome.CreatedItemsCount} produk PLU baru");
        vm.StatusMessage = extras.Count > 0
            ? $"Berhasil menerapkan {outcome.Lines.Count} item ({string.Join(", ", extras)})."
            : $"Berhasil menerapkan {outcome.Lines.Count} item dari faktur.";
    }

    public static void ApplyToConsignmentViewModel(ConsignmentEntryPageViewModel vm, ReceiptAppliedOutcome outcome)
    {
        vm.IsReturnMode = false;
        if (!string.IsNullOrWhiteSpace(outcome.KodePemasok))
        {
            if (outcome.SupplierCreated && !vm.Suppliers.Any(s => string.Equals(s.Kode, outcome.KodePemasok, StringComparison.OrdinalIgnoreCase)))
                vm.Suppliers.Add(new FilterOption(outcome.KodePemasok, outcome.NamaPemasok ?? outcome.KodePemasok));

            vm.SelectedSupplier = vm.Suppliers.FirstOrDefault(s => string.Equals(s.Kode, outcome.KodePemasok, StringComparison.OrdinalIgnoreCase))
                ?? vm.SelectedSupplier;
        }
        if (!string.IsNullOrWhiteSpace(outcome.InvoiceNumber) && string.IsNullOrWhiteSpace(vm.Catatan))
            vm.Catatan = $"Nota Titipan: {outcome.InvoiceNumber}";

        foreach (var l in outcome.Lines)
        {
            vm.AddOrMergeItem(new ScannedItemDto
            {
                KodeBarang = l.KodeBarang,
                NamaBarang = l.NamaBarang,
                SatuanDasar = l.Satuan,
                HrgBeli = l.HrgBeli,
                HrgJualDasar = l.HrgJual,
                Konsinyasi = 1
            }, l.Qty);
        }
        vm.RecalcTotals();

        var extras = new List<string>();
        if (outcome.SupplierCreated) extras.Add($"1 pemasok baru ({outcome.KodePemasok})");
        if (outcome.CreatedGroupsCount > 0) extras.Add($"{outcome.CreatedGroupsCount} kelompok baru");
        if (outcome.CreatedItemsCount > 0) extras.Add($"{outcome.CreatedItemsCount} produk konsinyasi baru");
        vm.StatusMessage = extras.Count > 0
            ? $"Berhasil menerapkan {outcome.Lines.Count} item ({string.Join(", ", extras)})."
            : $"Berhasil menerapkan {outcome.Lines.Count} item dari nota titipan.";
    }
}

