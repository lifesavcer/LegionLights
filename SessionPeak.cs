using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Meter only. Never opens an audio stream. Retain one running session, no app identifiers.
sealed class SessionPeak : IDisposable {
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class Enumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevices { [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IEndpoints devices); }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEndpoints {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice {
        [PreserveSig] int Activate(ref Guid iid,uint context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
        [PreserveSig] int OpenPropertyStore(uint access,[MarshalAs(UnmanagedType.IUnknown)]out object store);
    }
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager {
        [PreserveSig] int Slot1();[PreserveSig] int Slot2();
        [PreserveSig] int GetSessionEnumerator(out ISessions items);
    }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i,out IState s);
    }
    [ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IState { [PreserveSig] int GetState(out int state); }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVolume {
        [PreserveSig] int Slot01(); [PreserveSig] int Slot02(); [PreserveSig] int Slot03();
        [PreserveSig] int Slot04(); [PreserveSig] int Slot05(); [PreserveSig] int Slot06();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level); [PreserveSig] int Slot08(); [PreserveSig] int Slot09();
        [PreserveSig] int Slot10(); [PreserveSig] int Slot11(); [PreserveSig] int Slot12();
        [PreserveSig] int GetMute(out int muted);
    }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMeter {
        [PreserveSig] int GetPeakValue(out float peak);
        [PreserveSig] int GetMeteringChannelCount(out uint count);
        [PreserveSig] int GetChannelsPeakValues(uint count,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0,ArraySubType=UnmanagedType.R4)] float[] peaks);
    }

    internal static T Interface<T>(IDevice d) where T:class {
        Guid iid=typeof(T).GUID; object o=null;
        if(d.Activate(ref iid,1,IntPtr.Zero,out o)>=0 && o is T)return (T)o;
        Drop(o);return null;
    }
    internal static void Drop(object obj){
        if(obj==null)return;
        try{Marshal.ReleaseComObject(obj);}catch(InvalidComObjectException){}
    }
    IState session;
    IVolume volume;
    IMeter meter;
    long nextScan;
    long nextDeviceRefresh;
    sealed class Route {
        public IDevice endpoint;
        public IManager manager;
    }
    readonly List<Route> routes=new List<Route>();
    void ClearRoutes(){
        foreach(var route in routes){Drop(route.manager);Drop(route.endpoint);}
        routes.Clear();
    }
    public bool ProbeSucceeded {get; private set;}
    public static bool Permitted(byte line,bool enabled,int state,int muted){
        return line==1 && enabled && state==1 && muted==0;
    }
    bool Active(){
        int state=0,mute=1;
        return session!=null && meter!=null && volume!=null &&
          session.GetState(out state)>=0 && state==1 && volume.GetMute(out mute)>=0 &&
          Permitted(PowerColor.ReadLine(),true,state,mute);
    }
    bool FindOn(IDevice endpoint,IManager manager){
        ISessions sessions=null;
        try {
            if(manager==null || manager.GetSessionEnumerator(out sessions)<0 || sessions==null){nextDeviceRefresh=0;return false;}
            int n;
            if(sessions.GetCount(out n)<0)return false;
            ProbeSucceeded=true;
            for(int j=0;j<n;j++){
                IState candidate=null;IVolume control=null;IMeter peak=null;
                try{
                    int state,muted;
                    if(sessions.GetSession(j,out candidate)<0 || candidate==null ||
                        candidate.GetState(out state)<0 || state!=1)continue;
                    control=Interface<IVolume>(endpoint);
                    if(control==null||control.GetMute(out muted)<0||!Permitted(PowerColor.ReadLine(),true,state,muted))continue;
                    peak=Interface<IMeter>(endpoint);if(peak==null)continue;
                    session=candidate;volume=control;meter=peak;
                    candidate=null;control=null;peak=null;
                    return true;
                }finally{Drop(peak);Drop(control);Drop(candidate);}
            }
        }finally{Drop(sessions);}
        return false;
    }
    void RefreshRoutes(){
        ClearRoutes();
        IDevices catalog=null;IEndpoints endpoints=null;
        try {
            catalog=(IDevices)new Enumerator();uint count;
            if(catalog.EnumAudioEndpoints(1,1,out endpoints)<0||endpoints==null||endpoints.GetCount(out count)<0)return;
            for(uint i=0;i<count;i++){
                IDevice d=null;
                try {
                    if(endpoints.Item(i,out d)<0||d==null)continue;
                    IManager mgr=Interface<IManager>(d);
                    if(mgr!=null){routes.Add(new Route{endpoint=d,manager=mgr});d=null;}
                }
                catch(COMException){}finally{Drop(d);}
            }
        }finally{Drop(endpoints);Drop(catalog);}
    }
    bool Find(long now){
        ProbeSucceeded=false;
        if(now>=nextDeviceRefresh){
            RefreshRoutes();nextDeviceRefresh=now+(routes.Count==0?1600:7000);
        }
        foreach(var route in routes)if(FindOn(route.endpoint,route.manager))return true;
        return false;
    }
    // False means the caller should fall back to playback lighting.
    public bool TryRead(long now,bool enabled,out float peak){
        peak=0;
        if(!enabled || PowerColor.ReadLine()!=1){Dispose();return false;}
        try{
            if(session==null){
                if(now<nextScan)return false;
                nextScan=now+310;
                if(!Find(now))return false;
            }
            if(Active() && meter.GetPeakValue(out peak)>=0 && !float.IsNaN(peak) && !float.IsInfinity(peak)){
                peak=Math.Max(0,Math.Min(1,peak));return true;
            }
        }catch(COMException){}catch(InvalidComObjectException){}catch(UnauthorizedAccessException){}
        catch(InvalidCastException){}catch(NotSupportedException){}
        peak=0;Dispose();nextScan=now+180;return false;
    }
    public void Dispose(){
        Drop(meter);Drop(volume);Drop(session);
        ClearRoutes();nextDeviceRefresh=0;
        meter=null;volume=null;session=null;nextScan=0;
    }
}
