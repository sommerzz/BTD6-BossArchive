using System;
using System.Collections.Generic;
using UnityEngine;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Il2CppAssets.Scripts.Unity.UI_New.Main.HeroSelect;

namespace BossArchive;

// These controls live on the persistent foreground canvas. Do not reparent them
// under the short-lived archive panel or replace their native click handlers.
internal sealed class ArchiveControls
{
    sealed class Placement
    {
        readonly RectTransform rect;
        readonly Vector3 position,scale;
        readonly Bounds bounds;
        readonly Canvas canvas;
        public Placement(RectTransform control)
        {
            rect=control;
            position=rect.anchoredPosition3D;
            scale=rect.localScale;
            bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(rect,rect);
            canvas=rect.GetComponentInParent<Canvas>()?.rootCanvas;
        }
        public void Restore()
        {
            if(!rect)return;
            rect.localScale=scale;
            rect.anchoredPosition3D=position;
        }
        public void Align(Vector2 target,float width,float height)
        {
            Camera cam=CameraFor(canvas);
            var center=rect.TransformPoint(bounds.center);
            var current=RectTransformUtility.WorldToScreenPoint(cam,center);
            var corner=RectTransformUtility.WorldToScreenPoint(cam,rect.TransformPoint(bounds.max));
            float w=2*Math.Abs(corner.x-current.x),h=2*Math.Abs(corner.y-current.y);
            if(w<1 || h<1)return;
            float factor=Math.Min(width/w,height/h);
            if(Math.Abs(factor-1)>.002f){
                rect.localScale*=factor;
                center=rect.TransformPoint(bounds.center);
            }
            if(RectTransformUtility.ScreenPointToWorldPointInRectangle(rect,target,cam,out var point))
                rect.position+=point-center;
        }
    }
    readonly Dictionary<IntPtr,Placement> moved=new();
    static Camera CameraFor(Canvas c)=>c && c.renderMode!=RenderMode.ScreenSpaceOverlay?c.worldCamera:null;

    public void Restore()
    {
        foreach(var item in moved.Values)item.Restore();
        moved.Clear();
    }
    public void Align(BossEventScreen screen,RectTransform row)
    {
        var fg=CommonForegroundScreen.instance;
        if(!row || !fg){Restore();return;}
        var cam=CameraFor(row.GetComponentInParent<Canvas>()?.rootCanvas);
        Vector2 Pixel(float x,float y)=>RectTransformUtility.WorldToScreenPoint(cam,row.TransformPoint(new Vector3(x,y,0)));
        var origin=Pixel(0,0);
        float unitX=Math.Abs(Pixel(100,0).x-origin.x)/100;
        float unitY=Math.Abs(Pixel(0,100).y-origin.y)/100;
        if(unitX<.01f || unitY<.01f)return;
        void Move(Component c,int x,int y,int w,int h){
            if(!c || !c.gameObject.activeInHierarchy)return;
            var rect=c.GetComponent<RectTransform>();
            if(!rect)return;
            if(!moved.TryGetValue(rect.Pointer,out var placement)){
                placement=new Placement(rect);
                moved.Add(rect.Pointer,placement);
            }
            placement.Align(Pixel(x,y),w*unitX,h*unitY);
        }
        Component hero=fg.changeHeroButton;
        if(fg.changeHeroButtonBtn && (!hero || hero.transform.IsChildOf(fg.changeHeroButtonBtn.transform)))
            hero=fg.changeHeroButtonBtn;
        Move(hero,-321,0,138,94);
        void PlaceSettings(CommonForegroundExtraSettings settings){
            if(!settings || !settings.gameObject.activeInHierarchy)return;
            var cash=settings.doubleCashToggle;
            var fast=settings.fastTrackToggle;
            bool both=cash && fast && cash.gameObject.activeInHierarchy && fast.gameObject.activeInHierarchy;
            Move(cash,321,both?23:0,119,43);
            Move(fast,321,both?-23:0,119,43);
        }
        PlaceSettings(fg.extraSettings);
        if(screen.extraSettings && screen.extraSettings!=fg.extraSettings)PlaceSettings(screen.extraSettings);
    }
}
