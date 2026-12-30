using System.Globalization;
using System.Text.RegularExpressions;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Helpers;

/// <summary>
/// Fallback lokal deterministik saat server KasirApiService tidak dapat dijangkau.
/// Tetap menjawab pertanyaan tanggal/jam perangkat, sapaan, dan hitungan untung/margin modal.
/// </summary>
public static class LocalAiFallbackHelper
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Regex NumberRegex = new(@"\d+(?:[.,]\d+)?", RegexOptions.Compiled);

    public static AnalystStructuredCardDto BuildOfflineCard(string question, string? reason = null)
    {
        var q = (question ?? string.Empty).Trim().ToLowerInvariant();
        var now = DateTime.Now;
        var fullDate = now.ToString("dddd, d MMMM yyyy", IdCulture);
        var timeHm = now.ToString("HH:mm", IdCulture);

        if (IsDateOrTimeQuestion(q))
        {
            return new AnalystStructuredCardDto
            {
                Title = "Tanggal & Waktu Sekarang",
                ModeLabel = "Offline",
                IsOfflineFallback = true,
                VerifiedFacts = $"Hari ini adalah **{fullDate}**, pukul **{timeHm}**."
            };
        }

        if (IsGreeting(q))
        {
            return new AnalystStructuredCardDto
            {
                Title = "Halo!",
                ModeLabel = "Offline",
                IsOfflineFallback = true,
                VerifiedFacts = "Halo! Koneksi ke server toko sedang tidak aktif, tetapi saya tetap bisa bantu cek tanggal/jam atau hitung untung & margin modal sederhana."
            };
        }

        var math = TryAnswerTradeArithmetic(question ?? string.Empty);
        if (math is not null)
        {
            return new AnalystStructuredCardDto
            {
                Title = "Hitungan Dagang",
                ModeLabel = "Offline",
                IsOfflineFallback = true,
                VerifiedFacts = math
            };
        }

        var alertMsg = string.IsNullOrWhiteSpace(reason)
            ? "Tidak dapat terhubung ke server toko saat ini."
            : $"Tidak dapat terhubung ke server toko ({reason}).";

        return new AnalystStructuredCardDto
        {
            Title = "Sedang Offline",
            ModeLabel = "Offline",
            IsOfflineFallback = true,
            DataQualityAlerts = [alertMsg],
            VerifiedFacts = "Untuk membaca stok, penjualan, piutang, atau hasil opname terbaru, pastikan server **KasirApiService** sedang berjalan lalu coba kirim ulang pertanyaan Anda.",
            Recommendation = "Data toko Anda tetap aman tanpa ada perubahan apa pun."
        };
    }

    public static bool IsZeroOrBlankKpi(string? value)
    {
        var v = value?.Trim().ToLowerInvariant() ?? string.Empty;
        return v is "" or "0" or "0%" or "0.0%" or "0,0%" or "rp 0" or "rp0" or "0 pcs" or "0 sku" or "-";
    }

    private static bool IsDateOrTimeQuestion(string q)
    {
        if (q.Contains("penjualan") || q.Contains("omzet") || q.Contains("laba") || q.Contains("stok") || q.Contains("opname"))
            return false;
        return q.Contains("tanggal berapa") || q.Contains("tgl berapa") || q.Contains("hari apa") ||
               q.Contains("jam berapa") || q.Contains("pukul berapa") || q.Contains("tahun berapa") ||
               q.Trim() is "tanggal" or "hari ini" or "jam" or "waktu";
    }

    private static bool IsGreeting(string q)
    {
        var clean = Regex.Replace(q, @"[^a-zA-Z\s]", "").Trim();
        return clean is "halo" or "hai" or "hello" or "hi" or "pagi" or "siang" or "sore" or "malam"
            or "selamat pagi" or "selamat siang" or "selamat sore" or "selamat malam"
            or "makasih" or "terima kasih" or "tes" or "test";
    }

    private static string? TryAnswerTradeArithmetic(string question)
    {
        var q = question.ToLowerInvariant();
        if ((!q.Contains("margin") && !q.Contains("untung") && !q.Contains("laba")) || !q.Contains("modal"))
            return null;

        var nums = new List<decimal>();
        foreach (Match m in NumberRegex.Matches(question.Replace(".", "")))
        {
            var token = m.Value.Replace(",", ".");
            if (decimal.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                nums.Add(val);
        }
        if (nums.Count < 2) return null;

        decimal modal = nums[0];
        decimal jual = nums[1];
        decimal untung = jual - modal;
        decimal pctJual = jual > 0 ? (untung / jual) * 100m : 0m;
        decimal pctModal = modal > 0 ? (untung / modal) * 100m : 0m;

        return $"""
            Berikut hasil hitungan cepatnya:
            - Modal beli: **Rp {modal.ToString("N0", IdCulture)}**
            - Harga jual: **Rp {jual.ToString("N0", IdCulture)}**
            - Selisih untung: **Rp {untung.ToString("N0", IdCulture)}**
            - Persen untung dari harga jual: **{pctJual.ToString("0.0", CultureInfo.InvariantCulture)}%** (dari modal: **{pctModal.ToString("0.0", CultureInfo.InvariantCulture)}%**)
            """;
    }
}

