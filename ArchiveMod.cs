using System;
using System.Threading.Tasks;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.Menu;
using MainMenu = Il2CppAssets.Scripts.Unity.UI_New.Main.MainMenu;
using ModInfo = BossArchive.ModHelperData;

[assembly: MelonInfo(typeof(BossArchive.ArchiveMod),ModInfo.Name,ModInfo.Version,ModInfo.Author)]
[assembly: MelonGame("Ninja Kiwi","BloonsTD6")]
[assembly: MelonAdditionalDependencies("BloonsTD6 Mod Helper")]

namespace BossArchive;

public sealed partial class ArchiveMod : MelonMod
{
    internal static Event Selected;
    internal static Event[] Events;
    internal static Browser Ui;
    internal static Task<Event[]> Refresh;
    internal static string Status="Offline catalog";
    static bool couchCoop;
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
            ClearCoop();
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
                ClearCoop();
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
        static void Prefix(){EndNavigation();ResetSelection();ClearCoop();}
    }
    [HarmonyPatch(typeof(BossEventScreen),nameof(BossEventScreen.LoadClicked))]
    static class LoadSave
    {
        static bool Prefix(BossEventScreen __instance)
        {
            EndNavigation();
            ResetSelection();
            ClearCoop();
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
        static void Prefix(){EndNavigation();ClearCoop();}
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
            var entry=Event.Matches(Selected,__instance.challengeBossType.ToString(),__instance.selectedMapID)?Selected:null;
            PrepareCoop(entry);
        }
    }
    internal static void PrepareCoop(Event entry)
    {
        if(entry!=null && ReferenceEquals(CoopSelection.Selected,entry))return;
        archiveLobby=null;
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
}
