using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Infrastructure.Api;

namespace BackOffice.ViewModels.Pages;

public sealed record AiChatMessage(
    bool IsUser,
    string SenderLabel,
    string Content,
    string TimestampText,
    string MetaText);

public partial class TanyaDataAiPageViewModel : ObservableRecipient
{
    private readonly IKasirApiClient _apiClient;

    public ObservableCollection<AiChatMessage> Messages { get; } = [];

    [ObservableProperty] private string _promptText = string.Empty;
    [ObservableProperty] private bool _includeWebSearch;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _aiStatusBadge = "Memeriksa status AI server...";
    [ObservableProperty] private bool _isAiReady;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-30);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;

    public TanyaDataAiPageViewModel(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [RelayCommand]
    public async Task LoadStatusAsync()
    {
        try
        {
            var res = await _apiClient.GetAiStatusAsync();
            if (!res.Success || res.Data is null)
            {
                IsAiReady = false;
                AiStatusBadge = "Status AI tidak tersedia";
                return;
            }
            IsAiReady = res.Data.Enabled && res.Data.HasSumopodKey;
            AiStatusBadge = IsAiReady
                ? $"Aktif · Model: {res.Data.SumopodModel}{(res.Data.HasTavilyKey ? " · Web Search siap" : "")}"
                : "Belum aktif — atur API Key Sumopod di Pengaturan (Admin MN0147).";
        }
        catch (Exception ex)
        {
            IsAiReady = false;
            AiStatusBadge = $"Gagal memuat status AI: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task SendMessageAsync()
    {
        var q = PromptText?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(q) || IsBusy) return;

        ErrorMessage = null;
        PromptText = string.Empty;
        Messages.Add(new AiChatMessage(true, "Anda", q, DateTime.Now.ToString("HH:mm"), ""));
        IsBusy = true;
        try
        {
            var res = await _apiClient.AnalystChatAsync(new Infrastructure.Api.Models.AiAnalystChatRequestDto
            {
                Message = q,
                IncludeWebSearch = IncludeWebSearch,
                From = FromDate.Date,
                To = ToDate.Date
            });
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? "Gagal menghubungi layanan AI server.";
                return;
            }
            var meta = $"Model: {res.Data.Model} · Sumber: {string.Join(", ", res.Data.Sources)}";
            Messages.Add(new AiChatMessage(false, "Asisten AI SIMPOS", res.Data.Answer, DateTime.Now.ToString("HH:mm"), meta));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "TanyaDataAiPageViewModel.SendMessageAsync failed");
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void ClearChat()
    {
        Messages.Clear();
        ErrorMessage = null;
    }

    [RelayCommand]
    public void UseQuickPrompt(string prompt)
    {
        PromptText = prompt;
    }
}

