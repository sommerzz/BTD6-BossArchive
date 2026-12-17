using System;
using System.Linq;
using System.Text.Json;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;

namespace BossArchive;

// Keep a reference to the catalog entry, never deserialize game rules from a save.
internal sealed record ArchiveRun(Event Entry,bool Elite,string RankedMode,bool Rewards,bool Collection)
{
    public Rules Rules=>Elite?Entry.elite:Entry.normal;
    public const string Key="sommerzz.BossArchive.run.v1";
    sealed record Marker(string Id,string Boss,string Map,bool Elite,string RankedMode,
        bool Rewards,bool Collection,bool HasRules);

    public string Encode()=>JsonSerializer.Serialize(new Marker(Entry.id,Entry.boss,Entry.map,
        Elite,RankedMode,Rewards,Collection,Rules!=null));

    public static ArchiveRun Decode(string text,Event[] events,string boss,string map)
    {
        if(string.IsNullOrWhiteSpace(text) || text.Length>1024 || events==null)return null;
        Marker m;
        try{m=JsonSerializer.Deserialize<Marker>(text);}
        catch(JsonException){return null;}
        if(m==null || string.IsNullOrWhiteSpace(m.Id) || m.Map!=map ||
           !string.Equals(m.Boss,boss,StringComparison.OrdinalIgnoreCase))return null;
        var e=events.FirstOrDefault(x=>x.id==m.Id);
        if(e==null || e.map!=map || e.boss!=m.Boss)return null;
        var run=new ArchiveRun(e,m.Elite,m.RankedMode,m.Rewards,m.Rewards && m.Collection);
        if(m.HasRules!=(run.Rules!=null) || (run.Rules!=null && !run.Rules.Valid()))return null;
        if(m.RankedMode!=null && (run.Rules==null || e.source!="Open Data" ||
            !RankBoard.Supported(e.id,m.RankedMode) || m.RankedMode!=(m.Elite?e.es:e.ns)))return null;
        return run;
    }
}

internal static class ArchiveResume
{
    // LoadClicked synchronously creates fresh InGameData and calls SetupBossChallenge.
    // Keep the load separate from both browser selection and the outgoing game.
    [ThreadStatic] static ArchiveRun loading;
    [ThreadStatic] static Event legacy;
    public static string Action=>loading!=null?"Resumed":legacy!=null?"Recovered":"Started";
    public static void EndLoad()=>loading=null;

    public static bool BeginLoad(BossEventScreen screen)
    {
        loading=null;
        var save=screen.selectedChallengeSave;
        if(save==null || save.gameType!=GameType.BossChallenge || save.metaData==null)return legacy==null;
        if(save.metaData.TryGetValue(ArchiveRun.Key,out var text)){
            loading=ArchiveRun.Decode(text,ArchiveMod.Events,screen.challengeBossType.ToString(),save.mapName);
            return loading!=null;
        }
        return legacy==null || CanRecover(screen,legacy,screen.challengeBossType);
    }

    public static bool CanRecover(BossEventScreen screen,Event entry,BossType type)
    {
        var save=screen.selectedChallengeSave;
        if(save==null || save.gameType!=GameType.BossChallenge || save.mapName!=entry.map ||
            screen.challengeBossType!=type || !string.Equals(type.ToString(),entry.boss,StringComparison.OrdinalIgnoreCase) ||
            save.metaData==null || save.metaData.ContainsKey(ArchiveRun.Key) ||
            entry.normal==null || entry.elite==null)return false;
        // BTD6 keeps a separate native save slot for each boss.
        return save.savedMapsId==DailyChallengeExtensions.GetMapSaveId(ChallengeType.BossChallenge,
            false,new Il2CppSystem.Nullable<BossType>(type));
    }

    public static void Recover(BossEventScreen screen,Event entry)
    {
        legacy=entry;
        try{screen.LoadClicked();}
        finally{legacy=null;EndLoad();}
    }
    public static ArchiveRun Resolve(Event selected,BossType boss,string map,bool elite,bool ranked,bool rewards)
    {
        var entry=loading?.Entry??legacy??selected;
        if(entry==null || entry.map!=map || !string.Equals(entry.boss,boss.ToString(),StringComparison.OrdinalIgnoreCase))
            return null;
        if(loading!=null)elite=loading.Elite;
        rewards &= loading?.Rewards??true;
        bool collection=rewards && (loading?.Collection??true) && ArchiveRewards.CollectionActive;
        // A browser toggle cannot turn an ordinary save into a ranked entry.
        string scoring=loading!=null?loading.RankedMode:
            legacy==null && ranked?RankStore.Get(entry,elite)?.Mode:null;
        return new ArchiveRun(entry,elite,scoring,rewards,collection);
    }

    public static void Stamp(MapSaveDataModel save,ArchiveRun run)
    {
        if(save==null || save.gameType!=GameType.BossChallenge || save.mapName!=run.Entry.map)return;
        var text=run.Encode();
        var fields=save.metaData;
        if(fields==null)save.metaData=fields=new Il2CppSystem.Collections.Generic.Dictionary<string,string>();
        fields[ArchiveRun.Key]=text;
    }
}
