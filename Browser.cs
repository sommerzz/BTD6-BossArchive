using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Models.Store.Loot;
using System;
using System.Collections.Generic;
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
    RectTransform overlay,panel,dropdown;
    BossFilter choices;
    RankPanel rankings;
    ArchiveView view;
    readonly ArchiveScroll scroll=new();
    readonly EventRow[] rows=new EventRow[ArchiveScroll.PoolSize];
    Dictionary<string,(bool Normal,bool Elite)> completions;
    Event[] list=Array.Empty<Event>();
    RectTransform content,thumb;
    TMP_Text range;
    int firstRow=-1,rangeStart=-1;
    const int RowHeight=108,ViewHeight=ArchiveScroll.VisibleRows*RowHeight;
    readonly string[] bosses=Enum.GetNames<BossType>();
    int category,year,boss=-1;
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
        var open=ButtonAt(root,S.BlueBtnLong,"",Show,-485,446,266,88);
        Label(open,"Archive",0,2,228,65,40,Color.white);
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
        if(e!=null&&!ArchiveMod.Matches(screen.challengeBossType,screen.selectedMapID))
            ArchiveMod.ResetSelection();
    }
    public void Dispose(){
        Opened=false;
        if(root){root.gameObject.SetActive(false);UObject.Destroy(root.gameObject);}
    }
    public void Hide(){
        rankings?.Close();rankings=null;
        Opened=false;
        ClearRows();
        view=ArchiveView.List;
        if(overlay){overlay.gameObject.SetActive(false);UObject.Destroy(overlay.gameObject);}
        overlay=panel=null;
    }
    public void Back(){
        if(rankings?.Visible==true){rankings.Close();rankings=null;return;}
        if(dropdown){CloseMenu();return;}
        if(Location?.BackToList!=true){Hide();return;}
        view=ArchiveView.List;
        notice=null;
        Render();
    }
    ArchiveLocation location;
    internal ArchiveLocation Location=>location==null?null:location with {Offset=scroll.Offset};
    internal void Restore(ArchiveLocation state){
        category=state.Category; year=state.Year; boss=state.Boss; elite=state.Elite;
        scroll.Reset(ArchiveMod.Events.Length,state.Offset);
        preview=ArchiveMod.Events.FirstOrDefault(e=>e.id==state.PreviewId);
        view=preview==null?ArchiveView.List:state.View;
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
        scroll.Reset(0,0);
        elite=screen.IsEliteSelected;
        view=ArchiveView.Review;
        Show();
        return true;
    }
    bool Included(Event e){
        completions.TryGetValue(e.id,out var won);
        return ArchiveProgress.Matches(ProgressMode,won.Normal,won.Elite);
    }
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
        ArchiveRewards.SyncProgress();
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
    void Tab(int t){
        category=t;year=0;boss=-1;
        if(t==1 && ArchiveMod.Ranked.Value)SetRanked(false);else Filter();
    }
    void Filter(){scroll.Reset(0,0);preview=null;notice=null;Render();}
    void ClearRows(){
        dropdown=null;
        openMenu=MenuKind.None;
        Array.Clear(rows,0,rows.Length);
        content=thumb=null;
        range=null;
        firstRow=rangeStart=-1;
    }
    public void Keyboard(){
        if(rankings?.Visible==true){rankings.InputTick();return;}
        if(view!=ArchiveView.List || !content || dropdown)return;
        if(Input.GetKeyDown(KeyCode.RightArrow))scroll.Page(1);
        else if(Input.GetKeyDown(KeyCode.LeftArrow))scroll.Page(-1);
        else scroll.Wheel(Input.mouseScrollDelta.y);
        if(scroll.Advance(Time.unscaledDeltaTime))PositionRows();
    }
    static RectTransform Tint(Transform parent,float x,float y,float w,float h,Color color)
    {
        var t=Art(parent,S.InsertPanelWhite,x,y,w,h,true);
        t.GetComponent<Image>().color=color;
        return t;
    }
    static Image Hit(Transform host,string name,float x,float y,float w,float h,Action onClick)
    {
        var obj=Rect(name,host,x,y,w,h).gameObject;
        var mask=obj.AddComponent<Image>();
        mask.color=Color.clear;
        var action=obj.AddComponent<Button>();
        action.targetGraphic=mask;
        action.onClick.AddListener((UnityAction)onClick);
        return mask;
    }
    void Check(Transform parent,string title,MelonLoader.MelonPreferences_Entry<bool> setting,int x,int y,int w)
    {
        var field=Rect(title,parent,x,y,w,58);
        const int size=46;
        int left=(size-w)/2;
        Art(field,S.BlueInsertPanelRound,left,0,size,size,true);
        if(setting.Value)Art(field,S.TickGreenIcon,left,2,size-4,size-4);
        Label(field,title,(size+8)/2,1,w-size-12,46,27,setting.Value?Mint:Color.white,true);
        Hit(field,title,0,0,w,58,()=>{
            if(setting==ArchiveMod.Ranked){SetRanked(!setting.Value);return;}
            setting.Value=!setting.Value;
            MelonLoader.MelonPreferences.Save();
            notice=null;
            Render();
        });
    }
    enum MenuKind { None, Year, Boss, Progress }
    MenuKind openMenu;
    int[] years;
    int ProgressMode=>Math.Clamp(ArchiveMod.ProgressFilter.Value,0,ArchiveProgress.Filters.Length-1);
    const int FilterY=258;
    static int Center(MenuKind kind)=>kind switch{MenuKind.Year=>141,MenuKind.Boss=>378,_=>653};

    void ListHeader(Event[] all,Event[] available)
    {
        const int top=344;
        Label(panel,"Boss Archive",-542,top,500,72,52,Color.white,true);
        Check(panel,"Rewards",ArchiveMod.Rewards,353,top,204);
        Check(panel,"Ranked",ArchiveMod.Ranked,589,top,211);
        ButtonAt(panel,S.CloseBtn,"",Back,761,top,78,78);

        for(int i=0;i<2;i++){
            int k=i;
            var count=available.Count(e=>(e.source=="Map only")== (k==1) && (k!=0 || !ArchiveMod.Ranked.Value || RankStore.Available(e)));
            ButtonAt(panel,k==category?S.YellowBtnLong:S.BlueBtnLong,
                (k==0?"Bosses":"Map only")+" ("+count+")",()=>Tab(k),-665+k*268,FilterY,254,68);
        }
        years=new[]{0}.Concat(all.Where(e=>(e.source=="Map only")== (category==1) &&
                (!ArchiveMod.Ranked.Value || RankStore.Available(e)))
            .Select(e=>e.LocalStart.Year).Distinct().OrderByDescending(y=>y)).ToArray();
        Dropdown(MenuKind.Year,year==0?"All years":year.ToString(),202,year!=0);
        Dropdown(MenuKind.Boss,boss<0?"All bosses":bosses[boss],236,boss>=0);
        Dropdown(MenuKind.Progress,ArchiveProgress.Filters[ProgressMode],278,ProgressMode!=0);
    }
    void Dropdown(MenuKind kind,string text,int width,bool active)
    {
        var button=ButtonAt(panel,S.BlueBtnLong,"",()=>OpenMenu(kind),Center(kind),FilterY,width,68);
        Label(button,text,-14,3,width-62,48,30,active?Gold:Color.white).enableWordWrapping=false;
        var arrow=Label(button,">",width/2-31,2,34,34,28,Color.white);
        arrow.rectTransform.localRotation=Quaternion.Euler(0,0,-90);
    }
    void CloseMenu()
    {
        openMenu=MenuKind.None;
        if(!dropdown)return;
        dropdown.gameObject.SetActive(false);
        UObject.Destroy(dropdown.gameObject);
        dropdown=null;
    }
    void Choose(MenuKind kind,int index)
    {
        CloseMenu();
        if(kind==MenuKind.Boss)boss=index-1;
        else if(kind==MenuKind.Year)year=years[index];
        else{
            ArchiveMod.ProgressFilter.Value=index;
            MelonLoader.MelonPreferences.Save();
        }
        Filter();
    }
    void OpenMenu(MenuKind kind)
    {
        if(dropdown || !Visible || view!=ArchiveView.List)return;
        scroll.Reset(list.Length,scroll.Offset);
        openMenu=kind;
        dropdown=Rect("Archive dropdown",panel,0,0,1672,820);
        Hit(dropdown,"Dismiss filter",0,0,6000,3200,CloseMenu);
        bool byBoss=kind==MenuKind.Boss,byYear=kind==MenuKind.Year;
        int selected=byBoss?boss+1:byYear?Array.IndexOf(years,year):ProgressMode;
        int count=byBoss?bosses.Length+1:byYear?years.Length:ArchiveProgress.Filters.Length;
        int width=byBoss?458:byYear?250:444;
        float step=Math.Min(65f,510f/count);
        float height=count*step+28;
        // Keep the expanded list inside the right edge of the archive rows.
        int center=Math.Min(Center(kind),792-width/2);
        var menu=Art(dropdown,S.MainBGPanelGrey,center,215-height/2,width,height,true);
        menu.GetComponent<Image>().raycastTarget=true;
        for(int i=0;i<count;i++){
            int index=i;
            bool current=i==selected;
            string text=byBoss?(i==0?"All bosses":bosses[i-1]):
                byYear?(i==0?"All years":years[i].ToString()):ArchiveProgress.Filters[i];
            var row=Tint(menu,0,((count-1)*.5f-i)*step,width-26,step-4,current?Teal:Dark);
            float left=-(width-26)/2f;
            float size=Math.Min(37,step-12);
            Art(row,S.BlueInsertPanelRound,left+34,0,size,size,true);
            if(current)Art(row,S.TickGreenIcon,left+34,1,size-1,size-1);
            if(byBoss){
                float iconSize=Math.Min(56,step-6);
                if(i==0)Art(row,S.BossChallenge,left+91,0,iconSize,iconSize);
                else{
                    var icon=Rect("Boss",row,left+91,0,iconSize,iconSize).gameObject.AddComponent<Image>();
                    icon.preserveAspect=true;
                    icon.raycastTarget=false;
                    icon.SetSprite(GameData.Instance.bosses.GetBossData(Enum.Parse<BossType>(text)).eventIcon);
                }
                int total=choices.Select(i==0?null:text).Length;
                Label(row,total.ToString(),-left-42,1,67,step-10,25,Pale);
            }
            float start=left+(byBoss?127:66),end=-left-(byBoss?82:16);
            Label(row,text,(start+end)/2,1,end-start,step-8,28,current?Mint:Color.white,true);
            Hit(row,text,0,0,width-26,step,()=>{
                if(current)CloseMenu();else Choose(kind,index);
            });
        }
    }
    public void Render()
    {
        if(!Visible || rankings?.Visible==true)return;
        var reopen=openMenu;
        ClearRows();
        if(panel){panel.gameObject.SetActive(false);UObject.Destroy(panel.gameObject);}
        // Reserve the bottom of the screen for the game's foreground controls.
        // Both pages fit above y = -342 in the 1920 x 1080 reference canvas.
        var all=ArchiveMod.Events;
        // A review launched directly from Boss Challenge is independent of list filters.
        if(preview!=null)preview=all.FirstOrDefault(e=>e.id==preview.id);
        if(preview==null)view=ArchiveView.List;
        location=new(preview?.id,category,year,boss,scroll.Offset,elite,
            ArchiveMod.Selected?.id,screen.IsEliteSelected,view);
        if(view!=ArchiveView.List){
            panel=Art(overlay,S.MainBGPanelGrey,0,68,1280,804,true);
            ButtonAt(panel,S.CloseBtn,"",Back,581,345,82,82);
            Details(preview);
            return;
        }

        completions=ArchiveRewards.Completions();
        var available=all.Where(Included).ToArray();
        var filtered=ArchiveMod.Ranked.Value?available.Where(RankStore.Available).ToArray():available;
        choices=new BossFilter(filtered,category,year);
        list=choices.Select(boss<0?null:bosses[boss]);
        scroll.Reset(list.Length,scroll.Offset);
        panel=Art(overlay,S.MainBGPanelBlue,0,68,1672,820,true);
        ListHeader(all,available);
        if(list.Length==0)Label(panel,"No events match these filters",0,0,1080,90,40,Color.white);
        var viewport=Rect("Event viewport",panel,0,-53,1590,ViewHeight);
        viewport.gameObject.AddComponent<RectMask2D>();
        content=Rect("Events",viewport,0,0,1590,ViewHeight);
        if(scroll.Limit>0){
            var track=Tint(panel,804,-53,10,ViewHeight,Ink);
            thumb=Tint(track,0,0,10,Math.Max(30,ViewHeight*ArchiveScroll.VisibleRows/(float)list.Length),Pale);
        }
        ButtonAt(panel,S.BlueBtnLong,"Refresh",()=>{ArchiveMod.UpdateList();Render();},-683,-359,218,65);
        if(ArchiveMod.Selected!=null)
            ButtonAt(panel,S.BlueBtnLong,"Clear selection",()=>{ArchiveMod.ResetSelection();Hide();},-392,-359,330,65);
        int statusX=ArchiveMod.Selected==null?-261:63;
        Label(panel,ArchiveMod.Status,statusX,-344,382,29,21,Pale);
        Label(panel,ProfileProgress.Status,statusX,-373,382,29,20,Color.white);
        ButtonAt(panel,S.BlueBtn,"<",()=>scroll.Page(-1),407,-359,76,65);
        range=Label(panel,"",581,-359,240,57,30,Color.white);
        ButtonAt(panel,S.BlueBtn,">",()=>scroll.Page(1),754,-359,76,65);
        PositionRows();
        if(reopen!=MenuKind.None)OpenMenu(reopen);
    }
    void PositionRows()
    {
        content.anchoredPosition=new Vector2(0,scroll.Offset*RowHeight);
        if(thumb)thumb.anchoredPosition=new Vector2(0,(ViewHeight-thumb.sizeDelta.y)*(.5f-scroll.Offset/scroll.Limit));
        int start=(int)Math.Round(scroll.Offset);
        if(rangeStart!=start){
            rangeStart=start;
            range.text=list.Length==0?"0 / 0":$"{start+1}–{Math.Min(start+ArchiveScroll.VisibleRows,list.Length)} / {list.Length}";
        }
        if(firstRow==scroll.First)return;
        firstRow=scroll.First;
        int end=Math.Min(firstRow+rows.Length,list.Length);
        for(int i=firstRow;i<end;i++){
            int slot=i%rows.Length;
            var row=rows[slot]??=new EventRow(this);
            row.Bind(list[i],i);
        }
    }
    static bool Available(Event e,out BossType type){
        return Enum.TryParse(e.boss,true,out type)&&GameData.Instance.mapSet.TryGetMapDetails(e.map,out var map)&&map!=null;
    }
    static void MapImage(Transform parent,Event e,int x,int y,int width,int height)
    {
        if(!GameData.Instance.mapSet.TryGetMapDetails(e.map,out var map)||map==null)return;
        MapFrame(parent,x,y,width,height).SetSprite(map.mapSprite);
    }
    static Image MapFrame(Transform parent,int x,int y,int width,int height)
    {
        // Use a rectangular border for a rectangular sprite, including the
        // list thumbnails. Neither edge depends on a sliced panel's radius.
        var border=Rect("Map border",parent,x,y,width,height);
        var rim=border.gameObject.AddComponent<Image>();
        rim.color=Rim;rim.raycastTarget=false;
        var inset=Rect("Map inset",border,0,0,width-6,height-6).gameObject.AddComponent<Image>();
        inset.color=Ink;inset.raycastTarget=false;
        var img=Rect("Map",border,0,0,width-10,height-10).gameObject.AddComponent<Image>();
        img.raycastTarget=false;
        return img;
    }
    static string Source(Event e)=>e.source=="Open Data"?"Event rules":e.source=="Wiki"?"Recreated":"Map only";
    static Color SourceColor(Event e)=>e.source=="Open Data"?Mint:e.source=="Wiki"?Gold:Coral;
    // Keep a small pool of rows and only rebind the ones entering the viewport.
    // The click handlers always read the current event for their slot.
    sealed class EventRow
    {
        readonly Browser owner;
        readonly RectTransform box,info,normal,elite;
        readonly Image rim,fill,edge,map,icon;
        readonly TMP_Text title,mapName,dates,source,unavailable;
        Event entry;
        BossType type;
        bool playable;
        public EventRow(Browser owner)
        {
            this.owner=owner;
            box=Tint(owner.content,0,0,1584,102,Rim);
            rim=box.GetComponent<Image>();
            Tint(box,0,0,1578,96,Ink);
            fill=Tint(box,0,0,1572,90,Dark).GetComponent<Image>();
            if(frame || frameGold){
                edge=Rect("Leaderboard frame",box,0,0,1584,102).gameObject.AddComponent<Image>();
                edge.raycastTarget=false;
            }
            var row=Rect("Event",box,-80,0,1424,102);
            map=MapFrame(row,-531,0,133,82);
            icon=Rect("Boss",row,-653,0,100,94).gameObject.AddComponent<Image>();
            icon.preserveAspect=true;icon.raycastTarget=false;
            title=owner.Label(row,"",-255,20,378,40,34,Color.white,true);
            mapName=owner.Label(row,"",-255,-21,378,36,27,Gold,true);
            dates=owner.Label(row,"",137,0,375,38,25,Pale);
            source=owner.Label(row,"",458,0,249,46,28,Pale);
            normal=Badge(false);
            elite=Badge(true);
            unavailable=owner.Label(box,"Unavailable",726,0,111,60,18,Coral);
            Hit(box,"Inspect event",-58,0,1452,96,Inspect);
            info=owner.ButtonAt(box,S.InfoBtn,"",Inspect,726,0,78,78);
        }
        RectTransform Badge(bool hard){
            var badge=Tint(box,586,0,144,38,hard?new Color32(87,43,139,255):new Color32(12,83,78,255));
            Art(badge,S.TickGreenIcon,-50,1,32,32);
            owner.Label(badge,hard?"Elite":"Normal",17,1,100,31,22,hard?Gold:Mint);
            return badge;
        }
        public void Bind(Event e,int index)
        {
            if(entry==e)return;
            entry=e;
            box.anchoredPosition=new Vector2(0,ViewHeight/2-RowHeight/2-index*RowHeight);
            bool focus=e.id==ArchiveMod.Selected?.id;
            rim.color=focus?Gold:Rim;
            fill.color=focus?new Color32(28,111,162,255):Dark;
            if(edge){
                var sprite=focus&&frameGold?frameGold:frame;
                edge.enabled=sprite!=null;
                edge.sprite=sprite;
                if(sprite)edge.type=sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
            }
            bool hasMap=GameData.Instance.mapSet.TryGetMapDetails(e.map,out var details) && details!=null;
            map.enabled=hasMap;
            if(hasMap)map.SetSprite(details.mapSprite);
            playable=hasMap && Enum.TryParse(e.boss,true,out type);
            icon.enabled=playable;
            if(playable)icon.SetSprite(GameData.Instance.bosses.GetBossData(type).eventIcon);
            info.gameObject.SetActive(playable);
            unavailable.gameObject.SetActive(!playable);
            title.text=e.Title;mapName.text=e.MapName;dates.text=e.Dates;
            source.text=Source(e);source.color=SourceColor(e);
            owner.completions.TryGetValue(e.id,out var won);
            normal.gameObject.SetActive(won.Normal);
            elite.gameObject.SetActive(won.Elite);
            normal.anchoredPosition=new Vector2(586,won.Elite?21:0);
            elite.anchoredPosition=new Vector2(586,won.Normal?-21:0);
        }
        void Inspect(){
            if(!playable || !owner.Visible || owner.view!=ArchiveView.List)return;
            owner.preview=entry;
            owner.notice=null;
            if(ArchiveMod.Ranked.Value && RankStore.Get(entry,owner.elite)==null)owner.elite=!owner.elite;
            owner.view=ArchiveView.Event;
            owner.Bind(entry,type);
            owner.Render();
        }
    }
    void SetRanked(bool value)
    {
        ArchiveMod.Ranked.Value=value;
        MelonLoader.MelonPreferences.Save();
        notice=null;
        if(value){
            category=0;
            if(year!=0 && !ArchiveMod.Events.Any(e=>e.LocalStart.Year==year && RankStore.Available(e)))year=0;
        }
        if(view==ArchiveView.List){
            Filter();
        }else Render();
    }
    void RankedDetails(Event e,BossType type)
    {
        var board=RankStore.Get(e,elite);
        var box=panel;
        var card=Tint(box,0,-102,1180,273,Ink);
        Label(card,"Historical Ranked",0,97,920,56,37,Gold);
        if(board==null){
            Label(card,"No archived solo results on this difficulty",0,18,1032,62,33,Color.white);
            Label(card,"Choose another difficulty or return to standard play.",0,-50,1060,48,26,Pale);
        }else{
            var scores=RankStore.Read(Il2CppAssets.Scripts.Unity.Game.Player?.ID,board);
            Label(card,e.Score(elite)+" · Solo · "+ArchiveRewards.PrizeStatus(board),0,49,991,42,27,Pale);
            int last=board.Rows.Length;
            var cutoff=board.Thousandth??board.Rows[^1];
            void Stat(int x,string title,string result,Color color){
                var field=Tint(card,x,-46,371,122,Dark);
                Label(field,title,0,26,346,40,24,Pale);
                Label(field,result,0,-19,342,51,30,color);
            }
            Stat(-382,"#1 · "+board.Rows[0].Name,board.Rows[0].Display(board.Mode),Gold);
            Stat(0,board.Thousandth!=null?"#1,000 cutoff · Partial":last==1000?"Top 1,000 cutoff":"Partial · Top "+last,
                cutoff.Display(board.Mode),Color.white);
            Stat(382,scores==null?"Personal best":"Best · "+board.Placement(scores.Best),
                scores==null?"No run yet":scores.Best.Display(board.Mode),Mint);
            ButtonAt(box,S.BlueBtnLong,"Leaderboard",()=>{
                rankings=new RankPanel(overlay,screen.startBossEventBtnTxt,e,board,scores);
            },-33,-300,379,82);
            ButtonAt(box,S.GreenBtnLong,"Start ranked",()=>Play(e,type,false),392,-300,389,82);
        }
        ButtonAt(box,S.BlueBtnLong,"Standard",()=>SetRanked(false),-424,-300,332,82);
        Label(box,notice??"Local comparison · No powers, Instas, Double Cash or Fast Track",0,-365,1150,38,23,notice==null?Pale:Coral);
    }
    void Details(Event e)
    {
        var box=panel;
        if(!Available(e,out var type)){
            Label(box,"Unavailable on this version",0,0,741,80,40,Coral);return;
        }
        var data=GameData.Instance.bosses.GetBossData(type);
        var r=elite?e.elite:e.normal;
        void Mode(bool hard){
            elite=hard;notice=null;
            Bind(e,type);
            Render();
        }
        Label(box,e.Title,-392,342,404,65,41,Color.white,true);
        ButtonAt(box,!elite?S.YellowBtnLong:S.BlueBtnLong,"Normal",()=>Mode(false),-62,342,221,71);
        ButtonAt(box,elite?S.PurpleBtnLong:S.BlueBtnLong,"Elite",()=>Mode(true),160,342,195,71);
        Check(box,"Rewards",ArchiveMod.Rewards,402,342,231);
        var head=Tint(box,0,194,1190,183,Ink);
        var portrait=Rect("Portrait",head,-487,0,204,199).gameObject.AddComponent<Image>();
        portrait.SetSprite(elite?data.elitePortrait:data.normalPortrait);
        portrait.preserveAspect=true;portrait.raycastTarget=false;
        MapImage(head,e,-248,0,235,151);
        Label(head,e.MapName,128,57,459,49,39,Color.white,true);
        string mode=r?.mode switch{"Clicks"=>"CHIMPS","DoubleMoabHealth"=>"Double HP MOABs",
            "AlternateBloonsRounds"=>"Alternate Bloons Rounds","HalfCash"=>"Half Cash",_=>r?.mode};
        Label(head,r==null?"Standard Boss Challenge":r.difficulty+" · "+mode,128,13,459,38,27,Pale,true);
        if(r!=null){
            Art(head,S.LivesIcon2,-78,-42,44,44);
            Label(head,r.lives.ToString(),10,-42,110,43,30,Color.white,true);
            Art(head,S.CoinIcon,107,-42,44,44);
            Label(head,r.startingCash.ToString("N0",CultureInfo.InvariantCulture),244,-42,204,43,30,Color.white,true);
        }else Label(head,Source(e),128,-42,459,43,29,Coral,true);
        Art(head,S.ChallengeRulesBtn,485,15,118,118);
        Label(head,"Rules",485,-56,156,43,30,Color.white);
        Hit(head,"Challenge rules",485,0,166,166,()=>OpenRules(e,type));
        if(r!=null){
            Art(box,S.BossBoostIcon,-501,67,48,48);
            Label(box,$"Boss HP {r._bloonModifiers.healthMultipliers.boss*100:0.#}%",-332,67,272,43,26,Color.white,true);
            Art(box,S.FasterBossIcon,-149,67,48,48);
            Label(box,$"Boss speed {r._bloonModifiers.bossSpeedMultiplier*100:0.#}%",39,67,302,43,26,Color.white,true);
            Art(box,S.ParagonLimitIcon,255,67,48,48);
            Label(box,r.maxParagons>=99?"No paragon cap":"Paragons "+r.maxParagons,429,67,277,43,26,Color.white,true);
        }else Label(box,"Map only · Standard challenge rules",0,67,960,43,26,Coral);
        if(ArchiveMod.Ranked.Value && RankStore.Available(e)){
            RankedDetails(e,type);
            return;
        }
        var enabled=ArchiveMod.Rewards.Value;
        Label(box,enabled?"Rewards":"Rewards · Off",0,13,590,50,35,enabled?Gold:Color.white);
        bool collection=ArchiveRewards.CollectionActive;
        for(int tier=1;tier<=5;tier++)Tier(box,e,tier,type,collection);
        Label(box,notice??(enabled?"Once per tier, event and difficulty":"Enable Rewards to earn the items shown"),
            0,-243,1130,35,24,notice!=null?Coral:enabled?Mint:Pale);
        bool canRank=RankStore.Available(e);
        bool recover=ArchiveResume.CanRecover(screen,e,type);
        int count=2+(canRank?1:0)+(recover?1:0);
        int spacing=count==4?291:384;
        int x=-(count-1)*spacing/2;
        void ActionButton(string sprite,string title,Action click){
            ButtonAt(box,sprite,title,click,x,-305,spacing-25,84);
            x+=spacing;
        }
        ActionButton(S.GreenBtnLong,"Co-op",()=>Play(e,type,true));
        if(canRank)ActionButton(S.BlueBtnLong,"Ranked",()=>SetRanked(true));
        if(recover)ActionButton(S.BlueBtnLong,"Restore rules",()=>ConfirmRecovery(e,type));
        ActionButton(S.GreenBtnLong,"Start",()=>Play(e,type,false));
        Label(box,"Private co-op · Choose the same event and difficulty on each PC",0,-366,1116,32,22,Pale);
    }

    void ConfirmRecovery(Event e,BossType type)
    {
        if(dropdown || !Visible || !ArchiveResume.CanRecover(screen,e,type))return;
        var save=screen.selectedChallengeSave;
        dropdown=Rect("Restore archive rules",panel,0,0,1280,804);
        var dim=Hit(dropdown,"Dismiss recovery",0,0,6000,3200,CloseMenu);
        dim.color=new Color32(0,15,41,195);
        var box=Art(dropdown,S.MainBGPanelBlue,0,0,1040,494,true);
        Label(box,"Restore rules?",0,174,931,64,44,Gold);
        Label(box,e.Title+" · "+e.MapName+" · Round "+save.round,0,105,946,58,34,Color.white);
        Label(box,"This save has no archive ID. Only continue if you started this event.",0,37,953,48,26,Pale);
        Label(box,"Uses the saved difficulty. Future saves will keep these rules.",0,-13,941,48,26,Pale);
        Label(box,"Standard archive play · No ranked prize",0,-66,930,46,26,Gold);
        ButtonAt(box,S.BlueBtnLong,"Cancel",CloseMenu,-200,-153,338,87);
        ButtonAt(box,S.GreenBtnLong,"Load with rules",()=>{
            CloseMenu();
            if(screen.selectedChallengeSave?.Pointer!=save.Pointer || !ArchiveResume.CanRecover(screen,e,type)){
                notice="Save changed. Reopen the event.";Render();return;
            }
            ArchiveResume.Recover(screen,e);
        },190,-153,379,87);
    }

    void Tier(Transform host,Event e,int tier,BossType type,bool collection)
    {
        var plan=RewardPlan.For(tier,elite,collection);
        int status=ArchiveRewards.Status(e,elite,tier);
        var card=Tint(host,(tier-3)*235,-118,223,207,status==1?Mint:Rim);
        Tint(card,0,0,215,199,Teal);
        Label(card,"Tier "+tier,0,79,135,37,25,Color.white);
        for(int s=0;s<5;s++){
            var star=Art(card,S.Star,(s-2)*27,51,23,23);
            star.GetComponent<Image>().color=s<tier?new Color32(194,241,255,255):Dark;
        }
        int ix=plan.Trophies>0?-48:0;
        var money=Rect("Monkey Money",card,ix,17,56,37).gameObject.AddComponent<Image>();
        money.raycastTarget=false;
        money.preserveAspect=true;
        new MonkeyMoneyLoot(plan.Money).ApplySprite(money);
        Label(card,plan.Money.ToString(),ix,-6,68,31,23,Color.white);
        if(plan.Trophies>0){
            Art(card,S.TrophyIcon,48,18,42,42);
            Label(card,plan.Trophies.ToString(),48,-6,59,31,23,Color.white);
        }
        if(plan.Power!=null)Art(card,plan.Power switch{
            "CashDrop"=>S.CashDropIcon,"MoabMine"=>S.MoabMineIcon,
            "BananaFarmer"=>S.BananaFarmerIcon,"SuperMonkeyStorm"=>S.SuperMonkeyStormIcon,
            "MonkeyBoost"=>S.MonkeyBoostIcon,_=>S.TechbotIcon},
            plan.Insta>0?-48:0,plan.Badge?-45:-53,49,49);
        if(plan.Insta>0){
            Art(card,plan.Insta==2?S.InstaRandomTier2:plan.Insta==3?S.InstaRandomTier3:S.InstaRandomTier4,48,-48,46,46);
            Label(card,"x1",66,-62,36,25,17,Color.white);
        }
        if(plan.Badge){
            var badge=Rect("Boss medal",card,0,-52,44,44).gameObject.AddComponent<Image>();
            var info=GameData.Instance.bosses.GetBossData(type);
            badge.SetSprite(elite?info.eliteBadgeIcon:info.normalBadgeIcon);
            badge.preserveAspect=true;badge.raycastTarget=false;
            if(plan.Collection>0)Label(card,"+"+plan.Collection+" CE",0,-84,132,26,18,Gold);
        }
        if(status==1)Art(card,S.TickGreenIcon,82,77,40,40);
        else if(status<0)Label(card,"!",82,77,31,38,30,Coral);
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
            if(ArchiveMod.Ranked.Value && RankStore.Get(e,elite)!=null)ArchiveMod.RankedRules(dcm);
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
            if(coop){
                ArchiveMod.PrepareCoop(e);
                screen.CoopChallengeClicked();
            }
            else screen.StartChallengeClicked();
        }finally{launching=false;}
    }

    internal static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
    {
        var obj=new GameObject(name,Il2CppType.Of<RectTransform>());
        var t=obj.GetComponent<RectTransform>();
        t.SetParent(parent,false);
        obj.layer=parent.gameObject.layer;
        t.anchorMin=t.anchorMax=t.pivot=new Vector2(.5f,.5f);
        t.anchoredPosition=new Vector2(x,y); t.sizeDelta=new Vector2(width,height);
        return t;
    }
    internal static RectTransform Art(Transform parent,string sprite,float x,float y,float w,float h,bool sliced=false)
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
