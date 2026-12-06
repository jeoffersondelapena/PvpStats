using PvpStats.Fork;
using Xunit;

public sealed class WindowStampsTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("stamps").FullName;
    private DateTime _now = DateTime.UtcNow;

    public void Dispose() => Directory.Delete(_folder, true);

    private WindowStamps Window(int pid, long born = 1) => new(_folder, pid, born, () => _now);

    [Fact]
    public void A_window_alone_sees_no_change() {
        var a = Window(1);
        Assert.False(a.OthersChanged());
        a.Bump();
        Assert.False(a.OthersChanged());
    }

    [Fact]
    public void Another_windows_write_is_seen_once() {
        var a = Window(1);
        var b = Window(2);
        b.Bump();
        Assert.True(a.OthersChanged());
        Assert.False(a.OthersChanged());
        Assert.False(b.OthersChanged());
    }

    [Fact]
    public void Writes_between_two_looks_count_as_one_change_and_a_later_write_as_another() {
        var a = Window(1);
        var b = Window(2);
        b.Bump();
        b.Bump();
        Assert.True(a.OthersChanged());
        Assert.False(a.OthersChanged());
        b.Bump();
        Assert.True(a.OthersChanged());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void When_both_windows_write_each_sees_the_other(bool firstWriterIsA) {
        var a = Window(1);
        var b = Window(2);
        if(firstWriterIsA) { a.Bump(); b.Bump(); } else { b.Bump(); a.Bump(); }
        Assert.True(a.OthersChanged());
        Assert.True(b.OthersChanged());
        Assert.False(a.OthersChanged());
        Assert.False(b.OthersChanged());
    }

    [Fact]
    public void A_window_opened_after_others_wrote_starts_level_with_them() {
        var a = Window(1);
        a.Bump();
        var b = Window(2);
        Assert.False(b.OthersChanged());
        a.Bump();
        Assert.True(b.OthersChanged());
    }

    [Fact]
    public void Three_windows_each_see_the_other_two() {
        var a = Window(1);
        var b = Window(2);
        var c = Window(3);
        a.Bump();
        Assert.True(b.OthersChanged());
        Assert.True(c.OthersChanged());
        c.Bump();
        Assert.True(a.OthersChanged());
        Assert.True(b.OthersChanged());
        Assert.False(c.OthersChanged());
    }

    [Fact]
    public void A_write_made_just_before_a_window_closed_is_still_seen() {
        var a = Window(1);
        Window(2).Bump();
        Assert.True(File.Exists(Path.Combine(_folder, "window-2.sync")));
        Assert.True(a.OthersChanged());
        Assert.False(a.OthersChanged());
    }

    [Fact]
    public void A_new_window_with_an_old_windows_number_is_a_change_even_at_the_same_count() {
        var a = Window(1);
        Window(2, born: 100).Bump();
        Assert.True(a.OthersChanged());
        Window(2, born: 200).Bump();
        Assert.True(a.OthersChanged());
    }

    [Fact]
    public void A_file_caught_half_written_is_left_for_the_next_look() {
        var a = Window(1);
        var other = Path.Combine(_folder, WindowStamps.Prefix + "2" + WindowStamps.Suffix);
        File.WriteAllText(other, "");
        Assert.False(a.OthersChanged());
        File.WriteAllText(other, "5-1");
        Assert.True(a.OthersChanged());
    }

    [Fact]
    public void A_broken_file_left_by_a_dead_window_does_not_hide_later_writes() {
        var broken = Path.Combine(_folder, WindowStamps.Prefix + "9" + WindowStamps.Suffix);
        File.WriteAllText(broken, "garbage");
        File.SetLastWriteTimeUtc(broken, _now - WindowStamps.BeingWritten - TimeSpan.FromSeconds(1));
        var a = Window(1);
        var b = Window(2);
        Assert.False(a.OthersChanged());
        b.Bump();
        Assert.True(a.OthersChanged());
        Assert.False(a.OthersChanged());
    }

    [Fact]
    public void A_bump_that_could_not_be_written_is_written_later() {
        var a = Window(1);
        var b = Window(2);
        Directory.CreateDirectory(b.OwnPath);
        b.Bump();
        Assert.False(a.OthersChanged());
        Directory.Delete(b.OwnPath);
        b.Settle();
        Assert.True(a.OthersChanged());
        b.Settle();
        Assert.False(a.OthersChanged());
    }

    [Fact]
    public void A_bump_made_while_the_folder_was_away_is_written_when_it_is_back() {
        var a = Window(1);
        var b = Window(2);
        var away = _folder + "-away";
        Directory.Move(_folder, away);
        try {
            b.Bump();
            Assert.False(a.OthersChanged());
        } finally {
            Directory.Move(away, _folder);
        }
        Assert.False(a.OthersChanged());
        b.Settle();
        Assert.True(a.OthersChanged());
    }

    [Fact]
    public void Files_forgotten_for_a_month_are_swept_and_younger_ones_kept() {
        var old = Path.Combine(_folder, WindowStamps.Prefix + "7" + WindowStamps.Suffix);
        var young = Path.Combine(_folder, WindowStamps.Prefix + "8" + WindowStamps.Suffix);
        File.WriteAllText(old, "1-1");
        File.WriteAllText(young, "1-1");
        File.SetLastWriteTimeUtc(old, _now - WindowStamps.Forgotten - TimeSpan.FromHours(1));
        File.SetLastWriteTimeUtc(young, _now - WindowStamps.Forgotten + TimeSpan.FromHours(1));
        Window(1);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(young));
    }

    [Fact]
    public void Only_stamp_files_of_other_windows_are_read() {
        var a = Window(1);
        File.WriteAllText(Path.Combine(_folder, "data.db"), "x");
        File.WriteAllText(Path.Combine(_folder, "window-2.txt"), "1-1");
        File.WriteAllText(Path.Combine(_folder, "other-2.sync"), "1-1");
        File.WriteAllText(Path.Combine(_folder, "WINDOW-1.SYNC"), "1-7");
        Assert.False(a.OthersChanged());
    }

    [Fact]
    public void The_own_file_holds_when_the_window_was_born_and_how_often_it_wrote() {
        var a = Window(4, born: 77);
        a.Bump();
        a.Bump();
        Assert.Equal(Path.Combine(_folder, "window-4.sync"), a.OwnPath);
        Assert.Equal("77-2", File.ReadAllText(a.OwnPath));
    }
}
