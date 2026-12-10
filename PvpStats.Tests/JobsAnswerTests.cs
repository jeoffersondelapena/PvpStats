using System.Text.Json;
using PvpStats.Fork;
using Xunit;

public class JobsAnswerTests {
    private static readonly string[] Everyone = ["local player", "teammates", "opponents"];
    private static readonly JobLine Paladin = new("PLD", 148, 120, 80, 300, 5.25);
    private static readonly JobLine Machinist = new("MCH", 3, 1, 0, 2, 3);

    // XIV Helper's FrontlineJobTests parse this same text
    private const string Sample =
        "{\"version\":1,\"ready\":true,\"loadFailed\":false,\"skipped\":0,\"sources\":[\"local player\",\"teammates\",\"opponents\"],\"frontline\":{"
        + "\"all\":{\"matches\":8,\"jobs\":[{\"job\":\"MCH\",\"instances\":3,\"kills\":1,\"deaths\":0,\"assists\":2,\"kda\":3},"
        + "{\"job\":\"PLD\",\"instances\":148,\"kills\":120,\"deaths\":80,\"assists\":300,\"kda\":5.25}]},"
        + "\"maps\":[{\"duty\":130,\"map\":\"Seal Rock\",\"matches\":6,\"jobs\":[{\"job\":\"PLD\",\"instances\":148,\"kills\":120,\"deaths\":80,\"assists\":300,\"kda\":5.25}]},"
        + "{\"duty\":701,\"map\":\"Onsal Hakair\",\"matches\":1,\"jobs\":[{\"job\":\"MCH\",\"instances\":3,\"kills\":1,\"deaths\":0,\"assists\":2,\"kda\":3}]}]}}";

    private static JsonElement Read(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Before_the_lists_load_it_says_not_ready_and_nothing_else() {
        var answer = Read(JobsAnswer.NotReady());
        Assert.Equal(1, answer.GetProperty("version").GetInt32());
        Assert.False(answer.GetProperty("ready").GetBoolean());
        Assert.False(answer.TryGetProperty("frontline", out _));
    }

    [Fact]
    public void The_answer_is_the_text_xiv_helper_reads() {
        var maps = new[] {
            (701u, "Onsal Hakair", new JobSet(1, [Machinist])),
            (130u, "Seal Rock", new JobSet(6, [Paladin])),
        };
        Assert.Equal(Sample, JobsAnswer.Of(false, Everyone, 0, new JobSet(8, [Paladin, Machinist]), maps));
    }

    [Fact]
    public void Jobs_without_players_are_left_out_and_a_failed_start_is_said() {
        var answer = Read(JobsAnswer.Of(true, ["local player"], 3, new JobSet(2, [new JobLine("WAR", 0, 0, 0, 0, 0), Paladin]), []));
        Assert.True(answer.GetProperty("loadFailed").GetBoolean());
        Assert.Equal(3, answer.GetProperty("skipped").GetInt32());
        Assert.Equal(new[] { "local player" }, answer.GetProperty("sources").EnumerateArray().Select(item => item.GetString()).ToArray());
        var all = answer.GetProperty("frontline").GetProperty("all");
        Assert.Equal(2, all.GetProperty("matches").GetInt32());
        Assert.Equal(new[] { "PLD" }, all.GetProperty("jobs").EnumerateArray().Select(job => job.GetProperty("job").GetString()).ToArray());
        Assert.Empty(answer.GetProperty("frontline").GetProperty("maps").EnumerateArray());
    }
}
