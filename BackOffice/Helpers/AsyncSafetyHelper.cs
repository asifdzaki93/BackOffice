using Serilog;

namespace BackOffice.Helpers;

/// <summary>
/// Helper eksekusi async aman untuk event handler WinUI 3 agar exception tak terduga selalu tercatat dan tidak membuat crash.
/// </summary>
public static class AsyncSafetyHelper
{
    private static readonly ILogger _log = Log.ForContext("SourceContext", nameof(AsyncSafetyHelper));

    public static async void RunSafe(Func<Task> action, string context, Action<string>? onError = null)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            // Pembatalan normal saat navigasi keluar halaman
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Unhandled async error in {Context}", context);
            onError?.Invoke(ex.Message);
        }
    }
}

