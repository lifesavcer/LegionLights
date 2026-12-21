using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Lenovo Legion 5 16IRX9 four-zone LED interface only.
// Report layout reference: https://github.com/4JX/L5P-Keyboard-RGB/blob/v0.20.8/driver/src/lib.rs
// Never send features to a keyboard input collection, EC or firmware update endpoint.
sealed class RgbDevice : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int size; public Guid guid; public int flags; public IntPtr reserved; }
    [StructLayout(LayoutKind.Sequential,Size=64)] struct Caps { public ushort usage,page,inLen,outLen,featureLen; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c);
    [DllImport("hid.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] payload,int size);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g,string en,IntPtr owner,int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev,ref Guid g,uint idx,ref InterfaceData info);
    [DllImport("setupapi.dll", CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref InterfaceData info, IntPtr detail,int cap,out int len,IntPtr dev);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sec,uint disp,uint flags,IntPtr template);
    SafeFileHandle handle;
    public string Status = "standby";
    public bool Ready { get {return handle!=null && !handle.IsInvalid && !handle.IsClosed;} }
    public bool Open(){
        Dispose();
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18);
        Status="no matching lights";
        if(set==new IntPtr(-1))return false;
        try{
            InterfaceData info=new InterfaceData(); info.size=Marshal.SizeOf(info);
            for(uint i=0;SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref g,i,ref info);++i){
                int len; SetupDiGetDeviceInterfaceDetail(set,ref info,IntPtr.Zero,0,out len,IntPtr.Zero);
                if(len<10 || len>65536)continue;
                IntPtr detail=Marshal.AllocHGlobal(len);
                try {
                    Marshal.WriteInt32(detail,IntPtr.Size==8?8:6);
                    if(!SetupDiGetDeviceInterfaceDetail(set,ref info,detail,len,out len,IntPtr.Zero))continue;
                    string path=Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                    if(!path.StartsWith(@"\\?\hid#vid_048d&pid_c994&mi_00&col03#",StringComparison.OrdinalIgnoreCase))continue;
                    SafeFileHandle h=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
                    if(h.IsInvalid){Status="open error "+Marshal.GetLastWin32Error(); h.Dispose(); continue;}
                    IntPtr p;
                    if(!HidD_GetPreparsedData(h,out p)){h.Dispose(); continue;}
                    Caps caps; int rc;
                    try {rc=HidP_GetCaps(p,out caps);} finally {HidD_FreePreparsedData(p);}
                    Status=String.Format("usage {0:X4}:{1:X4}, {2} bytes",caps.page,caps.usage,caps.featureLen);
                    if(rc>=0 && caps.page==0xff89 && caps.usage==0xcc && caps.featureLen==33){
                        handle=h;return true;
                    }
                    h.Dispose();
                } finally {Marshal.FreeHGlobal(detail);}
            }
        }finally {SetupDiDestroyDeviceInfoList(set);}
        return false;
    }
    public static byte[] Report(int[] rgb, bool bright){
        if(rgb==null||rgb.Length!=4)throw new ArgumentException("Expected 4 zones");
        byte[] report=new byte[33];
        report[0]=0xcc;report[1]=0x16;report[2]=1;report[3]=1;report[4]=(byte)(bright?2:1);
        for(int i=0;i<4;i++){
            int c=rgb[i];report[5+3*i]=(byte)(c>>16);report[6+3*i]=(byte)(c>>8);report[7+3*i]=(byte)c;
        }
        return report;
    }
    public bool Send(int[] rgb,bool bright){
        if(!Ready)return false;
        byte[] data=Report(rgb,bright);
        if(HidD_SetFeature(handle,data,data.Length)){Status="OK";return true;}
        Status="HID error "+Marshal.GetLastWin32Error();Dispose();return false;
    }
    public void Dispose(){if(handle!=null){handle.Dispose();handle=null;}}
}
