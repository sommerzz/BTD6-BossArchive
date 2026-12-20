// Standalone lobby doubles for the production hooks in ArchiveChallenge.cs.
using System;
using System.Linq;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New.Coop;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

#pragma warning disable CS0649
namespace HarmonyLib {
    class HarmonyPatch:Attribute { public HarmonyPatch(Type type,string method){} }
}
namespace MelonLoader {
    static class MelonLogger { public static void Msg(string text){} public static void Warning(string text){} }
}
namespace Il2CppSystem {
    class Object { public T TryCast<T>() where T:class=>this as T; }
}
namespace Il2CppSystem.Collections.Generic {
    class List<T>:System.Collections.Generic.List<T> {}
}
namespace Il2CppAssets.Scripts.Data {
    record RoundSet(string name) { public static implicit operator bool(RoundSet r)=>r!=null; }
    class GameData {
        public static GameData Instance=new();
        public RoundSet[] mergeableRoundSets=new[]{"chimpsboss","alternateRound140","bossRounds","vortex","default1"}
            .Select(x=>new RoundSet(x)).ToArray();
    }
}
namespace Il2CppAssets.Scripts.Models.ServerEvents {
    class BossDataModel { public BossType bossType; }
    enum LeaderboardScoringType { GameTime,LeastCash,LeastTiers }
    class StartRules { public int cash=650,lives=200,maxLives,round,endRound; }
    class TowerData {
        public string tower;
        public bool isHero,restrictParagon;
        public int max,path1NumBlockedTiers,path2NumBlockedTiers,path3NumBlockedTiers;
    }
    class BloonHealthMultipliers { public float bloons,moabs,boss; }
    class BloonModifiers {
        public float speedMultiplier,moabSpeedMultiplier,bossSpeedMultiplier,regrowRateMultiplier;
        public bool allCamo,allRegen,allFortified;
        public BloonHealthMultipliers healthMultipliers;
    }
    class DailyChallengeModel {
        public string map,mode="Medium",difficulty="Medium";
        public StartRules startRules=new();
        public bool disableMK,disableSelling,disablePowers,disableInstas,disableFastTrack,disableDoubleCash,noContinues;
        public int maxTowers,maxParagons;
        public float removeableCostMultiplier,abilityCooldownReductionMultiplier;
        public BloonModifiers bloonModifiers;
        public Il2CppSystem.Collections.Generic.List<TowerData> towers;
        public Il2CppSystem.Collections.Generic.List<string> roundSets=new(){"default"};
        public bool validatedTowerSet;
        public void ValidateTowerSet()=>validatedTowerSet=true;
    }
}
namespace Il2CppAssets.Scripts.Unity.Network { class Btd6CoopGame {} }
namespace Il2CppAssets.Scripts.Unity.UI_New {
    class UI { public void LoadGame(){} }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.InGame {
    class BossGameData { public BossType bossBloon; public bool bossEliteMode,bossRankedMode; }
    class InGameData {
        public static InGameData Editable;
        public GameType gameType=GameType.BossChallenge;
        public BossGameData bossData=new();
        public string selectedMap,selectedMode,selectedDifficulty,gameEventId;
        public DailyChallengeModel dcModel;
        public void SetupBossChallenge(){}
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.Coop {
    enum CoopGameType { Standard,BossChallenge }
    class CoopLobbyData:Il2CppSystem.Object {
        public CoopGameType coopGameType=CoopGameType.BossChallenge;
        public bool quickMatch;
        public object bossChallengeMenuData;
    }
    class CoopLobbyScreen {
        public IntPtr Pointer=new(1);
        public CoopGameType currCoopGameType=CoopGameType.BossChallenge;
        public CoopLobbyData coopLobbyData;
        public BossDataModel bossDataModel;
        public bool isPublic,isOldFashionedQuickMatch;
        public static implicit operator bool(CoopLobbyScreen s)=>s!=null;
        public void Open(){} public void SetupBossChallenge(){}
        public void SetCoopGameType(CoopGameType type){}
        public void ShowChallengeRules(){} public void SetBossRankedMode(){}
    }
}
namespace BossArchive {
    static partial class ArchiveRewards {
        public static ArchiveRun Current;
        public static void Reset()=>Current=null;
        public static void Begin(ArchiveRun run,BossType boss,string id,RankBoard board)=>Current=run;
    }
    public sealed partial class ArchiveMod {
        record Setting(bool Value);
        static Setting Ranked=new(true),Rewards=new(false);
        static object Ui;
        static Event Selected;
        static bool couchCoop;
        static void EndNavigation()=>throw new Exception("Co-op entered solo navigation");
        static void Check(bool ok,string message){ if(!ok)throw new Exception(message); }

        internal static void VerifyLobby(Event[] events){
            VerifyBossSwap(events.Single(e=>e.id=="lych-2025-09-27"));
            VerifySwapScope(events);
            int count=0;
            foreach(var entry in events)
            foreach(bool hard in new[]{false,true}){
                var boss=Enum.Parse<BossType>(entry.boss,true);
                var map=hard?entry.map.ToUpperInvariant():entry.map;
                var rules=hard?entry.elite:entry.normal;
                var room=new CoopLobbyScreen{coopLobbyData=hard?null:new CoopLobbyData()};
                var data=InGameData.Editable=new InGameData{selectedMap=map};
                data.bossData.bossBloon=boss;
                data.bossData.bossEliteMode=hard;
                DailyChallengeModel Fresh()=>new(){map=map};
                void Verify(DailyChallengeModel d){
                    if(rules==null){
                        Check(!d.validatedTowerSet && d.startRules.cash==650,"Map only changed");
                        return;
                    }
                    Check(d.startRules.cash==rules.startingCash && d.startRules.lives==rules.lives &&
                        d.maxParagons==rules.maxParagons && d.maxTowers==rules.GameMaxTowers &&
                        d.validatedTowerSet && d.towers.Count==rules._towers.Length &&
                        d.bloonModifiers.bossSpeedMultiplier==rules._bloonModifiers.bossSpeedMultiplier &&
                        d.bloonModifiers.healthMultipliers.boss==rules._bloonModifiers.healthMultipliers.boss,
                        "Missing event rules for "+entry.id);
                    if(entry.id=="lych-2025-09-27"){
                        Check(d.startRules.cash==3000 && d.startRules.lives==(hard?100:200) &&
                            d.maxParagons==4 && d.towers.Single(t=>t.tower=="DartMonkey").max==0,"Wrong Lych #53");
                    }
                }
                CoopSelection.Select(entry);
                OpenLobby.Prefix(room,room.coopLobbyData);
                Check(MatchLobby(room,boss,"temporary-map")==null,"Matched early map");
                Check(MatchLobby(new CoopLobbyScreen{Pointer=new(2)},boss,map)==null,"Wrong room");
                for(int i=0;i<2;i++){
                    Lobby.Prefix(room,out var prior);
                    var d=Fresh();
                    bool elite=hard,ranked=true;
                    var scoring=LeaderboardScoringType.GameTime;
                    Setup.Prefix(boss,ref elite,ref ranked,d,ref scoring,out var state);
                    Check(state.Coop && state.Run?.Entry==entry && !ranked && elite==hard,"Lost co-op setup");
                    Verify(d);
                    data.dcModel=d;
                    Setup.Postfix(data,state);
                    Lobby.Finalizer(prior);
                    Check(settingUpLobby==null,"Leaked lobby setup scope");
                }
                // Simulate the game replacing its challenge independently before each consumer.
                data.dcModel=Fresh();
                LobbyPreview.Prefix(room);
                Verify(data.dcModel);
                ArchiveRewards.Reset();
                data.dcModel=Fresh();
                LobbyLaunch.Prefix(null);
                Check(!data.dcModel.validatedTowerSet,"Touched solo launch");
                LobbyLaunch.Prefix(new());
                Verify(data.dcModel);
                Check(ArchiveRewards.Current?.Entry==entry && ArchiveRewards.Current.Elite==hard,"Wrong run");
                if(rules!=null)Check(data.selectedDifficulty==rules.difficulty &&
                    data.selectedMode==(rules.mode=="Standard"?rules.difficulty:rules.mode),"Wrong lobby mode");
                data.dcModel=Fresh();
                room.isPublic=true;
                LobbyLaunch.Prefix(new());
                room.isPublic=false;
                data.selectedMap="unrelated-map";
                LobbyPreview.Prefix(room);
                data.selectedMap=map;
                ClearCoop();
                LobbyLaunch.Prefix(new());
                Check(!data.dcModel.validatedTowerSet,"Leaked rules after map switch, public or close");
                CoopSelection.Select(entry);
                room.coopLobbyData=new(){quickMatch=true};
                OpenLobby.Prefix(room,room.coopLobbyData);
                Check(MatchLobby(room,boss,map)==null,"Matched quick play");
                count++;
            }
            Console.WriteLine($"Verified {count} co-op cases through setup, rules preview and launch, including Lych #53");
        }

        static void VerifyBossSwap(Event entry){
            foreach(bool hard in new[]{false,true}){
                var room=new CoopLobbyScreen{coopLobbyData=hard?null:new CoopLobbyData(),
                    bossDataModel=new(){bossType=BossType.Lych}};
                var data=InGameData.Editable=new InGameData{selectedMap=entry.map};
                data.bossData.bossEliteMode=hard;
                CoopSelection.Select(entry);
                OpenLobby.Prefix(room,room.coopLobbyData);
                // SetCoopGameType substitutes Bloonarius before the challenge and
                // its boss-specific round set are generated.
                data.bossData.bossBloon=BossType.Bloonarius;
                Lobby.Prefix(room,out var prior);
                try{
                    var actual=data.bossData.bossBloon;
                    Check(actual==BossType.Lych,"Lych #53 became "+actual+" before round generation");
                    var d=data.dcModel=new DailyChallengeModel{map=entry.map};
                    d.roundSets.Add(actual.ToString().ToLowerInvariant());
                    bool elite=hard,ranked=false;
                    var scoring=LeaderboardScoringType.GameTime;
                    Setup.Prefix(actual,ref elite,ref ranked,d,ref scoring,out var state);
                    Setup.Postfix(data,state);
                }finally{Lobby.Finalizer(prior);}
                LobbyPreview.Prefix(room);
                LobbyLaunch.Prefix(new());
                Check(data.dcModel.roundSets.SequenceEqual(new[]{"default","lych"}) &&
                    data.bossData.bossBloon==BossType.Lych && data.dcModel.startRules.cash==3000 &&
                    data.dcModel.startRules.lives==(hard?100:200) && data.dcModel.maxParagons==4 &&
                    ArchiveRewards.Current?.Entry==entry && ArchiveRewards.Current.Elite==hard,
                    "Lych rules or progress lost after lobby substitution");
                ClearCoop();
            }
            Console.WriteLine("Verified Lych #53 round generation and rules after co-op substitution on both difficulties");
        }

        static void VerifySwapScope(Event[] events){
            foreach(var type in Enum.GetValues<BossType>()){
                var entry=events.First(e=>e.HasRules && Enum.Parse<BossType>(e.boss,true)==type);
                var fallback=type==BossType.Bloonarius?BossType.Lych:BossType.Bloonarius;
                var room=new CoopLobbyScreen{coopLobbyData=new(),bossDataModel=new(){bossType=type}};
                var data=InGameData.Editable=new InGameData{selectedMap=entry.map};
                void Expect(BossType expected,string stage){
                    data.bossData.bossBloon=fallback;
                    Lobby.Prefix(room,out var prior);
                    Lobby.Finalizer(prior);
                    Check(data.bossData.bossBloon==expected,"Unexpected boss during "+stage+" for "+type);
                }
                void Open(){
                    CoopSelection.Select(entry);
                    OpenLobby.Prefix(room,room.coopLobbyData);
                    ChooseGameType.Prefix(room,CoopGameType.BossChallenge);
                }
                ClearCoop();
                Expect(fallback,"ordinary game");
                Open();
                room.isPublic=true;
                Expect(fallback,"public lobby");
                room.isPublic=false;
                room.coopLobbyData.quickMatch=true;
                Open();
                Expect(fallback,"quick play");
                room.coopLobbyData.quickMatch=false;
                Open();
                room.currCoopGameType=CoopGameType.Standard;
                Expect(fallback,"other game type");
                room.currCoopGameType=CoopGameType.BossChallenge;
                room.bossDataModel.bossType=fallback;
                Expect(fallback,"different live event");
                room.bossDataModel.bossType=type;
                data.selectedMap="temporary-map";
                Expect(fallback,"wrong map");
                data.selectedMap=entry.map;
                Expect(type,"late map");
                Expect(fallback,"subsequent player choice");
                ChooseGameType.Prefix(room,CoopGameType.BossChallenge);
                Expect(type,"challenge rebuild");
                ClearCoop();
            }
            Console.WriteLine("Verified live event substitutions and private lobby isolation for every boss");
        }
    }
}
