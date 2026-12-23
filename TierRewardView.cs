using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Store;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.BossBloons;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppAssets.Scripts.Unity.UI_New.Store;
using MelonLoader;

namespace BossArchive;

// Display only. ArchiveRewards commits the claim before handing us the converted loot.
internal static class TierRewardView
{
    sealed record Receipt(InGame Game,int Tier,LootSet Loot);
    static readonly Queue<Receipt> waiting=new();
    static Receipt opening,final,checking;
    static BossVictoryScreen boundVictory;
    static long deadline;
    static bool retried;

    public static void Reset()
    {
        waiting.Clear();
        opening=final=checking=null;
        boundVictory=null;
        deadline=0;
        retried=false;
    }

    public static void Show(InGame game,int tier,LootSet loot)
    {
        var receipt=new Receipt(game,tier,loot);
        if(tier==5){
            Reset();
            final=receipt;
        }else if(TierNotices.UsePlayOn(tier,loot!=null)){
            // Wait for the next update, outside the BossDefeated callback.
            waiting.Enqueue(receipt);
        }
    }

    // BTD6 58.2's WaitAndShowRewardsPopup builds the menu argument and opens
    // BossTierRewardUI. Only the display routine runs, never BossDefeated again.
    // Keep compiler-generated interop types out of Tick if a future build renames them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void OpenNative(Receipt receipt)
    {
        var context=new InGame.__c__DisplayClass415_0{
            __4__this=receipt.Game,bossTier=receipt.Tier,isShowingBossLeaderboardScore=false
        };
        var popup=new InGame.__c__DisplayClass415_1{
            field_Public___c__DisplayClass415_0_0=context,lootSet=receipt.Loot
        };
        var task=popup.Method_Internal_Task_0();
        if(task==null || task.IsFaulted || task.IsCanceled)
            throw new InvalidOperationException("The game could not open the reward menu.");
    }

    static void OpenDirect(MenuManager manager,Receipt receipt)
    {
        retried=true;
        deadline=Environment.TickCount64+5000;
        manager.OpenMenu(SceneNames.BossTierRewardUI,
            new Il2CppSystem.Tuple<LootSet,int>(receipt.Loot,receipt.Tier),false,true);
    }

    static bool Current(Receipt receipt)=>receipt.Game && InGame.instance &&
        InGame.instance.Pointer==receipt.Game.Pointer && receipt.Game.GameType==GameType.BossChallenge;

    static void Reveal(LootPanel panel)
    {
        if(!panel)return;
        if(!panel.gameObject.activeSelf)panel.gameObject.SetActive(true);
        var items=panel.lootContainer;
        if(items && !items.gameObject.activeSelf)items.gameObject.SetActive(true);
    }

    static bool ItemsVisible(LootPanel panel)
    {
        if(!panel)return false;
        var items=panel.lootContainer;
        if(!items || !items.gameObject.activeInHierarchy)return false;
        for(int i=0;i<items.childCount;i++)
            if(items.GetChild(i).gameObject.activeInHierarchy)return true;
        return false;
    }

    // BossVictoryScreen.Open normally toggles the challenge banner and the
    // event loot objects in opposite directions. Mirror just the presentation.
    static void PresentVictory(BossVictoryScreen victory,Receipt receipt)
    {
        if(!victory || victory.isEventMode || !victory.leaderboardScreen)return;
        var rewards=victory.leaderboardScreen;
        var panel=rewards.lootPanel;
        bool paid=receipt.Loot?.Count>0;
        if(!rewards.claimedRewardsObj || (paid && !panel))return;
        var objects=victory.lootObjects;
        if(objects!=null)
            foreach(var obj in objects)if(obj && !obj.activeSelf)obj.SetActive(true);
        if(paid)Reveal(panel);
        if(!boundVictory || boundVictory.Pointer!=victory.Pointer || (paid && panel.lootSet==null)){
            if(!paid && panel && panel.lootSet!=null)panel.Bind(null);
            rewards.SetLoot(receipt.Loot);
            boundVictory=victory;
        }
        if(rewards.claimedRewardsObj.activeSelf==paid)rewards.claimedRewardsObj.SetActive(!paid);
        var challenge=victory.defeatedBossChallengeObj;
        if(challenge && challenge.activeSelf)challenge.SetActive(false);
    }

    // This runs immediately after the native challenge layout is selected.
    // Tick also handles late receipts and rechecks the layout after transitions.
    [HarmonyPatch(typeof(BossVictoryScreen),nameof(BossVictoryScreen.InitChallengeScores))]
    internal static class OpenVictory
    {
        internal static void Postfix(BossVictoryScreen __instance)
        {
            try{
                if(final!=null && Current(final))PresentVictory(__instance,final);
            }catch(Exception ex){
                MelonLogger.Warning("[Boss Archive] Waiting for the victory menu: "+ex.Message);
            }
        }
    }

    public static void Tick()
    {
        var receipt=final??checking??opening??(waiting.Count>0?waiting.Peek():null);
        if(receipt==null)return;
        try{
            if(!Current(receipt)){Reset();return;}
            var manager=MenuManager.instance;
            if(!manager || manager.IsTransitioning || manager.IsClosingOrOpeningMenu)return;
            var top=manager.GetCurrentMenu();
            if(final!=null){
                var victory=top?top.TryCast<BossVictoryScreen>():null;
                if(!victory)return;
                if(victory.isEventMode){Reset();return;}
                PresentVictory(victory,receipt);
                var rewards=victory.leaderboardScreen;
                bool visible=boundVictory && boundVictory.Pointer==victory.Pointer && rewards &&
                    (receipt.Loot==null?rewards.claimedRewardsObj && rewards.claimedRewardsObj.activeInHierarchy:
                    ItemsVisible(rewards.lootPanel));
                if(!visible){
                    if(deadline==0)deadline=Environment.TickCount64+3000;
                    if(Environment.TickCount64<deadline)return;
                    MelonLogger.Warning("[Boss Archive] Tier 5 reward panel did not become visible.");
                }else MelonLogger.Msg($"[Boss Archive] Tier 5 victory panel visible ({receipt.Loot?.Count??0} new items).");
                Reset();
                return;
            }
            if(top && top.TryCast<BossVictoryScreen>()){Reset();return;}
            var tierScreen=top?top.TryCast<BossTierRewardScreen>():null;
            if(tierScreen){
                // Bind may reuse an equal loot set from an earlier tier.
                if(opening!=null)CheckTier(opening);
                if(checking==null)return;
                var panel=tierScreen.lootPanel;
                Reveal(panel);
                if(ItemsVisible(panel))
                    MelonLogger.Msg($"[Boss Archive] Tier {receipt.Tier} reward items visible.");
                else if(Environment.TickCount64<deadline)return;
                else MelonLogger.Warning($"[Boss Archive] Tier {receipt.Tier} menu opened without visible items.");
                checking=null;
                return;
            }
            // Play On can close the screen before the next update. Never reopen it.
            if(checking!=null){checking=null;return;}
            if(PopupScreen.instance && PopupScreen.instance.IsPopupActiveOrLoading())return;
            if(opening!=null){
                if(Environment.TickCount64<deadline || manager.menuQueue?.Count>0)return;
                if(!retried){
                    MelonLogger.Warning($"[Boss Archive] Retrying the native tier {receipt.Tier} menu.");
                    OpenDirect(manager,receipt);
                }else{
                    opening=null;
                    MelonLogger.Warning($"[Boss Archive] Tier {receipt.Tier} menu did not open. Rewards already saved.");
                }
                return;
            }
            opening=waiting.Dequeue();
            retried=false;
            deadline=Environment.TickCount64+5000;
            MelonLogger.Msg($"[Boss Archive] Opening native tier {receipt.Tier} rewards (co-op={receipt.Game.IsCoop}).");
            try{OpenNative(receipt);}
            catch(Exception ex) when(opening!=null){
                MelonLogger.Warning("[Boss Archive] Opening the native reward menu directly: "+ex.Message);
                OpenDirect(manager,receipt);
            }
        }catch(Exception ex){
            Reset();
            MelonLogger.Warning("[Boss Archive] Reward display unavailable: "+ex.Message);
        }
    }

    static void CheckTier(Receipt receipt)
    {
        opening=null;
        checking=receipt;
        deadline=Environment.TickCount64+3000;
    }

    [HarmonyPatch(typeof(BossTierRewardScreen),nameof(BossTierRewardScreen.Open))]
    internal static class OpenTier
    {
        internal static void Postfix(BossTierRewardScreen __instance)
        {
            var receipt=opening;
            if(receipt==null)return;
            try{
                var panel=__instance.lootPanel;
                var bound=panel?.lootSet;
                if(bound==null || bound.Pointer!=receipt.Loot.Pointer)return;
                CheckTier(receipt);
                Reveal(panel);
                bool title=!string.IsNullOrWhiteSpace(__instance.titleTxt?.text);
                bool button=__instance.playOnBtn && __instance.playOnBtn.gameObject.activeSelf;
                if(!title || !button)
                    MelonLogger.Warning($"[Boss Archive] Check tier {receipt.Tier} panel: title={title}, Play On={button}.");
                else MelonLogger.Msg($"[Boss Archive] Native tier {receipt.Tier} reward screen bound {bound.Count} items with title and Play On.");
            }catch(Exception ex){
                opening=null;
                MelonLogger.Warning("[Boss Archive] Could not verify tier reward screen: "+ex.Message);
            }
        }
    }
}
