using System.Text.Json;
using PvpStats.Fork;
using Xunit;

public class JobsAnswerTests {
    private static readonly string[] Everyone = ["local player", "teammates", "opponents"];
    private static readonly JobLine Paladin = new("PLD", 148, 120, 80, 300, 5.25, 1850.12345, 40, 148, 310, 61_000_000.4, 70_000_000, 20_000_000);
    private static readonly JobLine Machinist = new("MCH", 3, 1, 0, 2, 3, 45, 2, 3, 5, 2_000_000, 900_000, 100_000);
    private static readonly JobLine Dragoon = new("DRG", 4, 9, 3, 12, 7, 20.5, 3, 4, 5, 3_000_000, 1_500_000, 400_000);
    private static readonly JobSet None = new(0, []);

    // XIV Helper's FrontlineJobTests parse this same text
    private const string Sample =
        "{\"version\":1,\"ready\":true,\"loadFailed\":false,\"sources\":[\"local player\",\"teammates\",\"opponents\"],\"frontline\":{\"skipped\":0,"
        + "\"all\":{\"matches\":8,\"jobs\":[{\"job\":\"MCH\",\"instances\":3,\"kills\":1,\"deaths\":0,\"assists\":2,\"kda\":3,\"minutes\":45,\"wins\":2,\"decided\":3,\"places\":5,\"damageToPCs\":2000000,\"damageTaken\":900000,\"hpRestored\":100000},"
        + "{\"job\":\"PLD\",\"instances\":148,\"kills\":120,\"deaths\":80,\"assists\":300,\"kda\":5.25,\"minutes\":1850.123,\"wins\":40,\"decided\":148,\"places\":310,\"damageToPCs\":61000000,\"damageTaken\":70000000,\"hpRestored\":20000000}]},"
        + "\"maps\":[{\"duty\":130,\"map\":\"Seal Rock\",\"matches\":6,\"jobs\":[{\"job\":\"PLD\",\"instances\":148,\"kills\":120,\"deaths\":80,\"assists\":300,\"kda\":5.25,\"minutes\":1850.123,\"wins\":40,\"decided\":148,\"places\":310,\"damageToPCs\":61000000,\"damageTaken\":70000000,\"hpRestored\":20000000}]},"
        + "{\"duty\":701,\"map\":\"Onsal Hakair\",\"matches\":1,\"jobs\":[{\"job\":\"MCH\",\"instances\":3,\"kills\":1,\"deaths\":0,\"assists\":2,\"kda\":3,\"minutes\":45,\"wins\":2,\"decided\":3,\"places\":5,\"damageToPCs\":2000000,\"damageTaken\":900000,\"hpRestored\":100000}]}],"
        + "\"own\":[{\"player\":\"Ann Example\",\"world\":\"Bahamut\",\"duty\":130,\"matches\":5,\"first\":2},{\"player\":\"Ann Example\",\"world\":\"Bahamut\",\"duty\":701,\"matches\":1,\"first\":0},{\"player\":\"Ann Example\",\"world\":\"Gungnir\",\"duty\":130,\"matches\":1,\"first\":1}]},"
        + "\"crystallineConflict\":{\"skipped\":1,\"all\":{\"matches\":2,\"jobs\":[{\"job\":\"DRG\",\"instances\":4,\"kills\":9,\"deaths\":3,\"assists\":12,\"kda\":7,\"minutes\":20.5,\"wins\":3,\"decided\":4,\"places\":5,\"damageToPCs\":3000000,\"damageTaken\":1500000,\"hpRestored\":400000}]},"
        + "\"places\":[{\"name\":\"The Palaistra\",\"matches\":2,\"jobs\":[{\"job\":\"DRG\",\"instances\":4,\"kills\":9,\"deaths\":3,\"assists\":12,\"kda\":7,\"minutes\":20.5,\"wins\":3,\"decided\":4,\"places\":5,\"damageToPCs\":3000000,\"damageTaken\":1500000,\"hpRestored\":400000}]},"
        + "{\"name\":\"Cloud Nine\",\"matches\":0,\"jobs\":[]}]},"
        + "\"rivalWings\":{\"skipped\":0,\"all\":{\"matches\":0,\"jobs\":[]},\"places\":[{\"name\":\"Astragalos\",\"matches\":0,\"jobs\":[]},{\"name\":\"Hidden Gorge\",\"matches\":0,\"jobs\":[]}]}}";

    private static JsonElement Read(string json) => JsonDocument.Parse(json).RootElement;

    private static string Answer()
        => JobsAnswer.Of(false, Everyone,
            (new JobSet(8, [Paladin, Machinist]), 0), [(701u, "Onsal Hakair", new JobSet(1, [Machinist])), (130u, "Seal Rock", new JobSet(6, [Paladin]))],
            (new JobSet(2, [Dragoon]), 1), [("The Palaistra", new JobSet(2, [Dragoon])), ("Cloud Nine", None)],
            (None, 0), [("Astragalos", None), ("Hidden Gorge", None)],
            [new("Ann Example", "Gungnir", 130, 1, 1), new("Ann Example", "Bahamut", 701, 1, 0), new("Ann Example", "Bahamut", 130, 5, 2)]);

    [Fact]
    public void Before_the_lists_load_it_says_not_ready_and_nothing_else() {
        var answer = Read(JobsAnswer.NotReady());
        Assert.Equal(1, answer.GetProperty("version").GetInt32());
        Assert.False(answer.GetProperty("ready").GetBoolean());
        Assert.False(answer.TryGetProperty("frontline", out _));
    }

    [Fact]
    public void The_answer_is_the_text_xiv_helper_reads() => Assert.Equal(Sample, Answer());

    [Fact]
    public void Arenas_keep_the_order_given_and_frontline_maps_go_by_duty() {
        var answer = Read(Answer());
        Assert.Equal(new uint[] { 130, 701 }, answer.GetProperty("frontline").GetProperty("maps").EnumerateArray().Select(map => map.GetProperty("duty").GetUInt32()).ToArray());
        Assert.Equal(new[] { "The Palaistra", "Cloud Nine" },
            answer.GetProperty("crystallineConflict").GetProperty("places").EnumerateArray().Select(place => place.GetProperty("name").GetString()).ToArray());
    }

    [Fact]
    public void Each_own_character_is_told_by_name_and_world_and_map_by_map() {
        var own = Read(Answer()).GetProperty("frontline").GetProperty("own").EnumerateArray()
            .Select(line => $"{line.GetProperty("player")}@{line.GetProperty("world")} {line.GetProperty("duty")}: {line.GetProperty("first")} of {line.GetProperty("matches")}").ToArray();
        Assert.Equal(new[] { "Ann Example@Bahamut 130: 2 of 5", "Ann Example@Bahamut 701: 0 of 1", "Ann Example@Gungnir 130: 1 of 1" }, own);
        Assert.Empty(Read(JobsAnswer.Of(false, Everyone, (None, 0), [], (None, 0), [], (None, 0), [])).GetProperty("frontline").GetProperty("own").EnumerateArray());
    }

    [Fact]
    public void Jobs_without_players_are_left_out_and_a_failed_start_is_said() {
        var answer = Read(JobsAnswer.Of(true, ["local player"], (new JobSet(2, [new JobLine("WAR", 0, 0, 0, 0, 0), Paladin]), 3), [], (None, 0), [], (None, 2), []));
        Assert.True(answer.GetProperty("loadFailed").GetBoolean());
        Assert.Equal(3, answer.GetProperty("frontline").GetProperty("skipped").GetInt32());
        Assert.Equal(2, answer.GetProperty("rivalWings").GetProperty("skipped").GetInt32());
        Assert.Equal(new[] { "local player" }, answer.GetProperty("sources").EnumerateArray().Select(item => item.GetString()).ToArray());
        var all = answer.GetProperty("frontline").GetProperty("all");
        Assert.Equal(2, all.GetProperty("matches").GetInt32());
        Assert.Equal(new[] { "PLD" }, all.GetProperty("jobs").EnumerateArray().Select(job => job.GetProperty("job").GetString()).ToArray());
        Assert.Empty(answer.GetProperty("frontline").GetProperty("maps").EnumerateArray());
    }
}
