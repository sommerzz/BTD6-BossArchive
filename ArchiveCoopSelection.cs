using System;

namespace BossArchive;

// The browser can close before the lobby receives its map and boss.
internal sealed class ArchiveCoopSelection
{
    Event selected;
    Event active;
    IntPtr lobby;

    public Event Selected=>selected;

    public void Select(Event entry)
    {
        Reset();
        selected=entry;
    }

    public Event BindLobby(IntPtr screen,bool privateChallenge,string boss,string map)
    {
        if(!privateChallenge || screen==IntPtr.Zero)return null;
        if(screen==lobby)return Event.Matches(active,boss,map)?active:null;
        if(lobby!=IntPtr.Zero)return null;
        if(!Event.Matches(selected,boss,map))return null;
        active=selected;
        selected=null;
        lobby=screen;
        return active;
    }

    public void Reset()
    {
        selected=active=null;
        lobby=IntPtr.Zero;
    }
}
