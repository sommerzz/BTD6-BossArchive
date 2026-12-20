using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Coop;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.Menu;
using MainMenu = Il2CppAssets.Scripts.Unity.UI_New.Main.MainMenu;
using ModInfo = BossArchive.ModHelperData;

[assembly: MelonInfo(typeof(BossArchive.ArchiveMod),ModInfo.Name,ModInfo.Version,ModInfo.Author)]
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
    static bool couchCoop;
    static readonly ArchiveCoopSelection CoopSelection=new();
    static bool settingUpLobby;
    static long nextRefresh;
    static readonly ArchiveNavigation Navigation=new();
    static MelonPreferences_Entry<bool> autoUpdate;
    internal static MelonPreferences_Entry<bool> Rewards,Ranked,ProfileCopy;
    static bool menuSeen;
    static Task boardRefresh;
    internal static MelonPreferences_Entry<int> ProgressFilter;

    public override void OnInitializeMelon()
    {
        Catalog.FileName=System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"BossArchive.json");
        var settings=MelonPreferences.CreateCategory("BossArchive");
        autoUpdate=settings.CreateEntry("AutoRefresh",true);
        Rewards=settings.CreateEntry("Rewards",false);
        ProfileCopy=settings.CreateEntry("ProfileCopy",true);
        Ranked=settings.CreateEntry("HistoricalRanked",false);
        var oldFilter=settings.CreateEntry("HideCompleted",false).Value;
        var oldMode=settings.CreateEntry("CompletionMode",0).Value;
        bool hideNormal=settings.CreateEntry("HideNormal",ArchiveProgress.InitialHide(oldFilter,oldMode,false)).Value;
        bool hideElite=settings.CreateEntry("HideElite",ArchiveProgress.InitialHide(oldFilter,oldMode,true)).Value;
        ProgressFilter=settings.CreateEntry("ProgressFilter",ArchiveProgress.InitialFilter(hideNormal,hideElite));
        Events=Catalog.Load();
        try{
            RankStore.Load(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"BossArchiveRanked"));
            LoggerInstance.Msg($"Loaded {RankStore.Count} archived solo leaderboards");
            if(RankStore.Warning!=null)LoggerInstance.Warning(RankStore.Warning);
        }catch(Exception ex){LoggerInstance.Warning("Leaderboard cache: "+ex.Message);}
        LoggerInstance.Msg($"Loaded {Events.Length} past boss events");
    }
    internal static void UpdateList()
    {
        if(Refresh!=null || boardRefresh!=null)return;
        Status="Checking for new events...";
        Refresh=Task.Run(()=>Catalog.Refresh(Events));
    }
    public override void OnUpdate()
    {
        TierRewardView.Tick();
        RankedResults.Tick();
        if(boardRefresh?.IsCompleted==true){
            if(boardRefresh.IsFaulted)LoggerInstance.Warning(boardRefresh.Exception?.GetBaseException().Message);
            else if(RankStore.Warning!=null)LoggerInstance.Warning(RankStore.Warning);
            boardRefresh=null;
            if(Ui?.Visible==true && Ranked.Value)Ui.Render();
        }
        if(menuSeen && autoUpdate.Value && Environment.TickCount64>=nextRefresh)UpdateList();
        if(ProfileProgress.Pending)ArchiveRewards.CheckMainMenu();
        if(Refresh?.IsCompleted==true){
            if(Refresh.IsCompletedSuccessfully){
                Events=Refresh.Result;
                Status=Catalog.Skipped>0?"Retrying missing events":"Up to date";
                nextRefresh=Environment.TickCount64+(Catalog.Skipped>0?2:30)*60000L;
            }else{
                Status="Offline catalog";
                nextRefresh=Environment.TickCount64+120000;
                LoggerInstance.Warning("Refresh: "+Refresh.Exception?.GetBaseException().Message);
            }
            Refresh=null;
            var catalog=Events;
            boardRefresh=Task.Run(()=>RankStore.Refresh(catalog));
            if(Ui?.Visible==true){
                ArchiveRewards.SyncProgress();
                Ui.Render();
            }
        }
        if(Ui?.Opened!=true && Navigation.Pending==null)return;
        var manager=MenuManager.instance;
        if(!manager || manager.IsTransitioning || manager.IsClosingOrOpeningMenu)return;
        var top=manager.GetCurrentMenu();
        if(!top)return;
        if(manager.IsOnlyMainMenuOpen() && top.TryCast<Il2CppAssets.Scripts.Unity.UI_New.Main.MainMenu>()!=null){
            EndNavigation();
            ResetSelection();
            CoopSelection.Reset();
            return;
        }
        if(Ui?.Opened!=true)return;
        // Some returns only swap the active panel within the same boss screen.
        if(!Ui.IsCurrent(top) || !Ui.Visible)SuspendArchive();
        else if(!HasPopup())Ui.Keyboard();
    }

    static bool HasPopup()=>PopupScreen.instance && PopupScreen.instance.IsPopupActiveOrLoading();
    internal static bool MainMenuReady()
    {
        var manager=MenuManager.instance;
        return manager && !manager.IsTransitioning && !manager.IsClosingOrOpeningMenu &&
            manager.IsOnlyMainMenuOpen() && manager.GetCurrentMenu()?.TryCast<MainMenu>()!=null && !HasPopup();
    }
    // Queue a single check per visit, after login, save selection and transitions.
    [HarmonyPatch(typeof(MainMenu),nameof(MainMenu.Open))]
    static class EnterMainMenu
    {
        static void Postfix(){menuSeen=true;ProfileProgress.Queue(Environment.TickCount64);}
    }
    [HarmonyPatch(typeof(MainMenu),nameof(MainMenu.ReOpen))]
    static class ReturnToMainMenu
    {
        static void Postfix(){menuSeen=true;ProfileProgress.Queue(Environment.TickCount64);}
    }
    static void SuspendArchive()
    {
        if(Ui?.Opened!=true)return;
        Navigation.Suspend(Ui.Location);
        Ui.Hide();
    }
    static void EndNavigation()
    {
        Navigation.Clear();
        if(Ui?.Opened==true)Ui.Hide();
    }
    internal static void ResetSelection()
    {
        Selected=null;
        couchCoop=false;
    }

    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Update))]
    static class Menu
    {
        static void Postfix(BossEventScreen __instance)
        {
            var screen=__instance;
            if(!screen.bossChallengeObj || !screen.startBossEventBtnTxt || screen.inTransitionAnimation)return;
            var state=Navigation.Pending;
            if(state!=null){
                var manager=MenuManager.instance;
                if(!manager)return;
                var step=Navigation.Next(manager.GetCurrentMenu()?.Pointer==screen.Pointer,
                    manager.IsTransitioning || manager.IsClosingOrOpeningMenu || HasPopup(),
                    screen.bossChallengeObj.activeInHierarchy);
                if(step==ArchiveNavigation.Step.Wait)return;
                if(step==ArchiveNavigation.Step.OpenChallenge){
                    screen.BossChallengeClicked();
                    return;
                }
            }
            if(!screen.bossChallengeObj.activeInHierarchy)return;
            if(Ui==null || !Ui.Attached(screen)){
                Ui?.Dispose();
                Ui=new Browser(screen);
            }
            if(state!=null){
                Navigation.Clear();
                Ui.Restore(state);
            }
            Ui.Tick();
            if(autoUpdate.Value && Refresh==null && Environment.TickCount64>=nextRefresh)UpdateList();
        }
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.OverrideClose))]
    static class Back
    {
        static bool Prefix(BossEventScreen __instance,ref bool __result){
            var manager=MenuManager.instance;
            if(Ui?.Visible!=true || !Ui.Attached(__instance) || HasPopup() ||
                !manager || manager.GetCurrentMenu()?.Pointer!=__instance.Pointer)return true;
            Ui.Back();
            __result=true;
            return false;
        }
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Open))]
    static class Enter
    {
        static void Prefix(){SuspendArchive(); ResetSelection(); Ui?.Dispose(); Ui=null;}
    }
    // Observe the parent instead of enumerating Rules, Heroes, Co-op, etc.
    // Native menus can hide, close or destroy their parent on the way in.
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.ReClose))]
    static class Covered
    {
        static void Prefix(BossEventScreen __instance){if(Ui?.Attached(__instance)==true)SuspendArchive();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.OnDisable))]
    static class Disabled
    {
        static void Prefix(BossEventScreen __instance){if(Ui?.Attached(__instance)==true)SuspendArchive();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.ReOpen))]
    static class Uncovered
    {
        static void Prefix(){SuspendArchive();}
    }
    [HarmonyPatch(typeof(MenuManager),nameof(MenuManager.GoToMainMenu))]
    static class Home
    {
        static void Prefix(){EndNavigation();ResetSelection();CoopSelection.Reset();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.LoadClicked))]
    static class LoadSave
    {
        static bool Prefix(BossEventScreen __instance)
        {
            EndNavigation();
            ResetSelection();
            CoopSelection.Reset();
            try{
                if(ArchiveResume.BeginLoad(__instance))return true;
            }catch(Exception ex){
                MelonLogger.Warning("[Boss Archive] Cannot read archive save: "+ex.Message);
            }
            MelonLogger.Warning("[Boss Archive] Could not match the saved event. Load cancelled.");
            if(PopupScreen.instance)PopupScreen.instance.ShowOkPopup(
                "Boss Archive could not match this save to its event. Refresh the archive and try again. Your save is unchanged.",null);
            return false;
        }
        static void Finalizer()=>ArchiveResume.EndLoad();
    }
    [HarmonyPatch(typeof(InGame),nameof(InGame.Awake))]
    static class Started
    {
        static void Prefix(){EndNavigation();CoopSelection.Reset();}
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
        static void Prefix(){SuspendArchive(); ResetSelection(); Ui?.Dispose(); Ui=null;}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.Close))]
    static class Close
    {
        static void Prefix(){SuspendArchive(); Ui?.Dispose(); Ui=null; if(!couchCoop)ResetSelection();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.CoopChallengeClicked))]
    static class Multiplayer
    {
        static void Prefix(BossEventScreen __instance){
            var entry=ArchiveCoopSelection.Matches(Selected,__instance.challengeBossType.ToString(),__instance.selectedMapID)?Selected:null;
            PrepareCoop(entry);
        }
    }
    internal static void PrepareCoop(Event entry)
    {
        if(entry!=null && ReferenceEquals(CoopSelection.Selected,entry))return;
        CoopSelection.Select(entry);
        if(entry!=null)MelonLogger.Msg($"[Boss Archive] Selected for private co-op: {entry.id} {entry.map}.");
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.CouchCoopClicked))]
    static class Couch
    {
        static void Prefix(){couchCoop=Selected!=null;}
    }
    [HarmonyPatch(typeof(BossEventCoopScreen),nameof(BossEventCoopScreen.Open))]
    static class PrivateLobby
    {
        static ButtonState previous;
        sealed record ButtonState(UnityEngine.UI.Button Button,bool Interactable);
        static void Postfix(BossEventCoopScreen __instance){
            if(CoopSelection.Selected!=null && __instance.bossChallengeData!=null && __instance.quickGameBtn){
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
        static bool Prefix(BossEventCoopScreen __instance)=>CoopSelection.Selected==null || __instance.bossChallengeData==null;
    }
    static Event BindPrivateLobby(CoopLobbyScreen screen,CoopLobbyData data)
    {
        bool privateChallenge=data!=null && !data.quickMatch && data.coopGameType==CoopGameType.BossChallenge;
        var settings=data?.bossChallengeMenuData;
        var pending=CoopSelection.Selected;
        var entry=CoopSelection.BindLobby(screen.Pointer,privateChallenge,settings?.boss.ToString(),settings?.map);
        if(entry!=null && pending!=null)MelonLogger.Msg($"[Boss Archive] Private lobby selected {entry.id}.");
        return entry;
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.Open))]
    static class OpenLobby
    {
        static void Prefix(CoopLobbyScreen __instance,Il2CppSystem.Object __0)
        {
            BindPrivateLobby(__instance,__0?.TryCast<CoopLobbyData>());
        }
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetupBossChallenge))]
    static class Lobby
    {
        static void Prefix(out bool __state)
        {
            __state=settingUpLobby;
            settingUpLobby=true;
        }
        static void Postfix(CoopLobbyScreen __instance)
        {
            if(__instance.isPublic)return;
            var entry=BindPrivateLobby(__instance,__instance.coopLobbyData);
            var data=InGameData.Editable;
            var boss=data?.bossData;
            if(entry==null || data?.gameType!=GameType.BossChallenge || boss==null || data.dcModel==null)return;
            if(!ArchiveCoopSelection.Matches(entry,boss.bossBloon.ToString(),data.selectedMap)){
                MelonLogger.Msg($"[Boss Archive] Waiting for {entry.boss} on {entry.map}. Lobby has {boss.bossBloon} on {data.selectedMap}.");
                return;
            }
            bool elite=boss.bossEliteMode;
            var run=ArchiveResume.Resolve(entry,boss.bossBloon,entry.map,elite,false,Rewards.Value);
            if(run==null)return;
            if(run.Rules!=null){
                Apply(data.dcModel,run.Rules,true);
                data.selectedDifficulty=data.dcModel.difficulty;
                data.selectedMode=data.dcModel.mode;
            }
            boss.bossRankedMode=false;
            ArchiveRewards.Begin(run,boss.bossBloon,data.gameEventId,null);
            var start=data.dcModel.startRules;
            MelonLogger.Msg($"[Boss Archive] Applied private co-op rules for {entry.id}: map={data.selectedMap} elite={elite} cash={start.cash} lives={start.lives} paragons={data.dcModel.maxParagons}.");
        }
        static void Finalizer(bool __state)=>settingUpLobby=__state;
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetBossRankedMode))]
    static class LobbyRuleFlags
    {
        static void Prefix(CoopLobbyScreen __instance,ref bool __0,out Rules __state)
        {
            __state=null;
            var entry=CoopSelection.ForSetup(__instance.Pointer,!__instance.isPublic);
            var data=InGameData.Editable;
            var boss=data?.bossData;
            if(data?.gameType!=GameType.BossChallenge || boss==null ||
                !ArchiveCoopSelection.Matches(entry,boss.bossBloon.ToString(),data.selectedMap))return;
            __state=boss.bossEliteMode?entry.elite:entry.normal;
            if(__state!=null)__0=false;
        }

        static void Postfix(Rules __state)
        {
            if(__state==null)return;
            // BTD6 clears these restrictions when it switches the lobby out of Ranked.
            var dcm=InGameData.Editable?.dcModel;
            if(dcm==null)return;
            dcm.disablePowers=__state.disablePowers;
            dcm.disableDoubleCash=__state.disableDoubleCash;
        }
    }
    internal static bool Matches(BossType boss,string map) => Selected!=null && Selected.map==map &&
        string.Equals(Selected.boss,boss.ToString(),StringComparison.OrdinalIgnoreCase);

    // This is the local Boss Challenge path shared by solo and the lobby.
    // Only apply archive rules to the local challenge model.
    [HarmonyPatch(typeof(InGameData),nameof(InGameData.SetupBossChallenge))]
    static class Setup
    {
        static void Prefix(BossType __1,ref bool __2,ref bool __3,DailyChallengeModel __4,ref LeaderboardScoringType __5,
            out (ArchiveRun Run,bool Coop) __state)
        {
            ArchiveRewards.Reset();
            __state=default;
            if(__4==null)return;
            if(settingUpLobby)return;
            bool isCoop=couchCoop;
            Event entry=Ui!=null || couchCoop?Selected:null;
            var run=ArchiveResume.Resolve(entry,__1,__4.map,__2,Ranked.Value && !isCoop,Rewards.Value);
            if(run==null)return;
            __2=run.Elite;
            if(run.Rules!=null)Apply(__4,run.Rules);
            __3=run.RankedMode!=null;
            if(__3){
                __5=Enum.Parse<LeaderboardScoringType>(run.RankedMode);
                RankedRules(__4);
            }
            __state=(run,isCoop);
            MelonLogger.Msg($"[Boss Archive] {ArchiveResume.Action} {run.Entry.id} {__4.map} elite={__2} source={run.Entry.source} coop={isCoop} ranked={__3} cash={__4.startRules.cash} mode={__4.mode} difficulty={__4.difficulty} maxMonkeys={__4.maxTowers}");
        }
        static void Postfix(InGameData __instance,(ArchiveRun Run,bool Coop) __state)
        {
            var run=__state.Run;
            if(run==null)return;
            if(!__state.Coop)EndNavigation();
            var b=__instance.bossData;
            if(b!=null && run.Entry.map==__instance.selectedMap && run.Elite==b.bossEliteMode)
                ArchiveRewards.Begin(run,b.bossBloon,__instance.gameEventId,
                    !__state.Coop && b.bossRankedMode && run.RankedMode!=null?RankStore.Get(run.Entry,b.bossEliteMode):null);
        }
    }

    internal static void RankedRules(DailyChallengeModel d)
    {
        d.disableDoubleCash=d.disableFastTrack=d.disableInstas=d.disablePowers=true;
    }
    internal static void Apply(DailyChallengeModel d,Rules r,bool lobbyRules=false)
    {
        d.difficulty=r.difficulty;
        if(r.mode!="Standard")d.mode=r.mode;
        else if(lobbyRules || d.mode=="Medium" || d.mode=="Easy" || d.mode=="Hard")d.mode=r.difficulty;
        var start=d.startRules;
        start.cash=r.startingCash; start.lives=r.lives; start.maxLives=r.maxLives;
        start.round=r.startRound; start.endRound=r.endRound;
        d.disableMK=r.disableMK; d.disableSelling=r.disableSelling;
        d.disablePowers=r.disablePowers; d.disableInstas=r.disableInstas;
        d.disableDoubleCash=r.disableDoubleCash; d.noContinues=r.noContinues;
        d.maxTowers=r.GameMaxTowers; d.maxParagons=r.maxParagons;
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
