using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppAssets.Scripts.Unity;
using MelonLoader;

namespace BossArchive;

// Only the visible completion badges use official results. Never call a save
// or claim API here, even when a result is missing from the local ledger.
internal static class OfficialWins
{
    public static void Include(Dictionary<string,(bool Normal,bool Elite)> wins,string user,Event[] events)
    {
        if(string.IsNullOrWhiteSpace(user))return;
        try{
            var player=Game.Player;
            var profile=player?.Data;
            if(profile==null || player.ID!=user ||
               (!string.IsNullOrWhiteSpace(profile.ownerID) && profile.ownerID!=user))return;
            var history=profile.bossesEventData;
            if(history==null || history.Count==0)return;
            var ids=new Dictionary<string,Event>(StringComparer.Ordinal);
            var numbers=new Dictionary<string,Event>(StringComparer.OrdinalIgnoreCase);
            foreach(var e in events){
                if(string.IsNullOrEmpty(e.id))continue;
                ids[e.id]=e;
                if(e.n<=0 || string.IsNullOrEmpty(e.boss) || !string.IsNullOrEmpty(e.tag))continue;
                string key=e.boss+e.n.ToString(CultureInfo.InvariantCulture);
                if(!numbers.TryAdd(key,e))numbers[key]=null;
            }
            foreach(var item in history){
                string id=item?.eventId;
                if(string.IsNullOrEmpty(id))continue;
                bool normal=item.normal?.hasCompleted==true,elite=item.elite?.hasCompleted==true;
                if(!normal && !elite)continue;
                if(!ids.TryGetValue(id,out var match)){
                    // Older catalog rows have synthetic date IDs. Allow a unique
                    // boss + edition number, optionally with an eight-character
                    // event suffix. Never override a different known API ID.
                    int split=id.IndexOf('_');
                    if(split>=0 && (split==0 || id.Length!=split+9 ||
                        !System.Text.RegularExpressions.Regex.IsMatch(id[(split+1)..],"^[a-z0-9]{8}$")))continue;
                    string number=split<0?id:id[..split];
                    if(!numbers.TryGetValue(number,out match) || match==null || match.source=="Open Data")continue;
                }
                wins.TryGetValue(match.id,out var old);
                wins[match.id]=(old.Normal || normal,old.Elite || elite);
            }
        }catch(Exception ex){
            MelonLogger.Warning("[Boss Archive] Could not read past boss results: "+ex.Message);
        }
    }
}
