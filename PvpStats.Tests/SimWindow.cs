using LiteDB;
using PvpStats.Fork;

/// <summary>One game window, reduced to what the fork changes: the shared database, a list in memory, the stamps and the gate.</summary>
public sealed class SimWindow : IDisposable {
    private const string Table = "flmatch";
    private readonly LiteDatabase _db;
    private readonly WindowStamps _stamps;
    private readonly SyncGate _gate = new();
    private readonly string _who;
    private int _played;

    public List<SimMatch> Shown { get; private set; }
    public int Reloads { get; private set; }

    public SimWindow(string folder, string who, int processId, long born) {
        // as the plugin sets it
        BsonMapper.Global.EmptyStringToNull = false;
        _who = who;
        _db = new LiteDatabase(new ConnectionString { Filename = Path.Combine(folder, "data.db"), Connection = ConnectionType.Shared });
        _stamps = new WindowStamps(folder, processId, born);
        Shown = Stored();
    }

    private ILiteCollection<SimMatch> Matches => _db.GetCollection<SimMatch>(Table);

    private List<SimMatch> Stored() => Matches.Query().ToList();

    public SimMatch Stored(ObjectId id) => Matches.FindById(id);

    // the start of a match is written without a signal, as the plugin does
    public SimMatch Begin() {
        var match = new SimMatch { Id = ObjectId.NewObjectId(), Window = _who, Number = ++_played };
        Shown.Add(match);
        Matches.Insert(match);
        return match;
    }

    public void End(SimMatch match, bool refresh = true) {
        match.Completed = true;
        // as the plugin's cache does: a reload meanwhile left a copy of the unfinished match in the list
        Shown = [.. Shown.Where(m => m.Id != match.Id), match];
        Matches.Update(match);
        _stamps.Bump();
        if(refresh) {
            Refresh();
        }
    }

    public SimMatch Play() {
        var match = Begin();
        End(match);
        return match;
    }

    // the Records tab's part of a refresh: a derived number is worked out once and written back
    public void Refresh() {
        foreach(var match in Shown.Where(m => m.Completed && m.Derived == null)) {
            match.Derived = match.Number * 10;
            WriteFields(match, nameof(SimMatch.Derived));
        }
    }

    public void Tag(SimMatch copy, string tags) {
        copy.Tags = tags;
        WriteFields(copy, nameof(SimMatch.Tags));
    }

    public void Time(SimMatch copy, TimeSpan? fastest) {
        copy.Fastest = fastest;
        WriteFields(copy, nameof(SimMatch.Fastest));
    }

    public void Bookmark(SimMatch copy, bool value) {
        copy.IsBookmarked = value;
        WriteFields(copy, nameof(SimMatch.IsBookmarked));
    }

    private void WriteFields(SimMatch copy, params string[] fields) {
        var cached = Shown.FirstOrDefault(m => m.Id == copy.Id);
        if(cached != null && !ReferenceEquals(cached, copy)) {
            MatchFields.Copy(copy, cached, fields);
        }
        MatchFields.Write(_db, Table, [copy], match => match.Id, fields);
        _stamps.Bump();
    }

    public void Tick() {
        _stamps.Settle();
        if(_gate.Look(_stamps.OthersChanged())) {
            Shown = Stored();
            Reloads++;
            Refresh();
        }
    }

    public string Summary() => string.Join(",", Shown.Where(m => m.Completed).OrderBy(m => m.Window).ThenBy(m => m.Number).Select(m => $"{m.Window}{m.Number}"));

    public string Marks() => string.Join(",", Shown.Where(m => m.Completed).OrderBy(m => m.Window).ThenBy(m => m.Number)
        .Select(m => $"{m.Window}{m.Number}{(m.IsBookmarked ? "*" : "")}{(m.Tags.Length > 0 ? "t" : "")}{(m.Derived != null ? "d" : "")}"));

    public void Dispose() {
        _db.Dispose();
    }
}

public sealed class SimMatch {
    public ObjectId Id { get; set; } = ObjectId.Empty;
    public string Window { get; set; } = "";
    public int Number { get; set; }
    public bool Completed { get; set; }
    public bool IsBookmarked { get; set; }
    public string Tags { get; set; } = "";
    public int? Derived { get; set; }
    public TimeSpan? Fastest { get; set; }
}
