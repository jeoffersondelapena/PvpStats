// TwoWindows.dll <folder> <who> <start delay ms> <matches> <gap ms> <run ms>
// One process stands for one game window; run two or more against one folder.
var folder = args[0]; var who = args[1];
var startDelay = int.Parse(args[2]); var matches = int.Parse(args[3]); var gap = int.Parse(args[4]); var run = int.Parse(args[5]);
string Stamp() => DateTime.Now.ToString("HH:mm:ss.fff");
var errors = 0;
try {
    using var window = new SimWindow(folder, who, Environment.ProcessId, DateTime.UtcNow.Ticks);
    Console.WriteLine($"{Stamp()} {who} opened, shows [{window.Summary()}]");
    var began = DateTime.UtcNow;
    var next = began.AddMilliseconds(startDelay);
    var left = matches;
    while((DateTime.UtcNow - began).TotalMilliseconds < run) {
        if(left > 0 && DateTime.UtcNow >= next) {
            try {
                var match = window.Play();
                Console.WriteLine($"{Stamp()} {who} played {match.Window}{match.Number}");
            } catch(Exception e) {
                errors++;
                Console.WriteLine($"{Stamp()} {who} PLAY ERROR {e.GetType().Name}: {e.Message.Split('\n')[0]}");
            }
            left--;
            next = DateTime.UtcNow.AddMilliseconds(gap);
        }
        try {
            window.Tick();
        } catch(Exception e) {
            errors++;
            Console.WriteLine($"{Stamp()} {who} TICK ERROR {e.GetType().Name}: {e.Message.Split('\n')[0]}");
        }
        Thread.Sleep(250);
    }
    Console.WriteLine($"{Stamp()} {who} END shows [{window.Summary()}] reloads {window.Reloads} errors {errors}");
} catch(Exception e) {
    Console.WriteLine($"{Stamp()} {who} FAILED {e.GetType().Name}: {e.Message.Split('\n')[0]}");
    return 3;
}
return errors == 0 ? 0 : 1;
