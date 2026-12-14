using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Models.Store.Loot;
using System;
using System.Linq;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using BTD_Mod_Helper.Extensions;
using S=BTD_Mod_Helper.Api.Enums.VanillaSprites;
using UObject=UnityEngine.Object;

namespace BossArchive;

internal sealed class Browser
{
    readonly BossEventScreen screen;
    readonly RectTransform root;
    RectTransform overlay,panel,actionRow;
    readonly ArchiveControls controls=new();
    TMP_Text caption;
    readonly string[] bosses=Enum.GetNames<BossType>();
    int category,page,year,boss=-1,pages;
    const int Size=5;
    static readonly Color Gold=new Color32(255,222,95,255),Pale=new Color32(182,231,255,255),
        Coral=new Color32(255,166,113,255),Mint=new Color32(140,255,160,255);
    static readonly Color Rim=new Color32(102,184,247,255), Ink=new Color32(22,48,82,255),
        Dark=new Color32(30,69,116,255), Teal=new Color32(15,127,165,255);
    Event preview;
    bool elite,launching;
    static Sprite frame,frameGold;
    string notice;
    public bool Opened {get;private set;}
    public bool Visible=>Opened && overlay && overlay.gameObject.activeInHierarchy;
    public bool IsCurrent(GameMenu top)=>screen && top && top.Pointer==screen.Pointer;
    public bool Attached(BossEventScreen s)=>root && screen && s.Pointer==screen.Pointer;
    public Browser(BossEventScreen owner)
    {
        screen=owner;
        root=Rect("Boss Archive",screen.bossChallengeObj.transform,0,0,1920,1080);
        Fit();
        var open=ButtonAt(root,S.BlueBtnLong,"",Show,-485,446,360,88);
        caption=Label(open,"Boss Archive",0,2,324,65,40,Color.white);
    }
    void Fit()
    {
        var canvas=screen.GetComponentInParent<Canvas>() ?? screen.startBossChallenge.GetComponentInParent<Canvas>();
        float factor=canvas?canvas.rootCanvas.scaleFactor:1;
        var scale=root.parent.lossyScale;
        float ratio=Math.Min(Screen.width/1920f,Screen.height/1080f);
        root.localScale=new Vector3(ratio/Math.Max(.001f,Math.Abs(scale.x)),ratio/Math.Max(.001f,Math.Abs(scale.y)),1);
        if(canvas){
            var viewport=canvas.rootCanvas.GetComponent<RectTransform>();
            if(viewport)root.position=viewport.TransformPoint(viewport.rect.center);
            if(canvas.rootCanvas.renderMode!=RenderMode.ScreenSpaceOverlay && viewport)
                root.localScale=new Vector3(ratio/factor*viewport.lossyScale.x/scale.x,ratio/factor*viewport.lossyScale.y/scale.y,1);
        }
    }
    public void Tick()
    {
        Fit();
        var e=ArchiveMod.Selected;
        if(e!=null&&!ArchiveMod.Matches(screen.challengeBossType,screen.selectedMapID)){
            ArchiveMod.ResetSelection();e=null;
        }
        string title=e==null?"Boss Archive":e.Title+" · Archive";
        if(caption.text!=title)caption.text=title;
    }
    public void AlignControls(){
        if(Visible && actionRow && screen && MenuManager.instance &&
            MenuManager.instance.GetCurrentMenu()?.Pointer==screen.Pointer)controls.Align(screen,actionRow);
        else controls.Restore();
    }
    public void Dispose(){
        Opened=false;
        controls.Restore();
        if(root){root.gameObject.SetActive(false);UObject.Destroy(root.gameObject);}
    }
    public void Hide(){
        Opened=false;
        controls.Restore();
        if(overlay){overlay.gameObject.SetActive(false);UObject.Destroy(overlay.gameObject);}
        overlay=panel=actionRow=null;
    }
    public void Back()=>Hide();
    internal ArchiveLocation Location {get;private set;}
    internal void Restore(ArchiveLocation state){
        category=state.Category; year=state.Year; boss=state.Boss; page=state.Page; elite=state.Elite;
        preview=ArchiveMod.Events.FirstOrDefault(e=>e.id==state.PreviewId);
        var selected=ArchiveMod.Events.FirstOrDefault(e=>e.id==state.SelectedId);
        ArchiveMod.ResetSelection();
        if(selected!=null && Available(selected,out var type))Bind(selected,type,state.SelectedElite);
        if(Visible)Render();else Show();
    }
    public bool ReviewBeforePlay(){
        if(launching || ArchiveMod.Selected==null || !ArchiveMod.Matches(screen.challengeBossType,screen.selectedMapID))return false;
        preview=ArchiveMod.Selected;
        category=preview.source=="Map only"?1:0;
        year=0;boss=-1;
        var group=Filtered();
        page=Math.Max(0,Array.FindIndex(group,e=>e.id==preview.id))/Size;
        elite=screen.IsEliteSelected;
        Show();
        return true;
    }
    Event[] Filtered()=>ArchiveMod.Events.Where(e=>(e.source=="Map only")== (category==1))
        .Where(e=>(year==0||e.LocalStart.Year==year)&&(boss<0||
            bosses[boss].Equals(e.boss,StringComparison.OrdinalIgnoreCase)))
        .OrderBy(e=>e.source=="Open Data"?0:1).ThenByDescending(e=>e.start).ToArray();
    static Sprite SpriteOf(GameObject go){
        if(!go)return null;
        var image=go.GetComponent<Image>();
        if(!image)image=go.GetComponentInChildren<Image>(true);
        return image?image.sprite:null;
    }
    public static void RememberFrames(LeaderboardPlayerPanel p){
        if(!p || frame && frameGold)return;
        var normal=SpriteOf(p.frame);
        if(normal)frame=normal;
        var gold=SpriteOf(p.frameGold);
        if(gold)frameGold=gold;
    }
    void ReadFrames(){
        // Leaderboard scene objects are not always resident. Only reuse their sprites.
        if(frame && frameGold)return;
        foreach(var p in Resources.FindObjectsOfTypeAll<LeaderboardPlayerPanel>()){
            RememberFrames(p);
            if(frame && frameGold)break;
        }
    }
    void Show()
    {
        if(Visible)return;
        ReadFrames();
        notice=null;
        root.SetAsLastSibling();
        overlay=Rect("Archive shade",root,0,0,6000,3200);
        Opened=true;
        var shade=overlay.gameObject.AddComponent<Image>();
        shade.color=new Color32(0,18,48,214);
        shade.raycastTarget=true;
        Render();
    }
    void Tab(int t){category=t;page=year=0;boss=-1;Filter();}
    void Filter(){preview=null;page=0;notice=null;Render();}
    void Page(int delta){
        int next=Math.Clamp(page+delta,0,pages-1);
        if(next==page)return;
        page=next;preview=null;notice=null;Render();
    }
    public void Keyboard(){
        float wheel=Input.mouseScrollDelta.y;
        if(wheel<0 || Input.GetKeyDown(KeyCode.RightArrow))Page(1);
        else if(wheel>0 || Input.GetKeyDown(KeyCode.LeftArrow))Page(-1);
    }
    static RectTransform Tint(Transform parent,float x,float y,float w,float h,Color color)
    {
        var t=Art(parent,S.InsertPanelWhiteRound,x,y,w,h,true);
        t.GetComponent<Image>().color=color;
        return t;
    }
    RectTransform Framed(Transform host,float x,float y,int w,int h,bool selected,Color fill)
    {
        var box=Tint(host,x,y,w,h,selected?Gold:Rim);
        Tint(box,0,0,w-6,h-6,Ink);
        Tint(box,0,0,w-12,h-12,fill);
        var sprite=selected&&frameGold?frameGold:frame;
        if(sprite){
            var edge=Rect("Leaderboard frame",box,0,0,w,h).gameObject.AddComponent<Image>();
            edge.raycastTarget=false;
            edge.sprite=sprite;
            edge.type=sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
        }
        return box;
    }
    static void Hit(Transform host,string name,float x,float y,float w,float h,Action onClick)
    {
        var obj=Rect(name,host,x,y,w,h).gameObject;
        var mask=obj.AddComponent<Image>();
        mask.color=Color.clear;
        var action=obj.AddComponent<Button>();
        action.targetGraphic=mask;
        action.onClick.AddListener((UnityAction)onClick);
    }
    void Check(Transform parent,string title,MelonLoader.MelonPreferences_Entry<bool> setting,int x,int y,int w)
    {
        var field=Rect(title,parent,x,y,w,58);
        int left=26-w/2;
        Art(field,S.BlueInsertPanelRound,left,0,50,50,true);
        if(setting.Value)Art(field,S.TickGreenIcon,left,2,45,45);
        Label(field,title,31,1,w-64,49,27,setting.Value?Mint:Color.white,true);
        Hit(field,title,0,0,w,58,()=>{
            setting.Value=!setting.Value;
            MelonLoader.MelonPreferences.Save();
            notice=null;
            Render();
        });
    }
    public void Render()
    {
        if(!Visible)return;
        if(panel){panel.gameObject.SetActive(false);UObject.Destroy(panel.gameObject);}
        panel=Art(overlay,S.MainBGPanelBlue,0,0,1836,982,true);
        actionRow=Rect("Archive controls",panel,454,-351,800,94);
        var all=ArchiveMod.Events;
        var group=all.Where(e=>(e.source=="Map only")== (category==1)).ToArray();
        var years=new[]{0}.Concat(group.Select(e=>e.LocalStart.Year).Distinct().OrderByDescending(y=>y)).ToArray();
        var list=Filtered();
        int index=preview==null?-1:Array.FindIndex(list,e=>e.id==preview.id);
        if(index>=0)page=index/Size;
        pages=Math.Max(1,(list.Length+Size-1)/Size);
        page=Math.Min(page,pages-1);
        var slice=list.Skip(page*Size).Take(Size).ToArray();
        preview=slice.FirstOrDefault(e=>e.id==preview?.id)??slice.FirstOrDefault();
        // Rules and Play temporarily bind the preview to the game. Remember
        // what the player saw before the click, even if the screen is destroyed.
        Location=new(preview?.id,category,year,boss,page,elite,
            ArchiveMod.Selected?.id,screen.IsEliteSelected);
        Label(panel,"Boss Archive",-600,416,550,85,63,Color.white,true);
        ButtonAt(panel,S.BlueBtnLong,year==0?"All years":year.ToString(),()=>{
            year=years[(Array.IndexOf(years,year)+1)%years.Length];Filter();
        },-130,416,252,76);
        ButtonAt(panel,S.BlueBtnLong,boss<0?"All bosses":bosses[boss],()=>{
            boss=boss==bosses.Length-1?-1:boss+1;Filter();
        },189,416,350,76);
        Check(panel,"Rewards",ArchiveMod.Rewards,606,416,241);
        ButtonAt(panel,S.CloseBtn,"",Hide,864,434,93,93);
        for(int i=0;i<2;i++){
            int k=i;
            var count=all.Count(e=>(e.source=="Map only")== (k==1));
            ButtonAt(panel,k==category?S.YellowBtnLong:S.BlueBtnLong,
                (k==0?"Bosses":"Map only")+" ("+count+")",()=>Tab(k),-723+k*300,319,284,72);
        }
        Check(panel,"Show scoring",ArchiveMod.ShowScoring,-127,318,277);
        if(list.Length==0)Label(panel,"Try another year or boss",-420,0,780,90,37,Color.white);
        for(int i=0;i<slice.Length;i++)Row(slice[i],207-i*129);
        ButtonAt(panel,S.BlueBtnLong,"Refresh",()=>{ArchiveMod.UpdateList();Render();},-760,-414,210,68);
        if(ArchiveMod.Selected!=null)
            ButtonAt(panel,S.BlueBtnLong,"Clear selection",()=>{ArchiveMod.ResetSelection();Hide();},-504,-413,254,66);
        else Label(panel,ArchiveMod.Status,-504,-413,269,54,24,Pale,true);
        ButtonAt(panel,S.BlueBtn,"<",()=>Page(-1),-305,-411,81,72);
        Label(panel,(page+1)+" / "+pages,-175,-413,160,58,32,Color.white);
        ButtonAt(panel,S.BlueBtn,">",()=>Page(1),-44,-411,81,72);
        if(preview!=null)Details(preview);
        else Label(panel,"No matching events",462,5,717,82,42,Pale);
    }
    static bool Available(Event e,out BossType type){
        return Enum.TryParse(e.boss,true,out type)&&GameData.Instance.mapSet.TryGetMapDetails(e.map,out var map)&&map!=null;
    }
    static void MapImage(Transform parent,Event e,int x,int y,int width,int height)
    {
        if(!GameData.Instance.mapSet.TryGetMapDetails(e.map,out var map)||map==null)return;
        var img=Rect("Map",parent,x,y,width,height).gameObject.AddComponent<Image>();
        img.SetSprite(map.mapSprite);
        img.raycastTarget=false;
    }
    static string Source(Event e)=>e.source=="Open Data"?"Event rules":e.source=="Wiki"?"Recreated":"Map only";
    static Color SourceColor(Event e)=>e.source=="Open Data"?Mint:e.source=="Wiki"?Gold:Coral;
    void Row(Event e,int y)
    {
        bool focus=e==preview, score=ArchiveMod.ShowScoring.Value&&category==0;
        var row=Framed(panel,-434,y,892,117,focus,focus?new Color32(28,111,162,255):Dark);
        bool playable=Available(e,out var type);
        if(playable){
            var bg=Rect("Boss banner",row,-352,0,139,91).gameObject.AddComponent<Image>();
            bg.SetSprite(GameData.Instance.bosses.GetBossData(type).eventBackground);
            bg.raycastTarget=false;
            MapImage(row,e,-337,0,140,91);
            var icon=Rect("Boss",row,-382,0,116,104).gameObject.AddComponent<Image>();
            icon.SetSprite(GameData.Instance.bosses.GetBossData(type).eventIcon);
            icon.preserveAspect=true;icon.raycastTarget=false;
        }
        Label(row,e.Title,-86,30,331,40,32,Color.white,true);
        Label(row,e.MapName,-86,-3,331,34,26,Gold,true);
        Label(row,e.Dates,-86,-34,331,30,20,Pale,true);
        if(score){
            Label(row,e.Score(false)+" · Normal",175,29,205,32,20,Color.white);
            Label(row,e.Score(true)+" · Elite",175,-1,205,32,20,Pale);
            Label(row,e.count.HasValue?e.count.Value.ToString("N0",CultureInfo.InvariantCulture)+" entries":Source(e),
                175,-32,206,30,19,SourceColor(e));
        }else{
            Label(row,Source(e),171,1,196,54,25,SourceColor(e));
        }
        if(!playable){Label(row,"Unavailable",354,0,148,56,21,Coral);return;}
        void Select(){
            preview=e;
            notice=null;
            Bind(e,type);
            Render();
        }
        Hit(row,"Inspect event",-80,0,710,108,Select);
        bool selected=e.id==ArchiveMod.Selected?.id;
        ButtonAt(row,selected?S.YellowBtnLong:S.GreenBtnLong,selected?"Selected":"Select",Select,353,0,149,66);
    }
    void Details(Event e)
    {
        var box=Framed(panel,454,-44,853,807,false,new Color32(53,83,117,255));
        if(!Available(e,out var type)){
            Label(box,"Unavailable on this version",0,0,741,80,40,Coral);return;
        }
        var data=GameData.Instance.bosses.GetBossData(type);
        var r=elite?e.elite:e.normal;
        void Mode(bool hard){
            elite=hard;notice=null;
            if(e.id==ArchiveMod.Selected?.id)Bind(e,type);
            Render();
        }
        ButtonAt(box,!elite?S.YellowBtnLong:S.BlueBtnLong,"Normal",()=>Mode(false),-189,336,329,78);
        ButtonAt(box,elite?S.PurpleBtnLong:S.BlueBtnLong,"Elite",()=>Mode(true),189,336,329,78);
        var head=Tint(box,0,195,803,180,Ink);
        var portrait=Rect("Portrait",head,-327,1,164,182).gameObject.AddComponent<Image>();
        portrait.SetSprite(elite?data.elitePortrait:data.normalPortrait);
        portrait.preserveAspect=true;portrait.raycastTarget=false;
        Tint(head,-159,0,157,112,Rim);
        MapImage(head,e,-159,0,148,102);
        Label(head,e.Title,96,58,319,43,30,Color.white,true);
        Label(head,e.MapName,96,20,319,34,26,Gold,true);
        string mode=r?.mode switch{"Clicks"=>"CHIMPS","DoubleMoabHealth"=>"Double HP MOABs",
            "AlternateBloonsRounds"=>"Alternate Bloons Rounds","HalfCash"=>"Half Cash",_=>r?.mode};
        Label(head,r==null?"Standard Boss Challenge":r.difficulty+" · "+mode,96,-12,319,31,22,Pale,true);
        if(r!=null){
            Art(head,S.LivesIcon2,-48,-53,35,35);
            Label(head,r.lives.ToString(),9,-53,71,37,23,Color.white,true);
            Art(head,S.CoinIcon,65,-53,36,36);
            Label(head,r.startingCash.ToString("N0",CultureInfo.InvariantCulture),163,-53,149,37,24,Color.white,true);
        }
        Art(head,S.ChallengeRulesBtn,323,14,106,106);
        Label(head,"Rules",323,-48,124,45,27,Color.white);
        Hit(head,"Challenge rules",323,0,140,155,()=>OpenRules(e,type));
        if(r!=null){
            Art(box,S.BossBoostIcon,-340,73,43,43);
            Label(box,$"HP {r._bloonModifiers.healthMultipliers.boss*100:0.#}%",-240,73,147,40,23,Color.white,true);
            Art(box,S.FasterBossIcon,-130,73,44,44);
            Label(box,$"Speed {r._bloonModifiers.bossSpeedMultiplier*100:0.#}%",-18,73,177,40,23,Color.white,true);
            Art(box,S.ParagonLimitIcon,127,73,43,43);
            Label(box,r.maxParagons>=99?"No paragon cap":"Paragons "+r.maxParagons,257,73,202,40,23,Color.white,true);
        }else Label(box,"Map only · Standard challenge rules",0,73,765,40,25,Coral);
        var enabled=ArchiveMod.Rewards.Value;
        Label(box,enabled?"Rewards":"Rewards · Off",0,20,587,55,35,enabled?Gold:Color.white);
        bool collection=ArchiveRewards.CollectionActive;
        for(int tier=1;tier<=5;tier++)Tier(box,e,tier,type,collection);
        Label(box,notice??(enabled?"Once per tier, event and difficulty on this PC":"Enable Rewards to earn the items shown"),
            0,-235,782,34,23,notice!=null?Coral:enabled?Mint:Pale);
        actionRow.SetParent(box,false);
        actionRow.anchoredPosition=new Vector2(0,-307);
        ButtonAt(actionRow,S.GreenBtnLong,"Co-op",()=>Play(e,type,true),-121,0,224,80);
        ButtonAt(actionRow,S.GreenBtnLong,"Start",()=>Play(e,type,false),121,0,224,80);
        Label(box,"Private co-op · Choose the same event and difficulty on each PC",0,-373,791,30,21,Pale);
    }

    void Tier(Transform host,Event e,int tier,BossType type,bool collection)
    {
        var plan=RewardPlan.For(tier,elite,collection);
        int status=ArchiveRewards.Status(e,elite,tier);
        var card=Tint(host,(tier-3)*159,-112,151,207,status==1?Mint:Rim);
        Tint(card,0,0,145,201,Teal);
        Label(card,"Tier "+tier,0,79,121,37,24,Color.white);
        for(int s=0;s<5;s++){
            var star=Art(card,S.Star,(s-2)*22,51,20,20);
            star.GetComponent<Image>().color=s<tier?new Color32(194,241,255,255):Dark;
        }
        int ix=plan.Trophies>0?-32:0;
        var money=Rect("Monkey Money",card,ix,17,56,37).gameObject.AddComponent<Image>();
        money.raycastTarget=false;
        money.preserveAspect=true;
        new MonkeyMoneyLoot(plan.Money).ApplySprite(money);
        Label(card,plan.Money.ToString(),ix,-6,68,31,23,Color.white);
        if(plan.Trophies>0){
            Art(card,S.TrophyIcon,33,18,42,42);
            Label(card,plan.Trophies.ToString(),33,-6,59,31,23,Color.white);
        }
        if(plan.Power!=null)Art(card,plan.Power switch{
            "CashDrop"=>S.CashDropIcon,"MoabMine"=>S.MoabMineIcon,
            "BananaFarmer"=>S.BananaFarmerIcon,"SuperMonkeyStorm"=>S.SuperMonkeyStormIcon,
            "MonkeyBoost"=>S.MonkeyBoostIcon,_=>S.TechbotIcon},
            plan.Insta>0?-33:0,-44,45,45);
        if(plan.Insta>0){
            Art(card,plan.Insta==2?S.InstaRandomTier2:plan.Insta==3?S.InstaRandomTier3:S.InstaRandomTier4,33,-44,43,43);
            Label(card,"x1",48,-59,36,25,17,Color.white);
        }
        if(plan.Badge){
            var badge=Rect("Boss medal",card,-34,-81,38,38).gameObject.AddComponent<Image>();
            var info=GameData.Instance.bosses.GetBossData(type);
            badge.SetSprite(elite?info.eliteBadgeIcon:info.normalBadgeIcon);
            badge.preserveAspect=true;badge.raycastTarget=false;
            if(plan.Collection>0)Label(card,"+"+plan.Collection+" CE",27,-82,75,27,18,Gold);
        }
        if(status==1)Art(card,S.TickGreenIcon,58,85,41,41);
        else if(status<0)Label(card,"!",58,85,31,38,30,Coral);
    }

    bool Bind(Event e,BossType type,bool? difficulty=null)
    {
        if(!screen || screen.inTransitionAnimation)return false;
        bool hard=difficulty??elite;
        ArchiveMod.ResetSelection();
        if(screen.IsEliteSelected!=hard)screen.SetEliteMode(hard);
        if(screen.challengeBossType!=type)screen.SelectBoss(type);
        if(screen.selectedMapID!=e.map)screen.RecieveMapInfo(e.map);
        else{
            screen.GetChallengeSave(false);
            screen.SetSavedGameButtons();
        }
        if(screen.selectedMapID!=e.map || screen.challengeBossType!=type || screen.IsEliteSelected!=hard){
            notice="Map or difficulty unavailable";return false;
        }
        ArchiveMod.Selected=e;
        return true;
    }
    void OpenRules(Event e,BossType type)
    {
        if(!Bind(e,type)){Render();return;}
        try{
            var dcm=screen.GenerateChallengeDCM();
            var rules=elite?e.elite:e.normal;
            if(rules!=null)ArchiveMod.Apply(dcm,rules);
            MenuManager.instance.OpenMenu("ChallengeRulesUI",dcm,false,true);
        }catch(Exception ex){
            notice="Could not open Challenge Rules";
            MelonLoader.MelonLogger.Warning("[Boss Archive] "+ex.Message);Render();
        }
    }
    void Play(Event e,BossType type,bool coop)
    {
        if(launching || !Visible)return;
        if(!Bind(e,type)){Render();return;}
        var button=coop?screen.coopBossChallengeBtn:screen.startBossChallenge;
        if(!button || !button.IsInteractable() || !button.gameObject.activeInHierarchy){
            notice=coop?"Co-op unavailable. Check your connection.":"Start is unavailable for this map.";
            Render();return;
        }
        launching=true;
        try{
            // Keep this view underneath connection dialogs and overwrite prompts.
            // Only a real menu transition or a started match should dismiss it.
            if(coop)screen.CoopChallengeClicked();
            else screen.StartChallengeClicked();
        }finally{launching=false;}
    }

    static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
    {
        var obj=new GameObject(name,Il2CppType.Of<RectTransform>());
        var t=obj.GetComponent<RectTransform>();
        t.SetParent(parent,false);
        obj.layer=parent.gameObject.layer;
        t.anchorMin=t.anchorMax=t.pivot=new Vector2(.5f,.5f);
        t.anchoredPosition=new Vector2(x,y); t.sizeDelta=new Vector2(width,height);
        return t;
    }
    static RectTransform Art(Transform parent,string sprite,float x,float y,float w,float h,bool sliced=false)
    {
        var t=Rect("Art",parent,x,y,w,h);
        var img=t.gameObject.AddComponent<Image>();
        img.SetSprite(sprite); img.raycastTarget=false;
        img.type=sliced?Image.Type.Sliced:Image.Type.Simple;
        img.preserveAspect=!sliced;
        return t;
    }
    RectTransform ButtonAt(Transform parent,string sprite,string title,Action click,float x,float y,float w,float h)
    {
        var t=Art(parent,sprite,x,y,w,h,w>h*1.5);
        var img=t.GetComponent<Image>(); img.raycastTarget=true;
        var btn=t.gameObject.AddComponent<Button>(); btn.targetGraphic=img;
        btn.onClick.AddListener((UnityAction)click);
        if(title.Length>0)Label(t,title,0,3,w-29,h-14,34,Color.white);
        return t;
    }
    TMP_Text Label(Transform parent,string value,float x,float y,float width,float height,int size,Color color,bool left=false)
    {
        var label=Rect("Text",parent,x,y,width,height).gameObject.AddComponent<TextMeshProUGUI>();
        var font=screen.startBossEventBtnTxt;
        label.font=font.font; label.fontSharedMaterial=font.fontSharedMaterial;
        label.raycastTarget=false; label.richText=false;
        label.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;
        label.enableAutoSizing=true; label.fontSizeMax=size; label.fontSizeMin=size*.55f;
        label.fontSize=size; label.color=color; label.text=value;
        return label;
    }
}
