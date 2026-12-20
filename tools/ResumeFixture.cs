// Standalone BTD6 save and menu doubles. No game installation or live save is used.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;

namespace Il2CppSystem {
    record Nullable<T>(T Value);
}
namespace Il2CppSystem.Collections.Generic {
    class Dictionary<K,V>:System.Collections.Generic.Dictionary<K,V> {}
}
namespace Il2CppAssets.Scripts.Data.Boss {
    enum BossType { Bloonarius,Lych,Vortex,Dreadbloon,Phayze,Blastapopoulos,Diamondback }
}
namespace Il2CppAssets.Scripts.Models {
    enum GameType { Standard,BossChallenge,BossBloon }
}
namespace Il2CppAssets.Scripts.Models.ServerEvents {
    enum ChallengeType { BossChallenge }
    static class DailyChallengeExtensions {
        public static string GetMapSaveId(ChallengeType type,bool coop,Il2CppSystem.Nullable<BossType> boss)
            =>"slot/"+boss.Value;
    }
}
namespace Il2CppAssets.Scripts.Models.Profile {
    class MapSaveDataModel {
        public string savedMapsId,mapName;
        public GameType gameType=GameType.BossChallenge;
        public int round=81;
        public Il2CppSystem.Collections.Generic.Dictionary<string,string> metaData=new();
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge {
    class BossEventScreen {
        public MapSaveDataModel selectedChallengeSave;
        public BossType challengeBossType;
        public Action LoadClicked;
    }
}
namespace BossArchive {
    public sealed partial class ArchiveMod { internal static Event[] Events; }
    static partial class ArchiveRewards { public static bool CollectionActive=true; }
    static class RankStore {
        public static RankBoard Get(Event e,bool elite)=>e.source=="Open Data"?
            new RankBoard(e.id,elite,elite?e.es:e.ns,null):null;
    }
    public static class ResumeFixture {
        static void Require(bool condition,string message){
            if(!condition)throw new Exception(message);
        }
        public static void Run(string path){
            var events=ArchiveMod.Events=JsonSerializer.Deserialize<Event[]>(File.ReadAllText(path),
                new JsonSerializerOptions{IncludeFields=true});
            int tested=0;
            foreach(var e in events){
                var boss=Enum.Parse<BossType>(e.boss,true);
                foreach(bool elite in new[]{false,true})
                foreach(bool ranked in e.source=="Open Data"?new[]{false,true}:new[]{false}){
                    var first=ArchiveResume.Resolve(e,boss,e.map,elite,ranked,elite);
                    var slot=new MapSaveDataModel{savedMapsId="slot/"+boss,mapName=e.map};
                    slot.metaData.Add("another.mod","unchanged");
                    var menu=new BossEventScreen{challengeBossType=boss,selectedChallengeSave=slot};
                    ArchiveResume.Stamp(slot,first);
                    ArchiveResume.Stamp(slot,first);
                    Require(slot.metaData.Count==2 && slot.metaData["another.mod"]=="unchanged" && slot.round==81,
                        "Changed native save or unrelated metadata");
                    Require(!ArchiveResume.CanRecover(menu,e,boss),"Recovery offered on tagged save");
                    Require(ArchiveResume.BeginLoad(menu),"Failed to load "+e.id);
                    // No active browser and both UI toggles changed since saving.
                    var loaded=ArchiveResume.Resolve(null,boss,e.map,!elite,!ranked,true);
                    Require(loaded==first && loaded.Rules==(elite?e.elite:e.normal),"Lost rules "+e.id);
                    Require((loaded.RankedMode!=null)==ranked && loaded.Rewards==elite,"Changed run settings");
                    Require(!ArchiveResume.Resolve(null,boss,e.map,elite,ranked,false).Rewards,"Enabled rewards on load");
                    ArchiveResume.EndLoad();
                    Require(ArchiveResume.Resolve(null,boss,e.map,elite,ranked,true)==null,"Stale selection");
                    tested++;
                }
            }
            var sample=events.First(e=>e.source=="Open Data");
            var type=Enum.Parse<BossType>(sample.boss,true);
            var save=new MapSaveDataModel{mapName=sample.map,savedMapsId="slot/"+type};
            var screen=new BossEventScreen{selectedChallengeSave=save,challengeBossType=type};
            var run=new ArchiveRun(sample,true,sample.es,true,true);
            foreach(var game in new[]{GameType.Standard,GameType.BossBloon}){
                save.gameType=game;
                ArchiveResume.Stamp(save,run);
                Require(save.metaData.Count==0 && !ArchiveResume.CanRecover(screen,sample,type),"Touched other save");
            }
            save.gameType=GameType.BossChallenge;
            Require(ArchiveResume.BeginLoad(screen) && ArchiveResume.Resolve(null,type,sample.map,true,true,true)==null,
                "Unmarked save was guessed");
            ArchiveResume.EndLoad();
            save.savedMapsId="wrong-slot";
            Require(!ArchiveResume.CanRecover(screen,sample,type),"Wrong boss slot");
            save.savedMapsId="slot/"+type;
            Require(ArchiveResume.CanRecover(screen,sample,type),"Missing manual recovery");
            screen.LoadClicked=()=>{
                Require(ArchiveResume.BeginLoad(screen),"Legacy load failed");
                var recovered=ArchiveResume.Resolve(null,type,sample.map,true,true,true);
                Require(recovered.Rules==sample.elite && recovered.RankedMode==null,"Wrong recovery mode");
                Require(save.metaData.Count==0,"Modified old save before gameplay");
                ArchiveResume.Stamp(save,recovered);
            };
            ArchiveResume.Recover(screen,sample);
            Require(ArchiveResume.Resolve(null,type,sample.map,true,false,true)==null,"Legacy selection leaked");
            Require(ArchiveResume.BeginLoad(screen),"Recovered save did not reload");
            ArchiveResume.EndLoad();
            save.mapName="another map";
            Require(!ArchiveResume.BeginLoad(screen),"Wrong map");
            save.mapName=sample.map;
            var previous=save.metaData[ArchiveRun.Key];
            ArchiveMod.Events=events.Where(e=>e.id!=sample.id).ToArray();
            Require(!ArchiveResume.BeginLoad(screen) && save.metaData[ArchiveRun.Key]==previous,"Missing catalog entry");
            ArchiveMod.Events=events;
            save.metaData[ArchiveRun.Key]="invalid";
            Require(!ArchiveResume.BeginLoad(screen),"Invalid marker");
            Console.WriteLine($"Verified {tested} resume cases, unmarked saves, slot isolation and manual recovery");
            ArchiveMod.VerifyLobby(events);
        }
    }
}
