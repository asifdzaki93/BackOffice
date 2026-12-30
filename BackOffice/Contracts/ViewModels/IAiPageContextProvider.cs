using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Contracts.ViewModels;

public sealed record AiPageContextSnapshot(
    AnalystPageContextDto Context,
    string ChipLabel,
    IReadOnlyList<string> SuggestedPrompts);

/// <summary>
/// Diimplementasikan oleh ViewModel halaman yang ingin memberikan konteks langsung
/// ke Copilot Side Drawer (ala Microsoft Copilot di Outlook).
/// </summary>
public interface IAiPageContextProvider
{
    AiPageContextSnapshot BuildAiPageContext();
}

