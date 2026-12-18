using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class AdminPage : Page
{
    public AdminPageViewModel ViewModel { get; }

    public AdminPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<AdminPageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void AddUser_Click(object sender, RoutedEventArgs e) =>
        await ShowUserDialogAsync(null);

    private async void EditUser_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is AdminRowModel row && ViewModel.IsUsersTab)
            await ShowUserDialogAsync(row);
    }

    private async void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Nonaktifkan User",
            Content = $"Nonaktifkan akun {row.Col1}?",
            PrimaryButtonText = "Nonaktifkan",
            CloseButtonText = "Batal"
        };
        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.DeactivateUserAsync(row.Col1);
    }

    private async void UserMenus_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
        var res = await ViewModel.GetUserMenusAsync(row.Col1);
        if (!res.Success || res.Data is null) return;

        var panel = new StackPanel { Spacing = 6 };
        var checks = new List<(string IdMenu, CheckBox Box)>();
        foreach (var m in res.Data)
        {
            var id = m.GetString("IDMENU");
            var label = $"{id} — {m.GetString("NAMA_MENU", m.GetString("KETERANGAN", id))}";
            var cb = new CheckBox { Content = label, IsChecked = m.GetInt("TAMPIL") == 1 };
            checks.Add((id, cb));
            panel.Children.Add(cb);
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Hak Akses: {row.Col1}",
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var list = checks.Select(c => new UserMenuPermissionItem
            {
                IdMenu = c.IdMenu,
                Tampil = c.Box.IsChecked == true ? 1 : 0
            }).ToList();
            await ViewModel.SaveUserMenusAsync(row.Col1, list);
        }
    }

    private async Task ShowUserDialogAsync(AdminRowModel? row)
    {
        var usrId = new TextBox { Header = "ID User", Text = row?.Col1 ?? string.Empty, IsReadOnly = row is not null };
        var kodeKaryawan = new TextBox { Header = "Kode Karyawan", Text = row?.Raw?.GetString("KODE_KARYAWAN", "") ?? string.Empty };
        var nama = new TextBox { Header = "Nama", Text = row?.Col2 ?? string.Empty };
        var level = new ComboBox { Header = "Level", SelectedIndex = row?.Col3 == "Administrator" ? 0 : 1 };
        level.Items.Add("Administrator");
        level.Items.Add("Kasir");
        var pass = new PasswordBox { Header = "Kata Sandi API (Opsional)" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(usrId);
        panel.Children.Add(kodeKaryawan);
        panel.Children.Add(nama);
        panel.Children.Add(level);
        panel.Children.Add(pass);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = row is null ? "Tambah User" : "Ubah User",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(usrId.Text))
        {
            await ViewModel.SaveUserAsync(new UserCreateUpdateRequest
            {
                UsrId = usrId.Text.Trim(),
                KodeKaryawan = string.IsNullOrWhiteSpace(kodeKaryawan.Text) ? usrId.Text.Trim() : kodeKaryawan.Text.Trim(),
                NamaKaryawan = nama.Text.Trim(),
                UsrLevel = level.SelectedItem?.ToString() ?? "Kasir",
                Aktif = 1,
                ApiPassword = string.IsNullOrWhiteSpace(pass.Password) ? null : pass.Password
            });
        }
    }
}

