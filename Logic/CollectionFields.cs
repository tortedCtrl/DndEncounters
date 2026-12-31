namespace DndEncounters;

// Конструктор описывает поля один раз при открытии списка. Выбор принадлежит только этому списку.
internal sealed class CollectionFields<T>
{
    internal sealed class Filter(string title, IEnumerable<string> options, Func<T, IEnumerable<string>> values,
        string? pickerLabel = null, bool isFlag = false)
    {
        public string Title => title;
        public string? PickerLabel => pickerLabel;
        public bool IsFlag => isFlag;
        // Списки в бою не запрашивают варианты для полей, видимых только в коллекции.
        public IEnumerable<string> Options { get; } = options.Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.CurrentCultureIgnoreCase);
        public HashSet<string> Selected { get; } = new(StringComparer.CurrentCultureIgnoreCase);

        public bool Matches(T item) => Selected.Count == 0 || Selected.Overlaps(values(item));
    }

    private readonly IEnumerable<T> items;
    private readonly Func<T, string> name;
    private readonly List<Func<T, string?>> searchFields;
    private readonly List<(string Label, Func<IEnumerable<T>, bool, IOrderedEnumerable<T>> Order)> sorts = [];
    public IEnumerable<string> SortLabels => sorts.Select(sort => sort.Label);
    public List<Filter> Filters { get; } = [];
    public string SearchHint { get; }

    public CollectionFields(IEnumerable<T> items, Func<T, string> name, string searchHint = "Поиск по имени",
        string nameSort = "По имени")
    {
        this.items = items;
        this.name = name;
        SearchHint = searchHint;
        searchFields = [name];
        SortBy(nameSort, name, StringComparer.CurrentCultureIgnoreCase);
    }

    private void SortBy<TKey>(string label, Func<T, TKey> key, IComparer<TKey>? comparer = null) =>
        sorts.Add((label, (source, reverse) => reverse
            ? source.OrderByDescending(key, comparer)
            : source.OrderBy(key, comparer)));

    public void Search(Func<T,string?> read) => searchFields.Add(read);

    public void Text(string title, Func<T, string> value, IEnumerable<string>? choices = null,
        string? sort = null, bool search = false, string? pickerLabel = null, char? separator = null)
    {
        if (sort != null) SortBy(sort, value, StringComparer.CurrentCultureIgnoreCase);
        if (search) searchFields.Add(value);
        IEnumerable<string> Values(T item) => separator is char split
            ? (value(item) ?? "").Split(split, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [value(item)];
        var existing = items.SelectMany(Values);
        Filters.Add(new Filter(title, choices?.Concat(existing) ?? existing.Order(StringComparer.CurrentCultureIgnoreCase),
            Values, pickerLabel));
    }

    public void Ranked(string title, Func<T, string> value, string[] order, string sort, string? pickerLabel = null)
    {
        Text(title, value, order, pickerLabel: pickerLabel);
        SortBy(sort, item => Array.IndexOf(order, value(item)));
    }

    public void Number(string title, Func<T, int?> value, string sort, Func<int, string>? format = null,
        IEnumerable<int>? choices = null)
    {
        SortBy(sort, item => value(item) ?? 0);
        string Label(int? number) => number is int n ? format?.Invoke(n) ?? n.ToString() : "Не указано";
        var options = choices?.Select(n => Label(n)) ?? items.Select(value).Distinct().Order().Select(Label);
        Filters.Add(new Filter(title, options, item => [Label(value(item))]));
    }

    public void Multiple(string title, params (string Label, Func<T, bool> Matches)[] choices) =>
        Filters.Add(new Filter(title, choices.Select(c => c.Label),
            item => choices.Where(c => c.Matches(item)).Select(c => c.Label)));

    public void Flag(string title, string yes, string no, Func<T, bool> value) =>
        Filters.Add(new Filter(title, [yes, no], item => [value(item) ? yes : no], isFlag: true));

    public void ManualOrder(Func<T,int> index) =>
        sorts.Insert(0, ("Мой порядок", (source, reverse) => reverse ? source.OrderByDescending(index) : source.OrderBy(index)));

    public List<T> Apply(string? search, int sortIndex, bool reverse)
    {
        var query = search?.Trim() ?? "";
        var matches = items.Where(item =>
            (query.Length == 0 || searchFields.Any(read =>
                read(item)?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true)) &&
            Filters.All(filter => filter.Matches(item)));
        var ordered = sorts[sortIndex].Order(matches, reverse);
        if (sortIndex == 0) return ordered.ToList();
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return (reverse ? ordered.ThenByDescending(name, comparer) : ordered.ThenBy(name, comparer)).ToList();
    }
}
