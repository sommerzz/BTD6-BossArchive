using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BossArchive;

// A profile-bound, add-only set. No player names, save paths or reward objects.
// Each event/difficulty has five paid bits, five interrupted bits and one win bit.
// A separate hash uses the first claim bit for placement, preserving the BA1 format.
internal sealed class ProgressCopy
{
    const int Win=1<<10, TierFive=1<<4, Paid=31, RecordBytes=14, TagBytes=16;
    const int MaxChars=16384;
    const string Prefix="BA1.";
    readonly SortedDictionary<string,int> records=new(StringComparer.Ordinal);
    readonly string profile;
    readonly byte[] owner;
    public int Count=>records.Count;
    public ProgressCopy(string profile)
    {
        if(string.IsNullOrWhiteSpace(profile))throw new ArgumentException("Missing player ID");
        this.profile=profile;
        owner=SHA256.HashData(Encoding.UTF8.GetBytes("BossArchive/v1/"+profile))[..TagBytes];
    }

    void Add(string id,int flags)
    {
        if(flags==0)return;
        records.TryGetValue(id,out var old);
        flags|=old;
        // A confirmed payment on either device takes precedence over a reservation.
        records[id]=flags & ~((flags & Paid)<<5);
    }

    public string Encode()
    {
        int length=2*TagBytes+RecordBytes*Count;
        if(Prefix.Length+4*((length+2)/3)>MaxChars)throw new InvalidDataException("Progress copy is full");
        var data=new byte[length];
        owner.CopyTo(data,0);
        int cursor=TagBytes;
        foreach(var (id,flags) in records){
            Convert.FromHexString(id).CopyTo(data,cursor);
            data[cursor+12]=(byte)flags;
            data[cursor+13]=(byte)(flags>>8);
            cursor+=RecordBytes;
        }
        SHA256.HashData(data.AsSpan(0,cursor))[..TagBytes].CopyTo(data,cursor);
        return Prefix+Convert.ToBase64String(data);
    }

    public bool Merge(string text)
    {
        if(text==null || text.Length>MaxChars || !text.StartsWith(Prefix,StringComparison.Ordinal))return false;
        byte[] data;
        try{data=Convert.FromBase64String(text[Prefix.Length..]);}
        catch(FormatException){return false;}
        int end=data.Length-TagBytes;
        if(end<TagBytes || (end-TagBytes)%RecordBytes!=0 ||
           !data.AsSpan(0,TagBytes).SequenceEqual(owner) ||
           !data.AsSpan(end).SequenceEqual(SHA256.HashData(data.AsSpan(0,end)).AsSpan(0,TagBytes)))return false;
        // Validate the whole payload before allowing it to change the union.
        for(int pos=TagBytes;pos<end;pos+=RecordBytes)
            if(data[pos+13]>7)return false;
        for(int pos=TagBytes;pos<end;pos+=RecordBytes)
            Add(Convert.ToHexString(data.AsSpan(pos,12)),data[pos+12] | (data[pos+13]<<8));
        return true;
    }

    // Only locally known event IDs can generate file names. Imported records
    // only mark existing progress and never call any of the game's loot APIs.
    public int MergeLocal(string directory,Event[] events)
    {
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(Directory.Exists(directory))
            foreach(string file in Directory.EnumerateFiles(directory))files.Add(Path.GetFileName(file));
        int imported=0;
        int MergeClaim(string key,int bit,int remote)
        {
            int status=files.Contains(key+".claim")?ClaimLedger.Status(directory,key):0;
            if(status==1)return bit;
            if(status<0)return bit<<5;
            if((remote & (bit | (bit<<5)))!=0){
                if(!ClaimLedger.Reserve(directory,key))throw new IOException("Cannot import claim");
                if((remote & bit)!=0)ClaimLedger.Complete(directory,key);
                imported++;
            }
            return 0;
        }
        foreach(var e in events){
            if(string.IsNullOrWhiteSpace(e.id))continue;
            for(int mode=0;mode<2;mode++){
                bool elite=mode==1;
                string finalKey=ClaimLedger.Key(profile,e.id,elite,5);
                string id=finalKey[..24];
                records.TryGetValue(id,out int remote);
                bool won=files.Contains(finalKey+".clear");
                int local=won?Win:0;
                for(int tier=1;tier<=5;tier++){
                    string key=tier==5?finalKey:ClaimLedger.Key(profile,e.id,elite,tier);
                    local|=MergeClaim(key,1<<(tier-1),remote);
                }
                // A legacy tier 5 payment proves a clear even if this device
                // already has an interrupted claim. Leave that claim untouched.
                if(!won && ((remote & Win)!=0 ||
                   ((remote & TierFive)!=0 && (local & (TierFive<<5))!=0))){
                    ArchiveProgress.Record(directory,profile,e.id,elite,5);
                    local|=Win;
                    imported++;
                }
                Add(id,local);
                string prizeKey=ClaimLedger.PlacementKey(profile,e.id,elite);
                string prizeId=prizeKey[..24];
                records.TryGetValue(prizeId,out int prize);
                Add(prizeId,MergeClaim(prizeKey,1,prize));
            }
        }
        return imported;
    }
}
