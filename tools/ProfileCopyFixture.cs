// Standalone test doubles. These are outside the mod's source directory and
// are only compiled by the separate profile isolation test.
using System;
using System.Collections.Generic;
using System.IO;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity;

namespace MelonLoader {
    static class MelonLogger {
        public static void Msg(string message){}
        public static void Warning(string message){}
    }
}
namespace Il2CppAssets.Scripts.Models {
    enum GameType { Standard, BossChallenge }
}
namespace Il2CppAssets.Scripts.Models.Profile {
    sealed class BossModeData { public bool hasCompleted; }
    sealed class BossEventData {
        public string eventId;
        public BossModeData normal,elite;
    }
    sealed class MapSaveDataModel {
        public GameType gameType=GameType.Standard;
        public string mapName="AlpineRun";
        public int round=63;
        public Dictionary<string,string> metaData=new();
    }
    sealed class ProfileModel {
        public IntPtr Pointer=new IntPtr(100);
        public string ownerID="fixture";
        public List<BossEventData> bossesEventData=new();
        public Dictionary<string,MapSaveDataModel> savedMaps=new();
    }
}
namespace Il2CppAssets.Scripts.Unity {
    static class Game { public static Player Player=new(); }
    sealed class Player {
        public string ID="fixture";
        public ProfileModel Data=new();
        public int calls;
        public bool fail;
        public void Save(){
            if(fail)throw new IOException("Simulated failure");
            calls++;
        }
    }
}
namespace BossArchive {
    sealed class Event {
        public string id="msi6n2qi",boss="dreadbloon",source="Open Data",tag="";
        public int n=37;
    }
    sealed class Setting { public bool Value=true; }
    static class ArchiveMod {
        public static readonly Setting ProfileCopy=new();
        public static readonly Event[] Events={new Event()};
        public static bool ready;
        public static bool MainMenuReady()=>ready;
    }
    public static class ProfileCopyFixture {
        static void CheckHistory(){
            var player=Game.Player;
            var old=new Event{id="lych-2022-09-24",boss="lych",n=23,source="Map only"};
            var events=new[]{
                new Event(),old,
                new Event{id="partial",boss="phayze",n=2},
                new Event{id="ambiguous-a",boss="lych",n=5,source="Wiki"},
                new Event{id="ambiguous-b",boss="lych",n=5,source="Wiki"},
                new Event{id="special",boss="lych",n=6,source="Wiki",tag="special"},
                new Event{id="Lych4_mx9p70l0",boss="lych",n=4},
                new Event{id="first",boss="vortex",n=1,source="Wiki"},
                new Event{id="unrelated",boss="vortex",n=11,source="Wiki"}
            };
            var complete=new BossModeData{hasCompleted=true};
            var history=player.Data.bossesEventData;
            history.AddRange(new BossEventData[]{
                new(){eventId="msi6n2qi",elite=complete},
                new(){eventId="partial",normal=new BossModeData()},
                new(){eventId="Lych23_a12bc345",normal=complete},
                new(){eventId="Lych5",normal=complete},
                new(){eventId="Lych6",normal=complete},
                new(){eventId="Lych4_other123",normal=complete},
                new(){eventId="Vortex11",elite=complete},
                new(){eventId="Vortex1_invalid",normal=complete},
                new(){eventId="unknown",elite=complete},null
            });
            var wins=new Dictionary<string,(bool Normal,bool Elite)>{{"msi6n2qi",(true,false)}};
            OfficialWins.Include(wins,"another-player",events);
            if(wins.Count!=1 || wins["msi6n2qi"].Elite)throw new Exception("Cross-profile result");
            OfficialWins.Include(wins,player.ID,events);
            if(wins.Count!=3 || wins["msi6n2qi"]!=(true,true) || wins[old.id]!=(true,false) ||
               wins["unrelated"]!=(false,true) || player.calls!=0 || history.Count!=10)
                throw new Exception("Incorrect official results");
            history.Clear();
        }
        public static void Run(){
            CheckHistory();
            const string key="sommerzz.BossArchive.progress.v1";
            var dir=Path.Combine(Path.GetTempPath(),"ArchiveTest-"+Guid.NewGuid().ToString("N"));
            var player=Game.Player;
            var slots=player.Data.savedMaps;
            var standard=new MapSaveDataModel();
            var fields=standard.metaData;
            fields.Add("another.mod","unchanged");
            var excluded=new MapSaveDataModel{gameType=GameType.BossChallenge};
            void Check(bool ok){
                if(!ok || fields["another.mod"]!="unchanged" || standard.metaData!=fields ||
                   standard.round!=63 || standard.mapName!="AlpineRun" || excluded.metaData.Count!=0)
                    throw new Exception("Unexpected change during profile copy");
            }
            void Sync()=>ProfileProgress.Sync(dir,player.ID);
            try{
                ArchiveProgress.Record(dir,player.ID,ArchiveMod.Events[0].id,false,5);
                Sync();
                Check(slots.Count==0 && player.calls==0);
                slots.Add("boss",excluded);
                slots.Add("standard",standard);
                slots.Add("empty",new MapSaveDataModel{metaData=null});
                ArchiveMod.ProfileCopy.Value=false;
                ProfileProgress.Queue(0);
                Check(!ProfileProgress.Pending);
                Sync();
                Check(fields.Count==1 && player.calls==0);
                ArchiveMod.ProfileCopy.Value=true;
                player.Data.ownerID="other";
                Sync();
                Check(fields.Count==1 && player.calls==0);
                player.Data.ownerID=player.ID;
                fields.Add(key,"unrecognized");
                Sync();
                Check(fields[key]=="unrecognized" && player.calls==0);
                fields.Remove(key);
                player.fail=true;
                Sync();
                Check(fields.Count==1);
                player.fail=false;
                ProfileProgress.Queue(0);
                ProfileProgress.CheckMainMenu(dir,1000);
                Check(ProfileProgress.Pending && fields.Count==1 && player.calls==0);
                ArchiveMod.ready=true;
                player.Data.ownerID="other";
                ProfileProgress.CheckMainMenu(dir,1500);
                Check(ProfileProgress.Pending && fields.Count==1 && player.calls==0);
                player.Data.ownerID=player.ID;
                ProfileProgress.CheckMainMenu(dir,1999);
                Check(ProfileProgress.Pending && player.calls==0);
                ProfileProgress.CheckMainMenu(dir,2000);
                Check(!ProfileProgress.Pending && fields.Count==2 && player.calls==1);
                ProfileProgress.Queue(3000);
                ProfileProgress.CheckMainMenu(dir,4000);
                Check(!ProfileProgress.Pending && player.calls==1);
                string previous=fields[key];
                ArchiveProgress.Record(dir,player.ID,ArchiveMod.Events[0].id,true,5);
                player.fail=true;
                Sync();
                Check(fields[key]==previous);
                player.fail=false;
                Sync();
                Check(fields[key]!=previous && player.calls==2 && slots.Count==3 &&
                      slots["standard"]==standard && slots["empty"].metaData==null);
                string merged=fields[key];
                slots.Remove("standard");
                Sync();
                Check(slots.Count==2 && player.calls==2 && ProfileProgress.Status=="Local · Save a map first");
                var replacement=new MapSaveDataModel{mapName="Logs",round=18};
                slots.Add("replacement",replacement);
                ProfileProgress.Queue(5000);
                ProfileProgress.CheckMainMenu(dir,6000);
                Check(slots.Count==3 && player.calls==3 && replacement.round==18 &&
                      replacement.metaData[key]==merged && fields[key]==merged);
                // A second installation receives the map but has no local win files.
                var remoteDir=Path.Combine(dir,"second");
                try{
                    ProfileProgress.Queue(7000);
                    ProfileProgress.CheckMainMenu(remoteDir,8000);
                    Check(player.calls==3 && !ProfileProgress.Pending);
                    foreach(bool elite in new[]{false,true})
                        Check(ArchiveProgress.Cleared(remoteDir,player.ID,ArchiveMod.Events[0].id,elite));
                }finally{
                    foreach(bool elite in new[]{false,true}){
                        string id=ClaimLedger.Key(player.ID,ArchiveMod.Events[0].id,elite,5);
                        if(Directory.Exists(remoteDir))File.Delete(Path.Combine(remoteDir,id+".clear"));
                    }
                    if(Directory.Exists(remoteDir))Directory.Delete(remoteDir);
                }
            }finally{
                foreach(bool elite in new[]{false,true}){
                    string id=ClaimLedger.Key(player.ID,ArchiveMod.Events[0].id,elite,5);
                    File.Delete(Path.Combine(dir,id+".clear"));
                }
                if(Directory.Exists(dir))Directory.Delete(dir);
            }
        }
    }
}
