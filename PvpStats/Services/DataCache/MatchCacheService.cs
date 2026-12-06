using LiteDB;
using PvpStats.Fork;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PvpStats.Services.DataCache;
internal abstract class MatchCacheService<T> where T : PvpMatch {
    protected readonly Plugin Plugin;
    //private readonly StorageService _storage;
    private List<T> _matches = [];
    private readonly object _gate = new();

    internal bool CachingEnabled { get; private set; }
    internal ReadOnlyCollection<T> Matches {
        get {
            if(CachingEnabled) {
                return _matches.AsReadOnly();
            } else {
                return GetFromStorage().ToList().AsReadOnly();
            }
        }
    }

    protected abstract IEnumerable<T> GetFromStorage();
    protected abstract Task AddToStorage(T match);
    protected abstract Task UpdateToStorage(T match);
    protected abstract Task UpdateManyToStorage(IEnumerable<T> matches);
    protected abstract Task UpdateFieldsToStorage(IEnumerable<T> matches, string[] fields);
    internal abstract PvpMatchTimeline? GetTimeline(T match);

    internal MatchCacheService(Plugin plugin) {
        Plugin = plugin;
    }

    internal void EnableCaching() {
        RebuildCache();
        CachingEnabled = true;
    }

    internal void DisableCaching() {
        ClearCache();
        CachingEnabled = false;
    }

    internal void Reload() {
        if(CachingEnabled) {
            RebuildCache();
        }
    }

    private void ClearCache() {
        lock(_gate) {
            _matches = [];
        }
    }

    private void RebuildCache() {
        var fresh = GetFromStorage().ToList();
        lock(_gate) {
            _matches = fresh;
        }
    }

    internal async Task AddMatch(T match) {
        if(CachingEnabled) {
            lock(_gate) {
                _matches = [.. _matches, match];
            }
        }
        await AddToStorage(match);
        Plugin.Ipc.OnMatchSaved(match.Id.ToString());
    }

    internal async Task UpdateMatch(T match) {
        if(CachingEnabled) {
            Replace([match]);
        }
        await UpdateToStorage(match);
    }

    internal async Task UpdateMatches(IEnumerable<T> matches) {
        if(CachingEnabled) {
            Replace(matches);
        }
        await UpdateManyToStorage(matches);
    }

    // a new list each time: a refresh may be reading the one it was handed
    private void Replace(IEnumerable<T> matches) {
        lock(_gate) {
            var next = new List<T>(_matches);
            var changed = false;
            foreach(var match in matches) {
                if(next.RemoveAll(x => x.Id == match.Id) > 0) {
                    next.Add(match);
                    changed = true;
                }
            }
            if(changed) {
                _matches = next;
            }
        }
    }

    internal Task UpdateFields(T match, params string[] fields) {
        return UpdateFields([match], fields);
    }

    // only the named fields are written: this copy may be older than what another game window stored
    internal async Task UpdateFields(IEnumerable<T> matches, params string[] fields) {
        var changed = matches.ToList();
        if(CachingEnabled) {
            lock(_gate) {
                foreach(var match in changed) {
                    var cached = _matches.FirstOrDefault(x => x.Id == match.Id);
                    if(cached != null && !ReferenceEquals(cached, match)) {
                        MatchFields.Copy(match, cached, fields);
                    }
                }
            }
        }
        await UpdateFieldsToStorage(changed, fields);
    }
}
