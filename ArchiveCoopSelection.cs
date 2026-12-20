using System;

namespace BossArchive;

// The browser can close before the lobby receives its map and boss.
internal sealed class ArchiveCoopSelection
{
    Event selected;
    Event joining;
    Event active;
    IntPtr lobby;

    public Event Selected=>selected;

    public void Select(Event entry)
    {
        Reset();
        selected=entry;
    }

    public void Join(string boss,string map,bool quickMatch)
    {
        joining=!quickMatch && Matches(selected,boss,map)?selected:null;
    }

    public void Enter(IntPtr screen,bool privateChallenge,string boss,string map)
    {
        // The client can receive the host's settings after Open.
        active=privateChallenge && (boss==null || Matches(joining,boss,map))?joining:null;
        lobby=active!=null?screen:IntPtr.Zero;
        selected=joining=null;
    }

    public Event ForSetup(IntPtr screen,bool privateChallenge)=>privateChallenge && screen==lobby?active:null;

    public void Reset()
    {
        selected=joining=active=null;
        lobby=IntPtr.Zero;
    }

    public static bool Matches(Event entry,string boss,string map)=>entry!=null && entry.map==map &&
        string.Equals(entry.boss,boss,StringComparison.OrdinalIgnoreCase);
}
