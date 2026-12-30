using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class AdminPage : Page
{
    public AdminPageViewModel ViewModel { get; }

    public AdminPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<AdminPageViewModel>();
        InitializeComponent();
        ViewModel.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(AdminPageViewModel.CompanyLogoBytes))
                await RenderCompanyLogoAsync(ViewModel.CompanyLogoBytes);
        };
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is int tabIdx)
        {
            ApplyTabSelection(tabIdx);
        }
        else if (e.Parameter is string s && string.Equals(s, "settings", StringComparison.OrdinalIgnoreCase))
        {
            ApplyTabSelection(1);
        }
    }

    private void ApplyTabSelection(int tabIdx)
    {
        var item = tabIdx switch
        {
            1 => TabItemSettings,
            2 => TabItemLogs,
            3 => TabItemMaintenance,
            4 => TabItemExcel,
            5 => TabItemRefs,
            _ => TabItemUsers
        };
        if (item is not null)
            AdminSelectorBar.SelectedItem = item;
        ViewModel.SelectedTabIndex = tabIdx;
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

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportExcel_Click(object sender, RoutedEventArgs e) 
    {
        try { await SaveExcelExportAsync(templateOnly: false); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.ExportExcel_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DownloadExcelTemplate_Click(object sender, RoutedEventArgs e) 
    {
        try { await SaveExcelExportAsync(templateOnly: true); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.DownloadExcelTemplate_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task SaveExcelExportAsync(bool templateOnly)
    {
        var bytes = await ViewModel.DownloadExcelAsync(templateOnly);
        if (bytes is null) return;

        var ext = ViewModel.SelectedExcelFormat;
        var label = ext == "xls" ? "Excel 97-2003 (Kompatibel KASIR.exe)" : "Excel Workbook";
        var fileExt = ext == "xls" ? ".xls" : ".xlsx";
        var suggested = $"{(templateOnly ? "Template_SIMPOS" : "Export_Master_SIMPOS")}_{DateTime.Now:yyyyMMdd_HHmm}";

        var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
            .PickSaveFileAsync(suggested, label, fileExt);
        if (string.IsNullOrEmpty(path)) return;

        await File.WriteAllBytesAsync(path, bytes);
        ViewModel.StatusMessage = $"File Excel berhasil disimpan ke: {path}";
    }

    private async void PickExcelImportFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickOpenFileAsync(".xlsx", ".xls");
            if (!string.IsNullOrEmpty(path))
                ViewModel.SetSelectedImportFile(path);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal memilih file Excel: {ex.Message}";
        }
    }

    private async void PreviewExcelImport_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.RunExcelImportAsync(dryRun: true); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.PreviewExcelImport_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void CommitExcelImport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var preview = ViewModel.LastImportResult;
            if (preview is null) return;

            var stockNote = ViewModel.ImportUpdateStock
                ? "\n\nPERINGATAN: Opsi timpa stok berjalan AKTIF — stok barang lama akan diubah mengikuti kolom STOK OPNAME."
                : "\n\nStok berjalan barang lama aman (tidak ditimpa).";

            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Impor Data Excel",
                Content = $"Terapkan perubahan dari '{preview.FileName}' ke DATA.FDB?\n\n" +
                          $"• Data baru ditambahkan: {preview.TotalInserted}\n" +
                          $"• Data eksisting diperbarui: {preview.TotalUpdated}\n" +
                          $"• Baris dilewati: {preview.TotalSkipped}\n" +
                          $"• Error validasi: {preview.TotalErrors}" + stockNote,
                PrimaryButtonText = "Ya, Terapkan Impor",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };

            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
                await ViewModel.RunExcelImportAsync(dryRun: false);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.CommitExcelImport_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void AddUser_Click(object sender, RoutedEventArgs e) 
    {
        try { await ShowUserDialogAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.AddUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is AdminRowModel row && ViewModel.IsUsersTab)
                await ShowUserDialogAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.EditUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
            var actionText = row.IsStatusActive ? "Nonaktifkan" : "Aktifkan Kembali";
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"{actionText} User",
                Content = row.IsStatusActive
                    ? $"Nonaktifkan akun '{row.Col1}' ({row.Col2})? User tidak akan dapat login sampai diaktifkan kembali."
                    : $"Aktifkan kembali akun '{row.Col1}' ({row.Col2})?",
                PrimaryButtonText = actionText,
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
                await ViewModel.ToggleUserActiveAsync(row);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.DeleteUser_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void UserMenus_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not AdminRowModel row || !ViewModel.IsUsersTab) return;
            var res = await ViewModel.GetUserMenusAsync(row.Col1);
            if (!res.Success || res.Data is null) { ViewModel.ErrorMessage = res.Error ?? "Gagal memuat hak akses menu."; return; }

            var items = res.Data.Select(m => (
                Id: m.GetString("idMenu", m.GetString("IDMENU", "")).Trim(),
                Caption: FirstNonEmpty(m.GetString("captionMenu", ""), m.GetString("CAPTION_MENU", ""), m.GetString("namaMenu", ""), m.GetString("NAMA_MENU", ""), m.GetString("idMenu", m.GetString("IDMENU", ""))),
                Parent: m.GetString("mParent", m.GetString("MPARENT", "0")).Trim(),
                Level: m.GetInt("mLevel") > 0 ? m.GetInt("mLevel") : m.GetInt("MLEVEL"),
                Tampil: m.GetInt("tampil") == 1 || m.GetInt("TAMPIL") == 1
            )).Where(x => !string.IsNullOrWhiteSpace(x.Id)).ToList();

            var root = new StackPanel { Spacing = 10, Width = 560 };
            var searchBox = new TextBox { PlaceholderText = "Cari nama menu atau kode MN..." };
            var counterText = new TextBlock { FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };

            var checkMap = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
            var rowMap = new Dictionary<string, (FrameworkElement Row, string SearchKey, string Parent)>(StringComparer.OrdinalIgnoreCase);
            var groupHeaders = new List<(string GroupId, CheckBox HeaderBox, List<string> ChildIds)>();

            var listPanel = new StackPanel { Spacing = 6 };
            var updating = false;

            void RefreshCounter()
            {
                int active = checkMap.Values.Count(c => c.IsChecked == true);
                counterText.Text = $"{active}/{checkMap.Count} menu aktif";
            }

            void RefreshGroupStates()
            {
                if (updating) return;
                updating = true;
                try
                {
                    foreach (var g in groupHeaders)
                    {
                        if (g.ChildIds.Count == 0) continue;
                        int onCount = g.ChildIds.Count(id => checkMap.TryGetValue(id, out var cb) && cb.IsChecked == true);
                        g.HeaderBox.IsChecked = onCount == g.ChildIds.Count ? true : onCount == 0 ? false : null;
                    }
                    RefreshCounter();
                }
                finally { updating = false; }
            }

            var topModules = items.Where(x => x.Level == 0 || x.Parent == "0" || string.IsNullOrWhiteSpace(x.Parent)).ToList();
            var assignedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var mod in topModules)
            {
                assignedIds.Add(mod.Id);
                var children = items.Where(x => string.Equals(x.Parent, mod.Id, StringComparison.OrdinalIgnoreCase) && !string.Equals(x.Id, mod.Id, StringComparison.OrdinalIgnoreCase)).ToList();
                // Include grandchildren recursively
                var allKids = new List<(string Id, string Caption, string Parent, int Level, bool Tampil)>();
                var queue = new Queue<string>(children.Select(c => c.Id));
                foreach (var c in children) { allKids.Add(c); assignedIds.Add(c.Id); }
                while (queue.Count > 0)
                {
                    var pid = queue.Dequeue();
                    foreach (var sub in items.Where(x => string.Equals(x.Parent, pid, StringComparison.OrdinalIgnoreCase) && !assignedIds.Contains(x.Id)))
                    {
                        assignedIds.Add(sub.Id);
                        allKids.Add(sub);
                        queue.Enqueue(sub.Id);
                    }
                }

                var headerBorder = new Border
                {
                    Padding = new Thickness(10, 6, 10, 6),
                    CornerRadius = new CornerRadius(6),
                    Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardSubtleBrush"]
                };
                var headerCb = new CheckBox
                {
                    IsThreeState = allKids.Count > 0,
                    IsChecked = mod.Tampil,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Content = $"{mod.Caption}  ({mod.Id})"
                };
                checkMap[mod.Id] = headerCb;
                headerBorder.Child = headerCb;
                listPanel.Children.Add(headerBorder);
                rowMap[mod.Id] = (headerBorder, $"{mod.Id} {mod.Caption}", mod.Id);

                var kidIds = allKids.Select(k => k.Id).ToList();
                groupHeaders.Add((mod.Id, headerCb, kidIds));

                headerCb.Click += (_, _) =>
                {
                    if (updating) return;
                    bool target = headerCb.IsChecked != false;
                    updating = true;
                    try
                    {
                        headerCb.IsChecked = target;
                        foreach (var kidId in kidIds)
                            if (checkMap.TryGetValue(kidId, out var kcb)) kcb.IsChecked = target;
                        RefreshCounter();
                    }
                    finally { updating = false; }
                };

                foreach (var kid in allKids)
                {
                    var cb = new CheckBox
                    {
                        IsChecked = kid.Tampil,
                        Margin = new Thickness(kid.Level >= 2 ? 36 : 20, 0, 0, 0),
                        Content = new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                new TextBlock { Text = kid.Caption, FontSize = 12.5 },
                                new TextBlock { Text = kid.Id, FontSize = 11, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center }
                            }
                        }
                    };
                    cb.Click += (_, _) => RefreshGroupStates();
                    checkMap[kid.Id] = cb;
                    listPanel.Children.Add(cb);
                    rowMap[kid.Id] = (cb, $"{kid.Id} {kid.Caption}", mod.Id);
                }
            }

            // Orphan items (if any)
            foreach (var orphan in items.Where(x => !assignedIds.Contains(x.Id)))
            {
                var cb = new CheckBox { IsChecked = orphan.Tampil, Content = $"{orphan.Caption} ({orphan.Id})" };
                cb.Click += (_, _) => RefreshCounter();
                checkMap[orphan.Id] = cb;
                listPanel.Children.Add(cb);
                rowMap[orphan.Id] = (cb, $"{orphan.Id} {orphan.Caption}", orphan.Id);
            }

            RefreshGroupStates();

            void ApplyPreset(Func<string, bool> predicate)
            {
                updating = true;
                try
                {
                    foreach (var (id, cb) in checkMap)
                        cb.IsChecked = predicate(id);
                }
                finally { updating = false; }
                RefreshGroupStates();
            }

            var btnAll = new Button { Content = "Pilih Semua", Padding = new Thickness(8, 4, 8, 4), FontSize = 11.5 };
            btnAll.Click += (_, _) => ApplyPreset(_ => true);
            var btnNone = new Button { Content = "Kosongkan", Padding = new Thickness(8, 4, 8, 4), FontSize = 11.5 };
            btnNone.Click += (_, _) => ApplyPreset(_ => false);
            var btnKasir = new Button { Content = "Preset Kasir", Padding = new Thickness(8, 4, 8, 4), FontSize = 11.5 };
            btnKasir.Click += (_, _) => ApplyPreset(id =>
            {
                if (!int.TryParse(id.Replace("MN", "", StringComparison.OrdinalIgnoreCase), out var n)) return false;
                return (n >= 1 && n <= 8) || (n >= 10 && n <= 24);
            });
            var btnGudang = new Button { Content = "Preset Gudang", Padding = new Thickness(8, 4, 8, 4), FontSize = 11.5 };
            btnGudang.Click += (_, _) => ApplyPreset(id =>
            {
                if (!int.TryParse(id.Replace("MN", "", StringComparison.OrdinalIgnoreCase), out var n)) return false;
                return (n >= 1 && n <= 8) || (n >= 25 && n <= 45) || (n >= 65 && n <= 80);
            });

            searchBox.TextChanged += (_, _) =>
            {
                var q = searchBox.Text.Trim();
                foreach (var (_, info) in rowMap)
                    info.Row.Visibility = string.IsNullOrWhiteSpace(q) || info.SearchKey.Contains(q, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            };

            var actionBar = new Grid { ColumnSpacing = 6 };
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            btnPanel.Children.Add(btnAll);
            btnPanel.Children.Add(btnNone);
            btnPanel.Children.Add(btnKasir);
            btnPanel.Children.Add(btnGudang);
            Grid.SetColumn(btnPanel, 0);
            Grid.SetColumn(counterText, 1);
            actionBar.Children.Add(btnPanel);
            actionBar.Children.Add(counterText);

            root.Children.Add(searchBox);
            root.Children.Add(actionBar);
            root.Children.Add(new ScrollViewer { Content = listPanel, MaxHeight = 420 });

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Hak Akses Menu — {row.Col1} ({row.Col3})",
                Content = root,
                PrimaryButtonText = "Simpan Hak Akses",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Primary
            };

            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog, 620) == ContentDialogResult.Primary)
            {
                var list = checkMap.Select(kv => new UserMenuPermissionItem
                {
                    IdMenu = kv.Key,
                    Tampil = kv.Value.IsChecked == true ? 1 : 0
                }).ToList();
                await ViewModel.SaveUserMenusAsync(row.Col1, list);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AdminPage.UserMenus_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private static string FirstNonEmpty(params string?[] vals)
    {
        foreach (var v in vals)
            if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
        return string.Empty;
    }

    private async Task ShowUserDialogAsync(AdminRowModel? row)
    {
        var errBar = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false, IsOpen = false };

        var empCombo = new ComboBox
        {
            Header = "Pilih dari Data Karyawan (Opsional)",
            PlaceholderText = "Auto-isi kode & nama karyawan...",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        foreach (var emp in ViewModel.EmployeeOptions)
            empCombo.Items.Add(emp);
        empCombo.DisplayMemberPath = nameof(FilterOption.Nama);

        var usrId = new TextBox
        {
            Header = "ID User *",
            MaxLength = 10,
            PlaceholderText = "mis. kasir1",
            Text = row?.Col1 ?? string.Empty,
            IsReadOnly = row is not null
        };
        var kodeKaryawan = new TextBox
        {
            Header = "Kode Karyawan",
            PlaceholderText = "mis. E0003",
            Text = row?.Raw?.GetString("KODE_KARYAWAN", "") ?? string.Empty
        };
        var nama = new TextBox
        {
            Header = "Nama Lengkap *",
            PlaceholderText = "Nama yang tampil di nota & log",
            Text = row?.Col2 ?? string.Empty,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        empCombo.SelectionChanged += (_, _) =>
        {
            if (empCombo.SelectedItem is FilterOption opt)
            {
                kodeKaryawan.Text = opt.Kode;
                var sepIdx = opt.Nama.IndexOf(" — ", StringComparison.Ordinal);
                nama.Text = sepIdx >= 0 ? opt.Nama[(sepIdx + 3)..] : opt.Nama;
            }
        };

        var level = new ComboBox { Header = "Level Akses", HorizontalAlignment = HorizontalAlignment.Stretch };
        string[] levels = ["Administrator", "Supervisor", "Kasir", "Gudang"];
        foreach (var lv in levels) level.Items.Add(lv);
        var currentLvl = row?.Col3 ?? "Kasir";
        level.SelectedItem = levels.FirstOrDefault(l => l.Equals(currentLvl, StringComparison.OrdinalIgnoreCase)) ?? "Kasir";

        var aktifToggle = new ToggleSwitch
        {
            Header = "Status Akun",
            OnContent = "Aktif",
            OffContent = "Nonaktif",
            IsOn = row?.IsStatusActive ?? true
        };

        var pass = new PasswordBox
        {
            Header = "Kata Sandi API (Opsional)",
            PlaceholderText = row is null ? "Kosong = sama dengan ID User saat login awal" : "Kosongkan bila tidak ingin mengubah sandi"
        };
        var passHint = new TextBlock
        {
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
            Text = "Mengubah data user di sini tidak menimpa kata sandi aplikasi KASIR.exe."
        };

        var row1 = new Grid { ColumnSpacing = 10 };
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(usrId, 0);
        Grid.SetColumn(kodeKaryawan, 1);
        row1.Children.Add(usrId);
        row1.Children.Add(kodeKaryawan);

        var row2 = new Grid { ColumnSpacing = 10 };
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(level, 0);
        Grid.SetColumn(aktifToggle, 1);
        row2.Children.Add(level);
        row2.Children.Add(aktifToggle);

        var panel = new StackPanel { Spacing = 10, Width = 420 };
        panel.Children.Add(errBar);
        if (ViewModel.EmployeeOptions.Count > 0) panel.Children.Add(empCombo);
        panel.Children.Add(row1);
        panel.Children.Add(nama);
        panel.Children.Add(row2);
        panel.Children.Add(pass);
        panel.Children.Add(passHint);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = row is null ? "Tambah User Baru" : $"Ubah User — {row.Col1}",
            Content = panel,
            PrimaryButtonText = "Simpan User",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (string.IsNullOrWhiteSpace(usrId.Text))
            {
                errBar.Message = "ID User wajib diisi.";
                errBar.IsOpen = true;
                args.Cancel = true;
                return;
            }
            if (string.IsNullOrWhiteSpace(nama.Text))
            {
                errBar.Message = "Nama lengkap wajib diisi.";
                errBar.IsOpen = true;
                args.Cancel = true;
            }
        };

        if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog, 470) == ContentDialogResult.Primary)
        {
            await ViewModel.SaveUserAsync(new UserCreateUpdateRequest
            {
                UsrId = usrId.Text.Trim(),
                KodeKaryawan = string.IsNullOrWhiteSpace(kodeKaryawan.Text) ? usrId.Text.Trim() : kodeKaryawan.Text.Trim(),
                NamaKaryawan = nama.Text.Trim(),
                UsrLevel = level.SelectedItem?.ToString() ?? "Kasir",
                Aktif = aktifToggle.IsOn ? 1 : 0,
                ApiPassword = string.IsNullOrWhiteSpace(pass.Password) ? null : pass.Password
            });
        }
    }

    private async void LogSearch_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter)
            await ViewModel.SearchLogsCommand.ExecuteAsync(null);
    }

    private async void ClosePeriod_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.KodePeriode)) return;
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Tutup Periode",
                Content = $"Tutup periode akuntansi '{ViewModel.KodePeriode.Trim()}' dan pindahkan saldo akhir menjadi saldo awal periode berikutnya?",
                PrimaryButtonText = "Ya, Tutup Periode",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.ClosePeriodCommand.ExecuteAsync(null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void RecalcKartuStok_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Rekalkulasi Kartu Stok",
                Content = "Hitung ulang seluruh saldo berjalan pada KARTU_STOK sekarang?",
                PrimaryButtonText = "Jalankan",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.RecalcKartuStokCommand.ExecuteAsync(null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DownloadBackup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not BackupFileVm item) return;
            var bytes = await ViewModel.DownloadBackupBytesAsync(item.FileName);
            if (bytes is null) return;
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickSaveFileAsync(Path.GetFileNameWithoutExtension(item.FileName), "Firebird Backup (.fdk)", ".fdk");
            if (string.IsNullOrWhiteSpace(path)) return;
            await File.WriteAllBytesAsync(path, bytes);
            ViewModel.StatusMessage = $"Backup disimpan ke: {path}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DeleteBackup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not BackupFileVm item) return;
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Hapus File Backup",
                Content = $"Hapus permanen file backup '{item.FileName}' ({item.SizeFormatted})?",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal",
                DefaultButton = ContentDialogButton.Close
            };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.DeleteBackupAsync(item.FileName);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void ExportImportIssues_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var text = ViewModel.BuildImportIssuesExportText();
            if (string.IsNullOrWhiteSpace(text)) return;
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickSaveFileAsync($"Log_Error_Impor_Excel_{DateTime.Now:yyyyMMdd_HHmm}", "Text File", ".txt");
            if (string.IsNullOrWhiteSpace(path)) return;
            await File.WriteAllTextAsync(path, text);
            ViewModel.StatusMessage = $"Log error impor disimpan ke: {path}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private void RefEntityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        if ((sender as ComboBox)?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            ViewModel.SelectedRefEntity = tag;
    }

    private async void AddRef_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRefEntity == "services") await ShowServiceDialogAsync(null);
            else await ShowReferenceDialogAsync(null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void EditRef_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row) return;
        try
        {
            if (ViewModel.SelectedRefEntity == "services") await ShowServiceDialogAsync(row);
            else await ShowReferenceDialogAsync(row);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DeleteRef_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not AdminRowModel row) return;
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Hapus Referensi",
                Content = $"Hapus data referensi {row.Col1} — {row.Col2}?",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.DeleteReferenceAsync(row.Col1);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async Task ShowServiceDialogAsync(AdminRowModel? row)
    {
        string? initialCode = row?.Col1;
        if (row is null)
        {
            var next = await Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>()
                .GetNextCodeAsync("/api/master/services/next-code");
            if (next.Success && !string.IsNullOrWhiteSpace(next.Data?.NextCode))
                initialCode = next.Data.NextCode;
        }
        var dialog = new BackOffice.Views.Dialogs.ServiceItemEditorDialog(initialCode, row?.Col2, row?.Raw?.GetDecimal("BIAYA") ?? 0, row is not null);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            await ViewModel.SaveReferenceAsync("/api/master/services", new { kodeService = dialog.CodeValue, namaService = dialog.NameValue, biaya = dialog.FeeValue }, "Jasa");
        }
    }

    private async Task ShowReferenceDialogAsync(AdminRowModel? row)
    {
        string? initialCode = row?.Col1;
        if (row is null && ViewModel.SelectedRefEntity is "divisions" or "groups" or "racks" or "branches" or "warehouses")
        {
            var next = await Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>()
                .GetNextCodeAsync($"/api/master/{ViewModel.SelectedRefEntity}/next-code");
            if (next.Success && !string.IsNullOrWhiteSpace(next.Data?.NextCode))
                initialCode = next.Data.NextCode;
        }
        var dialog = new BackOffice.Views.Dialogs.SimpleLookupEditorDialog(
            row is null ? "Tambah Referensi" : "Ubah Referensi",
            "Kode",
            "Nama",
            initialCode,
            row?.Col2,
            isEdit: row is not null,
            extraLabel: ViewModel.SelectedRefEntity == "groups" ? "Kode Divisi" : null,
            initialExtra: row?.Raw?.GetString("KODE_DIVISI", ""));

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            object payload = ViewModel.SelectedRefEntity switch
            {
                "divisions" => new { kodeDivisi = dialog.CodeValue, namaDivisi = dialog.NameValue },
                "groups" => new { kodeKelompok = dialog.CodeValue, namaKelompok = dialog.NameValue, kodeDivisi = dialog.ExtraValue },
                "units" => new { kodeSatuan = dialog.CodeValue, namaSatuan = dialog.NameValue },
                "warehouses" => new { kodeGudang = dialog.CodeValue, namaGudang = dialog.NameValue },
                "racks" => new { kodeRak = dialog.CodeValue, namaRak = dialog.NameValue },
                "banks" => new { kodeBank = dialog.CodeValue, namaBank = dialog.NameValue },
                _ => new { kodeCabang = dialog.CodeValue, namaCabang = dialog.NameValue }
            };
            await ViewModel.SaveReferenceAsync($"/api/master/{ViewModel.SelectedRefEntity}", payload, "Referensi");
        }
    }

    private async void RunInventoryUtility_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Utility Inventori",
                Content = "Jalankan aksi pemeliharaan inventori yang dipilih pada database aktif? Perubahan akan dicatat di USR_LOG.",
                PrimaryButtonText = "Proses",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.RunInventoryUtilityAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void UploadLogo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>().PickOpenFileAsync(".png", ".jpg", ".jpeg", ".webp");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            var bytes = await File.ReadAllBytesAsync(path);
            await ViewModel.UploadCompanyLogoAsync(bytes, Path.GetFileName(path));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void DeleteLogo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Hapus Logo Perusahaan",
                Content = "Hapus logo perusahaan saat ini? Seluruh PDF laporan akan kembali memakai monogram inisial toko.",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.DeleteCompanyLogoAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async Task RenderCompanyLogoAsync(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            CompanyLogoImage.Source = null;
            NoLogoHint.Visibility = Visibility.Visible;
            return;
        }
        try
        {
            using var stream = new global::Windows.Storage.Streams.InMemoryRandomAccessStream();
            await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(bytes));
            stream.Seek(0);
            var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            await bmp.SetSourceAsync(stream);
            CompanyLogoImage.Source = bmp;
            NoLogoHint.Visibility = Visibility.Collapsed;
        }
        catch
        {
            CompanyLogoImage.Source = null;
            NoLogoHint.Visibility = Visibility.Visible;
        }
    }
}

