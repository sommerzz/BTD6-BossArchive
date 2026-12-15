using System;
using MelonLoader;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity;

namespace BossArchive;

// MapSaveDataModel.metaData is the extension point used by Mod Helper's
// ModSaveData. Never create a map slot, replace a map or edit event history.
internal static class ProfileProgress
{
    const string Key="sommerzz.BossArchive.progress.v1";
    public static string Status { get; private set; }="Local progress";
    static bool running;

    public static void Sync(string directory,string user)
    {
        if(running)return;
        Status="Local progress";
        if(ArchiveMod.ProfileCopy?.Value!=true || string.IsNullOrWhiteSpace(user))return;
        running=true;
        try{
            var player=Game.Player;
            var profile=player?.Data;
            if(profile==null || player.ID!=user || (!string.IsNullOrWhiteSpace(profile.ownerID) && profile.ownerID!=user))return;
            var saves=profile.savedMaps;
            MapSaveDataModel target=null;
            string previous=null;
            var copy=new ProgressCopy(user);
            if(saves!=null){
                foreach(var save in saves.Values){
                    if(save==null || save.gameType!=GameType.Standard || string.IsNullOrEmpty(save.mapName) ||
                       save.metaData==null)continue;
                    if(save.metaData.TryGetValue(Key,out var text)){
                        if(!copy.Merge(text)){
                            Status="Local · Check profile copy";
                            MelonLogger.Warning("[Boss Archive] Unrecognized profile copy. No changes made.");
                            return;
                        }
                        // Prefer an existing copy over starting one on another map.
                        if(previous==null){target=save;previous=text;}
                    }else if(target==null)target=save;
                }
            }
            if(target==null){
                Status="Local · Save a map first";
                return;
            }
            int added=copy.MergeLocal(directory,ArchiveMod.Events);
            if(added!=0)MelonLogger.Msg($"[Boss Archive] Imported {added} local progress markers from the profile.");
            if(copy.Count==0){
                Status="Profile copy ready";
                return;
            }
            var merged=copy.Encode();
            if(merged!=previous){
                var fields=target.metaData;
                if(fields==null || Game.Player?.ID!=user || player.Data?.Pointer!=profile.Pointer ||
                   fields.TryGetValue(Key,out var check)!=(previous!=null) || check!=previous)return;
                if(previous==null)fields.Add(Key,merged);
                else fields[Key]=merged;
                try{
                    player.Save();
                }catch{
                    if(fields.TryGetValue(Key,out var written) && written==merged){
                        if(previous==null)fields.Remove(Key);
                        else fields[Key]=previous;
                    }
                    throw;
                }
                MelonLogger.Msg($"[Boss Archive] Saved profile copy on {target.mapName} ({copy.Count} difficulty records).");
            }
            Status="Profile copy · "+target.mapName;
        }catch(Exception ex){
            Status="Local · Profile copy failed";
            MelonLogger.Warning("[Boss Archive] Profile copy failed: "+ex.Message);
        }finally{running=false;}
    }
}
