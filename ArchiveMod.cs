using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Coop;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppAssets.Scripts.Unity.UI_New;

[assembly: MelonInfo(typeof(BossArchive.ArchiveMod),"Boss Archive","1.1.0","Local Mods")]
[assembly: MelonGame("Ninja Kiwi","BloonsTD6")]
[assembly: MelonAdditionalDependencies("BloonsTD6 Mod Helper")]

namespace BossArchive;

public sealed class ArchiveMod : MelonMod
{
    internal static Event Selected;
    internal static Event[] Events;
    internal static Browser Ui;
    internal static Task<Event[]> Refresh;
    internal static string Status="Offline catalog";
    static bool attempted,coop;
    static IntPtr lobby;
    static MelonPreferences_Entry<bool> autoUpdate;
    internal static MelonPreferences_Entry<bool> Rewards,ShowScoring;

    public override void OnInitializeMelon()
    {
        Catalog.FileName=System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"BossArchive.json");
        var settings=MelonPreferences.CreateCategory("BossArchive");
        autoUpdate=settings.CreateEntry("AutoRefresh",true);
        Rewards=settings.CreateEntry("Rewards",false);
        ShowScoring=settings.CreateEntry("ShowScoring",false);
        Events=Catalog.Load();
        LoggerInstance.Msg($"Loaded {Events.Length} past boss events");
    }
    internal static void UpdateList()
    {
        if(Refresh!=null)return;
        attempted=true;
        Status="Checking for new events...";
        Refresh=Task.Run(()=>Catalog.Refresh(Events));
    }
    public override void OnUpdate()
    {
        if(Refresh?.IsCompleted==true){
            if(Refresh.IsCompletedSuccessfully){
                Events=Refresh.Result;
                Status="Up to date";
            }else{
                Status="Offline catalog";
                LoggerInstance.Warning("Refresh: "+Refresh.Exception?.GetBaseException().Message);
            }
            Refresh=null;
            if(Ui?.Visible==true) Ui.Render();
        }
        if(Ui?.Visible==true)Ui.Keyboard();
    }
    internal static void ResetSelection()
    {
        Selected=null;
        coop=false;
        lobby=IntPtr.Zero;
    }

    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Update))]
    static class Menu
    {
        static void Postfix(BossEventScreen __instance)
        {
            var screen=__instance;
            if(!screen.bossChallengeObj || !screen.bossChallengeObj.activeInHierarchy ||
                !screen.startBossEventBtnTxt || screen.inTransitionAnimation) return;
            if(Ui==null || !Ui.Attached(screen)){
                Ui?.Dispose();
                Ui=new Browser(screen);
            }
            Ui.Tick();
            if(!attempted && autoUpdate.Value)UpdateList();
        }
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.OverrideClose))]
    static class Back
    {
        static bool Prefix(ref bool __result){
            if(Ui?.Visible!=true)return true;
            Ui.Back();
            __result=true;
            return false;
        }
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Open))]
    static class Enter
    {
        static void Prefix(){ResetSelection(); Ui?.Dispose(); Ui=null;}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.ReOpen))]
    static class ReturnFromRules
    {
        static void Postfix(BossEventScreen __instance){
            if(Ui?.ViewingRules==true && Ui.Attached(__instance))Ui.Returned();
        }
    }
    [HarmonyPatch(typeof(ChallengeRulesScreen),nameof(ChallengeRulesScreen.OnClose))]
    static class ReturnFromRulesPopup
    {
        static void Postfix(){
            if(Ui?.ViewingRules==true)Ui.Returned();
        }
    }
    [HarmonyPatch(typeof(LeaderboardPlayerPanel),nameof(LeaderboardPlayerPanel.Initialise))]
    static class LeaderboardFrames
    {
        static void Postfix(LeaderboardPlayerPanel __instance)=>Browser.RememberFrames(__instance);
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.StartChallengeClicked))]
    static class Review
    {
        static bool Prefix(BossEventScreen __instance)=>
            Ui==null || !Ui.Attached(__instance) || !Ui.ReviewBeforePlay();
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.BossEventClicked))]
    static class Leave
    {
        static void Prefix(){ResetSelection(); Ui?.Dispose(); Ui=null;}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.LoadClicked))]
    static class LoadSave
    {
        static void Prefix(){ResetSelection();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Close))]
    static class Close
    {
        static void Prefix(){Ui?.Dispose(); Ui=null; if(!coop)ResetSelection();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.CoopChallengeClicked))]
    static class Multiplayer
    {
        static void Prefix(BossEventScreen __instance){
            coop=Selected!=null && Matches(__instance.challengeBossType,__instance.selectedMapID);
        }
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.CouchCoopClicked))]
    static class Couch
    {
        static void Prefix(){coop=Selected!=null;}
    }
    [HarmonyPatch(typeof(BossEventCoopScreen),nameof(BossEventCoopScreen.Open))]
    static class PrivateLobby
    {
        static ButtonState previous;
        sealed record ButtonState(UnityEngine.UI.Button Button,bool Interactable);
        static void Postfix(BossEventCoopScreen __instance){
            if(coop && Selected!=null && __instance.bossChallengeData!=null && __instance.quickGameBtn){
                previous=new(__instance.quickGameBtn,__instance.quickGameBtn.interactable);
                __instance.quickGameBtn.interactable=false;
            }
        }
        internal static void Restore(){
            if(previous!=null && previous.Button)previous.Button.interactable=previous.Interactable;
            previous=null;
        }
    }
    [HarmonyPatch(typeof(BossEventCoopScreen),nameof(BossEventCoopScreen.Close))]
    static class CloseCoop
    {
        static void Prefix()=>PrivateLobby.Restore();
    }
    [HarmonyPatch(typeof(BossEventCoopScreen),nameof(BossEventCoopScreen.QuickGameClicked))]
    static class QuickPlay
    {
        static bool Prefix(BossEventCoopScreen __instance)=>!coop || Selected==null || __instance.bossChallengeData==null;
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetupBossChallenge))]
    static class Lobby
    {
        static void Prefix(CoopLobbyScreen __instance)
        {
            if(!coop||Selected==null)return;
            if(lobby!=IntPtr.Zero && lobby!=__instance.Pointer){ResetSelection();return;}
            lobby=__instance.Pointer;
            var settings=__instance.bossChallengeMenuData;
            if(settings!=null && !Matches(settings.boss,settings.map))ResetSelection();
        }
    }
    internal static bool Matches(BossType boss,string map) => Selected!=null && Selected.map==map &&
        string.Equals(Selected.boss,boss.ToString(),StringComparison.OrdinalIgnoreCase);

    // This is the local Boss Challenge path shared by solo and the lobby.
    // Never patch SetupBoss, server events, matchmaking data or leaderboard requests.
    [HarmonyPatch(typeof(InGameData),nameof(InGameData.SetupBossChallenge))]
    static class Setup
    {
        static void Prefix(BossType __1,bool __2,ref bool __3,DailyChallengeModel __4,ref LeaderboardScoringType __5,out Event __state)
        {
            ArchiveRewards.Reset();
            __state=null;
            if(__4==null || !Matches(__1,__4.map) || (Ui==null && !coop))return;
            var e=Selected;
            var rules=__2?e.elite:e.normal;
            if(rules!=null)Apply(__4,rules);
            if(!ShowScoring.Value)__3=false;
            else if(Enum.TryParse<LeaderboardScoringType>(__2?e.es:e.ns,out var score))__5=score;
            __state=e;
            MelonLogger.Msg($"[Boss Archive] {e.id} {__4.map} elite={__2} source={e.source} cash={__4.startRules.cash}");
        }
        static void Postfix(InGameData __instance,Event __state)
        {
            var b=__instance.bossData;
            if(__state!=null && b!=null && __state.map==__instance.selectedMap)
                ArchiveRewards.Begin(__state,b.bossBloon,b.bossEliteMode,__instance.gameEventId);
        }
    }

    internal static void Apply(DailyChallengeModel d,Rules r)
    {
        d.difficulty=r.difficulty;
        if(r.mode!="Standard")d.mode=r.mode;
        else if(d.mode=="Medium" || d.mode=="Easy" || d.mode=="Hard")d.mode=r.difficulty;
        var start=d.startRules;
        start.cash=r.startingCash; start.lives=r.lives; start.maxLives=r.maxLives;
        start.round=r.startRound; start.endRound=r.endRound;
        d.disableMK=r.disableMK; d.disableSelling=r.disableSelling;
        d.disablePowers=r.disablePowers; d.disableInstas=r.disableInstas;
        d.disableDoubleCash=r.disableDoubleCash; d.noContinues=r.noContinues;
        d.maxTowers=r.maxTowers; d.maxParagons=r.maxParagons;
        d.removeableCostMultiplier=r.removeableCostMultiplier;
        d.abilityCooldownReductionMultiplier=r.abilityCooldownReductionMultiplier;
        var b=r._bloonModifiers;
        d.bloonModifiers=new BloonModifiers {
            speedMultiplier=b.speedMultiplier, moabSpeedMultiplier=b.moabSpeedMultiplier,
            bossSpeedMultiplier=b.bossSpeedMultiplier, regrowRateMultiplier=b.regrowRateMultiplier,
            allCamo=b.allCamo, allRegen=b.allRegen, allFortified=b.allFortified,
            healthMultipliers=new BloonHealthMultipliers {bloons=b.healthMultipliers.bloons,
                moabs=b.healthMultipliers.moabs,boss=b.healthMultipliers.boss}
        };
        ApplySpecialRounds(d,r);
        var list=new Il2CppSystem.Collections.Generic.List<TowerData>();
        foreach(var t in r._towers)
            list.Add(new TowerData{tower=t.tower,isHero=t.isHero,max=t.max,restrictParagon=t.restrictParagon,
                path1NumBlockedTiers=t.path1NumBlockedTiers,path2NumBlockedTiers=t.path2NumBlockedTiers,
                path3NumBlockedTiers=t.path3NumBlockedTiers});
        d.towers=list;
        d.validatedTowerSet=false;
        d.ValidateTowerSet();
    }

    static void ApplySpecialRounds(DailyChallengeModel d,Rules r)
    {
        // Keep the base rounds and replace only the boss overlays. Old event
        // identifiers may no longer exist, so resolve the entire set first.
        var sets=r.roundSets?.Where(x=>x!="default").ToArray();
        if(sets==null || !sets.Any(x=>x is "chimpsboss" or "chimpsbloonarius"
            or "alternateRound140" or "bossRounds" or "default1"))return;
        var installed=GameData.Instance.mergeableRoundSets;
        var rounds=new Il2CppSystem.Collections.Generic.List<string>();
        if(d.roundSets?.Contains("default")==true)rounds.Add("default");
        foreach(var id in sets){
            var match=installed?.FirstOrDefault(s=>s && string.Equals(s.name,id,StringComparison.OrdinalIgnoreCase));
            if(!match && id=="chimpsbloonarius")
                match=installed?.FirstOrDefault(s=>s && s.name=="chimpsboss");
            if(!match){
                MelonLogger.Warning($"[Boss Archive] Round set {id} unavailable, keeping Boss Challenge rounds.");
                return;
            }
            rounds.Add(match.name);
        }
        d.roundSets=rounds;
    }
}
