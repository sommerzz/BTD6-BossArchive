using System;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using S=BTD_Mod_Helper.Api.Enums.VanillaSprites;
using UObject=UnityEngine.Object;

namespace BossArchive;

internal static class RankedResults
{
    sealed record Receipt(Event Event,RankBoard Board,PersonalScores Scores,string User,bool Saved,string Award=null);
    static Receipt pending;
    static BossVictoryScreen victory;
    static RankPanel panel;

    public static void Reset(){
        pending=null;
        panel?.Close();
        panel=null;
        victory=null;
    }
    public static bool Finish(InGame game,Event e,RankBoard board,string user,bool retry=true)
    {
        try{
            var result=game.GetBossScoreComponents();
            if(result==null)throw new InvalidOperationException("Missing challenge score");
            long ms=(long)Math.Round(result.timeRecord.TotalMilliseconds,MidpointRounding.AwayFromZero);
            if(ms<=0 && game.bridge!=null)
                ms=(long)Math.Round(game.bridge.GetBossTotalCompletionTime().TotalMilliseconds,MidpointRounding.AwayFromZero);
            long value=board.Mode switch{
                "LeastCash"=>result.cashRecord,"LeastTiers"=>result.tiersRecord,_=>ms
            };
            var score=new RankedScore("You",5,value,board.Mode=="GameTime"?0:ms);
            if(!score.Valid(board.Mode) || ms<=0)throw new InvalidOperationException("Invalid challenge score");
            string award=ArchiveRewards.AwardPlacement(game,board,score,user);
            try{
                pending=new(e,board,RankStore.Save(user,board,score),user,true,award);
            }catch(Exception ex){
                pending=new(e,board,new PersonalScores(score,score),user,false,award);
                MelonLogger.Warning("[Boss Archive] Record not saved: "+ex.Message);
            }
            MelonLogger.Msg($"[Boss Archive] {e.id} {board.Mode}: {score.Display(board.Mode)} · {board.Placement(score)}");
            return true;
        }catch(Exception ex){
            if(retry){
                // A score may not be finalized until the native victory screen opens.
                pending=new(e,board,null,user,false);
                return true;
            }
            MelonLogger.Warning("[Boss Archive] Historical Ranked result unavailable: "+ex.Message);
            return false;
        }
    }
    // Wait for the native victory menu. No requests to the live event or its submission path.
    public static void Tick()
    {
        if(pending==null && panel==null)return;
        try{
            var manager=MenuManager.instance;
            if(!manager || manager.IsTransitioning || manager.IsClosingOrOpeningMenu)return;
            var top=manager.GetCurrentMenu();
            if(panel!=null){
                if(!victory || !panel.Visible || !top || top.Pointer!=victory.Pointer)Reset();
                else panel.InputTick();
                return;
            }
            if(!top)return;
            var screen=top.TryCast<BossVictoryScreen>();
            if(!screen || screen.IsCoop)return;
            var receipt=pending;
            if(Game.Player?.ID!=receipt.User || InGameData.CurrentGame?.gameType!=GameType.BossChallenge)return;
            if(receipt.Scores==null){
                pending=null;
                var game=InGame.instance;
                if(!game || game.IsCoop || !Finish(game,receipt.Event,receipt.Board,receipt.User,false))return;
                ArchiveRewards.SyncProgress();
                receipt=pending;
            }
            victory=screen;
            pending=null;
            var canvas=screen.GetComponentInParent<Canvas>().rootCanvas;
            var view=canvas.GetComponent<RectTransform>();
            float scale=Math.Min(view.rect.width/1920f,view.rect.height/1080f);
            panel=new RankPanel(view,screen.defeatedBossTxt,receipt.Event,receipt.Board,receipt.Scores,scale,receipt.Saved,receipt.Award);
        }catch(Exception ex){
            Reset();
            MelonLogger.Warning("[Boss Archive] Victory comparison unavailable: "+ex.Message);
        }
    }
}

// One view for browsing a snapshot and comparing the last solo run.
internal sealed class RankPanel
{
    readonly TMP_Text font;
    readonly RankBoard board;
    readonly RankedScore run;
    readonly RectTransform root,box;
    RectTransform page;
    int first;
    int MyIndex=>run==null?-1:board.Position(run)-1;
    int Length=>board.Rows.Length+(run==null?0:1);
    const int VisibleRows=5;
    static readonly Color Gold=new Color32(255,223,90,255),Pale=new Color32(185,232,255,255),
        Mint=new Color32(153,255,164,255),Ink=new Color32(20,49,84,255),Blue=new Color32(29,72,120,255);
    public bool Visible=>root && root.gameObject.activeInHierarchy;
    public void Close(){if(root){root.gameObject.SetActive(false);UObject.Destroy(root.gameObject);}}
    public RankPanel(Transform parent,TMP_Text template,Event e,RankBoard data,PersonalScores scores,float scale=1,bool saved=true,string award=null)
    {
        font=template;
        board=data;
        run=scores?.Last;
        root=Browser.Rect("Historical Ranked",parent,0,0,6000,3600);
        try{
            root.localScale=new Vector3(scale,scale,1);
            var shade=root.gameObject.AddComponent<Image>();
            shade.color=new Color32(0,15,41,218);
            shade.raycastTarget=true;
            box=Browser.Art(root,S.MainBGPanelBlue,0,58,1296,814,true);
            Text(box,"Historical Ranked",-335,348,535,67,48,Gold);
            Text(box,e.Title+" · "+(board.Elite?"Elite":"Normal")+" · "+e.Score(board.Elite),230,348,611,60,32,Color.white);
            Button(box,S.CloseBtn,"",584,348,76,76,Close);
            var info=Bar(box,0,255,1202,104,Ink);
            if(run!=null){
                Text(info,board.Placement(run),-298,20,563,51,39,Mint);
                Text(info,board.Target(run),-298,-23,564,37,25,Pale);
                Text(info,saved?"Personal best · "+board.Placement(scores.Best):"Result not saved",291,22,569,39,25,Gold);
                Text(info,scores.Best.Display(board.Mode),291,-20,569,47,34,Color.white);
            }else{
                Text(info,"Solo · Beat the archived scores",0,19,1110,51,36,Mint);
                Text(info,"Finish tier 5 to see your estimated place and personal best.",0,-23,1110,38,26,Pale);
            }
            int i=0;
            foreach(int place in new[]{10,50,100,1000}){
                int rank=place;
                int x=-450+i++*300;
                var target=place<=board.Rows.Length?board.Rows[place-1]:place==1000?board.Thousandth:null;
                var card=place<=board.Rows.Length?
                    Button(box,S.BlueBtnLong,"",x,148,290,102,()=>Jump(rank-1+(MyIndex>=0 && MyIndex<rank?1:0))):
                    Bar(box,x,148,288,100,Ink);
                var prize=RewardPlan.Placement(place,board.Elite);
                Text(card,"Top "+place,0,28,251,28,23,Gold);
                Text(card,target==null?"No cutoff":target.Display(board.Mode),0,1,249,28,23,Color.white);
                Text(card,$"{prize.Money} MM · {prize.Trophies} trophies",0,-25,247,25,20,Mint);
            }
            Button(box,S.BlueBtnLong,"Top", -497,-272,198,68,()=>Jump(0));
            if(run!=null)Button(box,S.GreenBtnLong,"My run",-275,-272,215,68,()=>Jump(MyIndex));
            Button(box,S.BlueBtn,"<",192,-272,73,68,()=>Scroll(-VisibleRows));
            Button(box,S.BlueBtn,">",555,-272,73,68,()=>Scroll(VisibleRows));
            string coverage=board.Rows.Length==1000?"Top 1,000":"Partial · First "+board.Rows.Length+
                (board.Thousandth==null?"":" + #1,000 cutoff");
            Text(box,award??ArchiveRewards.PrizeStatus(board)+" · T2–4 Insta · Top 50 also gets Cash Drop",0,-331,1160,37,25,Gold);
            Text(box,coverage+"   /   Estimated solo rank · Current balance · No submissions",0,-366,1160,32,22,Pale);
            Scroll(Math.Max(0,MyIndex-2));
        }catch{Close();throw;}
    }
    public void InputTick()
    {
        if(!Visible)return;
        float delta=Input.mouseScrollDelta.y;
        if(Input.GetKeyDown(KeyCode.RightArrow))Scroll(VisibleRows);
        else if(Input.GetKeyDown(KeyCode.LeftArrow))Scroll(-VisibleRows);
        else if(delta!=0)Scroll(delta>0?-1:1);
    }
    void Jump(int index)=>Scroll(index-2-first);
    void Scroll(int amount)
    {
        first=Math.Clamp(first+amount,0,Math.Max(0,Length-VisibleRows));
        if(page){page.gameObject.SetActive(false);UObject.Destroy(page.gameObject);}
        page=Browser.Rect("Rankings",box,0,0,1220,600);
        int mine=MyIndex;
        for(int i=first;i<Math.Min(Length,first+VisibleRows);i++){
            bool self=i==mine;
            int index=mine>=0 && i>mine?i-1:i;
            var item=self?run:board.Rows[index];
            var row=Bar(page,0,62-(i-first)*65,1195,61,self?new Color32(11,122,121,255):i%2==0?Ink:Blue);
            string rank=self?(i==board.Rows.Length?"—":"#"+(i+1)):"#"+(index+1);
            Text(row,rank,-512,0,146,47,30,self?Mint:Gold);
            Text(row,item.Name,-190,0,466,47,30,self?Mint:Color.white);
            Text(row,item.Display(board.Mode),310,0,526,47,29,self?Mint:Pale);
        }
        Text(page,$"{first+1}–{Math.Min(first+VisibleRows,Length)} / {Length}",374,-272,273,53,26,Color.white);
    }
    RectTransform Bar(Transform parent,int x,int y,int w,int h,Color color){
        var t=Browser.Art(parent,S.InsertPanelWhite,x,y,w,h,true);
        t.GetComponent<Image>().color=color;
        return t;
    }
    RectTransform Button(Transform parent,string sprite,string text,int x,int y,int w,int h,Action click){
        var t=Browser.Art(parent,sprite,x,y,w,h,w>h*1.5f);
        var image=t.GetComponent<Image>();
        image.raycastTarget=true;
        var b=t.gameObject.AddComponent<Button>();b.targetGraphic=image;
        b.onClick.AddListener((UnityAction)click);
        if(text.Length>0)Text(t,text,0,2,w-25,h-14,30,Color.white);
        return t;
    }
    void Text(Transform parent,string text,int x,int y,int w,int h,int size,Color color){
        var label=Browser.Rect("Text",parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        if(font){label.font=font.font;label.fontSharedMaterial=font.fontSharedMaterial;}
        label.raycastTarget=false;label.richText=false;label.enableWordWrapping=false;
        label.alignment=TextAlignmentOptions.Center;label.color=color;
        label.enableAutoSizing=true;label.fontSizeMin=size*.5f;label.fontSizeMax=size;label.fontSize=size;
        label.text=text;
    }
}
