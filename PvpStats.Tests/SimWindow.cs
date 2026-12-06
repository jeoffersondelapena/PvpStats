using LiteDB;
using PvpStats.Fork;

/// <summary>One game window, reduced to what the fork changes: a shared database, a list in memory, the stamps and the gate.</summary>
public sealed class SimWindow : IDisposable {
    private readonly LiteDatabase _db;
    private readonly WindowStamps _stamps;
    private readonly SyncGate _gate = new();
    private readonly string _who;
    private int _played;

    public List<SimMatch> Shown { get; private set; }
    public int Reloads { get; private set; }

    public SimWindow(string folder, string who, int processId, long born) {
        _who = who;
        _db = new LiteDatabase(new ConnectionString { Filename = Path.Combine(folder, "data.db"), Connection = ConnectionType.Shared });
        _stamps = new WindowStamps(folder, processId, born);
        Shown = Stored();
    }

    private ILiteCollection<SimMatch> Matches => _db.GetCollection<SimMatch>("flmatch");

    private List<SimMatch> Stored() => Matches.Query().ToList();

    /// <summary>A match played in this window: started unfinished, completed later, as the plugin writes it.</summary>
    public SimMatch Play() {
        var match = new SimMatch { Id = ObjectId.NewObjectId(), Window = _who, Number = ++_played };
        Shown.Add(match);
        Matches.Insert(match);
        _stamps.Bump();
        match.Completed = true;
        Matches.Update(match);
        _stamps.Bump();
        return match;
    }

    public void Tick() {
        _stamps.Settle();
        if(_gate.Look(_stamps.OthersChanged())) {
            Shown = Stored();
            Reloads++;
        }
    }

    public string Summary() => string.Join(",", Shown.Where(m => m.Completed).OrderBy(m => m.Window).ThenBy(m => m.Number).Select(m => $"{m.Window}{m.Number}"));

    public void Dispose() {
        _db.Dispose();
    }
}

public sealed class SimMatch {
    public ObjectId Id { get; set; } = ObjectId.Empty;
    public string Window { get; set; } = "";
    public int Number { get; set; }
    public bool Completed { get; set; }
}
