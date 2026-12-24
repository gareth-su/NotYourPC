using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace NotYourPC {
internal sealed class AppVersion:IComparable<AppVersion> {
    readonly Version core;
    readonly int stage,sequence;
    AppVersion(Version version,int channel,int n){core=version;stage=channel;sequence=n;}
    internal static AppVersion Parse(string value){
        if(String.IsNullOrEmpty(value)||value.Length>50)return null;
        var match=Regex.Match(value,@"\A((?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))(?:-(beta|rc)\.([1-9][0-9]*))?\z");
        Version v;int n=0;
        if(!match.Success || !Version.TryParse(match.Groups[1].Value,out v))return null;
        var channel=match.Groups[2].Value;
        if(channel!="" && !Int32.TryParse(match.Groups[3].Value,out n))return null;
        return new AppVersion(v,channel=="beta"?0:channel=="rc"?1:2,n);
    }
    internal bool Preview {get{return stage<2;}}
    public int CompareTo(AppVersion other){
        int diff=core.CompareTo(other.core);
        if(diff!=0)return diff;
        return stage==other.stage?sequence.CompareTo(other.sequence):stage.CompareTo(other.stage);
    }
}

internal sealed class UpdateOffer {
    internal const int Limit=32*1024*1024;
    internal readonly string Version,Notes,Hash;
    internal readonly int Length;
    internal readonly byte[] Manifest;
    UpdateOffer(string[] f,int size,byte[] manifest){
        Version=f[1];Length=size;Hash=f[3];Notes=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(f[4]));
        Manifest=manifest;
    }
    internal static UpdateOffer Read(byte[] bytes,string expected){
        return Verify(bytes,expected,UpdateKey.Modulus,ReleaseInfo.Version);
    }
    internal static UpdateOffer Verify(byte[] bytes,string expected,string modulus,string installed){
        if(bytes.Length>65536 || bytes.Any(x=>x>127))throw new InvalidDataException();
        var f=Encoding.ASCII.GetString(bytes).Split('\n');
        int size;
        if(f.Length!=6 || f[0]!="NotYourPC/win-x64/1" || f[1]!=expected ||
            !Int32.TryParse(f[2],NumberStyles.None,CultureInfo.InvariantCulture,out size) || size<=0 || size>Limit ||
            !Regex.IsMatch(f[3],@"\A[0-9a-f]{64}\z"))throw new InvalidDataException();
        var v=AppVersion.Parse(expected);
        if(v==null || v.CompareTo(AppVersion.Parse(installed))<=0)throw new InvalidDataException();
        var signed=Encoding.ASCII.GetBytes(String.Join("\n",f,0,5));
        using(var key=new RSACng()){
            key.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(modulus),Exponent=new byte[]{1,0,1}});
            if(!key.VerifyData(signed,Convert.FromBase64String(f[5]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                throw new CryptographicException();
        }
        return new UpdateOffer(f,size,bytes);
    }
    internal static string Digest(byte[] bytes){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    internal void Check(byte[] bytes){
        if(bytes.Length!=Length || Digest(bytes)!=Hash)throw new InvalidDataException();
    }
}

internal static class UpdateFeed {
    const string Repo="gareth-su/NotYourPC";
    const string Api="https://api.github.com/repos/"+Repo+"/releases";
    const string Asset="https://github.com/"+Repo+"/releases/download/v";
    [DataContract] sealed class Published {
        [DataMember(Name="tag_name")] public string Tag {get;set;}
        [DataMember(Name="draft")] public bool Draft {get;set;}
        [DataMember(Name="prerelease")] public bool Pre {get;set;}
        [DataMember(Name="assets")] public FileAsset[] Files {get;set;}
    }
    [DataContract] sealed class FileAsset {
        [DataMember(Name="name")] public string Name {get;set;}
    }
    internal static string Select(byte[] json,bool preview,string installed){
        var parser=new DataContractJsonSerializer(typeof(Published[]));
        Published[] list;
        using(var input=new MemoryStream(json))list=(Published[])parser.ReadObject(input);
        if(list==null)throw new InvalidDataException();
        var best=AppVersion.Parse(installed);string found=null;
        foreach(var item in list){
            if(item==null||item.Draft||String.IsNullOrEmpty(item.Tag)||item.Tag[0]!='v')continue;
            var version=item.Tag.Substring(1);
            var candidate=AppVersion.Parse(version);
            if(candidate==null||item.Pre!=candidate.Preview||(!preview&&item.Pre)||candidate.CompareTo(best)<=0)continue;
            if(item.Files==null||!item.Files.Any(a=>a!=null&&a.Name=="NotYourPC.update")||
                !item.Files.Any(a=>a!=null&&a.Name=="NotYourPC.exe"))continue;
            best=candidate;found=version;
        }
        return found;
    }
    internal static bool Allowed(Uri uri){
        return uri.Scheme==Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo=="" &&
            (uri.Host=="github.com"||uri.Host=="api.github.com"||uri.Host=="release-assets.githubusercontent.com"||
             uri.Host=="objects.githubusercontent.com");
    }
    static byte[] Fetch(string url,int limit,CancellationToken cancel,Action<int> progress){
#if UPDATE_LAB
        return UpdateHost.FetchFixture(url,limit,cancel,progress);
#elif TEST
        cancel.ThrowIfCancellationRequested();
        return Encoding.ASCII.GetBytes("[]");
#else
        var uri=new Uri(url);
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var total=System.Diagnostics.Stopwatch.StartNew();
        for(int redirects=0;redirects<=4;redirects++){
            cancel.ThrowIfCancellationRequested();
            if(!Allowed(uri))throw new InvalidDataException();
            var request=(HttpWebRequest)WebRequest.Create(uri);
            request.Method="GET";request.UserAgent="NotYourPC";request.AllowAutoRedirect=false;
            request.Timeout=15000;request.ReadWriteTimeout=15000;
            request.UseDefaultCredentials=false;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(cancel.Register(request.Abort))
            using(var response=(HttpWebResponse)request.GetResponse()){
                int code=(int)response.StatusCode;
                if(code==301||code==302||code==303||code==307||code==308){
                    uri=new Uri(uri,response.Headers["Location"]);continue;
                }
                if(code!=200 || response.ContentLength>limit)throw new InvalidDataException();
                using(var input=response.GetResponseStream())
                using(var data=new MemoryStream()){
                    byte[] buffer=new byte[32768];int read,last=-1;
                    while((read=input.Read(buffer,0,buffer.Length))>0){
                        cancel.ThrowIfCancellationRequested();
                        if(total.Elapsed.TotalSeconds>120)throw new TimeoutException();
                        if(data.Length+read>limit)throw new InvalidDataException();
                        data.Write(buffer,0,read);
                        int n=(int)(100*data.Length/limit);
                        if(progress!=null && n!=last){last=n;progress(n);}
                    }
                    return data.ToArray();
                }
            }
        }
        throw new InvalidDataException();
#endif
    }
    internal static UpdateOffer Find(bool preview,CancellationToken cancel){
        var tag=Select(Fetch(Api+"?per_page=100",4*1024*1024,cancel,null),preview,ReleaseInfo.Version);
        if(tag==null)return null;
        return UpdateOffer.Read(Fetch(Asset+tag+"/NotYourPC.update",65536,cancel,null),tag);
    }
    internal static byte[] Download(UpdateOffer offer,CancellationToken cancel,Action<int> progress){
        var bytes=Fetch(Asset+offer.Version+"/NotYourPC.exe",offer.Length,cancel,progress);
        offer.Check(bytes);return bytes;
    }
}
}
