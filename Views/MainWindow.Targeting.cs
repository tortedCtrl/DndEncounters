using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private static readonly string[] TargetGroups = ["Любое существо","На себя","Союзник","Другой союзник","Враг","Другое существо",
            "Все существа","Предмет","Точка в пространстве","Согласное существо","Атакующий","Мёртвое существо"];
    private static readonly string[] TargetModes = ["Не задано","Одна цель","Несколько целей","Область","Отдельные лучи"];
    private static readonly string[] AreaShapes = ["Без формы","Сфера","Конус","Куб","Цилиндр","Линия","Круг","Квадрат","Стена","Полусфера","Кольцо"];

    private static string TargetSummary(Targeting t)
    {
        var parts = new List<string> { TargetGroups.ElementAtOrDefault((int)t.Group) ?? "Цель" };
        if (t.Mode != TargetMode.Unspecified) parts.Add(TargetModes.ElementAtOrDefault((int)t.Mode) ?? "");
        if (t.Limit > 0) parts.Add($"до {t.Limit}");
        if (t.Reach.Length > 0) parts.Add(t.Reach);
        if (t.Mode == TargetMode.Area)
        {
            parts.Add(AreaShapes.ElementAtOrDefault((int)t.Shape) ?? "");
            parts.Add(string.Join(" × ",new[] { t.Size,t.Width,t.Height }.Where(x => !string.IsNullOrWhiteSpace(x))));
        }
        return string.Join(" · ",parts.Where(x => x.Length > 0));
    }

    private Func<Targeting?> TargetFields(StackPanel parent,Targeting? saved)
    {
        var group = Select(TargetGroups,"Получатель");
        var mode = Select(TargetModes,"Выбор целей");
        var shape = Select(AreaShapes,"Форма");
        group.SelectedIndex = (int)(saved?.Group ?? 0);
        mode.SelectedIndex = (int)(saved?.Mode ?? 0);
        shape.SelectedIndex = (int)(saved?.Shape ?? 0);
        var limit = new NumericUpDown { Minimum = 0, Maximum = int.MaxValue, Value = saved?.Limit ?? 0, FormatString = "0" };
        var reach = Input("Касание или 60 фт.",text:saved?.Reach);
        var size = Input("20 фт.",text:saved?.Size);
        var width = Input("5 фт.",text:saved?.Width);
        var height = Input("40 фт.",text:saved?.Height);
        var area = FieldRow("*,*,*,*",Field("Форма",shape),Field("Радиус / длина / ребро",size),Field("Ширина",width),Field("Высота",height));
        void Update() => area.IsVisible = mode.SelectedIndex == (int)TargetMode.Area;
        mode.SelectionChanged += (_,_) => Update();
        Update();
        parent.Children.Add(FieldRow("*,*",Field("Получатель",group),Field("Выбор целей",mode)));
        parent.Children.Add(FieldRow("*,*",Field("Досягаемость",reach),Field("Целей или лучей · 0 без лимита",limit)));
        parent.Children.Add(area);
        return () =>
        {
            var result = new Targeting((TargetGroup)group.SelectedIndex,(TargetMode)mode.SelectedIndex,
                (int)(limit.Value ?? 0),area.IsVisible ? (AreaShape)shape.SelectedIndex : AreaShape.None,
                reach.Text?.Trim() ?? "",size.Text?.Trim() ?? "",width.Text?.Trim() ?? "",height.Text?.Trim() ?? "");
            return result == new Targeting(0,0,0,0,"","","","") ? null : result;
        };
    }
}
