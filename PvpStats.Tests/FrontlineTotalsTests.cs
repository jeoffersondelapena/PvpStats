using PvpStats.Types.Display;
using PvpStats.Types.Match;
using Xunit;

public class FrontlineTotalsTests {
    private static FLScoreboardTally Match(long dealt, long other) => new(new FrontlineScoreboard { DamageDealt = dealt, DamageToOther = other });

    [Fact]
    public void One_maps_damage_to_other_targets_is_shown_while_the_total_counts_on() {
        var (total, first) = (new FLScoreboardTally(), Match(1000, 300));
        total.AddScoreboard(first);
        total.CountOn();
        Assert.Equal((300, 700), (total.DamageToOther, total.DamageToPCs));
        // nothing played on that map yet
        total.ShowOther(0);
        Assert.Equal((0, 700), (total.DamageToOther, total.DamageToPCs));
        total.AddScoreboard(Match(500, 100));
        total.CountOn();
        Assert.Equal((400, 1100), (total.DamageToOther, total.DamageToPCs));
        total.ShowOther(100);
        Assert.Equal((100, 1100), (total.DamageToOther, total.DamageToPCs));
        total.RemoveScoreboard(first);
        total.CountOn();
        total.CountOn();
        Assert.Equal((100, 400), (total.DamageToOther, total.DamageToPCs));
    }
}
