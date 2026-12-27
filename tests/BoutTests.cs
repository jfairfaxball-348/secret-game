using SecretGame.Core.Bots;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

/// <summary>A few fights out of the many that "sg spar" lets bots have. What holds for all of them on the average is for that to say.</summary>
public class BoutTests
{
    private static Outcome[] Fights(int encounter, Skill skill, Habit habit, int many = 5)
    {
        var all = new Outcome[many];
        Parallel.For(0, many, i => all[i] = Bout.Fight(Bout.Encounters[encounter].Who, skill, habit, 40 + (ulong)i));
        return all;
    }

    [Fact]
    public void A_fight_goes_the_same_way_every_time() =>
        Assert.Equal(Bout.Fight(Bout.Encounters[3].Who, Skill.Average, Habit.None, 7), Bout.Fight(Bout.Encounters[3].Who, Skill.Average, Habit.None, 7));

    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)]
    public void Somebody_who_fights_well_wins_against_each_of_them(int encounter) => Assert.All(Fights(encounter, Skill.Skilled, Habit.None), o => Assert.True(o.Won, $"{o}"));

    [Theory]
    [InlineData(Habit.Strikes, 1)]
    [InlineData(Habit.Heavies, 1)]
    [InlineData(Habit.Slams, 1)]
    [InlineData(Habit.Drains, 2)]
    [InlineData(Habit.Drenches, 0)]
    [InlineData(Habit.Slips, 0)]
    [InlineData(Habit.StrikesAndSlips, 1)]
    public void Whoever_does_one_thing_over_and_over_meets_somebody_whom_that_does_not_help_against(Habit habit, int encounter) =>
        Assert.True(Fights(encounter, Skill.Skilled, habit).Count(o => o.Won) <= 2);
}
