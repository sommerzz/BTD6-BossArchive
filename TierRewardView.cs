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
using UnityEngine.Events;
using UnityEngine.UI;
using S=BTD_Mod_Helper.Api.Enums.VanillaSprites;
using UObject=UnityEngine.Object;

namespace BossArchive;

// Display only. The claim ledger has already been committed before Show runs.
internal static class TierRewardView
{
    sealed record Receipt(InGame Game,int Tier,LootSet Loot);
    static Receipt pending;
    static long fallbackAt,hideAt;
    static GameObject banner;
    static Button playOn;
    static Button.ButtonClickedEvent previousClick;

    static void RestoreButton(){
        if(playOn && previousClick!=null)playOn.onClick=previousClick;
        playOn=null;
        previousClick=null;
    }

    public static void Reset()
    {
        pending=null;
        fallbackAt=0;
        RestoreButton();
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
        try{
            var manager=MenuManager.instance;
            if(TierNotices.UsePlayOn(tier,game.IsCoop,loot!=null) && manager &&
               !manager.IsTransitioning && !manager.IsClosingOrOpeningMenu &&
               !(PopupScreen.instance && PopupScreen.instance.IsPopupActiveOrLoading())){
                pending=receipt;
                fallbackAt=Environment.TickCount64+2500;
                manager.OpenMenu(SceneNames.BossTierRewardUI,loot,false,true);
                return;
            }
        }catch(Exception ex){
            MelonLogger.Warning("[Boss Archive] Reward menu unavailable: "+ex.Message);
            pending=null;
            fallbackAt=0;
        }
        Banner(receipt);
    }
    public static void Tick(){
        if(hideAt!=0 && Environment.TickCount64>=hideAt)ClearBanner();
        if(fallbackAt==0 || Environment.TickCount64<fallbackAt)return;
        fallbackAt=0;
        // Keep the identity for a slow menu load, so it can never fall through
        // to the live event's Open handler with archive data.
        if(pending!=null && pending.Game)Banner(pending);
    }

    [HarmonyPatch(typeof(BossTierRewardScreen),nameof(BossTierRewardScreen.Open))]
    static class OpenTier
    {
        static bool Prefix(BossTierRewardScreen __instance,Il2CppSystem.Object __0)
        {
            RestoreButton();
            var receipt=pending;
            if(receipt==null || __0==null || receipt.Loot.Pointer!=__0.Pointer)return true;
            pending=null;
            fallbackAt=0;
            try{
                ClearBanner();
                __instance.titleTxt.text=$"Tier {receipt.Tier} defeated!";
                __instance.lootPanel.Bind(receipt.Loot);
                // Open normally wires the button. For this receipt, dismiss
                // the presentation without invoking a second reward path.
                playOn=__instance.playOnBtn;
                previousClick=playOn.onClick;
                playOn.onClick=new Button.ButtonClickedEvent();
                Action close=()=>{
                    var manager=MenuManager.instance;
                    if(!manager || manager.GetCurrentMenu()?.Pointer!=__instance.Pointer)return;
                    RestoreButton();
                    manager.CloseCurrentMenu();
                };
                playOn.onClick.AddListener((UnityAction)close);
                playOn.gameObject.SetActive(true);
                playOn.interactable=true;
                MelonLogger.Msg($"[Boss Archive] Showing tier {receipt.Tier} rewards.");
            }catch(Exception ex){
                RestoreButton();
                MelonLogger.Warning("[Boss Archive] Reward panel unavailable: "+ex.Message);
                Banner(receipt);
                MenuManager.instance.ForceCloseMenu(SceneNames.BossTierRewardUI,false);
            }
            return false;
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
