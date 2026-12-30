using Avalonia.Controls;

namespace DndEncounters;

public partial class MainWindow
{
    private sealed partial class SheetView
    {
        private void ShowWildMagic(WildMagic2014.Check check)
        {
            string roll = $"Дикая магия · к20 = {check.Die} · порог {check.Threshold}";
            if (check.Results.Length==0)
            {
                Notice(roll + (Auto.RisingWildMagic ? $" · следующий порог {WildMagic2014.Threshold(S,Auto)}" : ""));
                return;
            }
            var panel = Stack(Text(roll,17,true));
            void Present(WildMagic2014.Result effect,bool choose)
            {
                var card = Stack(w.CreateFormattedTextBlock(effect.Description));
                panel.Children.Add(Box($"к100 · {effect.Roll}",card));
                if (effect.Formula.Length>0) card.Children.Add(Text(effect.Formula,18,true));
                if (choose)
                {
                    card.Children.Add(Button("Выбрать этот эффект",() =>
                    {
                        panel.Children.Clear();
                        panel.Children.Add(Text(roll,17,true));
                        Present(effect,false);
                    }));
                    return;
                }
                if (effect.Action is not {} action) return;
                TextBox? healing = null;
                if (effect.Key == 83)
                {
                    healing = w.Input("Сумма урона","0");
                    card.Children.Add(w.Field("Фактический урон всем целям для лечения",healing));
                }
                var error = Text("");
                card.Children.Add(error);
                void Apply(bool half)
                {
                    int amount = 0;
                    if (healing != null && (!int.TryParse(healing.Text,out amount) || amount < 0))
                    {
                        error.Text = "Введите целое число от нуля.";
                        return;
                    }
                    CloseDialog(panel);
                    Commit(()=>WildMagic2014.Apply(S,effect,half,amount));
                }
                card.Children.Add(Button(action,()=>Apply(false),true));
                if (effect.Key==7)
                    card.Children.Add(Button($"Успех спасброска ЛОВ · получить {effect.Amount/2} урона огнём",()=>Apply(true)));
                if (effect.Key is 41 or 51 or 71 or 93 or 95 or 33)
                    card.Children.Add(Text("Снять досрочно можно в активных эффектах. Длительность отслеживает игрок."));
            }
            if (check.Results.Length>1) panel.Children.Add(Text("Контролируемый хаос · выберите одну волну"));
            foreach (var result in check.Results) Present(result,check.Results.Length>1);
            w.ShowSpellWindow("Волна дикой магии",panel, modal: true);
        }
    }
}
