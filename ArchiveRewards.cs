using System;
using System.IO;
using HarmonyLib;
using MelonLoader;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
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
    sealed record Attempt(string User,Event Event,BossType Boss,bool Elite,string GameEvent,bool Rewards,bool Collection,RankBoard Board)
    {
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
    public static void Begin(Event e,BossType boss,bool elite,string gameEvent,RankBoard board)
    {
        try{
            var user=Profile;
            if(string.IsNullOrWhiteSpace(user)){
                MelonLogger.Warning("[Boss Archive] No player ID. Progress and rewards disabled for this game.");
                return;
            }
            var rewards=ArchiveMod.Rewards.Value;
            current=new(user,e,boss,elite,gameEvent,rewards,rewards && CollectionActive,board);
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
                if(__instance.GameType!=GameType.BossChallenge || run.User!=Profile)return;
                var data=InGameData.CurrentGame;
                if(data?.bossData==null || data.gameType!=GameType.BossChallenge ||
                    data.gameEventId!=run.GameEvent || data.selectedMap!=run.Event.map ||
                    data.bossData.bossBloon!=run.Boss || data.bossData.bossEliteMode!=run.Elite)return;
                if(tier==5){
                    if(run.Board!=null && !run.Scored && !__instance.IsCoop && data.bossData.bossRankedMode &&
                       data.scoringType.ToString()==run.Board.Mode){
                        run.Scored=RankedResults.Finish(__instance,run.Event,run.Board,run.User);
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
