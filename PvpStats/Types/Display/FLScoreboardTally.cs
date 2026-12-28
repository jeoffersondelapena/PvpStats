using LiteDB;
using PvpStats.Types.Match;
using System;
using System.Threading;

namespace PvpStats.Types.Display;
public class FLScoreboardTally : ScoreboardTally {
    public long Occupations;
    public long DamageToOther;
    public TimeSpan ClaimTime;
    public long ClaimTimeTicks;
    [BsonIgnore]
    public long DamageToPCs => DamageDealt - DamageToOther - _otherElsewhere;
    public long Special1;
    private long _otherElsewhere;

    public FLScoreboardTally() {
    }

    // fork: the tabs show one map's damage to other targets over the total they go on counting with
    public void ShowOther(long shown) => (_otherElsewhere, DamageToOther) = (DamageToOther - shown, shown);

    public void CountOn() => (DamageToOther, _otherElsewhere) = (DamageToOther + _otherElsewhere, 0);

    public FLScoreboardTally(FrontlineScoreboard scoreboard) {
        Kills = scoreboard.Kills;
        Deaths = scoreboard.Deaths;
        Assists = scoreboard.Assists;
        DamageDealt = scoreboard.DamageDealt;
        DamageTaken = scoreboard.DamageTaken;
        HPRestored = scoreboard.HPRestored;
        Occupations = scoreboard.Occupations;
        ClaimTime = scoreboard.ClaimTime;
        ClaimTimeTicks = scoreboard.ClaimTime.Ticks;
        DamageToOther = scoreboard.DamageToOther;
        Special1 = scoreboard.Special1;
    }

    public void AddScoreboard(FLScoreboardTally scoreboard) {
        AddScoreboard(scoreboard as ScoreboardTally);
        Interlocked.Add(ref Occupations, scoreboard.Occupations);
        Interlocked.Add(ref DamageToOther, scoreboard.DamageToOther);
        Interlocked.Add(ref ClaimTimeTicks, scoreboard.ClaimTimeTicks);
    }

    public void RemoveScoreboard(FLScoreboardTally scoreboard) {
        RemoveScoreboard(scoreboard as ScoreboardTally);
        Interlocked.Add(ref Occupations, -scoreboard.Occupations);
        Interlocked.Add(ref DamageToOther, -scoreboard.DamageToOther);
        Interlocked.Add(ref ClaimTimeTicks, -scoreboard.ClaimTimeTicks);
    }
}
