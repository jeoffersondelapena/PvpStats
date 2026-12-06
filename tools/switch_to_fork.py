#!/usr/bin/env python3
"""Puts this fork in the official PvP Tracker's place on a Mac running the game through XIV on Mac.
Run with every game window closed: Dalamud rewrites its settings file while it runs.

  switch_to_fork.py            make the switch (a backup is taken first)
  switch_to_fork.py --check    say what would change, change nothing
  switch_to_fork.py --undo DIR put a backup folder's files back
"""
import datetime, json, os, shutil, subprocess, sys, uuid

HOME = os.path.expanduser("~")
XOM = os.path.join(HOME, "Library", "Application Support", "XIV on Mac")
CONFIG = os.path.join(XOM, "dalamudConfig.json")
OFFICIAL = os.path.join(XOM, "installedPlugins", "PvpStats")
DATA = os.path.join(XOM, "pluginConfigs", "PvpStats")
SETTINGS = os.path.join(XOM, "pluginConfigs", "PvpStats.json")
BUILD = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "PvpStats", "bin", "Release")
DLL = os.path.join(BUILD, "PvpStats.dll")
NAME = "PvpStats"
LOCATION_TYPE = "Dalamud.Configuration.DevPluginLocationSettings, Dalamud"
SETTING_TYPE = "Dalamud.Configuration.Internal.DevPluginSettings, Dalamud"
STRINGS_TYPE = "System.Collections.Generic.List`1[[System.String, System.Private.CoreLib]], System.Private.CoreLib"
PROFILE_TYPE = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud"


def wine_path(path):
    return "Z:" + path.replace("/", "\\")


def game_running():
    return subprocess.run(["pgrep", "-f", r"ffxiv_dx1[1]\.exe"], capture_output=True).returncode == 0


def read_config(path=CONFIG):
    with open(path, "rb") as f:
        raw = f.read()
    return json.loads(raw.decode("utf-8-sig")), raw.startswith(b"\xef\xbb\xbf"), b"\r\n" in raw


def write_config(config, bom, crlf, path=CONFIG):
    text = json.dumps(config, indent=2, ensure_ascii=False)
    if crlf:
        text = text.replace("\n", "\r\n")
    data = (b"\xef\xbb\xbf" if bom else b"") + text.encode("utf-8")
    tmp = path + ".tmp"
    with open(tmp, "wb") as f:
        f.write(data)
    os.replace(tmp, path)


def plan(config, dll=None, new_id=None):
    """Changes the settings for the fork in place and returns what it did, one line each."""
    dll = wine_path(DLL) if dll is None else dll
    done = []
    locations = config["DevPluginLoadLocations"]["$values"]
    if not any(entry.get("Path", "").lower() == dll.lower() for entry in locations):
        locations.append({"$type": LOCATION_TYPE, "Path": dll, "IsEnabled": True, "Nickname": None})
        done.append("dev plugin location added")
    settings = config["DevPluginSettings"]
    key = next((k for k in settings if k.lower() == dll.lower()), None)
    if key is None:
        key = dll
        settings[key] = {"$type": SETTING_TYPE, "StartOnBoot": True, "NotifyForErrors": True, "AutomaticReloading": False,
                         "WorkingPluginId": new_id or str(uuid.uuid4()),
                         "DismissedValidationProblems": {"$type": STRINGS_TYPE, "$values": []}}
        done.append("dev plugin settings added (starts with the game)")
    elif not settings[key].get("StartOnBoot"):
        settings[key]["StartOnBoot"] = True
        done.append("dev plugin set to start with the game")
    plugin_id = settings[key]["WorkingPluginId"]
    plugins = config["DefaultProfile"]["Plugins"]["$values"]
    entries = [entry for entry in plugins if entry.get("InternalName") == NAME]
    if len(entries) != 1 or entries[0].get("WorkingPluginId") != plugin_id or not entries[0].get("IsEnabled"):
        plugins[:] = [entry for entry in plugins if entry.get("InternalName") != NAME]
        plugins.append({"$type": PROFILE_TYPE, "InternalName": NAME, "WorkingPluginId": plugin_id, "IsEnabled": True})
        done.append("profile entry points at the fork and is enabled")
    return done


def backup():
    dest = os.path.join(XOM, "config-backups", "pvpstats-fork-" + datetime.datetime.now().strftime("%Y%m%d-%H%M%S"))
    os.makedirs(dest)
    shutil.copy2(CONFIG, os.path.join(dest, "dalamudConfig.json"))
    if os.path.exists(SETTINGS):
        shutil.copy2(SETTINGS, os.path.join(dest, "PvpStats.json"))
    if os.path.isdir(DATA):
        shutil.copytree(DATA, os.path.join(dest, "pluginConfigs-PvpStats"))
    return dest


def undo(source):
    for name, target in (("dalamudConfig.json", CONFIG), ("PvpStats.json", SETTINGS)):
        if os.path.exists(os.path.join(source, name)):
            shutil.copy2(os.path.join(source, name), target)
    data = os.path.join(source, "pluginConfigs-PvpStats")
    if os.path.isdir(data):
        shutil.rmtree(DATA, ignore_errors=True)
        shutil.copytree(data, DATA)
    official = os.path.join(source, "installedPlugins-PvpStats")
    if os.path.isdir(official) and not os.path.exists(OFFICIAL):
        shutil.move(official, OFFICIAL)
    print(f"put back from {source}")


def main(argv):
    check = "--check" in argv
    if game_running() and not check:
        print("The game is running. Close every game window first: Dalamud would overwrite the change.")
        return 2
    if "--undo" in argv:
        undo(argv[argv.index("--undo") + 1])
        return 0
    if not os.path.exists(DLL) or not os.path.exists(os.path.join(BUILD, "PvpStats.json")):
        print(f"No build of the fork at {BUILD}. Build it first: dotnet build PvpStats -c Release")
        return 2
    config, bom, crlf = read_config()
    done = plan(config)
    moves = os.path.isdir(OFFICIAL)
    if check:
        print("would change: " + ("; ".join(done) or "nothing in Dalamud's settings")
              + ("; the official build would be moved into the backup" if moves else ""))
        return 0
    dest = backup()
    if done:
        write_config(config, bom, crlf)
    if moves:
        shutil.move(OFFICIAL, os.path.join(dest, "installedPlugins-PvpStats"))
    again, _, _ = read_config()
    if plan(again):
        print("The settings file does not hold the change after writing it. Backup: " + dest)
        return 1
    print("; ".join(done) or "Dalamud's settings already pointed at the fork")
    if moves:
        print("official build moved into the backup")
    print("backup: " + dest)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
