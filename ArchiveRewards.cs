using System;
using System.IO;
using HarmonyLib;
using MelonLoader;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Models.Store;
using Il2CppAssets.Scripts.Models.Store.Loot;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.CollectionEvent;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace BossArchive;

internal static class ArchiveRewards
{
    static string DirectoryPath=>Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"BossArchiveClaims");
    static string Profile=>Game.Player?.ID;
    public static void SyncProgress()=>ProfileProgress.Sync(DirectoryPath,Profile);
    public static void CheckMainMenu()=>ProfileProgress.CheckMainMenu(DirectoryPath,Environment.TickCount64);
    public static bool CollectionActive {
        get{
            try{return CollectionEventDataHelper.instance?.IsEventActive()==true;}
            catch(Exception){return false;}
        }
    }
    sealed record Attempt(string User,ArchiveRun Run,BossType Boss,string GameEvent,RankBoard Board)
    {
        public Event Event=>Run.Entry;
        public bool Elite=>Run.Elite;
        public bool Rewards=>Run.Rewards;
        public bool Collection=>Run.Collection;
        public bool Scored;
        public readonly TierNotices Notices=new();
    }
    static Attempt current;
    public static void Reset(){
        current=null;
        RankedResults.Reset();
        TierRewardView.Reset();
    }
    public static int Status(Event e,bool elite,int tier)
    {
        var profile=Profile;
        return string.IsNullOrWhiteSpace(profile)?0:ClaimLedger.Status(DirectoryPath,ClaimLedger.Key(profile,e.id,elite,tier));
    }
    public static System.Collections.Generic.Dictionary<string,(bool Normal,bool Elite)> Completions()
    {
        string user=Profile;
        var wins=ArchiveProgress.Snapshot(DirectoryPath,user,ArchiveMod.Events);
        OfficialWins.Include(wins,user,ArchiveMod.Events);
        return wins;
    }
    public static void Begin(ArchiveRun run,BossType boss,string gameEvent,RankBoard board)
    {
        try{
            var user=Profile;
            if(string.IsNullOrWhiteSpace(user)){
                MelonLogger.Warning("[Boss Archive] No player ID. Progress and rewards disabled for this game.");
                return;
            }
            current=new(user,run,boss,gameEvent,board);
        }catch(Exception ex){MelonLogger.Warning("[Boss Archive] Progress and rewards unavailable: "+ex.Message);}
    }
    static LootSet Build(RewardPlan plan,BossType boss,bool elite)
    {
        var loot=new LootSet();
        loot.Add(new MonkeyMoneyLoot(plan.Money));
        if(plan.Trophies>0)loot.AddTrophies(plan.Trophies);
        if(plan.Power!=null){
            string id=null;
            foreach(var power in Game.instance.model.powers){
                if(string.Equals(power.PowerId,plan.Power,StringComparison.OrdinalIgnoreCase)){
                    id=power.PowerId;
                    break;
                }
            }
            if(id==null)throw new InvalidOperationException("Missing power "+plan.Power);
            loot.AddPower(id,1);
        }
        if(plan.Insta>0)loot.AddRandomInstaMonkey(null,plan.Insta,1,TowerSet.None);
        if(plan.Badge)loot.AddBossBadges(boss,elite,1,GameData.Instance.bosses.GetBossData(boss).LocsKey);
        if(plan.Collection>0)loot.AddCollectionEventItem(plan.Collection);
        return loot.Convert(null);
    }

    static bool Matches(InGame game,Attempt run)
    {
        var data=InGameData.CurrentGame;
        return run!=null && game.GameType==GameType.BossChallenge && run.User==Profile &&
            data?.bossData!=null && data.gameType==GameType.BossChallenge &&
            data.gameEventId==run.GameEvent && data.selectedMap==run.Event.map &&
            data.bossData.bossBloon==run.Boss && data.bossData.bossEliteMode==run.Elite;
    }
    const string Claimed="Placement prize already claimed", Interrupted="Placement claim interrupted · Check your profile";
    public static string PrizeStatus(RankBoard board)
    {
        var user=Profile;
        if(string.IsNullOrWhiteSpace(user))return "No player profile";
        var key=ClaimLedger.PlacementKey(user,board.Id,board.Elite);
        return ClaimLedger.Status(DirectoryPath,key) switch{
            1=>Claimed,-1=>Interrupted,
            _=>ArchiveMod.Rewards.Value?"One prize on your first qualifying win":"Rewards off"
        };
    }
    // Only a fresh tier 5 score can reach this path, including a delayed score on victory.
    public static string AwardPlacement(InGame game,RankBoard board,RankedScore score,string user)
    {
        bool reserved=false;
        try{
            var run=current;
            var data=InGameData.CurrentGame;
            if(!Matches(game,run) || game.IsCoop || run.User!=user || !ReferenceEquals(run.Board,board) ||
               run.Event.id!=board.Id || run.Elite!=board.Elite || !data.bossData.bossRankedMode ||
               data.scoringType.ToString()!=board.Mode)return "Placement prize unavailable";
            if(!run.Rewards || !ArchiveMod.Rewards.Value)return "Rewards off";
            string key=ClaimLedger.PlacementKey(user,board.Id,board.Elite);
            if(ClaimLedger.Status(DirectoryPath,key)!=0)return PrizeStatus(board);
            int bracket=board.RewardBracket(score);
            var plan=RewardPlan.Placement(bracket,board.Elite);
            if(plan==null)return board.Rows.Length<RankBoard.Limit && board.Thousandth==null?
                "No prize · Placement beyond the archived results is unknown":"No prize · Outside top 1,000";
            var loot=Build(plan,run.Boss,run.Elite);
            if(loot==null || loot.Count==0)return "Placement prize unavailable";
            reserved=ClaimLedger.Reserve(DirectoryPath,key);
            if(!reserved)return PrizeStatus(board);
            loot.Apply(LootFrom.ingameVictory);
            game.Player.Save();
            ClaimLedger.Complete(DirectoryPath,key);
            MelonLogger.Msg($"[Boss Archive] {board.Id} elite={board.Elite} top {bracket} prize applied.");
            return $"Top {bracket} prize · {plan.Prize}";
        }catch(Exception ex){
            MelonLogger.Warning("[Boss Archive] Placement prize error: "+ex.Message);
            return reserved?Interrupted:"Placement prize unavailable";
        }
    }

    [HarmonyPatch(typeof(InGame),nameof(InGame.CreateCurrentMapSave))]
    static class SaveRun
    {
        static void Postfix(InGame __instance,MapSaveDataModel __result)
        {
            var run=current;
            if(run==null || __result==null)return;
            try{
                if(Matches(__instance,run))ArchiveResume.Stamp(__result,run.Run);
            }catch(Exception ex){
                MelonLogger.Warning("[Boss Archive] Could not save archive rules: "+ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(InGameData),nameof(InGameData.CreateNewInstance))]
    static class NewGame { static void Prefix()=>Reset(); }

    [HarmonyPatch(typeof(InGame),nameof(InGame.OnDestroy))]
    static class EndGame { static void Prefix()=>Reset(); }

    [HarmonyPatch(typeof(InGame),nameof(InGame.BossDefeated))]
    static class Defeated
    {
        static void Postfix(InGame __instance,int __0)
        {
            int tier=__0;
            var run=current;
            if(run==null || tier is <1 or >5)return;
            bool changed=false;
            try{
                if(!Matches(__instance,run))return;
                var data=InGameData.CurrentGame;
                if(tier==5){
                    if(run.Board!=null && !run.Scored && !__instance.IsCoop && data.bossData.bossRankedMode &&
                       data.scoringType.ToString()==run.Board.Mode){
                        run.Scored=RankedResults.Finish(__instance,run.Event,run.Board,run.User);
                        changed=true;
                    }
                    try{
                        ArchiveProgress.Record(DirectoryPath,run.User,run.Event.id,run.Elite,tier);
                        changed=true;
                    }catch(Exception ex){
                        MelonLogger.Warning("[Boss Archive] Could not save completion: "+ex.Message);
                    }
                }
                if(!run.Rewards || !ArchiveMod.Rewards.Value)return;
                var key=ClaimLedger.Key(run.User,run.Event.id,run.Elite,tier);
                int status=ClaimLedger.Status(DirectoryPath,key);
                if(status!=0){
                    if(status==1 && run.Notices.First(tier))
                        TierRewardView.Show(__instance,tier,null);
                    return;
                }
                var plan=RewardPlan.For(tier,run.Elite,run.Collection && CollectionActive);
                var loot=Build(plan,run.Boss,run.Elite);
                if(loot==null || loot.Count==0 || !ClaimLedger.Reserve(DirectoryPath,key))return;
                changed=true;
                // Apply local victory loot only. Never complete or submit an active event.
                loot.Apply(LootFrom.ingameVictory);
                __instance.Player.Save();
                ClaimLedger.Complete(DirectoryPath,key);
                MelonLogger.Msg($"[Boss Archive] {run.Event.id} elite={run.Elite} tier {tier} reward applied.");
                if(run.Notices.First(tier))TierRewardView.Show(__instance,tier,loot);
            }catch(Exception ex){MelonLogger.Warning($"[Boss Archive] Tier {tier} reward error: {ex.Message}");}
            finally{if(changed)ProfileProgress.Sync(DirectoryPath,run.User);}
        }
    }
}
