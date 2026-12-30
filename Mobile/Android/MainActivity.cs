using Android.App;
using Android.Content.PM;
using Avalonia;
using Avalonia.Android;

namespace DndEncounters;

[Activity(Label = "DndEncounters", MainLauncher = true, Exported = true,
    Theme = "@style/MyTheme.NoActionBar", ScreenOrientation = ScreenOrientation.SensorLandscape,
    WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public sealed class MainActivity : AvaloniaMainActivity<App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder).WithInterFont();
}
