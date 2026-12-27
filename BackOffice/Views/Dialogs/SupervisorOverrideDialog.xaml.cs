using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Dialog otorisasi Supervisor/Administrator (POST /api/auth/verify-supervisor)
/// tanpa mengubah sesi akun yang sedang login (paritas SupervisorOverrideDialog Android).
/// </summary>
public sealed partial class SupervisorOverrideDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    public VerifySupervisorResponse? VerifiedSupervisor { get; private set; }

    public SupervisorOverrideDialog(IKasirApiClient apiClient, string actionLabel, string? description = null)
    {
        _apiClient = apiClient;
        InitializeComponent();
        ActionInfoBar.Message = string.IsNullOrWhiteSpace(description)
            ? $"Aksi \"{actionLabel}\" memerlukan otorisasi Supervisor atau Administrator. Akun login saat ini tidak berubah."
            : $"{actionLabel}: {description}\nAkun login saat ini tidak berubah.";
    }

    public static async Task<VerifySupervisorResponse?> RequestAsync(
        Window window,
        IKasirApiClient apiClient,
        ISessionService session,
        string actionLabel,
        string? description = null)
    {
        var level = session.CurrentUser?.UsrLevel?.Trim() ?? string.Empty;
        if (level.Equals("Administrator", StringComparison.OrdinalIgnoreCase) ||
            level.Equals("Supervisor", StringComparison.OrdinalIgnoreCase))
        {
            return new VerifySupervisorResponse
            {
                Authorized = true,
                Verified = true,
                SupervisorId = session.CurrentUser?.UsrId ?? string.Empty,
                SupervisorCode = session.CurrentUser?.KodeKaryawan ?? string.Empty,
                SupervisorName = session.CurrentUser?.NamaKaryawan ?? string.Empty,
                Level = level
            };
        }

        var dlg = new SupervisorOverrideDialog(apiClient, actionLabel, description);
        var res = await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(window, dlg, 440);
        return res == ContentDialogResult.Primary ? dlg.VerifiedSupervisor : null;
    }

    private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            ErrorText.Visibility = Visibility.Collapsed;
            var uid = UserIdBox.Text?.Trim() ?? string.Empty;
            var pwd = PasswordBox.Password ?? string.Empty;
            if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(pwd))
            {
                ErrorText.Text = "User ID dan password wajib diisi.";
                ErrorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }

            BusyBar.Visibility = Visibility.Visible;
            IsPrimaryButtonEnabled = false;
            var res = await _apiClient.VerifySupervisorAsync(uid, pwd);
            if (!res.Success || res.Data is null || (!res.Data.Authorized && !res.Data.Verified))
            {
                ErrorText.Text = res.Error ?? "Kredensial supervisor tidak valid atau tidak memiliki hak akses.";
                ErrorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }
            VerifiedSupervisor = res.Data;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SupervisorOverrideDialog verification failed");
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
        finally
        {
            BusyBar.Visibility = Visibility.Collapsed;
            IsPrimaryButtonEnabled = true;
            deferral.Complete();
        }
    }
}

