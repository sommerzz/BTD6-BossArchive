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
    static class ArchiveMod { public static Event[] Events; }
    static class ArchiveRewards { public static bool CollectionActive=true; }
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
            VerifyPrivateLobby(events);
        }

        static void VerifyPrivateLobby(Event[] events)
        {
            var selection=new ArchiveCoopSelection();
            var screen=new IntPtr(1);
            foreach(var entry in events.Where(e=>e.source=="Wiki" || e.source=="Open Data")){
                var boss=Enum.Parse<BossType>(entry.boss,true);
                foreach(bool elite in new[]{false,true}){
                    selection.Select(entry);
                    // The guest can get the challenge details after Open.
                    Require(selection.BindLobby(screen,true,null,null)==null && selection.Selected==entry,
                        "Incomplete lobby consumed the archive selection");
                    string map=elite?entry.map.ToUpperInvariant():entry.map;
                    Require(selection.BindLobby(screen,true,boss.ToString(),map)==entry,
                        "Private lobby lost the selected event");
                    Require(selection.Selected==null,"Browser selection escaped into lobby");
                    Require(selection.ForSetup(screen,false)==null &&
                        selection.ForSetup(new IntPtr(2),true)==null,"Rules leaked into another lobby");
                    Require(ArchiveResume.Resolve(selection.ForSetup(screen,true),boss,"temporary-map",elite,false,true)==null,
                        "Rules applied during incomplete lobby setup");
                    for(int i=0;i<2;i++){
                        var run=ArchiveResume.Resolve(selection.ForSetup(screen,true),boss,entry.map,elite,false,true);
                        Require(run?.Entry==entry && run.Rules==(elite?entry.elite:entry.normal) && run.RankedMode==null,
                            "Lost archive rules on lobby rebuild");
                    }
                    selection.Reset();
                    Require(selection.ForSetup(screen,true)==null,"Closed lobby kept rules");
                }
                selection.Select(entry);
                selection.BindLobby(screen,false,boss.ToString(),entry.map);
                Require(selection.ForSetup(screen,true)==null,"Quick match used private event rules");
                selection.Select(entry);
                selection.BindLobby(screen,true,boss.ToString(),"unrelated-map");
                Require(selection.ForSetup(screen,true)==null,"Attached to an unrelated lobby");
            }
            var lych=events.Single(e=>e.boss.Equals("lych",StringComparison.OrdinalIgnoreCase) && e.n==53);
            selection.Select(lych);
            var lychLobby=selection.BindLobby(screen,true,"Lych","#ouch");
            var lychRun=ArchiveResume.Resolve(lychLobby,BossType.Lych,"#ouch",false,false,false);
            Require(lychRun?.Rules.startingCash==3000 && lychRun.Rules.lives==200 && lychRun.Rules.maxParagons==4,
                "Mounted the wrong Lych #53 rules");
            Console.WriteLine("Verified private co-op rule selection for recreated and Open Data events");
        }
    }
}
