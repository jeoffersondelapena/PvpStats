using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PvpStats.Fork;

/// <summary>Per-window stamp files: how a game window sees that another one wrote to the shared database.</summary>
internal sealed class WindowStamps {
    internal const string Prefix = "window-";
    internal const string Suffix = ".sync";
    internal static readonly TimeSpan BeingWritten = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan Forgotten = TimeSpan.FromDays(30);
    private static readonly Regex Whole = new(@"^\d+-\d+$");

    private readonly object _gate = new();
    private readonly string _folder;
    private readonly string _ownName;
    private readonly long _born;
    private readonly Func<DateTime> _utcNow;
    private long _writes;
    private bool _owed;
    private string? _seen;

    internal WindowStamps(string folder, int processId, long born, Func<DateTime>? utcNow = null) {
        _folder = folder;
        _ownName = $"{Prefix}{processId}{Suffix}";
        _born = born;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        Sweep();
        _seen = Others();
    }

    internal string OwnPath => Path.Combine(_folder, _ownName);

    /// <summary>This window wrote to the database.</summary>
    internal void Bump() {
        lock(_gate) {
            _writes++;
            _owed = !TryWrite();
        }
    }

    /// <summary>Writes a bump that could not be written when it happened.</summary>
    internal void Settle() {
        lock(_gate) {
            if(_owed) {
                _owed = !TryWrite();
            }
        }
    }

    /// <summary>True once per change by the other windows; an unreadable file defers to the next look.</summary>
    internal bool OthersChanged() {
        lock(_gate) {
            var now = Others();
            if(now is null || now == _seen) {
                return false;
            }
            _seen = now;
            return true;
        }
    }

    private bool TryWrite() {
        try {
            using var stream = new FileStream(OwnPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            using var writer = new StreamWriter(stream);
            writer.Write($"{_born}-{_writes}");
            return true;
        } catch(IOException) {
            return false;
        } catch(UnauthorizedAccessException) {
            return false;
        }
    }

    // null while a file of another window is unreadable or half written
    private string? Others() {
        try {
            var parts = new List<string>();
            foreach(var path in OtherFiles()) {
                string text;
                using(var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using(var reader = new StreamReader(stream)) {
                    text = reader.ReadToEnd();
                }
                if(!Whole.IsMatch(text)) {
                    if(_utcNow() - File.GetLastWriteTimeUtc(path) < BeingWritten) {
                        return null;
                    }
                    // a dead window's broken file must not hold the look forever
                    text = "?";
                }
                parts.Add(Path.GetFileName(path) + "=" + text);
            }
            return string.Join("|", parts);
        } catch(IOException) {
            return null;
        } catch(UnauthorizedAccessException) {
            return null;
        }
    }

    private IEnumerable<string> OtherFiles()
        => Directory.EnumerateFiles(_folder, Prefix + "*" + Suffix)
            .Where(path => !string.Equals(Path.GetFileName(path), _ownName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal);

    // a closing window leaves its file, or a write made just before closing could go unseen
    private void Sweep() {
        try {
            foreach(var path in OtherFiles().ToList()) {
                if(_utcNow() - File.GetLastWriteTimeUtc(path) > Forgotten) {
                    File.Delete(path);
                }
            }
        } catch(IOException) {
        } catch(UnauthorizedAccessException) {
        }
    }
}
