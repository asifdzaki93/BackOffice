namespace WinUI3Template.Models;

public sealed record SalesNavigationArgs(
    string? CustomerCode = null,
    string? CashierCode = null,
    string? NoTrans = null,
    bool ShowAllPeriod = true);

