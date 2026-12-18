namespace WinUI3Template.Helpers.Application;

public class ConstantHelper
{
#if DEBUG
    public static readonly string AppDisplayName = "SIMPOS BackOffice (Debug)";
#else
    public static readonly string AppDisplayName = "SIMPOS BackOffice";
#endif
}
