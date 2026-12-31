namespace DndEncounters.Tests;

public class DescriptionRollTests
{
    [Theory]
    [InlineData(6, 5, "Перезарядка 5–6")]
    [InlineData(6, 6, "Перезарядка 6")]
    [InlineData(8, 6, "Перезарядка 6–8 (к8)")]
    [InlineData(20, 1, "Перезарядка 1–20 (к20)")]
    public void RechargeRange(int sides, int min, string text)
    {
        var roll = DescriptionRoll.Recharge(sides, min)!;
        Assert.Equal($"**{text}**", roll.Markup());
        Assert.Equal(roll, DescriptionRoll.Parse(text));
        Assert.Equal((sides - min + 1d) / sides, roll.Chance);
        Assert.False(roll.Recharged(min - 1));
        Assert.True(roll.Recharged(min));
        Assert.True(roll.Recharged(sides));
        Assert.False(roll.Recharged(sides + 1));
        Assert.Equal(1, roll.Roll.Amount.DiceCount);
        Assert.Equal(sides, roll.Roll.Amount.DieSides);
    }

    [Theory]
    [InlineData("1к4+2", "4 (**1к4+2**)")]
    [InlineData("2d6 - 1", "6 (**2к6-1**)")]
    [InlineData("3к8", "13 (**3к8**)")]
    [InlineData("1к4-5", "0 (**1к4-5**)")]
    public void Damage(string formula, string expected)
    {
        var roll = DescriptionRoll.FromInput(false, formula)!;
        Assert.Equal(expected, roll.Markup());
        Assert.Equal(roll, DescriptionRoll.Parse(expected.Split("**")[1]));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-2)]
    [InlineData(0)]
    public void Attack(int bonus)
    {
        var roll = DescriptionRoll.FromInput(true, bonus.ToString())!;
        Assert.Equal(roll, DescriptionRoll.Parse(roll.Markup().Trim('*')));
        var (dice, total) = roll.Roll.Roll();
        Assert.Equal(Assert.Single(dice) + bonus, total);
        Assert.Equal(20, roll.Roll.Amount.DieSides);
    }

    [Theory]
    [InlineData("+4")]
    [InlineData("0к4")]
    [InlineData("1001к6")]
    [InlineData("1к7")]
    [InlineData("1к4+")]
    [InlineData("Перезарядка 4–5")]
    [InlineData("Перезарядка 0–6")]
    [InlineData("Перезарядка 9–8 (к8)")]
    [InlineData("Перезарядка 5–7 (к7)")]
    public void OrdinaryTextOrInvalidRoll(string text) => Assert.Null(DescriptionRoll.Parse(text));
}
