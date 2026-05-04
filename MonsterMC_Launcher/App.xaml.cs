using System.Windows;
using MonsterMC.Services;

namespace MonsterMC;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AuthService.Initialize();
        SettingsService.Initialize();
    }
}