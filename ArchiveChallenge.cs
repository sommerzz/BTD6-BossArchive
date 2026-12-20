using System;
using System.Linq;
using HarmonyLib;
using MelonLoader;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.Coop;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace BossArchive;

public sealed partial class ArchiveMod
{
    static readonly ArchiveCoopSelection CoopSelection=new();
    [ThreadStatic] static CoopLobbyScreen settingUpLobby;
    static CoopLobbyScreen archiveLobby;
    static bool choosingChallenge;
    static void ClearCoop()
    {
        choosingChallenge=false;
        archiveLobby=null;
        CoopSelection.Reset();
    }

    // The menu payload can be missing on join. Use the actual challenge being
    // built, and only inside the private room opened from the archive.
    static Event MatchLobby(CoopLobbyScreen screen,BossType boss,string map)
    {
        if(!screen || !archiveLobby || screen.Pointer!=archiveLobby.Pointer)return null;
        var data=screen.coopLobbyData;
        bool privateChallenge=!screen.isPublic && !screen.isOldFashionedQuickMatch && data?.quickMatch!=true &&
            (screen.currCoopGameType==CoopGameType.BossChallenge || data?.coopGameType==CoopGameType.BossChallenge);
        var pending=CoopSelection.Selected;
        var entry=CoopSelection.BindLobby(screen.Pointer,privateChallenge,boss.ToString(),map);
        if(entry!=null && pending!=null)MelonLogger.Msg($"[Boss Archive] Private lobby selected {entry.id}.");
        return entry;
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.Open))]
    static class OpenLobby
    {
        internal static void Prefix(CoopLobbyScreen __instance,Il2CppSystem.Object __0)
        {
            var data=__0?.TryCast<CoopLobbyData>();
            if(CoopSelection.Selected==null || data?.quickMatch==true ||
                (data!=null && data.coopGameType!=CoopGameType.BossChallenge && data.bossChallengeMenuData==null)){
                ClearCoop();
                return;
            }
            archiveLobby=__instance;
            choosingChallenge=true;
            MelonLogger.Msg($"[Boss Archive] Waiting for {CoopSelection.Selected.id} in boss lobby.");
        }
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetCoopGameType))]
    static class ChooseGameType
    {
        internal static void Prefix(CoopLobbyScreen __instance,CoopGameType __0)
        {
            if(archiveLobby && __instance.Pointer==archiveLobby.Pointer)
                choosingChallenge=__0==CoopGameType.BossChallenge;
        }
    }

    // SetCoopGameType replaces a boss matching the live event with Bloonarius
    // (or Lych for a live Bloonarius). Undo that specific substitution before
    // GenerateBossChallengeDCM reads bossBloon to choose the round set.
    static void RestoreArchiveBoss(CoopLobbyScreen screen)
    {
        if(!choosingChallenge || !archiveLobby || screen.Pointer!=archiveLobby.Pointer ||
           screen.currCoopGameType!=CoopGameType.BossChallenge)return;
        var data=InGameData.Editable;
        var boss=data?.bossData;
        if(boss==null || string.IsNullOrEmpty(data.selectedMap))return;
        var live=screen.bossDataModel;
        if(live==null)return;
        var replacement=live.bossType==BossType.Bloonarius?BossType.Lych:BossType.Bloonarius;
        if(boss.bossBloon!=replacement)return;
        var entry=MatchLobby(screen,live.bossType,data.selectedMap);
        if(entry==null)return;
        choosingChallenge=false;
        boss.bossBloon=live.bossType;
        MelonLogger.Msg($"[Boss Archive] Restored {entry.id} on {data.selectedMap} after co-op selected {replacement}.");
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetupBossChallenge))]
    static class Lobby
    {
        internal static void Prefix(CoopLobbyScreen __instance,out CoopLobbyScreen __state)
        {
            __state=settingUpLobby;
            settingUpLobby=__instance;
            RestoreArchiveBoss(__instance);
        }
        internal static void Finalizer(CoopLobbyScreen __state)=>settingUpLobby=__state;
    }

    // BTD6 can replace the challenge after setup. Cover the two consumers of
    // the editable model: the rules dialog and the handoff to the game.
    static void ApplyLobbyRules(CoopLobbyScreen screen,bool launch)
    {
        if(!screen || !archiveLobby || screen.Pointer!=archiveLobby.Pointer)return;
        var data=InGameData.Editable;
        var boss=data?.bossData;
        if(data?.gameType!=GameType.BossChallenge || boss==null || data.dcModel==null)return;
        string stage=launch?"launch":"preview";
        var entry=MatchLobby(screen,boss.bossBloon,data.selectedMap);
        if(entry==null){
            MelonLogger.Warning($"[Boss Archive] Skipped {stage}: {boss.bossBloon} on {data.selectedMap}, type={screen.currCoopGameType} public={screen.isPublic} quick={screen.coopLobbyData?.quickMatch}.");
            return;
        }
        var run=ArchiveResume.Resolve(entry,boss.bossBloon,data.selectedMap,boss.bossEliteMode,false,Rewards.Value);
        if(run==null)return;
        var dcm=data.dcModel;
        if(run.Rules!=null){
            Apply(dcm,run.Rules,true);
            data.selectedDifficulty=dcm.difficulty;
            data.selectedMode=dcm.mode;
        }
        boss.bossRankedMode=false;
        if(launch)ArchiveRewards.Begin(run,boss.bossBloon,data.gameEventId,null);
        MelonLogger.Msg($"[Boss Archive] Co-op {stage} {entry.id} elite={run.Elite} cash={dcm.startRules.cash} lives={dcm.startRules.lives} paragons={dcm.maxParagons}.");
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.ShowChallengeRules))]
    static class LobbyPreview
    {
        internal static void Prefix(CoopLobbyScreen __instance)=>ApplyLobbyRules(__instance,false);
    }
    [HarmonyPatch(typeof(UI),nameof(UI.LoadGame))]
    static class LobbyLaunch
    {
        internal static void Prefix(Il2CppAssets.Scripts.Unity.Network.Btd6CoopGame __0)
        {
            if(__0!=null)ApplyLobbyRules(archiveLobby,true);
        }
    }
    [HarmonyPatch(typeof(CoopLobbyScreen),nameof(CoopLobbyScreen.SetBossRankedMode))]
    static class LobbyRuleFlags
    {
        internal static void Prefix(CoopLobbyScreen __instance,ref bool __0,out Rules __state)
        {
            __state=null;
            var data=InGameData.Editable;
            var boss=data?.bossData;
            if(data?.gameType!=GameType.BossChallenge || boss==null)return;
            __state=MatchLobby(__instance,boss.bossBloon,data.selectedMap)?.RulesFor(boss.bossEliteMode);
            if(__state!=null)__0=false;
        }

        internal static void Postfix(Rules __state)
        {
            if(__state==null)return;
            // BTD6 clears these restrictions when it switches the lobby out of Ranked.
            var dcm=InGameData.Editable?.dcModel;
            if(dcm==null)return;
            dcm.disablePowers=__state.disablePowers;
            dcm.disableDoubleCash=__state.disableDoubleCash;
        }
    }
    internal static bool Matches(BossType boss,string map)=>Event.Matches(Selected,boss.ToString(),map);

    // This is the local Boss Challenge path shared by solo and the lobby.
    // Only apply archive rules to the local challenge model.
    [HarmonyPatch(typeof(InGameData),nameof(InGameData.SetupBossChallenge))]
    static class Setup
    {
        internal static void Prefix(BossType __1,ref bool __2,ref bool __3,DailyChallengeModel __4,ref LeaderboardScoringType __5,
            out (ArchiveRun Run,bool Coop) __state)
        {
            ArchiveRewards.Reset();
            __state=default;
            if(__4==null)return;
            bool lobby=settingUpLobby!=null;
            bool isCoop=couchCoop || lobby;
            Event entry=lobby?MatchLobby(settingUpLobby,__1,__4.map):
                Ui!=null || couchCoop?Selected:null;
            var run=ArchiveResume.Resolve(entry,__1,__4.map,__2,Ranked.Value && !isCoop,Rewards.Value);
            if(run==null)return;
            if(lobby)choosingChallenge=false;
            __2=run.Elite;
            if(run.Rules!=null)Apply(__4,run.Rules,lobby);
            __3=run.RankedMode!=null;
            if(__3){
                __5=Enum.Parse<LeaderboardScoringType>(run.RankedMode);
                RankedRules(__4);
            }
            __state=(run,isCoop);
            MelonLogger.Msg($"[Boss Archive] {ArchiveResume.Action} {run.Entry.id} {__4.map} elite={__2} source={run.Entry.source} coop={isCoop} ranked={__3} cash={__4.startRules.cash} mode={__4.mode} difficulty={__4.difficulty} maxMonkeys={__4.maxTowers}");
        }
        internal static void Postfix(InGameData __instance,(ArchiveRun Run,bool Coop) __state)
        {
            var run=__state.Run;
            if(run==null)return;
            if(!__state.Coop)EndNavigation();
            var b=__instance.bossData;
            if(b!=null && Event.Matches(run.Entry,b.bossBloon.ToString(),__instance.selectedMap) && run.Elite==b.bossEliteMode)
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
