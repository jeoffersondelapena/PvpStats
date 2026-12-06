using LiteDB;
using PvpStats.Fork;
using Xunit;

public class MatchFieldsTests {
    [Fact]
    public void Only_the_named_properties_are_copied() {
        var from = new SimMatch { Tags = "new", IsBookmarked = true, Number = 5, Derived = 7 };
        var to = new SimMatch { Tags = "old", Number = 1 };
        MatchFields.Copy(from, to, nameof(SimMatch.Tags), nameof(SimMatch.Derived));
        Assert.Equal(("new", 7, false, 1), (to.Tags, to.Derived, to.IsBookmarked, to.Number));
    }

    [Fact]
    public void A_name_that_is_no_property_is_refused()
        => Assert.Throws<ArgumentException>(() => MatchFields.Copy(new SimMatch(), new SimMatch(), "Tagz"));

    [Fact]
    public void Only_the_named_fields_of_the_stored_match_change() {
        var stored = BsonMapper.Global.ToDocument(new SimMatch { Tags = "theirs", Number = 3, Completed = true });
        var mine = BsonMapper.Global.ToDocument(new SimMatch { Tags = "stale", Number = 9, IsBookmarked = true });
        MatchFields.Merge(stored, mine, nameof(SimMatch.IsBookmarked));
        Assert.True(stored["IsBookmarked"].AsBoolean);
        Assert.Equal("theirs", stored["Tags"].AsString);
        Assert.Equal(3, stored["Number"].AsInt32);
        Assert.True(stored["Completed"].AsBoolean);
    }

    [Fact]
    public void A_field_that_is_null_here_is_stored_as_null() {
        var stored = BsonMapper.Global.ToDocument(new SimMatch { Derived = 4 });
        var mine = BsonMapper.Global.ToDocument(new SimMatch { Derived = null });
        MatchFields.Merge(stored, mine, nameof(SimMatch.Derived));
        Assert.True(stored["Derived"].IsNull);
        Assert.Null(BsonMapper.Global.ToObject<SimMatch>(stored).Derived);
    }

    [Theory]
    [InlineData("Id")]
    [InlineData("_id")]
    public void The_id_is_never_written(string field) {
        var stored = BsonMapper.Global.ToDocument(new SimMatch { Id = ObjectId.NewObjectId() });
        var id = stored["_id"];
        Assert.Throws<ArgumentException>(() => MatchFields.Merge(stored, BsonMapper.Global.ToDocument(new SimMatch { Id = ObjectId.NewObjectId() }), field));
        Assert.Equal(id, stored["_id"]);
    }
}
