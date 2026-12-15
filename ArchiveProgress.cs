using System;
using System.Collections.Generic;
using System.IO;

namespace BossArchive;

// A clear and a payout have separate lifetimes. A .clear file must never
// reserve a reward or prevent the player from earning it on another run.
internal static class ArchiveProgress
{
    // Seed the two checkboxes from the previous filter on the first upgrade.
    // The old "Both" condition has no exact equivalent. Keep unfinished runs visible.
    public static bool InitialHide(bool enabled,int mode,bool elite)=>
        enabled && (mode==0 || mode==(elite?2:1));

    public static readonly string[] Filters={"All progress","Show completed","Show Normal wins",
        "Show Elite wins","Hide completed","Hide Normal wins","Hide Elite wins"};
    public static int InitialFilter(bool hideNormal,bool hideElite)=>
        hideNormal?(hideElite?4:5):(hideElite?6:0);
    public static bool Matches(int filter,bool normal,bool elite)=>filter switch{
        1=>normal || elite, 2=>normal, 3=>elite,
        4=>!normal && !elite, 5=>!normal, 6=>!elite,
        _=>true
    };

    // Look up the files once when opening the list. Filtering and recycling
    // rows must not touch the disk as the user scrolls.
    public static Dictionary<string,(bool Normal,bool Elite)> Snapshot(string directory,string profile,Event[] events)
    {
        var result=new Dictionary<string,(bool,bool)>();
        if(string.IsNullOrWhiteSpace(profile) || !Directory.Exists(directory))return result;
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try{
            foreach(var file in Directory.EnumerateFiles(directory))files.Add(Path.GetFileName(file));
        }catch(IOException){return result;}
        catch(UnauthorizedAccessException){return result;}
        bool Won(string id,bool elite){
            var key=ClaimLedger.Key(profile,id,elite,5);
            return (files.Contains(key+".clear") || files.Contains(key+".claim")) &&
                Cleared(directory,profile,id,elite);
        }
        foreach(var e in events){
            bool normal=Won(e.id,false),elite=Won(e.id,true);
            if(normal || elite)result[e.id]=(normal,elite);
        }
        return result;
    }

    public static bool Cleared(string directory,string profile,string eventId,bool elite)
    {
        if(string.IsNullOrWhiteSpace(profile) || string.IsNullOrEmpty(eventId))return false;
        var key=ClaimLedger.Key(profile,eventId,elite,5);
        // Older builds only recorded successful tier 5 claims.
        return File.Exists(Path.Combine(directory,key+".clear")) || ClaimLedger.Status(directory,key)==1;
    }

    public static void Record(string directory,string profile,string eventId,bool elite,int tier)
    {
        if(tier!=5 || string.IsNullOrWhiteSpace(profile) || string.IsNullOrEmpty(eventId))return;
        var path=Path.Combine(directory,ClaimLedger.Key(profile,eventId,elite,5)+".clear");
        Directory.CreateDirectory(directory);
        using var marker=File.Open(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read);
    }
}
