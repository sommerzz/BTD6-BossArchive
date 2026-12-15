using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BossArchive;

// For time events the primary value is milliseconds. Other events use time
// to break ties. Event submission timestamps cannot be reproduced in a replay.
public sealed record RankedScore(string Name,int Tier,long Value,long Time)
{
    public int Against(RankedScore other)
    {
        int order=other.Tier.CompareTo(Tier);
        if(order==0)order=Value.CompareTo(other.Value);
        return order!=0?order:Time.CompareTo(other.Time);
    }
    public bool Valid(string mode)=>Tier>=1 && Tier<=5 && Value>=0 && Value<=int.MaxValue &&
        (Tier<5 || Value>0) && (mode=="GameTime"?Time==0:Time>=0 && Time<=int.MaxValue) &&
        Name!=null && Name.Length<=48 && !Name.Any(char.IsControl);

    public static string Duration(long ms)=>$"{ms/60000}:{ms/1000%60:00}.{ms%1000:000}";
    public static string Format(string mode,long value)=>mode switch{
        "LeastCash"=>"$"+value.ToString("N0",CultureInfo.InvariantCulture),
        "LeastTiers"=>value+(value==1?" tier":" tiers"),
        _=>Duration(value)
    };
    public string Display(string mode)=>(Tier<5?$"T{Tier} · ":"")+Format(mode,Value)+
        (Time>0?" · "+Duration(Time):"");
}

public sealed record RankBoard(string Id,bool Elite,string Mode,RankedScore[] Rows,RankedScore Thousandth=null)
{
    public const int Limit=1000;
    public static bool Supported(string id,string mode)=>id!=null &&
        Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{1,90}\z") && mode is "GameTime" or "LeastCash" or "LeastTiers";
    public bool Valid(){
        if(!Supported(Id,Mode) || Rows==null || Rows.Length is <1 or >Limit)return false;
        for(int i=0;i<Rows.Length;i++)
            if(Rows[i]?.Valid(Mode)!=true || (i>0 && Rows[i-1].Against(Rows[i])>0))return false;
        return Thousandth==null || (Rows.Length<Limit && Thousandth.Valid(Mode) && Rows[^1].Against(Thousandth)<=0);
    }
    public string PathFor(int page)=>"/btd6/bosses/"+Id+"/leaderboard/"+(Elite?"elite":"standard")+"/1"+
        (page==1?"":"?page="+page);
    static RankedScore ReadScore(JsonElement row,string mode)
    {
        var parts=row.GetProperty("scoreParts");
        if(parts.GetArrayLength()<2 || parts[0].GetProperty("name").GetString()!="Boss Tier")
            throw new InvalidDataException("Missing boss tier");
        int tier=parts[0].GetProperty("score").GetInt32();
        var primary=parts[1];
        string name=primary.GetProperty("name").GetString();
        string type=primary.GetProperty("type").GetString();
        // The API calls the first time field "Least Cash" on GameTime boards.
        // The later time is the submission delay on those boards.
        bool matches=mode switch{
            "GameTime"=>type=="time" && (name=="Least Cash" || name=="Game Time"),
            "LeastCash"=>type=="number" && name=="Least Cash",
            "LeastTiers"=>type=="number" && (name=="Tier Count" || name=="Least Tiers"),
            _=>false
        };
        if(!matches)throw new InvalidDataException("Wrong primary score");
        long time=0;
        if(mode!="GameTime"){
            if(parts.GetArrayLength()<3 || parts[2].GetProperty("name").GetString()!="Game Time" ||
               parts[2].GetProperty("type").GetString()!="time")throw new InvalidDataException("Missing tie time");
            time=parts[2].GetProperty("score").GetInt64();
        }
        string player=row.TryGetProperty("displayName",out var title)?title.GetString():null;
        if(string.IsNullOrWhiteSpace(player))player="Player";
        player=new string(player.Where(c=>!char.IsControl(c) && char.GetUnicodeCategory(c)!=UnicodeCategory.Format)
            .Take(48).ToArray());
        var result=new RankedScore(player,tier,primary.GetProperty("score").GetInt64(),time);
        if(!result.Valid(mode))throw new InvalidDataException("Invalid result");
        return result;
    }

    // Replies may arrive out of order. Never stitch over a missing or reversed page.
    public int Append(string batch,int first,List<RankedScore> rows)
    {
        if(first<1 || first>40 || rows.Count!=(first-1)*25)throw new InvalidDataException("Missing pages");
        var pages=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(string line in batch.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
            if(string.IsNullOrWhiteSpace(line))continue;
            using var doc=JsonDocument.Parse(line);
            var root=doc.RootElement;
            if(root.GetProperty("s").GetInt32()!=200)continue;
            if(root.TryGetProperty("b",out var body) && body.ValueKind==JsonValueKind.Object &&
               body.TryGetProperty("success",out var ok) && ok.ValueKind==JsonValueKind.True)
                pages.Add(root.GetProperty("k").GetString(),body.Clone());
        }
        for(int n=first;n<first+8 && n<=40;n++){
            if(!pages.TryGetValue(PathFor(n),out var page))return 0;
            var items=page.GetProperty("body");
            if(items.GetArrayLength() is <1 or >25)return 0;
            var scores=items.EnumerateArray().Select(x=>ReadScore(x,Mode)).ToArray();
            var prev=rows.LastOrDefault();
            foreach(var item in scores){
                if(prev!=null && prev.Against(item)>0)return 0;
                prev=item;
            }
            if(rows.Count>=25 && scores.Length==25 && rows.TakeLast(25).SequenceEqual(scores))return 0;
            rows.AddRange(scores);
            if(scores.Length!=25 || rows.Count>=Limit || !page.TryGetProperty("next",out var next) ||
               next.ValueKind!=JsonValueKind.String || string.IsNullOrEmpty(next.GetString()))return 0;
        }
        return first+8;
    }

    public int Position(RankedScore score)
    {
        int i=0;
        while(i<Rows.Length && Rows[i].Against(score)<0)i++;
        return i+1;
    }
    public int RewardBracket(RankedScore score)
    {
        if(score?.Tier!=5 || !Supported(Id,Mode) || !score.Valid(Mode) ||
           (Mode!="GameTime" && score.Time<=0))return 0;
        int rank=Position(score);
        // Insertion after the last consecutive row is only a lower bound on rank.
        if(rank>Rows.Length)return Thousandth!=null && score.Against(Thousandth)<=0?1000:0;
        return rank switch{<=10=>10,<=50=>50,<=100=>100,_=>1000};
    }
    public string Placement(RankedScore score)
    {
        int place=Position(score);
        if(place>Rows.Length){
            if(Thousandth!=null)return score.Against(Thousandth)<=0?$"#{Rows.Length+1}–1,000 · partial":"Outside top 1,000";
            return Rows.Length==Limit?"Outside top 1,000":"Outside top "+Rows.Length+" · partial";
        }
        bool tied=Rows[place-1].Against(score)==0;
        string bracket=place switch{1=>"First",<=10=>"Top 10",<=50=>"Top 50",<=100=>"Top 100",
            _=>Rows.Length==Limit?"Top 1,000":"Top "+Rows.Length};
        return (tied?"Tied ":"")+"#"+place+" · "+bracket;
    }
    public string Target(RankedScore score)
    {
        int index=Position(score)-1;
        if(index==Rows.Length || Rows[index].Against(score)!=0)index--;
        if(index<0)return "Ahead of every archived result";
        var target=Rows[index];
        if(Thousandth!=null && score.Against(Thousandth)>=0){target=Thousandth;index=999;}
        string goal="Beat #"+(index+1)+" · ";
        if(Mode!="GameTime" && score.Value==target.Value)
            return goal+"cut "+RankedScore.Duration(score.Time-target.Time+1)+" at this score";
        long gap=score.Value-target.Value+(Mode!="GameTime" && score.Time<target.Time?0:1);
        return goal+(Mode=="GameTime"?"cut ":"save ")+RankedScore.Format(Mode,gap);
    }
    public RankedScore Tail(string batch){
        using var doc=JsonDocument.Parse(batch.Trim());
        var root=doc.RootElement;
        if(root.GetProperty("k").GetString()!=PathFor(40) || root.GetProperty("s").GetInt32()!=200 ||
           !root.GetProperty("b").GetProperty("success").GetBoolean())return null;
        var items=root.GetProperty("b").GetProperty("body");
        return items.GetArrayLength()==25?ReadScore(items[24],Mode):null;
    }
    public static void Pack(string dir,string catalog,string output)
    {
        using var meta=JsonDocument.Parse(File.ReadAllText(catalog));
        var boards=new List<RankBoard>();
        foreach(var e in meta.RootElement.EnumerateArray()){
            if(e.GetProperty("source").GetString()!="Open Data")continue;
            foreach(bool elite in new[]{false,true}){
                string id=e.GetProperty("id").GetString(),mode=e.GetProperty(elite?"es":"ns").GetString();
                if(!Supported(id,mode))throw new InvalidDataException("Invalid seed event");
                var board=new RankBoard(id,elite,mode,null);
                var rows=new List<RankedScore>();
                for(int page=1;page!=0;){
                    string path=Path.Combine(dir,id+(elite?"-elite-":"-standard-")+page+".ndjson");
                    if(!File.Exists(path))break;
                    page=board.Append(File.ReadAllText(path),page,rows);
                }
                board=board with{Rows=rows.ToArray()};
                string tail=Path.Combine(dir,id+(elite?"-elite-":"-standard-")+"40.ndjson");
                if(rows.Count<Limit && File.Exists(tail))board=board with{Thousandth=board.Tail(File.ReadAllText(tail))};
                if(!board.Valid())throw new InvalidDataException("No usable results for "+id+" "+elite);
                boards.Add(board);
            }
        }
        using var gzip=new GZipStream(File.Create(output),CompressionLevel.Optimal);
        JsonSerializer.Serialize(gzip,boards);
    }
}
