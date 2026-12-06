using Xunit;

public sealed class TwoWindowsTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("two-windows").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private static void Ticks(int count, params SimWindow[] windows) {
        for(var i = 0; i < count; i++) {
            foreach(var window in windows) {
                window.Tick();
            }
        }
    }

    [Fact]
    public void Matches_played_alternately_show_in_both_windows_without_a_restart() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        a.Play();
        Ticks(2, a, b);
        Assert.Equal("A1", a.Summary());
        Assert.Equal("A1", b.Summary());
        b.Play();
        Ticks(2, a, b);
        Assert.Equal("A1,B1", a.Summary());
        Assert.Equal("A1,B1", b.Summary());
        a.Play();
        a.Play();
        b.Play();
        Ticks(3, a, b);
        Assert.Equal("A1,A2,A3,B1,B2", a.Summary());
        Assert.Equal("A1,A2,A3,B1,B2", b.Summary());
    }

    [Fact]
    public void A_window_shows_nothing_new_until_the_other_has_gone_quiet_for_a_look() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        a.Play();
        b.Tick();
        Assert.Equal("", b.Summary());
        b.Tick();
        Assert.Equal("A1", b.Summary());
        Assert.Equal(1, b.Reloads);
    }

    [Fact]
    public void A_match_played_here_never_makes_this_window_reload() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        a.Play();
        a.Play();
        Ticks(3, a);
        Assert.Equal(0, a.Reloads);
        Assert.Equal("A1,A2", a.Summary());
    }

    [Fact]
    public void A_window_opened_later_starts_with_every_match_and_keeps_up() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        a.Play();
        a.Play();
        using var b = new SimWindow(_folder, "B", 2, 20);
        Assert.Equal("A1,A2", b.Summary());
        a.Play();
        Ticks(2, b);
        Assert.Equal("A1,A2,A3", b.Summary());
    }

    [Fact]
    public void A_window_that_closed_and_came_back_has_what_was_played_meanwhile() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using(var first = new SimWindow(_folder, "B", 2, 20)) {
            first.Play();
        }
        a.Play();
        using var again = new SimWindow(_folder, "B", 2, 30);
        Assert.Equal("A1,B1", again.Summary());
        Ticks(2, a);
        Assert.Equal("A1,B1", a.Summary());
    }
}
