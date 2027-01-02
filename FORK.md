# This fork

PvP Tracker 2.7.1.1 with two changes. It works in several game windows at once: every open window records its
own matches, and each window shows the matches of all of them, without a plugin reload or a game restart. And
another plugin can read its Jobs tabs' numbers (below).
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
- **What the reload leaves alone.** It saves no settings. The settings window's link lists are refreshed with
  the rest, except the manual links while some are being edited there: those edits stay, and with them the
  list they were made on. A Save there reads the list again.
- **One reload and one refresh at a time.** A reload that fails is tried again at the next look, then at
  growing intervals of up to about half a minute. A refresh waits for the one before it, and reloads that arrive
  while one waits share it.
- **The start of a match sends no signal.** An unfinished match shows nowhere; the other windows reload when
  it ends.
- **A closing window leaves its file.** Removing it would hide a write made just before closing. Files not
  touched for 30 days are removed when a window starts.
- **Edits are written field by field.** A favourite, tags and the numbers the Records tabs work out once are
  written with `MatchCacheService.UpdateFields` (`Fork/MatchFields.cs`): the stored match is read, the named
  fields are set and it is written back, in one transaction. A window whose copy of a match is old, such as
  an open detail window, can then no longer undo what another window stored in other fields. Whole matches
  are still written by the window that plays them, at the start and the end, by the checks the plugin runs
  when it starts (they change something only after an upgrade or for a damaged match), and by the debug-only
  full edit.
- **The match list in memory is never changed once handed out.** A change makes a new list, so a refresh
  reading the old one is not disturbed.
- **Link lists are replaced in one transaction**, so two windows logging in together cannot double them. A list that
  says what the table already does is not written and sends no signal (`Fork/WholeList.cs`, 2026-12-27): the plugin
  stores its automatic links at every login, and each time the other windows read every match again and counted
  their three trackers anew, at the very moment the Mac was busy with that login.
- **Stopping.** Unloading stops a reload between its steps, waits up to a second for a refresh the sync
  started and up to five for the data queue to empty, so a match save waiting behind a reload is still
  written. A refresh that takes longer runs on, and what it then fails to write is only logged; a database
  that fails to close does not cut the rest of the unload short.
- **Opening a match's details** over IPC or from a Records tab is queued like the match list's own, since it
  reads the timeline from the database.
- **Settings save.** A save that fails because another window has the settings file open is logged and left
  to the next save.
- **Name.** The plugin list and the launcher window say "PvP Tracker (fork)".

## The Jobs tabs for another plugin

A call and a message (`Fork/PvpJobsIpc.cs`), for XIV Helper's "PvP job rankings" page and its info bar entry:

- `PvpStats.Fork.PvpJobs` (no arguments → `string`): JSON (`Fork/JobsAnswer.cs`, version 1) with each Jobs tab's
  numbers: Frontline for all maps and each map that has a match (keyed by duty id), Crystalline Conflict for all
  arenas and each arena, Rival Wings for both maps and each map (arenas and maps in the plugin's own order, every one
  listed). Per job seen: "Total Instances", kills, deaths, assists and "KDA Ratio", with the match count; and since
  2026-12-29, for the other columns, the minutes played (`minutes`), wins, the instances they count in (`decided`), the
  places added up (`places`; a loss is a second place where two teams meet), damage to players, damage taken and HP
  restored. A "Per Min" column is one of these by `minutes`, "Win Rate" `wins` by `decided`, "Average Place" `places` by
  `decided`. Frontline's `own` (since 2027-01-02) has each character of the player's own, by name and home world, with
  how many matches of each map it played to the end and in how many its team came first: XIV Helper's Seal Rock page
  reckons the matches to go by it. Fields were added only, so the version stays 1. It runs
  each tab's own counting (subclasses of `FrontlineJobList`, `CrystallineConflictJobList`, `RivalWingsJobList`) over
  the matches each window starts from, with every stat source on and no player filter, whatever the windows'
  filters. `ready` is false until the start-up ends; `loadFailed` says it threw; each mode's `skipped` counts
  matches whose record could not be counted, left out as the tabs leave them out. One Frontline map has one duty: the plugin sets
  a match's map from its duty. It counts on the caller's thread: call it off the frame thread.
- `PvpStats.Fork.PvpJobsChanged` (message, no arguments): sent after any of the three Jobs tabs counted again
  (`Refreshable.Refreshed`, the windows' `JobList`: a match ended, another window wrote, a filter changed) and when
  the start-up ends, failed or not (`Plugin.Ready`, `Plugin.LoadFailed`). Upstream's `PvpStats.OnMatchSaved` is
  sent when a match starts, before it counts.

Upstream bugs fixed on the way: with one map chosen, a match that has no map made the Map filter throw, and the
plugin then dropped that filter and showed every map (`FrontlineStatsManager.ApplyFilter`). In Crystalline Conflict
a player with no job, a match with no own team, or a post-match record without the player's team threw in the middle
of a match's count, so the players before stayed counted and the rest of the match was lost
(`CrystallineConflictJobList.ProcessMatch`, `CrystallineConflictStatsManager.AddPlayerJobStat`). Frontline's summary,
Players tab and Jobs tab show "Damage to Other" for The Fields of Glory alone and wrote that number over the total they
go on counting with, so from the next match on the damage done to other targets on the other maps counted as damage to
players (`FLScoreboardTally.ShowOther`, `CountOn`).

## Limits

- Every window must run this build. The official build still takes the file for itself.
- A window shows another window's match a few seconds after it was saved, not at once.
- Settings are one file and each window keeps its own copy in memory. The window that saves last wins, which
  in practice is the one closed last, and a setting changed in one window reaches the other only at its next
  start.
- The same field of the same match edited in two windows: the later write wins. A detail window keeps the
  copy of the match it was opened with, so tags set later in another window do not show there, and setting
  tags there replaces them.
- Links edited in the settings window while another window saves its own links: the later save wins.

## Tests

`PvpStats.Tests` compiles the fork's own logic from its source (the plugin itself needs Windows and Dalamud)
and runs a stand-in for a game window, `SimWindow`, against a real LiteDB file in shared mode:

```
dotnet test PvpStats.Tests
```

`tools/TwoWindows` runs one such stand-in per process, for a run under Wine with several processes at once.
To put the fork in the official build's place, register the built `PvpStats.dll` with Dalamud as a dev plugin
and remove the official install, with every game window closed.

## Keeping up with upstream

The `upstream-sync` workflow rebases `patches` onto upstream's `master`, runs the tests above, builds on a Mac
and publishes the build under its commit. A rebase that conflicts, or a test that fails, stops it there and
leaves the branch alone.
