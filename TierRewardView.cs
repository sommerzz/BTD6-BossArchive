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
using MelonLoader;

namespace BossArchive;

// Display only. ArchiveRewards commits the claim before handing us the converted loot.
internal static class TierRewardView
{
    sealed record Receipt(InGame Game,int Tier,LootSet Loot);
    static readonly Queue<Receipt> waiting=new();
    static Receipt opening,final;
    static long deadline;
    static bool retried;

    public static void Reset()
    {
        waiting.Clear();
        opening=final=null;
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

    public static void Tick()
    {
        var receipt=final??opening??(waiting.Count>0?waiting.Peek():null);
        if(receipt==null)return;
        try{
            if(!receipt.Game || !InGame.instance || InGame.instance.Pointer!=receipt.Game.Pointer ||
               receipt.Game.GameType!=GameType.BossChallenge){Reset();return;}
            var manager=MenuManager.instance;
            if(!manager || manager.IsTransitioning || manager.IsClosingOrOpeningMenu)return;
            var top=manager.GetCurrentMenu();
            if(final!=null){
                var victory=top?top.TryCast<BossVictoryScreen>():null;
                if(!victory || !victory.leaderboardScreen || victory.isEventMode)return;
                final=null;
                // Boss Challenge hides these reward objects. Restore only the
                // display, without passing paid loot back through OnVictory.
                var objects=victory.lootObjects;
                if(objects!=null)
                    foreach(var obj in objects)if(obj)obj.SetActive(true);
                victory.leaderboardScreen.SetLoot(receipt.Loot);
                MelonLogger.Msg($"[Boss Archive] Tier 5 bound to the victory screen ({receipt.Loot?.Count??0} items).");
                return;
            }
            if(top && top.TryCast<BossVictoryScreen>()){Reset();return;}
            if(top && top.TryCast<BossTierRewardScreen>()){
                // Bind may reuse an equal loot set from an earlier tier.
                // Seeing the menu also confirms delivery if the observer missed it.
                opening=null;
                return;
            }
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

    [HarmonyPatch(typeof(BossTierRewardScreen),nameof(BossTierRewardScreen.Open))]
    static class OpenTier
    {
        static void Postfix(BossTierRewardScreen __instance)
        {
            var receipt=opening;
            if(receipt==null)return;
            try{
                var panel=__instance.lootPanel;
                var bound=panel?.lootSet;
                if(bound==null || bound.Pointer!=receipt.Loot.Pointer)return;
                opening=null;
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
