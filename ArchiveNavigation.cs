namespace BossArchive;

// Input.mouseScrollDelta can report fractions of a notch or an entire burst.
// Drop excess movement instead of continuing to turn pages after scrolling stops.
internal sealed class WheelPaging
{
    float amount;
    long lastInput,ready;
    public void Reset(){amount=0;lastInput=ready=0;}
    public int Read(float delta,long now)
    {
        if(delta==0 || now<ready || !float.IsFinite(delta))return 0;
        if(now-lastInput>700 || delta*amount<0)amount=0;
        lastInput=now;
        amount+=delta;
        if(System.Math.Abs(amount)<2f)return 0;
        amount=0;
        ready=now+320;
        return delta<0?1:-1;
    }
}

// The archive's list and event pages share one native menu. A review opened
// directly by Start Boss Challenge goes back to the challenge screen.
internal enum ArchiveView { List, Event, Review }
internal sealed record ArchiveLocation(string PreviewId,int Category,int Year,int Boss,
    int Page,bool Elite,string SelectedId,bool SelectedElite,ArchiveView View)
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
