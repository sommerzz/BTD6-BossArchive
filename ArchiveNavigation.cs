namespace BossArchive;

// The game owns the entire child menu stack. Only the archive overlay is
// missing from it. Preserve that one level across native menu replacement.
internal sealed record ArchiveLocation(string PreviewId,int Category,int Year,int Boss,
    int Page,bool Elite,string SelectedId,bool SelectedElite);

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
