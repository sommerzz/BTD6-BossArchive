using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace BossArchive;

// Per-run notifications are independent of the permanent claim ledger.
internal sealed class TierNotices
{
    readonly System.Collections.Generic.HashSet<int> seen=new();
    public bool First(int tier)=>tier is >=1 and <=5 && seen.Add(tier);
    public static bool UsePlayOn(int tier,bool coop,bool awarded)=>
        awarded && !coop && tier is >=1 and <5;
}

// Keep the UI and grant path on the same tables.
internal sealed record RewardPlan(int Money,int Trophies,string Power,int Insta,bool Badge,int Collection)
{
    public static RewardPlan Placement(int bracket,bool elite)=>bracket switch{
        10=>new(500,elite?40:30,"CashDrop",4,false,0),
        50=>new(450,elite?30:25,"CashDrop",3,false,0),
        100=>new(400,elite?25:20,null,3,false,0),
        1000=>new(300,elite?15:10,null,2,false,0),
        _=>null
    };
    public string Prize=>$"{Money} MM · {Trophies} trophies · T{Insta} Insta"+(Power==null?"":" · Cash Drop");

    public static RewardPlan For(int tier,bool elite,bool collection)
    {
        if(tier is <1 or >5)throw new ArgumentOutOfRangeException(nameof(tier));
        int money=tier switch{1 or 2=>50,3=>75,4=>100,_=>125};
        int trophies=tier switch{3 when elite=>5,4=>elite?15:5,5=>elite?50:25,_=>0};
        string power=tier switch{
            3=>elite?"CashDrop":"MoabMine",
            4=>elite?"SuperMonkeyStorm":"BananaFarmer",
            5=>elite?"MonkeyBoost":"TechBot",_=>null};
        return new(money*(elite?2:1),trophies,power,tier<4?0:tier-(elite?1:2),
            tier==5,tier==5 && collection?(elite?70:35):0);
    }
}

internal static class ClaimLedger
{
    // One shared claim across all placement brackets, separate from the five tier claims.
    public static string PlacementKey(string profile,string id,bool elite)=>Key(profile,"ranked/"+id,elite,5);
    public static string Key(string profile,string id,bool elite,int tier)
    {
        if(string.IsNullOrWhiteSpace(profile)||string.IsNullOrEmpty(id)||tier is <1 or >5)
            throw new ArgumentException("Missing reward identity");
        var bytes=Encoding.UTF8.GetBytes(profile+"\0"+id+"\0"+(elite?"E":"N")+tier);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
    // A failed/partial grant must never automatically repeat a wallet operation.
    public static bool Reserve(string directory,string key)
    {
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,key+".claim");
        try{
            using var s=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            s.WriteByte(0);
            s.Flush(true);
            return true;
        }catch(IOException) when(File.Exists(file)){return false;}
    }
    public static void Complete(string directory,string key)=>
        File.WriteAllBytes(Path.Combine(directory,key+".claim"),new byte[]{1});
    public static int Status(string directory,string key)
    {
        var path=Path.Combine(directory,key+".claim");
        if(!File.Exists(path))return 0;
        try{return File.ReadAllBytes(path) is {Length:1} b && b[0]==1?1:-1;}
        catch(IOException){return -1;}
        catch(UnauthorizedAccessException){return -1;}
    }
}
