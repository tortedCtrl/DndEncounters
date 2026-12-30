using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DndEncounters;

public partial class MainWindow
{
    private void ToggleTheme()
    {
        if (ThemeSnapshot.IsVisible) return;

        StartThemeTransition();
        _isLightTheme = !_isLightTheme;
        ApplyTheme();
        try
        {
            _store.Configure(theme: _isLightTheme ? "light" : "dark");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowToast(new TextBlock { Text = "Не удалось сохранить выбор темы для следующего запуска." });
        }
    }

    private void StartThemeTransition()
    {
        if (TopLevel.GetTopLevel(this) is not { } topLevel) return;
        var size = RootGrid.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0 ||
            ThemeButton.TranslatePoint(new Rect(ThemeButton.Bounds.Size).Center, RootGrid) is not { } center)
            return;

        // Снимок прежней темы закрывает страницу. Растущий круг открывает обновлённые элементы.
        var scale = ScreenScale;
        RenderTargetBitmap? snapshot = null;
        try
        {
            snapshot = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
            snapshot.Render(RootGrid);
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
        {
            snapshot?.Dispose();
            return;
        }

        // Фон заполняет окно без повторного применения масштаба экрана к снимку.
        var brush = new ImageBrush(snapshot) { Stretch = Stretch.Fill };
        ThemeSnapshot.Background = brush;
        ThemeSnapshot.IsVisible = true;
        var bounds = new RectangleGeometry(new Rect(size));
        var dx = Math.Max(center.X, size.Width - center.X);
        var dy = Math.Max(center.Y, size.Height - center.Y);
        var maxRadius = Math.Sqrt(dx * dx + dy * dy);
        TimeSpan? start = null;
        topLevel.RequestAnimationFrame(Advance);

        void Advance(TimeSpan now)
        {
            if (ThemeSnapshot.Background != brush) return;
            start ??= now;
            var progress = (now - start.Value).TotalMilliseconds / 500;
            if (progress >= 1 || RootGrid.Bounds.Size != size || ScreenScale != scale)
            {
                EndThemeTransition();
                return;
            }

            var radius = maxRadius * progress * (2 - progress);
            var circle = new EllipseGeometry(new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius));
            ThemeSnapshot.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, bounds, circle);
            topLevel.RequestAnimationFrame(Advance);
        }
    }

    private void EndThemeTransition()
    {
        var snapshot = (ThemeSnapshot.Background as ImageBrush)?.Source as RenderTargetBitmap;
        ThemeSnapshot.IsVisible = false;
        ThemeSnapshot.Background = null;
        ThemeSnapshot.Clip = null;
        snapshot?.Dispose();
    }
}
