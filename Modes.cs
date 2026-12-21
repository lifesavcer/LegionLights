using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;

static class PowerColor {
    [StructLayout(LayoutKind.Sequential)] struct Battery {public byte line,flags,percent,saver; public int seconds,full;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Battery status);
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr guid);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);
    [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid guid);
    public const int Quiet=0x1870FF, Fast=0xFF1710, Normal=0xA8DCFF;
    public static string Plan="";
    // ACLineStatus is independent of the power scheme and charging limits.
    public static byte ReadLine(){
        Battery b;
        return GetSystemPowerStatus(out b)?b.line:(byte)255;
    }
    public static int Choose(string id,byte ac,byte saving,string overlay){
        if(ac==0 || saving==1 || id=="a1841308-3541-4fab-bc81-f71556f20b4a"
            || overlay=="961cc777-2547-4f9d-8174-7d86181b8a7a")return Quiet;
        if(id=="8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" || id=="e9a42b02-d5df-448d-aa00-03f14749eb61"
            || overlay=="ded574b5-45a0-4f42-8737-46345c09c238")return Fast;
        return Normal;
    }
    public static int Read(){
        IntPtr ptr;
        if(PowerGetActiveScheme(IntPtr.Zero,out ptr)==0 && ptr!=IntPtr.Zero){
            try {Plan=Marshal.PtrToStructure(ptr,typeof(Guid)).ToString();} finally {LocalFree(ptr);}
        }
        Battery s;if(!GetSystemPowerStatus(out s))s.line=255;
        string overlay="";
        try {Guid g;if(PowerGetEffectiveOverlayScheme(out g)==0)overlay=g.ToString();} catch(EntryPointNotFoundException){}
        return Choose(Plan,s.line,s.saver,overlay);
    }
    public static string Label(int c){return c==Quiet?Ui.T("Power saver","توفير الطاقة"):c==Fast?Ui.T("High performance","أداء عالٍ"):Ui.T("Balanced","متوازن");}
}
sealed class Downloads {
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    public static string Folder(){
        Guid g=new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr p;
        if(SHGetKnownFolderPath(ref g,0,IntPtr.Zero,out p)==0){
            try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    }
    readonly string folder;
    // Keep only transient sizes and write times of unfinished downloads. Never open a download.
    Dictionary<string,Tuple<long,long,long>> old=new Dictionary<string,Tuple<long,long,long>>(StringComparer.OrdinalIgnoreCase);
    public Downloads(string where){folder=where;}
    public bool FilesActive(long now){
        var next=new Dictionary<string,Tuple<long,long,long>>(StringComparer.OrdinalIgnoreCase);
        bool active=false;
        try {
            var dir=new DirectoryInfo(folder);
            foreach(string filter in new[]{"*.crdownload","*.part","*.download"}){
                foreach(var f in dir.EnumerateFiles(filter,SearchOption.TopDirectoryOnly)){
                    try {
                        var ext=f.Extension.ToLowerInvariant();
                        if(ext!=".crdownload"&&ext!=".part"&&ext!=".download")continue;
                        if((f.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                        long len=f.Length,stamp=f.LastWriteTimeUtc.Ticks,last=now-10000;
                        Tuple<long,long,long> prev;
                        if(old.TryGetValue(f.Name,out prev))last=prev.Item1!=len||prev.Item2!=stamp?now:prev.Item3;
                        else if(Math.Abs(DateTime.UtcNow.Ticks-stamp)<TimeSpan.FromSeconds(4).Ticks)last=now;
                        next[f.Name]=Tuple.Create(len,stamp,last);
                        if(now-last<4500)active=true;
                    } catch(IOException){} catch(UnauthorizedAccessException){}
                }
            }
        } catch(IOException){} catch(UnauthorizedAccessException){}
        old=next; return active;
    }
    long before=-1,lastTime=0,netActiveUntil=-1;
    public bool TrafficActive(long now){
        long sum=0;
        try{
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                if(nic.OperationalStatus!=OperationalStatus.Up || (nic.NetworkInterfaceType!=NetworkInterfaceType.Ethernet && nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211))continue;
                sum+=nic.GetIPStatistics().BytesReceived;
            }
        }catch(NetworkInformationException){return false;}
        if(before>=0 && now>lastTime && (sum-before)*1000.0/(now-lastTime)>524288)netActiveUntil=now+2000;
        before=sum;lastTime=now;return now<netActiveUntil;
    }
}

sealed class Lights {
    // Per-zone pulse times and optional fading strengths. No key history.
    readonly long[] start={-10000,-10000,-10000,-10000};
    readonly double[] warmth=new double[4];
    public int effect,speed=1;
    public int voiceStyle=VoiceWave.Center;
    public readonly VoiceWave voice=new VoiceWave();
    public readonly Playback playback=new Playback();
    public bool WantsVoice(long now){
        return voiceStyle>VoiceWave.Disabled && voiceStyle<=VoiceWave.Bar && !off && !classic &&
            ActiveEffect==Effects.Music && PluggedIn && sequence==null && now>=demoUntil;
    }
    public byte line=255;
    public bool PluggedIn { get {return line==1;} }
    // Keep the user's choice across disconnects, including gallery previews.
    public int ActiveEffect { get{return effect==Effects.Music&&!PluggedIn?0:effect;} }
    public int MeterEffect(long now){
        return off||classic||(downloading&&ActiveEffect!=Effects.Music)||sequence!=null||now<demoUntil?0:ActiveEffect;
    }
    public double level;
    public static readonly int[] Classic={0x46B4FF,0xB450FF,0xFF5FA0,0xFFD282};
    public int color=PowerColor.Normal;
    public bool downloading,classic,off;
    public long demoUntil;
    public int demoColor;
    public int[] sequence;
    public long sequenceAt;
    public const int Beat=390;
    double HeatAt(int zone,long ms){return warmth[zone]*Math.Exp(-Math.Max(0,ms-start[zone])/2150.0);}
    public void Pulse(int zone,long ms){
        if(zone<0||zone>3)return;
        if(effect==Effects.Heat)warmth[zone]=Math.Min(1,HeatAt(zone,ms)+.28);
        start[zone]=ms;
    }
    public void ClearPulses(){
        voice.Reset();playback.Reset();
        for(int i=0;i<4;i++){start[i]=-10000;warmth[i]=0;}
        level=0;
    }
    public static int Mix(int a,int b,double v){
        double t=Math.Max(0,Math.Min(1,v));
        int result=0;
        for(int shift=0;shift<=16;shift+=8){
            int x=(a>>shift)&255,y=(b>>shift)&255;
            result|=(int)Math.Round(x+(y-x)*t)<<shift;
        }
        return result;
    }
    public bool Animated(long now){
        if(off)return false;
        if(sequence!=null || downloading || now<demoUntil)return true;
        if(ActiveEffect!=0&&ActiveEffect!=Effects.Spot&&ActiveEffect!=Effects.Heat)return true;
        for(int i=0;i<4;i++)if(now-start[i]<(effect==Effects.Heat?12000:840))return true;
        return false;
    }
    public int[] Frame(long now){
        int[] rgb=new int[4];
        if(off)return rgb;
        if(sequence!=null){
            long elapsed=now-sequenceAt;
            if(elapsed>=0 && elapsed<sequence.Length*Beat){
                int pos=(int)(elapsed/Beat);
                if(elapsed%Beat<Beat-60)rgb[sequence[pos]]=0x39FFCA;
                return rgb;
            }
            sequence=null;
        }
        bool mic=voice.Active&&WantsVoice(now);
        bool demo=now<demoUntil;
        int baseColor=demo && demoColor!=0?demoColor:color;
        bool wave=demo?demoColor==0:downloading;
        bool legacy=classic && !demo;
        bool music=!demo&&!legacy&&ActiveEffect==Effects.Music&&playback.Active;
        int fx=demo||legacy||wave||ActiveEffect==Effects.Music?0:ActiveEffect;
        double tSeconds=now*.001*Effects.Rate(speed);
        for(int i=0;i<4;i++){
            int primary=legacy?Classic[i]:baseColor;
            int c=legacy?0:Mix(0,primary,baseColor==PowerColor.Quiet?0.17:0.23);
            if(fx!=0){
                c=Effects.Zone(fx,i,tSeconds,baseColor,fx==Effects.Heat?HeatAt(i,now):0,level);
                if(fx==Effects.Heat){rgb[i]=c;continue;}
                primary=fx==Effects.Spot?0x58F1CD:Mix(c,0xF5FAFF,.82);
            }
            if(wave){
                // Wrap the bright spot from zone 4 back to zone 1.
                double phase=(now%1500)/1500.0*4.0;
                double d=Math.Abs(phase-i);d=Math.Min(d,4.0-d);
                double intensity=(1.0+Math.Cos(Math.Min(1,d/1.65)*Math.PI))*0.5;
                c=Mix(c,0x21FFD1,intensity);
            }
            if(music){
                int media=playback.Zone(i,baseColor);
                c=wave?Mix(media,c,.20):media;
            }
            if(mic)c=voice.Zone(i,voiceStyle,now,c,music||wave);
            if(music||mic)primary=Mix(c,0xF5FAFF,.82);
            double pulse=0;
            for(int j=0;j<4;j++){
                int dist=Math.Abs(j-i);
                if(fx==Effects.Spot&&dist!=0)continue;
                long age=now-start[j]-dist*145;
                if(age<0||age>=395)continue;
                double t=Math.Min(1,(395.0-age)/295);
                pulse=Math.Max(pulse,t*t*(1.0-0.16*dist));
            }
            rgb[i]=Mix(c,primary,pulse);
        }
        return rgb;
    }
}
