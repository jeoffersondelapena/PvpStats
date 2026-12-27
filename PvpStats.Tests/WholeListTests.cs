using LiteDB;
using PvpStats.Fork;
using Xunit;

public class WholeListTests : IDisposable {
    // as the plugin's own link: a row that was never stored has the empty id
    public class Link {
        [BsonId]
        public ObjectId Id { get; init; } = new();
        public bool IsAuto { get; set; } = true;
        public string? Current { get; set; }
        public List<string> Linked { get; set; } = [];
    }

    private const string Table = "links";
    private readonly string folder = Directory.CreateTempSubdirectory("links").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private LiteDatabase Shared() => new(new ConnectionString { Filename = Path.Combine(folder, "data.db"), Connection = ConnectionType.Shared });

    private static Link[] Links() => [new() { Current = "Ann", Linked = ["Bea", "Cid"] }, new() { Current = "Dot", Linked = ["Eve"] }, new() { Linked = ["Fay"] }];

    private static string Names(LiteDatabase db) => string.Join("; ", db.GetCollection<Link>(Table).FindAll().OrderBy(l => l.Current).Select(l => $"{l.Current}: {string.Join(", ", l.Linked)}"));

    [Fact]
    public void A_first_list_is_stored_with_an_id_for_each_row() {
        using var db = Shared();
        Assert.True(WholeList.Replace(db, Table, Links()));
        Assert.Equal(": Fay; Ann: Bea, Cid; Dot: Eve", Names(db));
        var ids = db.GetCollection<Link>(Table).FindAll().Select(l => l.Id).ToList();
        Assert.Equal(3, ids.Distinct().Count());
        Assert.DoesNotContain(ObjectId.Empty, ids);
    }

    [Fact]
    public void The_same_list_again_writes_nothing() {
        using var db = Shared();
        WholeList.Replace(db, Table, Links());
        var ids = db.GetCollection<Link>(Table).FindAll().Select(l => l.Id).ToList();
        Assert.False(WholeList.Replace(db, Table, Links()));
        // read back and stored again, as a Save in the settings does
        Assert.False(WholeList.Replace(db, Table, db.GetCollection<Link>(Table).FindAll().ToList()));
        // PlayerTrack tells the players and their former names in no order of its own
        Assert.False(WholeList.Replace(db, Table, Links().Reverse().Select(l => new Link { Current = l.Current, Linked = [.. Enumerable.Reverse(l.Linked)] })));
        Assert.Equal(ids, db.GetCollection<Link>(Table).FindAll().Select(l => l.Id));
    }

    [Fact]
    public void Any_difference_stores_the_list_anew() {
        using var db = Shared();
        void Changes(string expected, params Link[] links) {
            WholeList.Replace(db, Table, Links());
            Assert.True(WholeList.Replace(db, Table, links), expected);
            Assert.Equal(expected, Names(db));
        }
        var (ann, dot, none) = (Links()[0], Links()[1], Links()[2]);
        Changes(": Fay; Ann: Bea, Cid", ann, none);
        Changes(": Fay; Ann: Bea, Cid; Dot: Eve; Gus: Hal", ann, dot, none, new Link { Current = "Gus", Linked = ["Hal"] });
        Changes(": Fay; Ann: Bea; Dot: Eve", new Link { Current = "Ann", Linked = ["Bea"] }, dot, none);
        Changes(": Fay; Ann: Bea, Cid; Dot: Eve", new Link { Current = "Ann", Linked = ["Bea", "Cid"], IsAuto = false }, dot, none);
        Changes(": Fay; Ann: Bea, Cid; Ann: Bea, Cid; Dot: Eve", ann, Links()[0], dot, none);
        Changes("");
    }

    [Fact]
    public void What_cannot_be_stored_leaves_the_list_as_it_was() {
        using var db = Shared();
        WholeList.Replace(db, Table, Links());
        var id = ObjectId.NewObjectId();
        Assert.ThrowsAny<LiteException>(() => WholeList.Replace(db, Table, [new Link { Id = id, Current = "Ivy" }, new Link { Id = id, Current = "Jan" }]));
        Assert.Equal(": Fay; Ann: Bea, Cid; Dot: Eve", Names(db));
    }
}
