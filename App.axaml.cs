using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace DndEncounters
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
#if MOBILE
            if (ApplicationLifetime is ISingleViewApplicationLifetime mobile)
                mobile.MainView = new MainWindow();
#else
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow().CreateDesktopWindow();
            }
#endif

            base.OnFrameworkInitializationCompleted();
        }
    }
}
