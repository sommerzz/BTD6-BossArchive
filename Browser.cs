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
    RectTransform overlay,panel,detail;
    TMP_Text caption;
    readonly string[] sources={"Open Data","Wiki","Map only"};
    readonly string[] tabs={"Event rules","Recreated","Map only"};
    readonly string[] bosses=Enum.GetNames<BossType>();
    int category,page,year,boss=-1,pages;
    const int Size=5;
    static readonly Color Gold=new Color32(255,222,95,255),Pale=new Color32(182,231,255,255),
        Coral=new Color32(255,166,113,255),Mint=new Color32(140,255,160,255);
    public bool Visible=>overlay && overlay.gameObject.activeInHierarchy;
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
        string title=e==null?"Boss Archive":e.Title+" · "+tabs[Array.IndexOf(sources,e.source)];
        if(caption.text!=title)caption.text=title;
    }
    public void Dispose(){if(root){root.gameObject.SetActive(false);UObject.Destroy(root.gameObject);}}
    public void Hide(){
        if(overlay){overlay.gameObject.SetActive(false);UObject.Destroy(overlay.gameObject);}
        overlay=panel=detail=null;
    }
    public void Back(){
        if(detail){detail.gameObject.SetActive(false);UObject.Destroy(detail.gameObject);detail=null;}
        else Hide();
    }
    void Show()
    {
        if(Visible)return;
        root.SetAsLastSibling();
        overlay=Rect("Archive shade",root,0,0,6000,3200);
        var shade=overlay.gameObject.AddComponent<Image>();
        shade.color=new Color32(0,18,48,214);
        shade.raycastTarget=true;
        Render();
    }
    void Tab(int t){category=t;page=year=0;boss=-1;Render();}
    void Page(int delta){
        int next=Math.Clamp(page+delta,0,pages-1);
        if(next==page)return;
        page=next;Render();
    }
    public void Keyboard(){
        if(detail)return;
        float wheel=Input.mouseScrollDelta.y;
        if(wheel<0 || Input.GetKeyDown(KeyCode.RightArrow))Page(1);
        else if(wheel>0 || Input.GetKeyDown(KeyCode.LeftArrow))Page(-1);
    }
    public void Render()
    {
        if(!Visible||detail)return;
        if(panel){panel.gameObject.SetActive(false);UObject.Destroy(panel.gameObject);}
        panel=Art(overlay,S.MainBGPanelBlue,0,0,1610,974,true);
        var all=ArchiveMod.Events;
        var group=all.Where(e=>e.source==sources[category]).ToArray();
        var years=new[]{0}.Concat(group.Select(e=>e.LocalStart.Year).Distinct().OrderByDescending(y=>y)).ToArray();
        var list=group.Where(e=>(year==0||e.LocalStart.Year==year)&&(boss<0||
            bosses[boss].Equals(e.boss,StringComparison.OrdinalIgnoreCase))).ToArray();
        pages=Math.Max(1,(list.Length+Size-1)/Size);
        page=Math.Min(page,pages-1);
        Label(panel,"Boss Archive",-515,431,465,86,65,Color.white,true);
        ButtonAt(panel,S.BlueBtnLong,year==0?"All years":year.ToString(),()=>{
            year=years[(Array.IndexOf(years,year)+1)%years.Length];page=0;Render();
        },95,430,245,74);
        ButtonAt(panel,S.BlueBtnLong,boss<0?"All bosses":bosses[boss],()=>{
            boss=boss==bosses.Length-1?-1:boss+1;page=0;Render();
        },409,430,355,74);
        ButtonAt(panel,S.CloseBtn,"",Hide,754,449,94,94);
        for(int i=0;i<3;i++){
            int k=i;
            ButtonAt(panel,k==category?S.YellowBtnLong:S.BlueBtnLong,
                tabs[k]+"  ("+all.Count(e=>e.source==sources[k])+")",()=>Tab(k),-492+k*492,341,480,76);
        }
        Label(panel,category switch{
            0=>"BTD6 Open Data  •  Normal & Elite event rules  •  Local times",
            1=>"Recreated from Bloons Wiki  •  Some rules and custom rounds may differ",
            _=>"No event rules available  •  Standard Boss Challenge on the original map"
        },0,278,1470,44,30,category==0?Mint:category==1?Gold:Coral);
        if(list.Length==0)Label(panel,"No matches. Try another year or boss.",0,-30,1300,95,45,Color.white);
        for(int i=0;i<Size && page*Size+i<list.Length;i++) Row(list[page*Size+i],192-i*126);
        ButtonAt(panel,S.BlueBtnLong,"Refresh",()=>{ArchiveMod.UpdateList();Render();},-633,-406,228,68);
        Label(panel,ArchiveMod.Status,-358,-405,289,58,24,Pale,true);
        ButtonAt(panel,S.BlueBtn,"<",()=>Page(-1),-160,-401,86,73);
        Label(panel,(page+1)+" / "+pages,0,-402,218,60,38,Color.white);
        ButtonAt(panel,S.BlueBtn,">",()=>Page(1),160,-401,86,73);
        if(ArchiveMod.Selected!=null)ButtonAt(panel,S.YellowBtnLong,"Clear selection",()=>{
            ArchiveMod.ResetSelection();Hide();
        },540,-405,385,70);
        else Label(panel,"Private co-op: pick the same event on every PC",482,-405,490,60,23,Pale);
    }

    void Row(Event e,int y)
    {
        var row=Art(panel,S.BlueInsertPanel,0,y,1510,120,true);
        var map=GameData.Instance.mapSet;
        bool found=map.TryGetMapDetails(e.map,out var details) && details!=null;
        if(found){
            var preview=Rect("Map",row,-621,0,229,106).gameObject.AddComponent<Image>();
            preview.SetSprite(details.mapSprite);
            preview.raycastTarget=false;
        }
        bool known=Enum.TryParse<BossType>(e.boss,true,out var type);
        if(known) Art(row,type switch{
            BossType.Lych=>S.LychEventIcon,BossType.Bloonarius=>S.BloonariusEventIcon,
            BossType.Vortex=>S.VortexEventIcon,BossType.Dreadbloon=>S.DreadbloonEventIcon,
            BossType.Phayze=>S.PhayzeEventIcon,BossType.Diamondback=>S.DiamondbackEventIcon,
            _=>S.BlastapopoulosEventIcon},-659,0,145,117);
        Label(row,e.Title,-282,33,403,46,35,Color.white,true);
        Label(row,e.MapName,-282,-4,403,35,29,Gold,true);
        Label(row,e.Dates,-282,-37,403,31,23,Pale,true);
        if(e.source=="Map only"){
            Label(row,"No event modifiers",110,10,355,48,30,Coral,true);
            Label(row,"Default rules",110,-28,355,36,24,Pale,true);
        }else{
            foreach(bool elite in new[]{false,true}){
                string score=e.Score(elite);
                int yy=elite?-3:31;
                if(score!="Unknown")Art(row,score=="Least Cash"?S.LeastCashIcon:
                    score=="Least Tiers"?S.LeastTiersIcon:S.StopWatch,-56,yy,32,32);
                Label(row,score+" · "+(elite?"Elite":"Normal"),139,yy,344,39,26,elite?Pale:Color.white,true);
            }
            Label(row,e.count.HasValue?e.count.Value.ToString("N0",CultureInfo.InvariantCulture)+" entries":"Entry count unavailable",117,-37,385,30,22,Pale,true);
        }
        int days=Math.Max(0,(int)(DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeMilliseconds(e.end)).TotalDays);
        Label(row,days==0?"Ended today":"Ended "+days+"d ago",414,18,220,44,26,Color.white);
        Label(row,category==0?"Event rules":category==1?"Recreated":"Map only",414,-22,215,44,24,category==0?Mint:category==1?Gold:Coral);
        if(found&&known){
            ButtonAt(row,S.GreenBtn,"Select",()=>Choose(e,type),633,0,202,82);
            var info=Rect("Show rules",row,-96,0,1250,114);
            var hit=info.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            var action=info.gameObject.AddComponent<Button>();
            action.targetGraphic=hit;
            action.onClick.AddListener((UnityAction)(()=>Details(e,type)));
        }
        else Label(row,"Unavailable",633,0,194,66,25,Coral);
    }
    void Details(Event e,BossType type)
    {
        if(detail)return;
        detail=Rect("Event details",overlay,0,0,6000,3200);
        detail.gameObject.AddComponent<Image>().color=new Color32(0,15,42,215);
        var card=Art(detail,S.MainBGPanelBlue,0,0,1320,770,true);
        Label(card,e.Title+"  ·  "+e.MapName,0,307,1120,88,54,Color.white);
        ButtonAt(card,S.CloseBtn,"",Back,608,336,84,84);
        Label(card,e.Dates+"   /   "+tabs[category],0,235,1160,52,33,Gold);
        foreach(bool hard in new[]{false,true}){
            var rule=hard?e.elite:e.normal;
            int x=hard?304:-304;
            Art(card,S.BlueInsertPanel,x,29,582,327,true);
            Label(card,hard?"Elite":"Normal",x,147,540,60,40,hard?Gold:Mint);
            if(rule==null){
                Label(card,"Standard Boss Challenge",x,41,518,56,35,Color.white);
                Label(card,"Weekly rules unavailable",x,-23,518,50,30,Coral);
                continue;
            }
            var b=rule._bloonModifiers;
            var count=rule._towers.Count(t=>!t.isHero && t.max==0);
            string mode=rule.mode=="Clicks"?"CHIMPS":rule.mode;
            string[] lines={rule.difficulty+"  /  "+mode+"  /  "+e.Score(hard),
                "$"+rule.startingCash+"    "+rule.lives+" lives    R"+rule.startRound+"–"+rule.endRound,
                $"Boss HP {b.healthMultipliers.boss*100:0.#}%    Speed {b.bossSpeedMultiplier*100:0.#}%",
                count+" banned towers    "+(rule.maxParagons>=99?"No paragon cap":rule.maxParagons+" paragons"),
                "Knowledge "+(rule.disableMK?"off":"on")+"    Selling "+(rule.disableSelling?"off":"on")};
            for(int i=0;i<lines.Length;i++)Label(card,lines[i],x,91-45*i,536,45,29,i==2?Gold:Color.white);
        }
        Label(card,"Private co-op requires everyone to select the same event and difficulty.",0,-185,1200,57,29,Pale);
        ButtonAt(card,S.GreenBtnLong,"Open Boss Challenge",()=>Choose(e,type),0,-284,584,104);
    }
    void Choose(Event e,BossType type)
    {
        if(!screen || screen.inTransitionAnimation)return;
        ArchiveMod.ResetSelection();
        screen.SelectBoss(type);
        screen.RecieveMapInfo(e.map);
        if(screen.selectedMapID!=e.map || screen.challengeBossType!=type){
            Label(panel,"This map is unavailable",0,-457,950,35,24,Coral);return;
        }
        ArchiveMod.Selected=e;
        Hide();
        Tick();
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

