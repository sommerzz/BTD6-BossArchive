namespace BossArchive;

using System;

// Keep the position in rows so input is independent of screen resolution.
internal sealed class ArchiveScroll
{
    public const int VisibleRows=5;
    public const int PoolSize=VisibleRows+3;
    const float RowsPerNotch=.35f,MaxWheelTravel=2f;
    public float Offset {get;private set;}
    public int Limit {get;private set;}
    public int First=>Math.Max(0,Math.Min((int)Offset-1,Limit+VisibleRows-PoolSize));
    float target;

    public void Reset(int count,float offset)
    {
        Limit=Math.Max(0,count-VisibleRows);
        Offset=target=Math.Clamp(offset,0,Limit);
    }
    public void Wheel(float delta)
    {
        if(delta==0 || !float.IsFinite(delta))return;
        float move=-Math.Clamp(delta,-3f,3f)*RowsPerNotch;
        if((target-Offset)*move<0)target=Offset;
        // Bound the distance still to travel after a fast wheel gesture.
        float pending=Math.Clamp(target+move-Offset,-MaxWheelTravel,MaxWheelTravel);
        target=Math.Clamp(Offset+pending,0,Limit);
    }
    public void Page(int direction)=>target=Math.Clamp(target+direction*VisibleRows,0,Limit);
    public bool Advance(float seconds)
    {
        if(Offset==target || seconds<=0 || !float.IsFinite(seconds))return false;
        float next=target+(Offset-target)*MathF.Exp(-16f*seconds);
        Offset=Math.Abs(next-target)<.001f || next==Offset?target:next;
        return true;
    }
}

// The archive's list and event pages share one native menu. A review opened
// directly by Start Boss Challenge goes back to the challenge screen.
internal enum ArchiveView { List, Event, Review }
internal sealed record ArchiveLocation(string PreviewId,int Category,int Year,int Boss,
    float Offset,bool Elite,string SelectedId,bool SelectedElite,ArchiveView View)
{
    public bool BackToList=>View==ArchiveView.Event;
}

internal sealed class ArchiveNavigation
{
    public ArchiveLocation Pending { get; private set; }
    bool openingChallenge;

    public void Suspend(ArchiveLocation location)
    {
        // Entering a second child must not overwrite the original selection.
        Pending??=location;
    }
    public void Clear()
    {
        Pending=null;
        openingChallenge=false;
    }
    public enum Step { None, Wait, OpenChallenge, Restore }
    public Step Next(bool bossIsTop,bool busy,bool challengeVisible)
    {
        if(Pending==null)return Step.None;
        if(!bossIsTop || busy)return Step.Wait;
        if(challengeVisible)return Step.Restore;
        if(openingChallenge)return Step.Wait;
        openingChallenge=true;
        return Step.OpenChallenge;
    }
}
