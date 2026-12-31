using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private void KeepDraft(object card)
    {
        try
        {
            var draft = _store.CreateDraft(card);
            _store.Save<EditorDraft>("editor_drafts.json", [.. _library.EditorDrafts, draft], draft.Id);
            _library.EditorDrafts.Add(draft);
            ShowHome();
            ShowToast(Card("Черновик сохранён", "Откройте его на главной странице."));
        }
        catch (Exception ex) { ShowToast(Card("Не удалось сохранить черновик", ex.Message)); }
    }

    private void DraftList(StackPanel page)
    {
        if (_library.EditorDrafts.Count == 0) return;
        var list = new StackPanel { Spacing = 8 };
        foreach (var draft in _library.EditorDrafts)
        {
            var label = draft.Kind switch
            {
                nameof(HomebrewSpell) => "Заклинание", nameof(HomebrewMagicItem) => "Предмет",
                nameof(HomebrewEquipment) => "Снаряжение", nameof(HomebrewRace) => "Раса",
                nameof(HomebrewClass) => "Класс", nameof(HomebrewFeat) => "Черта",
                nameof(HomebrewBackground) => "Предыстория", nameof(Monster) => "Монстр",
                nameof(Hero) => "Герой", nameof(Encounter) => "Энкаунтер", _ => "Карточка"
            };
            var open = ActionButton(label + " · " + draft.Name, () =>
            {
                try
                {
                    // Каждое открытие создаёт копию, чтобы повторное сохранение не заменило оригинал.
                    T Copy<T>() where T : class => _store.ReadDraft<T>(draft);
                    switch (draft.Kind)
                    {
                        case nameof(HomebrewSpell): ShowSpellEditor(Copy<HomebrewSpell>()); break;
                        case nameof(HomebrewMagicItem): ShowMagicItemEditor(Copy<HomebrewMagicItem>()); break;
                        case nameof(HomebrewEquipment): ShowEquipmentEditor(Copy<HomebrewEquipment>()); break;
                        case nameof(HomebrewRace): ShowRaceEditor(Copy<HomebrewRace>()); break;
                        case nameof(HomebrewClass): ShowClassEditor(Copy<HomebrewClass>()); break;
                        case nameof(HomebrewFeat): ShowFeatEditor(Copy<HomebrewFeat>()); break;
                        case nameof(HomebrewBackground): ShowBackgroundEditor(Copy<HomebrewBackground>()); break;
                        case nameof(Monster): ShowMonsterEditor(Copy<Monster>()); break;
                        case nameof(Hero): ShowQuickHeroEditor(Copy<Hero>(), true); break;
                        case nameof(Encounter): ShowEncounterEditor(Copy<Encounter>(), true); break;
                        default: throw new ArgumentException("Неизвестный тип черновика.");
                    }
                }
                catch (Exception ex) { ShowToast(Card("Не удалось открыть черновик", ex.Message)); }
            });
            list.Children.Add(FieldRow("*,Auto", open, Trash("Удалить черновик", () =>
            {
                try
                {
                    var updated = _library.EditorDrafts.Where(x => x.Id != draft.Id).ToList();
                    _store.Save("editor_drafts.json", updated, draft.Id);
                    _library.EditorDrafts.Remove(draft);
                    ShowHome();
                }
                catch (Exception ex) { ShowToast(Card("Не удалось удалить черновик", ex.Message)); }
            })));
        }
        page.Children.Add(Card("Черновики", "Открываются как новые карточки. Удалите черновик после сохранения."));
        page.Children.Add(list);
    }
}
