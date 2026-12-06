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

    private static LiteDatabase Shared(string folder)
        => new(new ConnectionString { Filename = Path.Combine(folder, "data.db"), Connection = ConnectionType.Shared });

    [Fact]
    public void A_field_write_changes_the_stored_match_and_nothing_else_in_it() {
        var folder = Directory.CreateTempSubdirectory("fields").FullName;
        try {
            using var db = Shared(folder);
            var matches = db.GetCollection<SimMatch>("flmatch");
            var match = new SimMatch { Id = ObjectId.NewObjectId(), Window = "A", Number = 1, Completed = true, Tags = "theirs" };
            var other = new SimMatch { Id = ObjectId.NewObjectId(), Window = "A", Number = 2, Tags = "untouched" };
            matches.Insert([match, other]);
            var stale = new SimMatch { Id = match.Id, Window = "old", Number = 99, Tags = "stale", IsBookmarked = true, Fastest = TimeSpan.FromSeconds(83.5) };
            MatchFields.Write(db, "flmatch", [stale], m => m.Id, nameof(SimMatch.IsBookmarked), nameof(SimMatch.Fastest));
            var stored = matches.FindById(match.Id);
            Assert.Equal(("A", 1, true, "theirs", true, TimeSpan.FromSeconds(83.5)), (stored.Window, stored.Number, stored.Completed, stored.Tags, stored.IsBookmarked, stored.Fastest));
            var second = matches.FindById(other.Id);
            Assert.Equal(("untouched", false, (TimeSpan?)null), (second.Tags, second.IsBookmarked, second.Fastest));
            MatchFields.Write(db, "flmatch", [new SimMatch { Id = match.Id }], m => m.Id, nameof(SimMatch.Fastest));
            Assert.Null(matches.FindById(match.Id).Fastest);
            Assert.Equal(2, matches.Count());
        } finally {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_match_that_is_not_stored_is_not_created_by_a_field_write() {
        var folder = Directory.CreateTempSubdirectory("fields").FullName;
        try {
            using var db = Shared(folder);
            MatchFields.Write(db, "flmatch", [new SimMatch { Id = ObjectId.NewObjectId(), IsBookmarked = true }], m => m.Id, nameof(SimMatch.IsBookmarked));
            Assert.Equal(0, db.GetCollection<SimMatch>("flmatch").Count());
        } finally {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_step_that_throws_undoes_the_steps_before_it_and_leaves_the_database_free() {
        var folder = Directory.CreateTempSubdirectory("fields").FullName;
        try {
            using var db = Shared(folder);
            var matches = db.GetCollection<SimMatch>("flmatch");
            matches.Insert(new SimMatch { Id = ObjectId.NewObjectId(), Window = "A", Number = 1 });
            Assert.Throws<InvalidOperationException>(() => MatchFields.InOneGo(db, () => {
                matches.DeleteAll();
                throw new InvalidOperationException("midway");
            }));
            Assert.Equal(1, matches.Count());
            using var other = Shared(folder);
            var fromElsewhere = Task.Run(() => other.GetCollection<SimMatch>("flmatch").Insert(new SimMatch { Id = ObjectId.NewObjectId(), Window = "B", Number = 1 }));
            Assert.True(fromElsewhere.Wait(TimeSpan.FromSeconds(10)), "the database was still held after the failed steps");
            Assert.Equal(2, matches.Count());
        } finally {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void While_steps_run_in_one_go_a_write_from_elsewhere_waits_for_them() {
        var folder = Directory.CreateTempSubdirectory("fields").FullName;
        try {
            using var db = Shared(folder);
            using var other = Shared(folder);
            var matches = db.GetCollection<SimMatch>("flmatch");
            var id = ObjectId.NewObjectId();
            matches.Insert(new SimMatch { Id = id, Window = "A", Number = 1, Tags = "before" });
            using var inside = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            Task? fromElsewhere = null;
            var holder = new Thread(() => MatchFields.InOneGo(db, () => {
                var stored = matches.FindById(id);
                inside.Set();
                release.Wait();
                stored.IsBookmarked = true;
                matches.Update(stored);
            }));
            holder.Start();
            Assert.True(inside.Wait(TimeSpan.FromSeconds(10)));
            fromElsewhere = Task.Run(() => MatchFields.Write(other, "flmatch", [new SimMatch { Id = id, Tags = "after" }], m => m.Id, nameof(SimMatch.Tags)));
            Assert.False(fromElsewhere.Wait(TimeSpan.FromMilliseconds(400)), "the other write got in between the steps");
            release.Set();
            holder.Join();
            Assert.True(fromElsewhere.Wait(TimeSpan.FromSeconds(10)));
            var end = matches.FindById(id);
            Assert.Equal(("after", true), (end.Tags, end.IsBookmarked));
        } finally {
            Directory.Delete(folder, true);
        }
    }
}
