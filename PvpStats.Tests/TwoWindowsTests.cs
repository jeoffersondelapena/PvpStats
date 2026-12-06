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

    [Fact]
    public void A_match_that_has_only_started_reloads_no_other_window() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var match = a.Begin();
        Ticks(4, a, b);
        Assert.Equal(0, b.Reloads);
        a.End(match);
        Ticks(2, a, b);
        Assert.Equal(1, b.Reloads);
        Assert.Equal("A1", b.Summary());
    }

    [Fact]
    public void A_copy_gone_stale_in_one_window_cannot_undo_an_edit_made_in_the_other() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var match = a.Play();
        Ticks(2, a, b);
        var heldByDetailWindow = b.Shown.Single(m => m.Id == match.Id);
        a.Tag(match, "good game");
        Ticks(2, a, b);
        b.Bookmark(heldByDetailWindow, true);
        var stored = a.Stored(match.Id);
        Assert.Equal("good game", stored.Tags);
        Assert.True(stored.IsBookmarked);
        Ticks(2, a, b);
        foreach(var window in new[] { a, b }) {
            var shown = window.Shown.Single(m => m.Id == match.Id);
            Assert.Equal("good game", shown.Tags);
            Assert.True(shown.IsBookmarked);
        }
    }

    [Fact]
    public void An_edit_reaches_the_copy_this_window_shows_as_well_as_the_one_it_was_made_on() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var match = a.Play();
        Ticks(2, a, b);
        var old = b.Shown.Single(m => m.Id == match.Id);
        a.Tag(match, "x");
        Ticks(2, a, b);
        var shown = b.Shown.Single(m => m.Id == match.Id);
        Assert.NotSame(old, shown);
        b.Bookmark(old, true);
        Assert.True(shown.IsBookmarked);
        Assert.Equal("x", shown.Tags);
    }

    [Fact]
    public void Numbers_a_refresh_writes_back_cost_one_more_reload_and_then_the_windows_rest() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var match = a.Begin();
        a.End(match, refresh: false);
        Ticks(6, b, a);
        Assert.Equal(10, a.Stored(match.Id).Derived);
        var settled = (a.Reloads, b.Reloads);
        Assert.Equal((1, 1), settled);
        Ticks(12, a, b);
        Assert.Equal(settled, (a.Reloads, b.Reloads));
    }

    [Fact]
    public void An_edit_to_a_match_that_is_gone_writes_nothing() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        a.Bookmark(new SimMatch { Id = LiteDB.ObjectId.NewObjectId() }, true);
        Assert.Empty(a.Shown);
    }

    [Fact]
    public void Matches_played_in_both_windows_at_the_same_time_are_both_kept_and_shown_in_both() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var inA = a.Begin();
        var inB = b.Begin();
        Ticks(3, a, b);
        b.End(inB);
        Ticks(3, a, b);
        Assert.Equal("B1", a.Summary());
        a.End(inA);
        Ticks(3, a, b);
        Assert.Equal("A1,B1", a.Summary());
        Assert.Equal("A1,B1", b.Summary());
        Assert.True(a.Stored(inA.Id).Completed);
        Assert.True(b.Stored(inB.Id).Completed);
    }

    [Fact]
    public void A_reload_during_a_match_here_does_not_lose_that_match_when_it_ends() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var mine = a.Begin();
        b.Play();
        b.Play();
        Ticks(3, a, b);
        Assert.Equal(1, a.Reloads);
        Assert.Equal("B1,B2", a.Summary());
        a.End(mine);
        Assert.Equal("A1,B1,B2", a.Summary());
        Assert.Single(a.Shown, m => m.Id == mine.Id);
        Ticks(3, a, b);
        Assert.Equal("A1,B1,B2", b.Summary());
    }

    [Fact]
    public void Matches_ending_in_the_same_moment_in_both_windows_are_both_kept() {
        using var a = new SimWindow(_folder, "A", 1, 10);
        using var b = new SimWindow(_folder, "B", 2, 20);
        var inA = a.Begin();
        var inB = b.Begin();
        using var go = new ManualResetEventSlim();
        var endA = new Thread(() => { go.Wait(); a.End(inA); });
        var endB = new Thread(() => { go.Wait(); b.End(inB); });
        endA.Start();
        endB.Start();
        go.Set();
        endA.Join();
        endB.Join();
        Ticks(4, a, b);
        Assert.Equal("A1,B1", a.Summary());
        Assert.Equal("A1,B1", b.Summary());
    }
}
