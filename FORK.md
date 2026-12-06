# This fork

PvP Tracker 2.7.1.1 with one change: it works in several game windows at once. Every open window records its
own matches, and each window shows the matches of all of them, without a plugin reload or a game restart.
Branch `patches`, on upstream `master`.

## Why

The plugin opens `data.db` in LiteDB's default mode, which lets one process have the file. With two game
windows sharing one plugin folder, the window that loads the plugin first keeps the file and the plugin fails
to load in the other ("The process cannot access the file ... because it is being used by another process").
Nothing shows which window records, so a match played in the other one is lost without a word.

## What changed

- **Shared database.** `StorageService` opens the file with `Connection = Shared`: LiteDB then opens it for each
  operation under a named mutex that every window honours.
- **A signal between windows.** After a write a window rewrites its own small file, `window-<process id>.sync`,
  in the plugin's config folder (`Fork/WindowStamps.cs`). Every two seconds each window reads the others' files
  (`Services/WindowSyncService.cs`, `Fork/SyncLoop.cs`). When they changed and have then been quiet for one
  look, or after five looks of steady change (`Fork/SyncGate.cs`), the window reads its match lists and player
  links from the database again and refreshes its three trackers in full. The refresh is full because matches
  compare by id: an edit to a match already shown would otherwise be skipped.
- **What the reload leaves alone.** It saves no settings, and it does not refresh the settings window while
  that is open, so a manual link being typed is not reset.
- **The start of a match sends no signal.** An unfinished match shows nowhere; the other windows reload when
  it ends.
- **A closing window leaves its file.** Removing it would hide a write made just before closing. Files not
  touched for 30 days are removed when a window starts.
- **Edits are written field by field.** A favourite, tags and the numbers the Records tabs work out once are
  written with `MatchCacheService.UpdateFields` (`Fork/MatchFields.cs`): the stored match is read, the named
  fields are set and it is written back, in one transaction. A window whose copy of a match is old, such as
  an open detail window, can then no longer undo what another window stored in other fields. Whole matches
  are still written by the window that plays them, at the start and the end, and by the debug-only full edit.
- **Link lists are replaced in one transaction**, so two windows logging in together cannot double them.
- **Stopping.** Unloading waits up to a second and a half for a data task in the middle of a database call,
  and a database that still fails to close does not cut the rest of the unload short.
- **Opening a match over IPC** is queued like the plugin's own, since it reads the timeline from the database.
- **Settings save.** A save that fails because another window has the settings file open is logged and left
  to the next save.
- **Name.** The plugin list and the launcher window say "PvP Tracker (fork)".

## Limits

- Every window must run this build. The official build still takes the file for itself.
- A window shows another window's match a few seconds after it was saved, not at once.
- Settings are one file and each window keeps its own copy in memory. The window that saves last wins, which
  in practice is the one closed last, and a setting changed in one window reaches the other only at its next
  start.
- The same field of the same match edited in two windows: the later write wins.

## Tests

`PvpStats.Tests` compiles the fork's own logic from its source (the plugin itself needs Windows and Dalamud)
and runs a stand-in for a game window, `SimWindow`, against a real LiteDB file in shared mode:

```
dotnet test PvpStats.Tests
```

`tools/TwoWindows` runs one such stand-in per process, for a run under Wine with several processes at once.
`tools/switch_to_fork.py` puts the fork in the official build's place on a Mac, with every game window closed.
