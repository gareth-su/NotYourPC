using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using NotYourPC;

static class UpdateChecks {
    static bool Reject(Action test){
        try{test();return false;}catch(InvalidDataException){return true;}catch(CryptographicException){return true;}
    }
    internal static void Run(Action<bool,string> check){
        var versions=new[]{"0.5.0-beta.2","0.5.0-beta.11","0.5.0-rc.1","0.5.0","0.5.1-beta.1","0.10.0"};
        for(int i=1;i<versions.Length;i++)check(AppVersion.Parse(versions[i]).CompareTo(AppVersion.Parse(versions[i-1]))>0,"version ordering "+versions[i]);
        check(new[]{"01.0.0","0.0","0.0.0-rc.0","../evil","1.0.0\n","1.0.0-alpha.3"}.All(x=>AppVersion.Parse(x)==null),"reject invalid version and path");
        string assets="\"assets\":[{\"name\":\"NotYourPC.exe\"},{\"name\":\"NotYourPC.update\"}]";
        var json=Encoding.UTF8.GetBytes("[{\"tag_name\":\"v9.0.0\",\"draft\":true,"+assets+"},"+
            "{\"tag_name\":\"v2.0.0-beta.4\",\"prerelease\":true,"+assets+"},"+
            "{\"tag_name\":\"v8.0.0\"},{\"tag_name\":\"v3.0.0-beta.1\","+assets+"},"+
            "{\"tag_name\":\"v1.5.0\","+assets+"},{\"tag_name\":\"v1.4.0\","+assets+"}]");
        check(UpdateFeed.Select(json,false,"1.0.0")=="1.5.0" && UpdateFeed.Select(json,true,"1.0.0")=="2.0.0-beta.4","release filters and highest version");
        check(UpdateFeed.Select(json,false,"1.5.0")==null,"no downgrades");
        check(UpdateFeed.Allowed(new Uri("https://release-assets.githubusercontent.com/x")) &&
            new[]{"http://github.com","https://github.com:9000","https://github.com.evil.org","https://bad@github.com"}.All(x=>!UpdateFeed.Allowed(new Uri(x))),"HTTPS and redirect boundaries");
        using(var rsa=new RSACng(2048)){
            string key=Convert.ToBase64String(rsa.ExportParameters(false).Modulus);
            var exe=new byte[]{1,2,3};
            string body="NotYourPC/win-x64/1\n1.1.0\n3\n"+UpdateOffer.Digest(exe)+"\nSGk=";
            var sig=rsa.SignData(Encoding.ASCII.GetBytes(body),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            var bytes=Encoding.ASCII.GetBytes(body+"\n"+Convert.ToBase64String(sig));
            var signed=UpdateOffer.Verify(bytes,"1.1.0",key,"1.0.0");
            signed.Check(exe);check(signed.Notes=="Hi","signed manifest and payload");
            check(Reject(()=>UpdateOffer.Verify(bytes,"1.1.0",UpdateKey.Modulus,"1.0.0")),"reject foreign key");
            check(Reject(()=>UpdateOffer.Verify(bytes,"1.1.0",key,"1.1.0"))&&Reject(()=>UpdateOffer.Verify(bytes,"1.2.0",key,"1.0.0")),"reject replay and mismatched tag");
            exe[0]=0;check(Reject(()=>signed.Check(exe)),"reject altered download");
            bytes[body.Length-2]=(byte)'A';check(Reject(()=>UpdateOffer.Verify(bytes,"1.1.0",key,"1.0.0")),"reject altered notes");
        }
        check(Tray.CanUpdate(false,false,false,false,true,false) && Enumerable.Range(0,6).All(i=>!Tray.CanUpdate(i==0,i==1,i==2,i==3,i!=4,i==5)),"install gate for protection, drafts, repair, dialogs, background and shutdown");
        var consent=new Options{AutoUpdate=true,PreviewUpdates=true};
        var clean=Preferences.PublicCopy(consent);
        check(!clean.AutoUpdate&&!clean.PreviewUpdates&&Preferences.NeedsConfirmation(clean,consent),"update consent excluded from exports and external edits");
        var timer=new UpdateSchedule{Last=DateTime.UtcNow.Ticks};
        check(!timer.Due(timer.Last+TimeSpan.TicksPerHour*23)&&timer.Due(timer.Last+TimeSpan.TicksPerDay),"daily auto-check interval");
        check(!UpdateInstall.RestartArgs(new[]{"--updated","..\\x"}) && UpdateInstall.Apply(new[]{"--apply-update","1","bad","1.2.0"})==2,"invalid handoff denied");
    }
}
