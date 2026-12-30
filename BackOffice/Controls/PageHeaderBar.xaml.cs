using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace BackOffice.Controls;

public sealed partial class PageHeaderBar : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty BranchLabelProperty =
        DependencyProperty.Register(nameof(BranchLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Pusat"));
    public static readonly DependencyProperty PeriodLabelProperty =
        DependencyProperty.Register(nameof(PeriodLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty UserLabelProperty =
        DependencyProperty.Register(nameof(UserLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Admin"));
    public static readonly DependencyProperty SearchTextProperty =
        DependencyProperty.Register(nameof(SearchText), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty SearchPlaceholderProperty =
        DependencyProperty.Register(nameof(SearchPlaceholder), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Cari transaksi, SKU..."));
    public static readonly DependencyProperty ShowSearchProperty =
        DependencyProperty.Register(nameof(ShowSearch), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowRefreshProperty =
        DependencyProperty.Register(nameof(ShowRefresh), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));
    public static readonly DependencyProperty HasAlertProperty =
        DependencyProperty.Register(nameof(HasAlert), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowAiQuickAskProperty =
        DependencyProperty.Register(nameof(ShowAiQuickAsk), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(true));

    public event RoutedEventHandler? RefreshClicked;
    public event RoutedEventHandler? NotificationClicked;
    public event EventHandler? SearchSubmitted;

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string BranchLabel { get => (string)GetValue(BranchLabelProperty); set => SetValue(BranchLabelProperty, value); }
    public string PeriodLabel { get => (string)GetValue(PeriodLabelProperty); set => SetValue(PeriodLabelProperty, value); }
    public string UserLabel { get => (string)GetValue(UserLabelProperty); set => SetValue(UserLabelProperty, value); }
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    public string SearchPlaceholder { get => (string)GetValue(SearchPlaceholderProperty); set => SetValue(SearchPlaceholderProperty, value); }
    public bool ShowSearch { get => (bool)GetValue(ShowSearchProperty); set => SetValue(ShowSearchProperty, value); }
    public bool ShowRefresh { get => (bool)GetValue(ShowRefreshProperty); set => SetValue(ShowRefreshProperty, value); }
    public bool HasAlert { get => (bool)GetValue(HasAlertProperty); set => SetValue(HasAlertProperty, value); }
    public bool ShowAiQuickAsk { get => (bool)GetValue(ShowAiQuickAskProperty); set => SetValue(ShowAiQuickAskProperty, value); }

    private BackOffice.Contracts.Services.IPdfViewerService? _pdfViewer;

    public PageHeaderBar()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _pdfViewer ??= CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetService<BackOffice.Contracts.Services.IPdfViewerService>();
            if (_pdfViewer is null) return;
            _pdfViewer.StateChanged -= OnPdfStateChanged;
            _pdfViewer.StateChanged += OnPdfStateChanged;
            UpdatePdfBadge();
        };
        Unloaded += (_, _) =>
        {
            if (_pdfViewer is not null) _pdfViewer.StateChanged -= OnPdfStateChanged;
        };
    }

    private void OnPdfStateChanged(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess) UpdatePdfBadge();
        else DispatcherQueue.TryEnqueue(UpdatePdfBadge);
    }

    private void UpdatePdfBadge()
    {
        int count = _pdfViewer?.Tabs.Count ?? 0;
        PdfBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PdfBadgeText.Text = count > 9 ? "9+" : count.ToString();
        ToolTipService.SetToolTip(PdfViewerButton, count > 0
            ? $"Penampil PDF · {count} dokumen terbuka"
            : "Penampil PDF · belum ada dokumen terbuka");
    }

    private void PdfViewerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_pdfViewer is null || _pdfViewer.Tabs.Count == 0) return;
        if (_pdfViewer.IsOverlayOpen) _pdfViewer.Minimize();
        else _pdfViewer.Restore();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshClicked?.Invoke(this, e);
    private void NotificationButton_Click(object sender, RoutedEventArgs e) => NotificationClicked?.Invoke(this, e);
    private void AiQuickAskButton_Click(object sender, RoutedEventArgs e) =>
        CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
            .GetRequiredService<BackOffice.Services.AiCopilotCoordinatorService>()
            .ToggleDrawer();

    private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            SearchSubmitted?.Invoke(this, EventArgs.Empty);
    }

    private void AccountFlyout_Opening(object sender, object e)
    {
        var session = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
            .GetService<BackOffice.Core.Contracts.Services.ISessionService>();
        var u = session?.CurrentUser;
        var displayName = !string.IsNullOrWhiteSpace(u?.NamaKaryawan)
            ? u!.NamaKaryawan.Trim()
            : (!string.IsNullOrWhiteSpace(UserLabel) ? UserLabel.Trim() : "Pengguna");

        AccountInitialsText.Text = BuildInitials(displayName);
        AccountNameText.Text = displayName;
        AccountRoleText.Text = string.IsNullOrWhiteSpace(u?.UsrLevel)
            ? (session?.IsAdministrator == true ? "ADMIN" : "USER")
            : u!.UsrLevel.Trim().ToUpperInvariant();

        var usrId = string.IsNullOrWhiteSpace(u?.UsrId) ? displayName.ToLowerInvariant() : u!.UsrId.Trim();
        var kdKar = u?.KodeKaryawan?.Trim();
        AccountMetaText.Text = string.IsNullOrWhiteSpace(kdKar) || string.Equals(kdKar, usrId, StringComparison.OrdinalIgnoreCase)
            ? $"@{usrId}"
            : $"@{usrId} · {kdKar}";

        AccountBranchText.Text = string.IsNullOrWhiteSpace(BranchLabel) ? "Pusat" : BranchLabel;
        AccountAccessText.Text = session?.IsAdministrator == true
            ? "Administrator (Akses Penuh)"
            : $"{session?.AllowedMenus.Count ?? 0} menu aktif";
        AccountServerText.Text = string.IsNullOrWhiteSpace(session?.ServerBaseUrl)
            ? "-"
            : session!.ServerBaseUrl;
    }

    private static string BuildInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        if (parts.Length == 1 && parts[0].Length >= 2)
            return parts[0][..2].ToUpperInvariant();
        return parts.Length == 1 ? parts[0][..1].ToUpperInvariant() : "AD";
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        AccountFlyout.Hide();
        var nav = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
            .GetRequiredService<BackOffice.Contracts.Services.INavigationService>();
        nav.NavigateTo(typeof(BackOffice.ViewModels.Pages.SettingsPageViewModel).FullName!);
    }

    private async void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        AccountFlyout.Hide();
        try
        {
            var newPass = new PasswordBox { Header = "Kata Sandi Baru", PlaceholderText = "Minimal 4 karakter" };
            var dialog = new ContentDialog
            {
                Title = "Ganti Kata Sandi",
                Content = newPass,
                PrimaryButtonText = "Simpan",
                CloseButtonText = "Batal"
            };
            var dlgSvc = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>();
            if (await dlgSvc.ShowDialogAsync(App.MainWindow, dialog, 400) == ContentDialogResult.Primary)
            {
                if (string.IsNullOrWhiteSpace(newPass.Password) || newPass.Password.Length < 4)
                {
                    await dlgSvc.ShowOneButtonDialogAsync(App.MainWindow, "Validasi Gagal", "Kata sandi minimal 4 karakter.");
                    return;
                }
                var api = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                    .GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
                var res = await api.ChangePasswordAsync(newPass.Password);
                if (res.Success)
                    await dlgSvc.ShowOneButtonDialogAsync(App.MainWindow, "Berhasil", "Kata sandi berhasil diperbarui.");
                else
                    await dlgSvc.ShowOneButtonDialogAsync(App.MainWindow, "Gagal Mengganti Kata Sandi", res.Error ?? "Terjadi kesalahan.");
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PageHeaderBar.ChangePassword_Click failed");
        }
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        AccountFlyout.Hide();
        try
        {
            var dlgSvc = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>();
            var confirm = new ContentDialog
            {
                Title = "Keluar dari Akun?",
                Content = "Sesi Anda saat ini akan diakhiri dan Anda akan kembali ke halaman login.",
                PrimaryButtonText = "Keluar",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dlgSvc.ShowDialogAsync(App.MainWindow, confirm, 400) != ContentDialogResult.Primary)
                return;

            var session = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.ISessionService>();
            session.ClearSession();
            await App.ReturnToLoginWindowAsync();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PageHeaderBar.Logout_Click failed");
        }
    }
}

