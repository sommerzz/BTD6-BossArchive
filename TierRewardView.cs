using System;
using BTD_Mod_Helper.Extensions;
using HarmonyLib;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Models.Store;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.BossBloons;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using S=BTD_Mod_Helper.Api.Enums.VanillaSprites;
using UObject=UnityEngine.Object;

namespace BossArchive;

// Display only. The claim ledger has already been committed before Show runs.
internal static class TierRewardView
{
    sealed record Receipt(InGame Game,int Tier,LootSet Loot);
    static Receipt pending;
    static Il2CppSystem.Tuple<LootSet,int> menuData;
    static long deadline,hideAt;
    static GameObject banner;

    static void ClearPending(){
        pending=null;
        menuData=null;
        deadline=0;
    }
    public static void Reset()
    {
        ClearPending();
        ClearBanner();
    }
    static void ClearBanner(){
        if(banner)UObject.Destroy(banner);
        banner=null;
        hideAt=0;
    }
    public static void Show(InGame game,int tier,LootSet loot)
    {
        var receipt=new Receipt(game,tier,loot);
        if(!TierNotices.UsePlayOn(tier,game.IsCoop,loot!=null)){
            Banner(receipt);
            return;
        }
        pending=receipt;
        deadline=Environment.TickCount64+3000;
        Tick();
    }
    public static void Tick(){
        long now=Environment.TickCount64;
        if(hideAt!=0 && now>=hideAt)ClearBanner();
        var receipt=pending;
        if(receipt==null)return;
        if(!receipt.Game){ClearPending();return;}
        try{
            if(now<deadline){
                if(menuData!=null)return;
                var manager=MenuManager.instance;
                if(!manager || manager.IsTransitioning || manager.IsClosingOrOpeningMenu ||
                   (PopupScreen.instance && PopupScreen.instance.IsPopupActiveOrLoading()))return;

                // BossTierRewardScreen.Open deconstructs this tuple, binds the actual
                // loot and formats TierBossDefeated. OnEnable wires Play On.
                ClearBanner();
                menuData=new Il2CppSystem.Tuple<LootSet,int>(receipt.Loot,receipt.Tier);
                deadline=now+5000;
                manager.OpenMenu(SceneNames.BossTierRewardUI,menuData,false,true);
                return;
            }
            MelonLogger.Warning("[Boss Archive] Timed out waiting for tier rewards. Showing a banner.");
        }catch(Exception ex){
            MelonLogger.Warning("[Boss Archive] Reward menu unavailable: "+ex.Message);
        }
        ClearPending();
        Banner(receipt);
    }

    // Observe our own screen only. The game owns its title, layout, reward
    // icons, input handling and close action. It never receives a second grant.
    [HarmonyPatch(typeof(BossTierRewardScreen),nameof(BossTierRewardScreen.Open))]
    static class OpenTier
    {
        static void Postfix(BossTierRewardScreen __instance,Il2CppSystem.Object __0)
        {
            var receipt=pending;
            if(receipt==null || menuData==null || __0==null || __0.Pointer!=menuData.Pointer)return;
            ClearPending();
            try{
                var bound=__instance.lootPanel?.lootSet;
                bool title=!string.IsNullOrWhiteSpace(__instance.titleTxt?.text);
                bool button=__instance.playOnBtn && __instance.playOnBtn.gameObject.activeSelf;
                if(bound==null || bound.Pointer!=receipt.Loot.Pointer || !title || !button)
                    MelonLogger.Warning($"[Boss Archive] Check tier {receipt.Tier} panel: title={title}, Play On={button}, items={bound?.Count??0}.");
                else MelonLogger.Msg($"[Boss Archive] Native tier {receipt.Tier} reward screen bound {bound.Count} items with title and Play On.");
            }catch(Exception ex){
                MelonLogger.Warning("[Boss Archive] Could not verify tier reward screen: "+ex.Message);
            }
        }
    }

    // A non-interactive overlay leaves the victory screen and co-op simulation
    // in control. Use real converted loot, including the actual Insta-Monkey.
    static void Banner(Receipt receipt)
    {
        try{
            ClearBanner();
            var loot=receipt.Loot;
            int count=loot?.Count??0;
            var font=receipt.Game.roundHintTxt;
            banner=new GameObject("Archive tier rewards",Il2CppType.Of<RectTransform>());
            var canvas=banner.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=30000;
            var scale=Math.Min(Screen.width/1920f,Screen.height/1080f);
            int width=Math.Max(590,count*126+74);
            var box=Browser.Art(banner.transform,S.MainBGPanelBlue,0,0,width,count>0?218:100,true);
            box.anchorMin=box.anchorMax=new Vector2(.5f,1);
            box.pivot=new Vector2(.5f,1);
            box.anchoredPosition=new Vector2(0,-86*scale);
            box.localScale=new Vector3(scale,scale,1);
            void Text(string message,int x,int y,int w,int size,Color color){
                var label=Browser.Rect("Label",box,x,y,w,size+12).gameObject.AddComponent<TextMeshProUGUI>();
                if(font){label.font=font.font;label.fontSharedMaterial=font.fontSharedMaterial;}
                label.color=color;
                label.raycastTarget=false;
                label.alignment=TextAlignmentOptions.Center;
                label.enableAutoSizing=true;label.fontSizeMax=size;label.fontSizeMin=size*.55f;
                label.fontSize=size;label.text=message;
            }
            Text(count>0?$"Tier {receipt.Tier} rewards":$"Tier {receipt.Tier} · Already claimed",
                0,count>0?66:0,width-52,36,new Color32(255,221,88,255));
            for(int i=0;i<count;i++){
                int x=(2*i-count+1)*63;
                var item=loot[i];
                var icon=Browser.Rect("Reward",box,x,-4,92,82).gameObject.AddComponent<Image>();
                icon.raycastTarget=false;icon.preserveAspect=true;
                item.ApplySprite(icon);
                Text("×"+Math.Max(1,item.GetQuantity()),x,-64,116,29,Color.white);
            }
            hideAt=Environment.TickCount64+(count>0?6000:2500);
        }catch(Exception ex){
            ClearBanner();
            MelonLogger.Warning("[Boss Archive] Reward notification unavailable: "+ex.Message);
        }
    }
}
