using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Controls;

public sealed partial class ConnectionStatusBanner : UserControl
{
    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(ConnectionStatusBanner), new PropertyMetadata(false));
    public static readonly DependencyProperty LoadingTextProperty =
        DependencyProperty.Register(nameof(LoadingText), typeof(string), typeof(ConnectionStatusBanner), new PropertyMetadata("Memuat data dari server..."));
    public static readonly DependencyProperty ErrorKindProperty =
        DependencyProperty.Register(nameof(ErrorKind), typeof(ApiErrorKind), typeof(ConnectionStatusBanner),
            new PropertyMetadata(ApiErrorKind.None, OnErrorChanged));
    public static readonly DependencyProperty ErrorDetailProperty =
        DependencyProperty.Register(nameof(ErrorDetail), typeof(string), typeof(ConnectionStatusBanner),
            new PropertyMetadata(string.Empty, OnErrorChanged));
    public static readonly DependencyProperty HasErrorProperty =
        DependencyProperty.Register(nameof(HasError), typeof(bool), typeof(ConnectionStatusBanner), new PropertyMetadata(false));
    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(ConnectionStatusBanner), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty ErrorGlyphProperty =
        DependencyProperty.Register(nameof(ErrorGlyph), typeof(string), typeof(ConnectionStatusBanner), new PropertyMetadata("\uE783"));

    public event RoutedEventHandler? RetryClicked;

    public bool IsLoading { get => (bool)GetValue(IsLoadingProperty); set => SetValue(IsLoadingProperty, value); }
    public string LoadingText { get => (string)GetValue(LoadingTextProperty); set => SetValue(LoadingTextProperty, value); }
    public ApiErrorKind ErrorKind { get => (ApiErrorKind)GetValue(ErrorKindProperty); set => SetValue(ErrorKindProperty, value); }
    public string ErrorDetail { get => (string)GetValue(ErrorDetailProperty); set => SetValue(ErrorDetailProperty, value); }
    public bool HasError { get => (bool)GetValue(HasErrorProperty); private set => SetValue(HasErrorProperty, value); }
    public string ErrorTitle { get => (string)GetValue(ErrorTitleProperty); private set => SetValue(ErrorTitleProperty, value); }
    public string ErrorGlyph { get => (string)GetValue(ErrorGlyphProperty); private set => SetValue(ErrorGlyphProperty, value); }

    public ConnectionStatusBanner() => InitializeComponent();

    private static void OnErrorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ConnectionStatusBanner banner)
            banner.UpdateErrorState();
    }

    private void UpdateErrorState()
    {
        HasError = ErrorKind != ApiErrorKind.None || !string.IsNullOrWhiteSpace(ErrorDetail);
        if (!HasError)
        {
            ErrorTitle = string.Empty;
            return;
        }

        (ErrorTitle, ErrorGlyph) = ErrorKind switch
        {
            ApiErrorKind.NetworkOffline => ("Koneksi Jaringan / Internet Tidak Tersedia", "\uF384"),
            ApiErrorKind.ApiUnreachable => ("Server API Tidak Terhubung", "\uE839"),
            ApiErrorKind.DatabaseDisconnected => ("Database Firebird API Tidak Terhubung", "\uE968"),
            ApiErrorKind.Unauthorized => ("Sesi Login Berakhir", "\uE72E"),
            _ => ("Gagal Memuat Data", "\uE783")
        };
    }

    private void RetryButton_Click(object sender, RoutedEventArgs e) => RetryClicked?.Invoke(this, e);
}

