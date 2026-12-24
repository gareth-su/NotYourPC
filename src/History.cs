using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
namespace dontouchmypc {
internal static class History {
    static bool Expired(DateTime end,DateTime now,int days){return end.Date<now.Date.AddDays(1-days);}
    public static string[] Filter(IEnumerable<string> records,DateTime now,int days,out long today){
        var result=new List<string>();today=0;
        foreach(var entry in records){
            string[] fields=entry.Split('\t');long ticks,length;
            if(fields.Length!=3 || !long.TryParse(fields[0],out ticks)||!long.TryParse(fields[1],out length))continue;
            if(ticks<=0 || ticks>DateTime.MaxValue.Ticks || length<0 || length>TimeSpan.FromDays(365).TotalMilliseconds)continue;
            var end=new DateTime(ticks);
            if(Expired(end,now,days))continue;
            // Clock corrections and DST can move "now" before a real session end.
            // Retain the record until it ages out, but do not count future time.
            if(end<=now && end.Date==now.Date)today+=Math.Min(length,(long)end.TimeOfDay.TotalMilliseconds);
            result.Add(entry);
        }
        return result.ToArray();
    }
    static string PathName {get{return Path.Combine(Records.Dir,"history.txt");}}
    static string[] Recent(int days,out long today,bool prune=false){
        string[] lines=File.Exists(PathName)?File.ReadAllLines(PathName):new string[0];
        var keep=Filter(lines,DateTime.Now,days,out today);
        if(prune && keep.Length!=lines.Length){
            string temp=PathName+"."+Guid.NewGuid().ToString("N");
            try{File.WriteAllLines(temp,keep);File.Replace(temp,PathName,null);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        return keep;
    }
    public static void Prune(Options o){
        // The last accepted retention policy applies even after recording is disabled.
        try{long total;Recent(o.Retention,out total,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public static void Save(Options o,string result,SessionTime timing){
        try{
            Directory.CreateDirectory(Records.Dir);
            long total;Recent(o.Retention,out total,true);
            if(Expired(timing.Ended,DateTime.Now,o.Retention))return;
            string payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(result));
            File.AppendAllText(PathName,timing.Ended.Ticks+"\t"+timing.Duration+"\t"+payload+Environment.NewLine);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public static string Read(Options o){
        try{
            long total;
            var lines=Recent(o.Retention,out total);
            if(lines.Length==0)return "";
            var sb=new StringBuilder(o.T("今日累计  ","Today  ")+Activity.Length(total)+"\n");
            foreach(string item in lines.Reverse().Take(100)){
                var f=item.Split('\t');
                sb.AppendLine().AppendLine(new DateTime(long.Parse(f[0])).ToString("yyyy-MM-dd")).AppendLine(Encoding.UTF8.GetString(Convert.FromBase64String(f[2])));
            }
            return sb.ToString();
        }catch{return o.T("本地历史无法读取。","History unavailable.");}
    }
}
}
