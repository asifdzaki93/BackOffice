namespace WinUI3Template.Infrastructure.Helpers;

/// <summary>
/// Kalkulasi harga 2-arah yang identik dengan KASIR.exe (FrmDataBarang2):
/// - BARANG.MARGIN adalah Markup % terhadap Harga Beli: (HrgJual - HrgBeli) / HrgBeli * 100.
/// - BARANG.MARGIN1..5 adalah Diskon % terhadap Harga Jual: HrgJual - (HrgJual * MarginN / 100).
/// </summary>
public static class ItemPricingCalculator
{
    public static decimal ComputeMarkupPercent(decimal hrgBeli, decimal hrgJual)
    {
        if (hrgBeli <= 0m) return 0m;
        return Math.Round((hrgJual - hrgBeli) / hrgBeli * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal ComputeProfit(decimal hrgBeli, decimal hrgJual) =>
        Math.Round(hrgJual - hrgBeli, 2, MidpointRounding.AwayFromZero);

    public static decimal ComputeSellingPriceFromMarkup(decimal hrgBeli, decimal markupPercent)
    {
        if (hrgBeli <= 0m) return 0m;
        var price = Math.Round(hrgBeli * (1m + (markupPercent / 100m)), 2, MidpointRounding.AwayFromZero);
        return Math.Max(0m, price);
    }

    public static decimal ComputeSellingPriceFromProfit(decimal hrgBeli, decimal labaRp) =>
        Math.Max(0m, Math.Round(hrgBeli + labaRp, 2, MidpointRounding.AwayFromZero));

    public static decimal ComputeLevelPrice(decimal hrgJual, decimal discountPercent)
    {
        if (hrgJual <= 0m) return 0m;
        var price = Math.Round(hrgJual - (hrgJual * discountPercent / 100m), 2, MidpointRounding.AwayFromZero);
        return Math.Max(0m, price);
    }

    public static decimal ComputeLevelDiscountPercent(decimal hrgJual, decimal levelPrice)
    {
        if (hrgJual <= 0m) return 0m;
        return Math.Round((hrgJual - levelPrice) / hrgJual * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal SafeDecimal(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0m : Math.Max(0m, Convert.ToDecimal(value));

    public static decimal SafeSignedDecimal(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0m : Convert.ToDecimal(value);
}

