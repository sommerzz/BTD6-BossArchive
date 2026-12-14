namespace BossArchive;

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
