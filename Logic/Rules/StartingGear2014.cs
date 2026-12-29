namespace DndEncounters;

internal static class StartingGear2014
{
    internal record Bundle(string Title,params string[] Slots);
    private static readonly Bundle Crossbow = new("Лёгкий арбалет и 20 болтов","Арбалет, лёгкий","Арбалетные болты (20)");
    private static readonly Bundle Simple = new("Простое оружие","Простое оружие");
    private static readonly Bundle Melee = new("Простое рукопашное оружие","Простое рукопашное оружие");
    private static readonly Bundle[] Martial = [new("Воинское оружие и щит","Воинское оружие","Щит"),new("Два воинских оружия","Воинское оружие","Воинское оружие")];
    private static readonly Bundle[] Focus = [One("Мешочек с компонентами"),One("Магическая фокусировка")];
    private static Bundle One(string name) => new(name,name);
    private static Bundle[] Packs(params string[] names) => names.Select(n=>One("Набор "+n)).ToArray();
    private const string Dungeon="исследователя подземелий", Travel="путешественника", Priest="священника";
    internal static Bundle[][] Groups(string name) => name switch
    {
        "Паладин" => [Martial,[new("Пять метательных копий","Метательное копьё:5"),Melee],Packs(Priest,Travel),[One("Кольчуга")],[One("Священный символ")]],
        "Воин" => [[One("Кольчуга"),new("Кожаный доспех, длинный лук и 20 стрел","Кожаный","Длинный лук","Стрелы (20)")],Martial,[Crossbow,new("Два ручных топора","Ручной топор","Ручной топор")],Packs(Dungeon,Travel)],
        "Варвар" => [[One("Секира"),One("Воинское рукопашное оружие")],[new("Два ручных топора","Ручной топор","Ручной топор"),Simple],Packs(Travel),[new("Четыре метательных копья","Метательное копьё:4")]],
        "Изобретатель" => [[new("Два простых оружия","Простое оружие","Простое оружие")],[Crossbow],[One("Проклёпанный кожаный"),One("Чешуйчатый")],[One("Воровские инструменты")],Packs(Dungeon)],
        "Бард" => [[One("Кожаный")],[One("Кинжал")],[One("Рапира"),One("Длинный меч"),Simple],Packs("дипломата","артиста"),[One("Музыкальный инструмент")]],
        "Жрец" => [[One("Булава"),One("Боевой молот")],[One("Чешуйчатый"),One("Кожаный"),One("Кольчуга")],[Crossbow,Simple],Packs(Priest,Travel),[One("Щит")],[One("Священный символ")]],
        "Друид" => [[new("Деревянный щит","Щит"),Simple],[One("Скимитар"),Melee],[One("Кожаный")],Packs(Travel),[One("Фокусировка друида")]],
        "Монах" => [[One("Короткий меч"),Simple],Packs(Dungeon,Travel),[new("Десять дротиков","Дротик:10")]],
        "Следопыт" => [[One("Чешуйчатый"),One("Кожаный")],[new("Два коротких меча","Короткий меч","Короткий меч"),new("Два простых рукопашных оружия",Melee.Title,Melee.Title)],Packs(Dungeon,Travel),[new("Длинный лук и 20 стрел","Длинный лук","Стрелы (20)")]],
        "Плут" => [[One("Рапира"),One("Короткий меч")],[new("Короткий лук и 20 стрел","Короткий лук","Стрелы (20)"),One("Короткий меч")],Packs("взломщика",Dungeon,Travel),[One("Кожаный")],[new("Два кинжала","Кинжал","Кинжал")],[One("Воровские инструменты")]],
        "Чародей" => [[Crossbow,Simple],Focus,Packs(Dungeon,Travel),[new("Два кинжала","Кинжал","Кинжал")]],
        "Колдун" => [[Crossbow,Simple],Focus,Packs("учёного",Dungeon),[One("Кожаный")],[Simple],[new("Два кинжала","Кинжал","Кинжал")]],
        "Волшебник" => [[One("Боевой посох"),One("Кинжал")],Focus,Packs("учёного",Travel),[One("Книга заклинаний")]],
        _ => []
    };

    internal static HomebrewEquipment[] Items(string slot) => Equipment2014.Items.Where(i=>slot switch
    {
        "Воинское оружие" => i.Category.StartsWith("Воинское "),
        "Простое оружие" => i.Category.StartsWith("Простое "),
        "Магическая фокусировка" => i.Name is "Волшебная палочка" or "Жезл" or "Кристалл" or "Посох" or "Сфера",
        "Фокусировка друида" => i.Name is "Веточка омелы" or "Деревянный посох" or "Тисовая палочка" or "Тотем",
        "Священный символ" => i.Name is "Амулет" or "Реликварий" or "Эмблема",
        _ => i.Category==slot || i.Name==slot.Split(':')[0]
    }).ToArray();

    internal static void Select(CharacterSheet s,string key,Bundle? bundle)
    {
        s.Gear.RemoveAll(g=>g.OriginChoice?.StartsWith(key+"/")==true);
        s.Fields.Remove(key);
        if (bundle==null) return;
        s.Fields[key]=bundle.Title;
        for(int i=0;i<bundle.Slots.Length;i++)
        {
            var slot=bundle.Slots[i];
            var items=Items(slot);
            if(items.Length==1) s.Gear.Add(new Gear {Equipment=items[0],OriginChoice=key+"/"+i,
                Quantity=int.TryParse(slot.Split(':').Last(),out int count)?count:1});
        }
    }
}
