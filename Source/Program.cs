using static GrandBazaarSync.Localization;

namespace GrandBazaarSync;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Initialize();
        using var instance = new Mutex(true, @"Local\GrandBazaarSaveSync", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show(T("AlreadyOpen"), T("AppTitle"));
            return;
        }
        Application.Run(new MainForm());
    }
}
