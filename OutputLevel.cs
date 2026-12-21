using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Render endpoint meters only. No loopback stream, recording, or volume changes.
sealed class OutputLevel : IDisposable {
    const int Render = 0;
    const uint Active = 1;
    const int RefreshMs = 4500;
    readonly List<Route> routes = new List<Route>();
    long refreshAt;
    public float Left {get;private set;}
    public float Right {get;private set;}
    public int RouteCount {get{return routes.Count;}}
    public int StereoCount {
        get { int n=0; foreach(var r in routes)if(r.peaks!=null && r.peaks.Length>=2)n++;return n; }
    }

    [StructLayout(LayoutKind.Sequential, Pack=4)]
    struct Key { public Guid category; public uint id; }
    [StructLayout(LayoutKind.Explicit, Size=24)]
    struct Variant {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(8)] public IntPtr text;
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IProperties {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index,out Key key);
        [PreserveSig] int GetValue(ref Key key,out Variant value);
    }

    // Some virtual microphone buses also appear in the render collection.
    // Read the label during discovery only, and reject unidentified routes.
    internal static bool IsPlaybackName(string name) {
        if(string.IsNullOrWhiteSpace(name))return false;
        if(name.IndexOf("microphone",StringComparison.OrdinalIgnoreCase)>=0)return false;
        if(name.IndexOf("sonar",StringComparison.OrdinalIgnoreCase)<0)return true;
        return name.IndexOf("mic",StringComparison.OrdinalIgnoreCase)<0 &&
               name.IndexOf("mikro",StringComparison.OrdinalIgnoreCase)<0 &&
               name.IndexOf("ميكروفون",StringComparison.OrdinalIgnoreCase)<0;
    }
    static bool IsPlayback(SessionPeak.IDevice endpoint){
        object raw=null;var value=new Variant();
        try{
            if(endpoint.OpenPropertyStore(0,out raw)<0 || raw==null)return false;
            var key=new Key{category=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
            return ((IProperties)raw).GetValue(ref key,out value)>=0 &&
                   value.type==31 && value.text!=IntPtr.Zero && IsPlaybackName(Marshal.PtrToStringUni(value.text));
        } finally {
            PropVariantClear(ref value);
            SessionPeak.Drop(raw);
        }
    }

    static bool Finite(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
    static float Clamp(float v){return Finite(v)?Math.Max(0f,Math.Min(1f,v)):0f;}
    // For channels beyond the front pair we do not assume any speaker layout.
    // Center those peaks, taking maxima so mirrored outputs never double-count.
    public static void Split(float[] peaks,out float left,out float right){
        left=right=0;
        if(peaks==null||peaks.Length==0)return;
        left=Clamp(peaks[0]);
        right=peaks.Length>1?Clamp(peaks[1]):left;
        for(int i=2;i<peaks.Length;i++){
            float extra=Clamp(peaks[i]);
            left=Math.Max(left,extra);right=Math.Max(right,extra);
        }
    }
    sealed class Route : IDisposable {
        public SessionPeak.IVolume volume;
        public SessionPeak.IMeter meter;
        public float[] peaks;
        public bool Read(out float left,out float right){
            left=right=0;
            int muted;float amount;
            if(volume.GetMute(out muted)<0)return false;
            if(muted!=0)return true;
            if(volume.GetMasterVolumeLevelScalar(out amount)<0 || !Finite(amount))return false;
            if(amount<=0)return true;
            if(peaks!=null){
                try{
                    if(meter.GetChannelsPeakValues((uint)peaks.Length,peaks)>=0){
                        bool valid=true;
                        for(int i=0;i<peaks.Length;i++)if(!Finite(peaks[i])){valid=false;break;}
                        if(valid){Split(peaks,out left,out right);return true;}
                    }
                }catch(COMException){}
                // An endpoint may change formats between refreshes.
                peaks=null;
            }
            float mono;
            if(meter.GetPeakValue(out mono)<0 || !Finite(mono))return false;
            left=right=Clamp(mono);return true;
        }
        public void Dispose(){
            SessionPeak.Drop(meter);SessionPeak.Drop(volume);
            meter=null;volume=null;peaks=null;
        }
    }
    void Add(SessionPeak.IDevice endpoint){
        if(!IsPlayback(endpoint))return;
        Route route=new Route();
        try{
            route.volume=SessionPeak.Interface<SessionPeak.IVolume>(endpoint);
            if(route.volume==null)return;
            route.meter=SessionPeak.Interface<SessionPeak.IMeter>(endpoint);
            if(route.meter==null)return;
            try{
                uint count;
                if(route.meter.GetMeteringChannelCount(out count)>=0 && count>0 && count<=128)
                    route.peaks=new float[count];
            }catch(COMException){}
            routes.Add(route);route=null;
        }finally{if(route!=null)route.Dispose();}
    }
    void Refresh(long nowMs){
        Dispose();refreshAt=nowMs+1500;
        SessionPeak.IDevices devices=null;SessionPeak.IEndpoints endpoints=null;
        try{
            devices=(SessionPeak.IDevices)new SessionPeak.Enumerator();
            uint count;
            if(devices.EnumAudioEndpoints(Render,Active,out endpoints)<0 || endpoints==null || endpoints.GetCount(out count)<0)return;
            for(uint i=0;i<count;i++){
                SessionPeak.IDevice endpoint=null;
                try{
                    if(endpoints.Item(i,out endpoint)>=0 && endpoint!=null)Add(endpoint);
                }catch(COMException){}
                 catch(InvalidCastException){}
                 catch(InvalidComObjectException){}
                 catch(UnauthorizedAccessException){}
                 catch(NotSupportedException){}
                finally{SessionPeak.Drop(endpoint);}
            }
            if(routes.Count>0)refreshAt=nowMs+RefreshMs;
        }catch(COMException){}
         catch(InvalidCastException){}
         catch(InvalidComObjectException){}
         catch(UnauthorizedAccessException){}
         catch(NotSupportedException){}
        finally{SessionPeak.Drop(endpoints);SessionPeak.Drop(devices);}
    }

    // -1 means no usable endpoint or battery power. Muted/silent routes read zero.
    public float Read(long nowMs){
        Left=Right=0;
        if(PowerColor.ReadLine()!=1){Dispose();return -1;}
        if(nowMs>=refreshAt){
            Refresh(nowMs);
            if(PowerColor.ReadLine()!=1){Dispose();return -1;}
        }
        for(int i=routes.Count-1;i>=0;i--){
            Route route=routes[i];
            try{
                float l,r;
                if(route.Read(out l,out r)){
                    Left=Math.Max(Left,l);Right=Math.Max(Right,r);
                    continue;
                }
            }catch(COMException){}
             catch(InvalidComObjectException){}
             catch(UnauthorizedAccessException){}
             catch(NotSupportedException){}
            route.Dispose();routes.RemoveAt(i);
            refreshAt=Math.Min(refreshAt,nowMs+1250);
        }
        return routes.Count>0?Math.Max(Left,Right):-1f;
    }

    public void Dispose(){
        foreach(var route in routes)route.Dispose();
        routes.Clear();refreshAt=0;Left=Right=0;
    }
}
