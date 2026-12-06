using PvpStats.Fork;
using Xunit;

public class SyncGateTests {
    private static bool[] Run(SyncGate gate, params bool[] looks) => looks.Select(gate.Look).ToArray();

    [Fact]
    public void Nothing_changed_nothing_due()
        => Assert.Equal(new[] { false, false, false }, Run(new SyncGate(), false, false, false));

    [Fact]
    public void A_change_is_acted_on_at_the_first_quiet_look_and_only_once()
        => Assert.Equal(new[] { false, true, false, false }, Run(new SyncGate(), true, false, false, false));

    [Fact]
    public void A_burst_of_changes_is_one_reload()
        => Assert.Equal(new[] { false, false, false, true, false }, Run(new SyncGate(), true, true, true, false, false));

    [Fact]
    public void Changes_that_never_pause_are_acted_on_at_the_limit_and_again_after_it() {
        var gate = new SyncGate(3);
        Assert.Equal(new[] { false, false, true, false, false, true, false }, Run(gate, true, true, true, true, true, true, false));
    }

    [Fact]
    public void The_default_limit_is_five_looks() {
        Assert.Equal(5, SyncGate.DefaultLimit);
        Assert.Equal(new[] { false, false, false, false, true }, Run(new SyncGate(), true, true, true, true, true));
    }

    [Fact]
    public void Two_separate_changes_are_two_reloads()
        => Assert.Equal(new[] { false, true, false, false, true }, Run(new SyncGate(), true, false, false, true, false));

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-4)]
    public void A_limit_of_one_or_less_acts_at_once(int limit)
        => Assert.Equal(new[] { true, false, true }, Run(new SyncGate(limit), true, false, true));
}
