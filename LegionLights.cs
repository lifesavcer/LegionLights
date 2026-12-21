using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

sealed class LegionLights : Form {
    [StructLayout(LayoutKind.Sequential)] struct RawDevice { public ushort page,usage; public uint flags; public IntPtr target; }
    [StructLayout(LayoutKind.Sequential)] struct RawHead {public uint type,size;public IntPtr device,param;}
    [StructLayout(LayoutKind.Sequential)] struct ZoneInput {public RawHead header; public ushort scan,flags,unused,vk;public uint message,extra;}
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices([In]RawDevice[] d,uint n,uint size);
    [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr h,uint what,out ZoneInput d,ref uint length,uint header);
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    static readonly uint headSize=(uint)Marshal.SizeOf(typeof(RawHead)),dataSize=(uint)Marshal.SizeOf(typeof(ZoneInput));
    readonly RgbDevice led=new RgbDevice();
    readonly Lights lights=new Lights();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Downloads downloads=new Downloads(Downloads.Folder());
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly Timer timer=new Timer();
    readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    readonly KeyCard card=new KeyCard();
    readonly OutputLevel audio=new OutputLevel();
    readonly SessionPeak input=new SessionPeak();
    readonly LoadMeter cpu=new LoadMeter();
    Gallery gallery;
    bool galleryKey,audioUnavailable,meterOpen;
    int savedEffect,savedSpeed,originalMode,savedVoice;
    long lastLevelMs;
    bool showingGallery { get{return gallery!=null&&!gallery.IsDisposed;} }
    ToolStripMenuItem mode,classic,off,files,network,none,overlay,bright,showKey;
    int activity=0;
    bool useCard=true,high,raw,shortcut,busy,locked,suspended;
    long nextCheck,nextConnect,refresh,expires;
    WordKeys word;
    int[] previous;
    int iconColor=-1;
    string health;
    static readonly int sessionMessage=unchecked((int)0x02B1);
    [DllImport("wtsapi32.dll")]static extern bool WTSRegisterSessionNotification(IntPtr window,int flags);
    [DllImport("wtsapi32.dll")]static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    static bool IsHotkeyOk(IntPtr h){return RegisterHotKey(h,74,0x4003,0x4b);}
    [STAThread] public static int Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\LegionZoneLights_DA5A_v1",out first)){
            if(!first)return 0;
            try{
                using(var app=new LegionLights()){app.ActivateLights();Application.Run();}
                return 0;
            }catch(Exception e){
                try{File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"health.txt"),"Controller failed: "+e.GetType().Name);}catch{}
                return 1;
            }finally{mutex.ReleaseMutex();}
        }
    }
    public LegionLights(){
        Ui.Load(root);
        lights.voiceStyle=VoiceWave.Disabled;
        ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        try{
            var fields=File.ReadAllText(Path.Combine(root,"preferences.txt")).Split(',');
            if(fields.Length>=5){
                lights.classic=fields[0]=="1";lights.off=fields[1]=="1";useCard=fields[2]!="0";high=fields[3]=="1";
                activity=fields[4]=="0"?0:fields[4]=="2"?2:1;
                int n;
                if(fields.Length>5&&int.TryParse(fields[5],out n)&&n>=0&&n<=Effects.Count&&!lights.off&&!lights.classic)lights.effect=n;
                if(fields.Length>6&&int.TryParse(fields[6],out n)&&n>=0&&n<=2)lights.speed=n;
                if(fields.Length>7&&int.TryParse(fields[7],out n)&&n>=0&&n<=VoiceWave.Bar)lights.voiceStyle=n;
            }
        } catch(IOException){} catch(UnauthorizedAccessException){}
    }
    void ActivateLights(){
        var h=Handle;
        WTSRegisterSessionNotification(h,0);
        // Consume only the physical zone in RAM. No keyboard hooks, text conversion, logging or injection.
        raw=RegisterRawInputDevices(new[]{new RawDevice{page=1,usage=6,flags=0x100,target=h}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));
        shortcut=IsHotkeyOk(h);
        galleryKey=RegisterHotKey(h,75,0x4003,0x4c);
        BuildMenu();
        timer.Tick+=delegate{TickLights();};timer.Interval=40;
        TickLights();tray.Visible=true;timer.Start();
    }
    void Save(){
        try{
            File.WriteAllText(Path.Combine(root,"preferences.txt"),String.Join(",",new[]{lights.classic?1:0,lights.off?1:0,useCard?1:0,high?1:0,activity,lights.effect,lights.speed,lights.voiceStyle}));
        }catch(IOException){Tip(Ui.T("Could not save your settings. Changes apply only to this session.","تغيّر التأثير لهذه الجلسة فقط. تعذّر حفظ التفضيلات."));}catch(UnauthorizedAccessException){Tip(Ui.T("Could not save your settings. Changes apply only to this session.","تغيّر التأثير لهذه الجلسة فقط. تعذّر حفظ التفضيلات."));}
        previous=null;nextCheck=0;TickLights();
    }
    static Icon Mark(int color){
        using(Bitmap b=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.MidnightBlue,0,0,31,31);
                using(var brush=new SolidBrush(Color.FromArgb((int)(0xFF000000|((uint)color))))){
                    g.FillEllipse(brush,2,2,28,28);
                }
                using(var pen=new Pen(Color.White,2.4f)){
                    g.DrawLines(pen,new[]{new Point(11,8),new Point(11,22),new Point(22,22)});
                }
            }
            IntPtr h=b.GetHicon();try{using(var i=Icon.FromHandle(h))return (Icon)i.Clone();}finally{DestroyIcon(h);}
        }
    }
    ToolStripMenuItem Item(string title,Action click){
        var m=new ToolStripMenuItem(title);m.Click+=delegate{click();};menu.Items.Add(m);return m;
    }
    void ToggleLanguage(){
        bool saved=Ui.Toggle(root);
        if(menu.Visible)menu.Close();
        while(menu.Items.Count>0)menu.Items[0].Dispose();
        FillMenu();
        card.Invalidate();
        RefreshTray();
        if(!saved)Tip(Ui.T("Language changed for this session only. Choose a writable folder to save it.","تغيّرت اللغة لهذه الجلسة فقط. اختر مجلداً يسمح بحفظ التفضيلات."));
    }
    void FillMenu(){
        menu.RightToLeft=Ui.Arabic?RightToLeft.Yes:RightToLeft.No;
        Item(galleryKey?Ui.T("Lighting effects     Ctrl + Alt + L","معرض التأثيرات     Ctrl + Alt + L"):Ui.T("Lighting effects","معرض التأثيرات"),delegate{OpenGallery();});
        Item(Ui.T("العربية","English"),delegate{BeginInvoke((Action)ToggleLanguage);});
        menu.Items.Add(new ToolStripSeparator());
        mode=Item(Ui.T("Power colors with typing ripples","ألوان الطاقة مع موجة الضغط"),delegate{SetMode(0);});
        classic=Item(Ui.T("Classic rainbow ripple","موجة الألوان السابقة"),delegate{SetMode(1);});
        off=Item(Ui.T("Lights off","إطفاء الإضاءة"),delegate{SetMode(2);});
        bright=Item(Ui.T("High brightness","سطوع مرتفع"),delegate{high=!high;Save();});
        menu.Items.Add(new ToolStripSeparator());
        files=Item(Ui.T("Animate browser downloads","حركة عند تنزيل ملفات المتصفح"),delegate{activity=1;Save();});
        network=Item(Ui.T("Animate heavy network traffic","حركة عند استقبال بيانات كثيف"),delegate{activity=2;Save();});
        none=Item(Ui.T("Disable download effects","بدون حركة تنزيل"),delegate{activity=0;Save();});
        menu.Items.Add(new ToolStripSeparator());
        showKey=Item(Ui.T("Light up the selection   Ctrl + Alt + K","إضاءة الكلمة المحددة   Ctrl + Alt + K"),delegate{ReadSelection();});
        Item(Ui.T("Light up the copied word","إضاءة كلمة نسختها الآن"),delegate{
            try{Display(Clipboard.ContainsText()?Clipboard.GetText():"",WordKeys.German());}catch{Tip(Ui.T("Could not read the clipboard.","تعذّرت قراءة الكلمة المنسوخة."));}
        });
        overlay=Item(Ui.T("Show the on-screen word guide","عرض لوحة الحروف على الشاشة"),delegate{useCard=!useCard;card.Set(null,0);Save();});
        var demo=new ToolStripMenuItem(Ui.T("Test lights","تجربة الإضاءة"));
        demo.DropDownItems.Add(Ui.T("High performance","أداء عالٍ"),null,delegate{Preview(PowerColor.Fast);});
        demo.DropDownItems.Add(Ui.T("Power saver","توفير الطاقة"),null,delegate{Preview(PowerColor.Quiet);});
        demo.DropDownItems.Add(Ui.T("File download","تنزيل ملف"),null,delegate{Preview(0);});
        demo.DropDownItems.Add(Ui.T("Sample word “Glow”","كلمة «أنا»"),null,delegate{Display(Ui.T("Glow","أنا"),false);});
        menu.Items.Add(demo);
        menu.Items.Add(new ToolStripSeparator());
        Item(Ui.T("Reconnect keyboard","إعادة توصيل الإضاءة"),delegate{Reconnect();TickLights();});
        Item(Ui.T("Exit LegionLights","الخروج من البرنامج"),delegate{lights.off=true;TickLights();Application.ExitThread();});
    }
    readonly Font menuFont=new Font("Segoe UI",10f);
    void BuildMenu(){
        menu.Font=menuFont;
        FillMenu();
        menu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if(showingGallery){e.Cancel=true;gallery.Activate();return;}
            classic.Checked=lights.classic&&!lights.off;mode.Checked=!lights.classic&&!lights.off&&lights.effect==0;off.Checked=lights.off;
            files.Checked=activity==1;network.Checked=activity==2;none.Checked=activity==0;bright.Checked=high;overlay.Checked=useCard;
            showKey.Text=shortcut?Ui.T("Selected word   Ctrl + Alt + K","الكلمة المحددة   Ctrl + Alt + K"):Ui.T("Word shortcut unavailable","اختصار الكلمة مشغول");
            showKey.Enabled=false;
        };
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenGallery();};
    }
    void Tip(string msg){tray.ShowBalloonTip(3000,"Legion Lights",msg,ToolTipIcon.Info);}
    void SetMode(int n){lights.off=n==2;lights.classic=n==1;lights.effect=0;lights.ClearPulses();lights.demoUntil=0;ClearWord();Save();}
    void ApplyTrial(int fx,int speed){
        lights.off=fx<0&&originalMode==2;lights.classic=fx<0&&originalMode==1;
        lights.effect=fx<0?savedEffect:fx;lights.speed=speed;
        lights.demoUntil=0;lights.ClearPulses();ClearWord();lights.downloading=false;
        nextCheck=0;previous=null;TickLights();
    }
    void OpenGallery(){
        if(locked||suspended)return;
        if(showingGallery){gallery.Activate();return;}
        if(menu.Visible)menu.Close();
        savedEffect=lights.effect;savedSpeed=lights.speed;originalMode=lights.off?2:lights.classic?1:0;
        savedVoice=lights.voiceStyle;
        var view=new Gallery(originalMode==0?savedEffect:-1,savedSpeed,tray.Icon);
        view.VoiceStyle=savedVoice;
        view.ToggleLanguage=ToggleLanguage;
        view.VoiceChanged=delegate(int n){lights.voiceStyle=n;};
        view.VoiceLive=delegate{return lights.voice.Active;};
        gallery=view;
        view.Power=delegate{return lights.color;};
        view.Current=delegate{return previous;};
        view.AudioUnavailable=delegate{return audioUnavailable;};
        view.MusicOnHold=delegate{return !lights.PluggedIn;};
        view.Preview=ApplyTrial;
        view.Apply=delegate(int fx,int speed){ApplyTrial(fx,speed);Save();};
        view.FormClosed+=delegate{
            gallery=null;
            if(!view.Accepted){lights.voiceStyle=savedVoice;ApplyTrial(-1,savedSpeed);}
            nextCheck=0;TickLights();
        };
        view.Show();view.Activate();nextCheck=0;TickLights();
    }
    void EndInput(){
        input.Dispose();lights.voice.Reset();
    }
    void ReleaseLevels(){
        EndInput();
        if(meterOpen){audio.Dispose();meterOpen=false;}
        lights.playback.Reset();cpu.Reset();lights.level=0;audioUnavailable=false;lastLevelMs=0;
    }
    void Levels(long ms){
        int fx=lights.MeterEffect(ms);
        if(fx==Effects.Music){
            if(!meterOpen){cpu.Reset();lights.level=0;lastLevelMs=0;meterOpen=true;}
            audioUnavailable=audio.Read(ms)<0;
            if(audioUnavailable)lights.playback.Reset();
            else lights.playback.Feed(ms,audio.Left,audio.Right);
            if(lights.WantsVoice(ms)){
                float peak;
                if(input.TryRead(ms,true,out peak))lights.voice.Feed(ms,peak);
                else lights.voice.Reset();
            }else EndInput();
            if(PowerColor.ReadLine()!=1)ReleaseLevels();
            return;
        }
        if(fx!=Effects.Cpu){ReleaseLevels();return;}
        if(meterOpen)ReleaseLevels();
        double sample=cpu.Read(ms);
        double dt=lastLevelMs==0?50:Math.Max(1,ms-lastLevelMs);
        lights.level+=(sample-lights.level)*(1-Math.Exp(-dt/250));
        lastLevelMs=ms;
    }
    void ClearWord(){word=null;lights.sequence=null;card.Set(null,0);}
    void Preview(int c){
        if(lights.off){Tip(Ui.T("Turn the lights on first.","اختر وضع الإضاءة أولاً."));return;}
        ClearWord();lights.demoColor=c;lights.demoUntil=clock.ElapsedMilliseconds+3800;TickLights();
    }
    void ReadSelection(){
        if(busy||locked||suspended)return;
        if(lights.off){Tip(Ui.T("Turn the lights on first.","اختر وضع الإضاءة أولاً."));return;}
        busy=true;
        bool german=WordKeys.German();
        long t=clock.ElapsedMilliseconds;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            string s=WordKeys.Selection();
            try{BeginInvoke((Action)delegate{busy=false;if(!locked&&!suspended&&clock.ElapsedMilliseconds-t<4000)Display(s,german);});}
            catch(InvalidOperationException){}
        });
    }
    void Display(string text,bool german){
        if(lights.off){Tip(Ui.T("Turn the lights on first.","اختر وضع الإضاءة أولاً."));return;}
        var w=new WordKeys(text,german);
        if(w.ids.Length==0){Tip(Ui.T("Select a word and press Ctrl + Alt + K. If that fails, copy it and choose “Light up the copied word”.","حدّد كلمة واضغط Ctrl + Alt + K. إذا لم يدعم البرنامج التحديد، انسخ الكلمة واختر «إضاءة كلمة نسختها الآن»."));return;}
        lights.demoUntil=0;word=w;lights.sequence=w.zones;lights.sequenceAt=clock.ElapsedMilliseconds;
        expires=lights.sequenceAt+w.ids.Length*Lights.Beat+1300;
        TickLights();
    }
    void Reconnect(){
        led.Dispose();previous=null;nextCheck=0;nextConnect=0;
    }
    void Health(){
        // Diagnostic state only, no words, key events, window titles, network or file activity.
        string status=String.Format("RGB={0}  Power={1:X6}  ZoneResponse={2}  Shortcut={3}  Mode={4}  DownloadsSetting={5}  ScreenKeys={6}",led.Status,lights.color,raw,shortcut,lights.off?"off":lights.classic?"classic":"auto",activity,useCard);
        status+="  GalleryKey="+galleryKey+"  Effect="+lights.effect+"  Rate="+lights.speed+"  Version=2.4.0";
        status+="  Line="+lights.line+"  Effective="+lights.ActiveEffect+"  VoiceStyle="+lights.voiceStyle;
        if(health==status)return;
        try{File.WriteAllText(Path.Combine(root,"health.txt"),status);health=status;}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void RefreshTray(){
        int c=!led.Ready||lights.off?0x808B9A:lights.downloading?0x12B99B:lights.classic?0x9E59D7:lights.color;
        if(lights.voice.Active)c=0x5C58E7;
        if(iconColor!=c){
            Icon old=tray.Icon;tray.Icon=Mark(c);if(old!=null)old.Dispose();iconColor=c;
        }
        string title="Legion Lights · "+(!led.Ready?Ui.T("Waiting for keyboard","بانتظار الكيبورد"):lights.off?Ui.T("Off","متوقف"):lights.downloading?Ui.T("Downloading","تنزيل"):lights.classic?Ui.T("Classic ripple","موجة ملونة"):PowerColor.Label(lights.color));
        if(led.Ready&&!lights.off&&!lights.downloading&&lights.ActiveEffect!=0)title="Legion Lights  ·  "+Effects.Names[lights.ActiveEffect];
        if(led.Ready&&!lights.off&&!lights.downloading&&lights.effect==Effects.Music&&!lights.PluggedIn)title=Ui.T("Legion Lights · Audio sync paused on battery","Legion Lights  ·  إيقاع الصوت بانتظار الشاحن");
        if(lights.voice.Active)title="Legion Lights  ·  "+(lights.playback.Active?Ui.T("Media + mic","الصوت والمايك"):Ui.T("Mic","الميكروفون"))+"  ·  "+VoiceWave.Names[lights.voiceStyle];
        if(title.Length>63)title=title.Substring(0,62)+"…";
        if(tray.Text!=title)tray.Text=title;
        Health();
    }
    void TickLights(){
        if(locked||suspended)return;
        long ms=clock.ElapsedMilliseconds;
        if(lights.effect==Effects.Music||ms>=nextCheck){
            byte line=PowerColor.ReadLine();
            if(lights.line!=line){
                lights.line=line;nextCheck=0;
                if(lights.effect==Effects.Music){ReleaseLevels();lights.ClearPulses();previous=null;}
            }
        }
        if(ms>=nextCheck){
            lights.color=PowerColor.Read();
            if(lights.line==0)lights.color=PowerColor.Quiet;
            lights.downloading=!showingGallery&&!lights.off&&!lights.classic&&(activity==1?downloads.FilesActive(ms):activity==2&&downloads.TrafficActive(ms));
            nextCheck=ms+1250;
        }
        if(word!=null){
            if(ms>=expires)ClearWord();
            else if(useCard)card.Set(word,(int)Math.Min(word.ids.Length,(ms-lights.sequenceAt)/Lights.Beat));
        }
        if(!led.Ready && ms>=nextConnect){led.Open();nextConnect=ms+3000;previous=null;}
        if(led.Ready){
            Levels(ms);
            int[] frame=lights.Frame(ms);
            if(previous==null || !frame.SequenceEqual(previous) || ms>=refresh){
                if(led.Send(frame,high)){previous=frame;refresh=ms+18000;}
                else {previous=null;nextConnect=ms+2000;}
            }
        }else ReleaseLevels();
        RefreshTray();
        int interval=lights.Animated(ms)||word!=null?(lights.ActiveEffect==Effects.Music?35:lights.ActiveEffect==Effects.Cpu?65:lights.color==PowerColor.Quiet?60:42):450;
        if(timer.Interval!=interval)timer.Interval=interval;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x00ff && raw && !locked&&!suspended&&!lights.off){
            ZoneInput d; uint len=dataSize;
            if(GetRawInputData(m.LParam,0x10000003,out d,ref len,headSize)==dataSize && d.header.type==1 && (d.flags&1)==0){
                int zone=WordKeys.ScanZone(d.scan,d.flags);
                if(zone>=0){
                    lights.Pulse(zone,clock.ElapsedMilliseconds);
                    if(timer.Interval>100)timer.Interval=25;
                }
            }
        }else if(m.Msg==0x0312 && (int)m.WParam==74){ReadSelection();}
        else if(m.Msg==0x0312 && (int)m.WParam==75){OpenGallery();}
        else if(m.Msg==sessionMessage){
            if(m.WParam.ToInt32()==7){locked=true;ClearWord();ReleaseLevels();led.Dispose();if(showingGallery)gallery.Close();}
            if(m.WParam.ToInt32()==8){locked=false;Reconnect();}
        }else if(m.Msg==0x0218){
            int what=m.WParam.ToInt32();
            if(what==4){suspended=true;ClearWord();ReleaseLevels();led.Dispose();if(showingGallery)gallery.Close();}
            else if(what==7||what==18){suspended=false;Reconnect();}
            else if(what==10){
                nextCheck=0;
                if(lights.effect==Effects.Music){
                    if(PowerColor.ReadLine()!=1)ReleaseLevels();
                    if(!suspended&&!locked&&IsHandleCreated&&!Disposing)BeginInvoke((Action)TickLights);
                }
            }
        }
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            timer.Stop();timer.Dispose();
            if(IsHandleCreated){WTSUnRegisterSessionNotification(Handle);if(shortcut)UnregisterHotKey(Handle,74);if(galleryKey)UnregisterHotKey(Handle,75);}
            if(showingGallery)gallery.Dispose();
            ReleaseLevels();
            led.Dispose();tray.Visible=false;var i=tray.Icon;tray.Dispose();if(i!=null)i.Dispose();
            menu.Dispose();menuFont.Dispose();card.Dispose();
        }
        base.Dispose(disposing);
    }
}
