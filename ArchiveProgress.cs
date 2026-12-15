using System.IO;

namespace BossArchive;

// A clear and a payout have separate lifetimes. A .clear file must never
// reserve a reward or prevent the player from earning it on another run.
internal static class ArchiveProgress
{
    public static bool Cleared(string directory,string profile,string eventId,bool elite)
    {
        if(string.IsNullOrWhiteSpace(profile) || string.IsNullOrEmpty(eventId))return false;
        var key=ClaimLedger.Key(profile,eventId,elite,5);
        // Older builds only recorded successful tier 5 claims.
        return File.Exists(Path.Combine(directory,key+".clear")) || ClaimLedger.Status(directory,key)==1;
    }

    public static void Record(string directory,string profile,string eventId,bool elite,int tier)
    {
        if(tier!=5 || string.IsNullOrWhiteSpace(profile) || string.IsNullOrEmpty(eventId))return;
        var path=Path.Combine(directory,ClaimLedger.Key(profile,eventId,elite,5)+".clear");
        Directory.CreateDirectory(directory);
        using var marker=File.Open(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read);
    }
}
