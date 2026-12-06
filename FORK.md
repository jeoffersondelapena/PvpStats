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
- **A signal between windows.** After each write a window rewrites its own small file,
  `window-<process id>.sync`, in the plugin's config folder (`Fork/WindowStamps.cs`). Every two seconds each
  window reads the others' files (`Services/WindowSyncService.cs`). When they changed and have then been quiet
  for one look, or after five looks of steady change (`Fork/SyncGate.cs`), the window reads its match lists and
  player links from the database again and refreshes its trackers in full.
- **A closing window leaves its file.** Removing it would hide a write made just before closing. Files not
  touched for 30 days are removed when a window starts.
- **Settings save.** A save that fails because another window has the settings file open is logged and left to
  the next save.
- **Name.** The plugin list and the launcher window say "PvP Tracker (fork)".

## Limits

- Both windows must run this build. The official build still takes the file for itself.
- A window shows another window's match a few seconds after it was saved, not at once.
- Settings are one file and each window keeps its own copy in memory: the window that saves last wins, and a
  setting changed in one window reaches the other only at its next start.
- A match is written as a whole. Editing the same match (tags, bookmark, full edit) in two windows within a
  few seconds of each other can lose the first edit.

## Tests

`PvpStats.Tests` compiles the fork's own logic from its source (the plugin itself needs Windows and Dalamud):

```
dotnet test PvpStats.Tests
```

`tools/TwoWindows` runs one stand-in game window per process against a real LiteDB file in shared mode, for a
run under Wine with several processes at once.
