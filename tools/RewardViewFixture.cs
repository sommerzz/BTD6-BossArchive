// Compiled only by verify-reward-view.ps1. Loot has no grant or wallet API here.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Store;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.BossBloons;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;

namespace HarmonyLib {
    class HarmonyPatch:Attribute { public HarmonyPatch(Type type,string method){} }
}
namespace MelonLoader {
    static class MelonLogger {
        public static void Msg(string text){}
        public static void Warning(string text){}
    }
}
namespace Il2CppSystem { record Tuple<T,U>(T Item1,U Item2); }
namespace Il2CppAssets.Scripts { static class SceneNames { public const string BossTierRewardUI="Tier"; } }
namespace Il2CppAssets.Scripts.Models { enum GameType { BossChallenge,Standard } }
namespace Il2CppAssets.Scripts.Models.Store { record LootSet(int Pointer,int Count=1); }
namespace Il2CppAssets.Scripts.Unity.Menu {
    class View {
        public static implicit operator bool(View obj)=>obj!=null;
        public T TryCast<T>() where T:class=>this as T;
        public bool activeSelf {get;private set;}
        public void SetActive(bool value)=>activeSelf=value;
        public View gameObject=>this;
    }
    class MenuManager:View {
        public static MenuManager instance;
        public bool IsTransitioning {get;set;}
        public bool IsClosingOrOpeningMenu {get;set;}
        public List<string> menuQueue=new();
        public View Top;
        public View GetCurrentMenu()=>Top;
        public int Native,Direct;
        public void OpenMenu(string name,Il2CppSystem.Tuple<LootSet,int> data,bool mute,bool check){
            Direct++;
            Top=new BossTierRewardScreen(data.Item1,data.Item2);
        }
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.Popups {
    class PopupScreen:View {
        public static PopupScreen instance=new();
        public bool Busy;
        public bool IsPopupActiveOrLoading()=>Busy;
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.InGame.BossBloons {
    class BossTierRewardScreen:View {
        public record Panel(LootSet lootSet);
        public Panel lootPanel;
        public int Tier;
        public View playOnBtn=new();
        public BossTierRewardScreen(LootSet loot,int tier){lootPanel=new(loot);Tier=tier;}
        public BossTierRewardScreen titleTxt=>this;
        public string text=>"Tier";
        public void Open(){}
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.GameOver {
    class BossVictoryScreen:View {
        public bool isEventMode {get;set;}
        public View[] lootObjects={new(),new()};
        public BossVictoryScreen leaderboardScreen=>this;
        public LootSet Shown;
        public int Bindings;
        public void SetLoot(LootSet loot){Shown=loot;Bindings++;}
    }
}
namespace Il2CppAssets.Scripts.Unity.UI_New.InGame {
    class InGame:View {
        public static InGame instance;
        public int Pointer {get;set;}=1;
        public bool IsCoop,Fail;
        public GameType GameType=GameType.BossChallenge;
        public class __c__DisplayClass415_0 {
            public InGame __4__this;
            public int bossTier;
            public bool isShowingBossLeaderboardScore;
        }
        public class __c__DisplayClass415_1 {
            public __c__DisplayClass415_0 field_Public___c__DisplayClass415_0_0;
            public LootSet lootSet;
            public Task Method_Internal_Task_0(){
                var context=field_Public___c__DisplayClass415_0_0;
                if(context.__4__this.Fail)throw new MissingMethodException();
                var manager=MenuManager.instance;
                manager.Native++;
                manager.Top=new BossTierRewardScreen(lootSet,context.bossTier);
                return Task.CompletedTask;
            }
        }
    }
}
namespace BossArchive {
    public static class RewardViewFixture {
        public static void Run(){
            foreach(bool coop in new[]{false,true}){
                TierRewardView.Reset();
                var game=InGame.instance=new InGame{IsCoop=coop};
                var menus=MenuManager.instance=new MenuManager();
                var loot=new LootSet(1);
                TierRewardView.Show(game,1,null);
                TierRewardView.Tick();
                if(menus.Top)throw new Exception("Replay reopened a paid tier");
                PopupScreen.instance.Busy=true;
                for(int tier=1;tier<=4;tier++)TierRewardView.Show(game,tier,loot);
                TierRewardView.Tick();
                PopupScreen.instance.Busy=false;
                menus.IsTransitioning=true;
                TierRewardView.Tick();
                if(menus.Top)throw new Exception("Opened over a busy menu");
                menus.IsTransitioning=false;
                for(int tier=1;tier<=4;tier++){
                    game.Fail=tier==4;
                    TierRewardView.Tick();
                    TierRewardView.Tick();
                    if(menus.Top is not BossTierRewardScreen screen || screen.Tier!=tier ||
                       screen.lootPanel.lootSet!=loot)throw new Exception("Wrong native menu");
                    menus.Top=null;
                }
                TierRewardView.Tick();
                if(menus.Native!=3 || menus.Direct!=1 || menus.Top)throw new Exception("Duplicate or missing window");
                TierRewardView.Show(game,5,loot);
                TierRewardView.Tick();
                if(menus.Top)throw new Exception("Tier 5 interrupted victory");
                var victory=new BossVictoryScreen();
                menus.Top=victory;
                TierRewardView.Tick();
                TierRewardView.Tick();
                if(victory.Shown!=loot || victory.Bindings!=1 || !Array.TrueForAll(victory.lootObjects,o=>o.activeSelf))
                    throw new Exception("Wrong victory loot");
                menus.Top=null;
                TierRewardView.Show(game,2,loot);
                InGame.instance=new InGame{Pointer=2};
                TierRewardView.Tick();
                if(menus.Top)throw new Exception("Notification escaped the game");
            }
        }
    }
}
