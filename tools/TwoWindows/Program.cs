// TwoWindows.dll <folder> <who> <start delay ms> <matches> <gap ms> <run ms> [tag|bookmark <at ms>]
// One process stands for one game window; run two or more against one folder.
var folder = args[0]; var who = args[1];
var startDelay = int.Parse(args[2]); var matches = int.Parse(args[3]); var gap = int.Parse(args[4]); var run = int.Parse(args[5]);
var edit = args.Length > 7 ? args[6] : "";
var editAt = args.Length > 7 ? int.Parse(args[7]) : int.MaxValue;
string Stamp() => DateTime.Now.ToString("HH:mm:ss.fff");
var errors = 0;
try {
    using var window = new SimWindow(folder, who, Environment.ProcessId, DateTime.UtcNow.Ticks);
    Console.WriteLine($"{Stamp()} {who} opened, shows [{window.Summary()}]");
    var began = DateTime.UtcNow;
    var next = began.AddMilliseconds(startDelay);
    var left = matches;
    while((DateTime.UtcNow - began).TotalMilliseconds < run) {
        try {
            if(left > 0 && DateTime.UtcNow >= next) {
                left--;
                next = DateTime.UtcNow.AddMilliseconds(gap);
                var match = window.Play();
                Console.WriteLine($"{Stamp()} {who} played {match.Window}{match.Number}");
            }
            if(edit.Length > 0 && (DateTime.UtcNow - began).TotalMilliseconds >= editAt) {
                // from the copies held before any reload this edit triggers, as an open detail window would
                var held = window.Shown.Where(m => m.Completed).ToList();
                foreach(var match in held) {
                    if(edit == "tag") {
                        window.Tag(match, "t-" + who);
                    } else {
                        window.Bookmark(match, true);
                    }
                }
                Console.WriteLine($"{Stamp()} {who} did {edit} on {held.Count} matches");
                edit = "";
            }
            window.Tick();
        } catch(Exception e) {
            errors++;
            Console.WriteLine($"{Stamp()} {who} ERROR {e.GetType().Name}: {e.Message.Split('\n')[0]}");
        }
        Thread.Sleep(250);
    }
    Console.WriteLine($"{Stamp()} {who} END shows [{window.Marks()}] reloads {window.Reloads} errors {errors}");
} catch(Exception e) {
    Console.WriteLine($"{Stamp()} {who} FAILED {e.GetType().Name}: {e.Message.Split('\n')[0]}");
    return 3;
}
return errors == 0 ? 0 : 1;
