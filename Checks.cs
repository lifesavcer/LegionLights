using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Windows.Automation;
class Checks {
    static int passes;
    static void Check(bool test,string name){if(!test)throw new ApplicationException(name);Console.WriteLine("OK "+name);passes++;}
    [STAThread] static void Main(string[] args){
        if(args.Length>0 && args[0]=="--selection"){SelectionTest();return;}
        if(args.Length>0 && args[0]=="--meters"){
            if(PowerColor.ReadLine()!=1){Console.WriteLine("No confirmed AC. Skipping playback meter.");return;}
            using(var output=new OutputLevel()){
                float a=output.Read(0);output.Dispose();float b=output.Read(1000);
                Check(a>=0&&b>=0&&a<=1&&b<=1,"output meter available after reconnect");
                bool audible=false,stereo=false,motion=false;
                var test=new Lights{effect=Effects.Music,line=1};
                var unlit=test.Frame(1000);
                var watch=Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<5100){
                    long ms=1000+watch.ElapsedMilliseconds;
                    if(output.Read(ms)<0){Console.WriteLine("Power or output unavailable");return;}
                    test.playback.Feed(ms,output.Left,output.Right);
                    audible|=Math.Max(output.Left,output.Right)>.00035;
                    stereo|=Math.Abs(output.Left-output.Right)>.00035;
                    motion|=!test.Frame(ms).SequenceEqual(unlit);
                    Thread.Sleep(35);
                }
                Console.WriteLine("Routes={0} StereoRoutes={1} PlaybackDetected={2} DistinctChannels={3} RGBResponse={4}",
                    output.RouteCount,output.StereoCount,audible,stereo,motion);
                Check(output.RouteCount>0,"routes reacquired after timed refresh");
                output.Dispose();
                Check(output.RouteCount==0 && output.Left==0 && output.Right==0,"output cleared after release");
            }
            var cpu=new LoadMeter();cpu.Read(0);Thread.Sleep(540);double load=cpu.Read(540);
            Check(load>=0&&load<=1,"processor sample in range");return;
        }
        string high="8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        Check(PowerColor.Choose(high,1,0,"")==PowerColor.Fast,"charging performance");
        Check(PowerColor.Choose(high,0,0,"")==PowerColor.Quiet,"battery priority");
        Check(PowerColor.Choose(high,1,1,"")==PowerColor.Quiet,"energy saver");
        Check(PowerColor.Choose("a1841308-3541-4fab-bc81-f71556f20b4a",1,0,"")==PowerColor.Quiet,"power saver plan");
        Check(PowerColor.Choose("",1,0,"")==PowerColor.Normal,"balanced");
        Check(PowerColor.Choose("e9a42b02-d5df-448d-aa00-03f14749eb61",1,0,"")==PowerColor.Fast,"ultra plan");
        Console.WriteLine("Live color {0:X6}",PowerColor.Read());
        var l=new Lights();l.color=PowerColor.Fast;var idle=l.Frame(5000);
        l.Pulse(0,5000);
        Check(l.Frame(5050)[0]==PowerColor.Fast && l.Frame(5050)[1]==idle[1],"local press"); 
        Check(l.Frame(5200)[1]!=idle[1],"ripple"); 
        Check(l.Frame(6000).SequenceEqual(idle),"return to idle");
        l.downloading=true;
        Check(l.Frame(6000)[0]==0x21FFD1&&l.Frame(6375)[1]==0x21FFD1&&l.Frame(7125)[3]==0x21FFD1&&l.Frame(7500)[0]==0x21FFD1,"travel 1-2-3-4-1");
        l.downloading=false;
        Check(l.Frame(7550).SequenceEqual(idle),"download end");
        var word=new WordKeys("أنا",false);
        Check(word.ids.SequenceEqual(new int[]{37,39,37})&&word.zones.SequenceEqual(new int[]{1,1,1}),"Arabic ANA physical H-K-H (one hardware zone)");
        Check(new WordKeys("أَنَا",false).ids.SequenceEqual(word.ids),"Arabic vowel marks");
        Check(new WordKeys("AzP",false).zones.SequenceEqual(new[]{0,0,2}),"Latin");
        Check(new WordKeys("Öl",true).ids.Length==2,"German");
        Check(WordKeys.ScanZone(30,0)==0&&WordKeys.ScanZone(79,0)==3&&WordKeys.ScanZone(79,2)==2,"A vs numpad vs End");
        l.sequence=word.zones;l.sequenceAt=8000;
        Check(l.Frame(8100).Count(c=>c!=0)==1&&l.Frame(8350).All(c=>c==0)&&l.Frame(8420)[1]!=0,"word gap");
        Check(l.Frame(9400).SequenceEqual(idle),"word ends");
        var r=RgbDevice.Report(new[]{0xff3355,0,0,0x3377bb},false);
        Check(r.Length==33&&r[0]==204&&r[1]==22&&r[2]==1&&r[4]==1&&r[5]==255&&r[6]==51&&r[7]==85&&r[16]==187&&r.Skip(17).All(c=>c==0),"LED packet");
        string dir=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"test-"+Guid.NewGuid().ToString("N"))).FullName;
        string file=Path.Combine(dir,"test.crdownload");
        try{
            var d=new Downloads(dir);Check(!d.FilesActive(0),"no traffic");
            File.WriteAllText(file,"mock");
            Check(d.FilesActive(1300),"browser partial");
            Check(!d.FilesActive(8300),"paused");
            File.AppendAllText(file," second chunk");
            Check(d.FilesActive(9500),"resumed");
            File.Delete(file);
            Check(!d.FilesActive(10500),"finished");
        } finally{if(File.Exists(file))File.Delete(file);Directory.Delete(dir,false);}
        using(var c=new KeyCard())using(var bmp=new Bitmap(620,246))using(var g=Graphics.FromImage(bmp)){
            c.PaintCard(g,word,0);bmp.Save("word-test.png");
        }
        LanguageTests();
        EffectTests();
        PowerGateTests();
        VoiceTests();
        MediaTests();
        Console.WriteLine("Tests passed: "+passes);
    }
    static void PowerGateTests(){
        var m=new Lights(){effect=Effects.Music,color=PowerColor.Fast};
        m.playback.Feed(5000,1,1);
        var energy=new Lights(){color=PowerColor.Fast};
        Check(m.MeterEffect(5000)==0&&m.Frame(5000).SequenceEqual(energy.Frame(5000)),"unconfirmed startup skips audio");
        m.line=1;
        Check(m.ActiveEffect==Effects.Music&&m.MeterEffect(5100)==Effects.Music&&m.Animated(5100),"AC enables music");
        m.playback.Reset();
        Check(m.Frame(5200).SequenceEqual(energy.Frame(5200)),"silence preserves energy color");
        m.playback.Feed(5300,1,1);
        Check(!m.Frame(5300).SequenceEqual(energy.Frame(5300)),"speaker output changes the AC lights");
        m.line=0;m.color=PowerColor.Quiet;energy.color=m.color;
        Check(m.MeterEffect(5400)==0 && !m.Animated(5400)&&m.ActiveEffect==0 && m.effect==Effects.Music,"unplug stops monitoring, retains selection");
        Check(m.Frame(5450).SequenceEqual(energy.Frame(5450)),"battery ignores stale sound level");
        m.Pulse(2,5500);energy.Pulse(2,5500);
        Check(m.Frame(5580).SequenceEqual(energy.Frame(5580))&&m.MeterEffect(5580)==0,"battery preserves typing ripple");
        m.line=255;
        Check(!m.PluggedIn&&m.MeterEffect(7200)==0,"unknown power remains muted");
        m.line=1;
        Check(m.MeterEffect(7400)==Effects.Music&&m.color==PowerColor.Quiet,"AC reconnect works even on saving plan");
        m.downloading=true;
        Check(m.MeterEffect(7500)==Effects.Music&&m.Frame(7500)[0]!=0x21FFD1,"downloading keeps playback responsive on AC");
        m.playback.Reset();
        Check(m.Frame(7500)[0]==0x21FFD1,"silent download uses full pattern");
        m.downloading=false;m.sequence=new[]{3};m.sequenceAt=7600;
        Check(m.MeterEffect(7650)==0&&m.Frame(7650)[3]==0x39FFCA,"selected word priority while on AC");
        m.sequence=null;m.line=0;m.effect=Effects.Aurora;
        Check(m.ActiveEffect==Effects.Aurora,"other gallery effects unchanged");
        m.effect=Effects.Music;m.line=1;m.off=true;
        Check(m.MeterEffect(8800)==0&&m.Frame(8800).All(x=>x==0),"off overrides music");
    }
    static void VoiceTests(){
        Check(SessionPeak.Permitted(1,true,1,0),"active and unmuted");
        Check(!SessionPeak.Permitted(0,true,1,0)&&!SessionPeak.Permitted(255,true,1,0),"no input level on battery or unknown power");
        Check(!SessionPeak.Permitted(1,false,1,0)&&!SessionPeak.Permitted(1,true,0,0)&&!SessionPeak.Permitted(1,true,2,0)&&!SessionPeak.Permitted(1,true,1,1),"disabled, inactive, expired, muted");
        Check(VoiceWave.Strength(.003)==0&&VoiceWave.Strength(1)==1&&VoiceWave.Strength(.1)>VoiceWave.Strength(.02),"quiet threshold and compression");
        var m=new Lights(){effect=Effects.Music,line=1,color=PowerColor.Fast};
        Check(m.WantsVoice(5000)&&!m.voice.Active,"idle mic falls back to speakers");
        m.voice.Feed(5000,.32);
        var first=m.Frame(5000);
        Check(first[1]==first[2]&&first[0]==first[3]&&first[1]!=first[0],"center pair responds first");
        m.voice.Feed(5100,.035);
        Check(m.Frame(5100)[0]!=first[0],"outer pulse delayed");
        m.downloading=true;
        Check(m.Frame(5100)[0]!=first[0]&&m.WantsVoice(5100),"live voice remains active during download");
        m.downloading=false;m.voiceStyle=2;m.voice.Reset();m.voice.Feed(6000,.5);
        var trail=m.Frame(6000);
        Check(trail[0]!=trail[1]&&trail[1]==trail[2]&&trail[1]==trail[3],"travel starts on left");
        m.voice.Feed(6255,0);
        Check(m.Frame(6255)[3]!=trail[3],"travel reaches right");
        m.voiceStyle=3;m.voice.Reset();m.voice.Feed(7000,.02);
        var bar=m.Frame(7000);
        m.voice.Feed(7160,1);
        Check(bar[3]!=m.Frame(7160)[3],"volume bar responds to amplitude");
        m.voice.Reset();m.playback.Feed(7800,.36,.15);var speakers=m.Frame(7800);m.voice.Feed(7800,0);
        var quiet=m.Frame(7800);
        Check(quiet.SequenceEqual(speakers),"silent open mic never blocks speakers");
        m.voice.Reset();Check(m.Frame(7900).SequenceEqual(speakers),"end of mic restores playback");
        m.voice.Feed(8000,.7);m.line=0;m.color=PowerColor.Quiet;
        Check(!m.WantsVoice(8000)&&m.Frame(8000).SequenceEqual(new Lights(){color=PowerColor.Quiet}.Frame(8000)),"instant battery fallback");
        m.line=1;m.voiceStyle=0;Check(!m.WantsVoice(8100),"voice opt-out");
        m.voiceStyle=1;m.sequence=new[]{3};m.sequenceAt=8100;
        Check(!m.WantsVoice(8100)&&m.Frame(8100)[3]==0x39FFCA,"manual word retains priority");
        m.sequence=null;m.off=true;Check(!m.WantsVoice(8100),"off blocks microphone");
        m.off=false;m.effect=Effects.Aurora;Check(!m.WantsVoice(8200),"other effects never use mic");
    }
    static void MediaTests(){
        float left,right;
        OutputLevel.Split(new float[]{.72f,.02f},out left,out right);
        Check(left==.72f && right==.02f,"independent Windows channels");
        OutputLevel.Split(new float[]{.36f},out left,out right);
        Check(left==right&&right==.36f,"mono routed to both halves");
        OutputLevel.Split(new float[]{.4f,0f,.26f,.18f},out left,out right);
        Check(left==.4f && right==.26f,"surround center audible without summing");
        OutputLevel.Split(new float[]{float.NaN,float.PositiveInfinity,-2},out left,out right);
        Check(left==0&&right==0,"invalid samples ignored");
        Check(!OutputLevel.IsPlaybackName("SteelSeries Sonar - Microphone (SteelSeries Sonar Virtual Audio Device)") &&
            OutputLevel.IsPlaybackName("SteelSeries Sonar - Gaming") && OutputLevel.IsPlaybackName("Speakers (Realtek(R) Audio)"),"virtual mic excluded from playback");
        Check(Playback.Scale(.0001)==0 && Playback.Scale(double.NaN)==0 && Playback.Scale(.003)>.04 && Playback.Scale(.2)>Playback.Scale(.03),"quiet signal and noise gate");
        var m=new Lights{effect=Effects.Music,line=1,color=PowerColor.Fast};
        int[] idle=m.Frame(0);
        m.playback.Feed(35,.7,0);var first=m.Frame(35);
        Check(first[0]!=idle[0]&&first[1]!=idle[1]&&first[2]==idle[2]&&first[3]==idle[3],"left audio lights only left pair");
        m.playback.Reset();m.playback.Feed(35,0,.7);
        Check(m.Frame(35).SequenceEqual(first.Reverse()),"right audio mirrors left pair");
        m.playback.Reset();m.playback.Feed(35,.001,.001);
        Check(!m.Frame(35).SequenceEqual(idle),"soft dialogue changes illumination");
        m.playback.Reset();m.playback.Feed(35,.7,.7);var note=m.Frame(35);
        for(int i=2;i<=25;i++)m.playback.Feed(35*i,.7,.7);
        Check(!m.Frame(875).SequenceEqual(note),"pulse softens while a note is held");
        m.playback.Feed(910,0,0);
        Check(m.playback.Active,"short gaps retain light");
        for(int i=27;i<55;i++)m.playback.Feed(35*i,0,0);
        Check(!m.playback.Active&&m.Frame(1900).SequenceEqual(idle),"fade to power color on pause");
        for(int style=1;style<=3;style++){
            m.ClearPulses();m.voiceStyle=style;m.playback.Feed(2100,.4,.06);
            int[] music=m.Frame(2100);m.voice.Feed(2100,0);
            Check(m.Frame(2100).SequenceEqual(music),"silent mic passes media with style "+style);
            m.voice.Feed(2135,.43);var both=m.Frame(2135);
            m.playback.Reset();int[] speech=m.Frame(2135);
            Check(!both.SequenceEqual(music)&&!both.SequenceEqual(speech),"voice and media contribute with style "+style);
        }
        m.playback.Feed(2170,.55,.18);m.voiceStyle=0;
        var only=m.Frame(2170);m.voice.Reset();
        Check(m.Frame(2170).SequenceEqual(only)&&!only.SequenceEqual(idle),"mic opt-out keeps sound output");
        m.Pulse(3,2170);
        Check(m.Frame(2200)[3]!=only[3]&&m.Frame(2200)[0]==only[0],"key feedback above media");
        m.voice.Feed(2200,.7);m.ClearPulses();
        Check(!m.voice.Active&&!m.playback.Active&&m.Frame(2200).SequenceEqual(idle),"reset clears both meters");
    }
    static void EffectTests(){
        Check(Effects.Count+1==Effects.Names.Length&&Effects.Notes.Length==Effects.Names.Length,"catalog labels");
        var l=new Lights();l.color=PowerColor.Fast;l.line=1;
        var normal=l.Frame(5000);
        for(int fx=1;fx<=Effects.Count;fx++){
            l.effect=fx;l.ClearPulses();l.downloading=false;
            bool different=false;int[] first=l.Frame(100);
            for(int j=1;j<=180;j++){
                long at=j*75;
                l.level=(Math.Sin(j*.1)+1)*.5;
                if(fx==Effects.Music)l.playback.Feed(at,l.level,1-l.level);
                if(fx==Effects.Spot||fx==Effects.Heat){if(j%13==0)l.Pulse(j%4,at);}
                var frame=l.Frame(at);
                if(frame.Length!=4||frame.Any(x=>x<0||x>0xFFFFFF))throw new ApplicationException("Invalid colors");
                if(!frame.SequenceEqual(first))different=true;
            }
            l.ClearPulses();l.downloading=true;
            Check(different && l.Frame(15000)[0]==0x21FFD1,"effect "+fx+" animates and yields to download");
            l.downloading=false;
        }
        l.effect=Effects.Spot;l.Pulse(2,20000);
        Check(l.Frame(20055)[2]!=0 && l.Frame(20270).Where((v,i)=>i!=2).All(v=>v==0)&&l.Frame(20500).All(v=>v==0),"one-zone accuracy, no spill");
        l.effect=Effects.Heat;l.ClearPulses();
        int cold=l.Frame(40000)[0];l.Pulse(0,40000);int warm=l.Frame(40000)[0];
        for(int i=1;i<=5;i++)l.Pulse(0,40000+i*100);
        Check(cold!=warm && l.Frame(40500)[0]!=warm && l.Frame(40500)[1]==cold && l.Frame(60000)[0]==cold,"heat rises locally then clears");
        l.effect=Effects.Music;l.playback.Reset();int[] silent=l.Frame(70000);l.playback.Feed(70000,1,1);
        Check(!l.Frame(70000).SequenceEqual(silent),"audio level reaction");
        l.sequence=new[]{3,0};l.sequenceAt=70000;
        Check(l.Frame(70040)[3]==0x39FFCA&&l.Frame(70400)[0]==0x39FFCA,"selected word takes priority");
        l.effect=Effects.Aurora;l.off=true;
        Check(l.Frame(71000).All(v=>v==0),"off overrides effects");
        l.off=false;l.effect=0;Check(l.Frame(72000).SequenceEqual(normal),"normal restored");
        l.effect=Effects.Aurora;l.speed=0;int[] slow=l.Frame(73000);l.speed=2;
        Check(!l.Frame(73000).SequenceEqual(slow),"speed control");
        using(var view=new Gallery(Effects.Music,1,null))using(var bmp=new Bitmap(744,666))using(var g=Graphics.FromImage(bmp)){
            view.Current=delegate{return Enumerable.Range(0,4).Select(i=>Effects.Zone(Effects.Music,i,4.7,PowerColor.Fast,0,.76)).ToArray();};
            view.Render(g,4.7);bmp.Save("gallery.png");
            int choice=-1,rate=-1,saved=-1;
            view.Preview=delegate(int n,int s){choice=n;rate=s;};
            view.Apply=delegate(int n,int s){saved=n;};
            var choose=typeof(Gallery).GetMethod("Choose",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            Action<int> click=delegate(int i){choose.Invoke(view,new object[]{i});};
            int voice=-1;view.VoiceChanged=delegate(int n){voice=n;};
            click(42);Check(voice==2&&choice==Effects.Music&&saved<0,"voice trial activates audio mode");
            click(40);Check(voice==0&&choice==Effects.Music,"disable voice without disabling playback");
            click(41);Check(voice==1&&choice==Effects.Music,"center voice option");
            click(9);click(32);Check(choice==9&&rate==2&&saved<0,"trial does not commit");
            click(21);Check(choice==1,"tour starts");
            click(21);click(20);Check(choice==0,"energy shortcut");
            click(8);click(22);Check(view.Accepted&&saved==8,"save gallery choice");
        }
    }
    static void LanguageTests(){
        Check(Ui.IsArabic("","ar")&&!Ui.IsArabic("","de"),"system language fallback");
        Check(Ui.IsArabic("ar","en")&&!Ui.IsArabic("en","ar"),"saved language override");
        string dir=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"test-"+Guid.NewGuid().ToString("N"))).FullName;
        string language=Path.Combine(dir,"language.txt");
        try{
            Ui.Arabic=false;
            using(var view=new Gallery(Effects.Music,1,null))
            using(var bmp=new Bitmap(744,666))using(var g=Graphics.FromImage(bmp)){
                view.ToggleLanguage=delegate{Check(Ui.Toggle(dir),"write language setting");};
                var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                var choose=typeof(Gallery).GetMethod("Choose",flags);
                Check(Effects.Names[11]=="Audio sync"&&VoiceWave.Names[0]=="Off","English catalog");
                var names=Effects.Names;var notes=Effects.Notes;
                view.VoiceStyle=VoiceWave.Center;
                view.Current=delegate{return new[]{0x1AED95,0x95EE5B,0x8562F7,0x2BB6FF};};
                view.Render(g,4.7);bmp.Save("gallery-en.png");
                choose.Invoke(view,new object[]{24});
                Ui.Arabic=false;Ui.Load(dir);
                Check(Ui.Arabic&&Effects.Names[11]=="إيقاع الصوت"&&PowerColor.Label(PowerColor.Fast)=="أداء عالٍ","Arabic catalog, persistence and tray state");
                Check(Enumerable.Range(0,Effects.Count+1).All(i=>names[i]!=Effects.Names[i]&&notes[i]!=Effects.Notes[i]&&notes[i].Length>0&&Effects.Notes[i].Length>0),"translations for every effect");
                Check(view.Selection==Effects.Music&&!view.Accepted&&!File.Exists(Path.Combine(dir,"preferences.txt")),"language change keeps uncommitted preview");
                view.Render(g,4.7);bmp.Save("gallery-ar.png");
                choose.Invoke(view,new object[]{24});
                Ui.Arabic=true;Ui.Load(dir);
                Check(!Ui.Arabic&&VoiceWave.Names[1]=="Center pulse","back to English");
            }
        }finally{if(File.Exists(language))File.Delete(language);Directory.Delete(dir,false);Ui.Arabic=false;}
    }
    static void SelectionTest(){
        // Only a test string in our own short-lived form. No other application's text is queried.
        using(var f=new Form())using(var t=new TextBox()){
            f.Text="Legion Lights";f.Size=new Size(290,116);f.StartPosition=FormStartPosition.CenterScreen;
            t.Text="أنا";t.Dock=DockStyle.Fill;t.Font=new Font("Segoe UI",18f);t.RightToLeft=RightToLeft.Yes;
            f.Controls.Add(t);
            f.Shown+=delegate{
                t.SelectAll(); IntPtr target=t.Handle;
                ThreadPool.QueueUserWorkItem(delegate{
                    System.Threading.Thread.Sleep(400);
                    bool direct=false,found=false;
                    try{
                        var x=AutomationElement.FromHandle(target);
                        if(x.Current.ProcessId==Process.GetCurrentProcess().Id){
                            direct=true;
                            found=WordKeys.FromElement(x,(uint)Process.GetCurrentProcess().Id)=="أنا";
                        }
                    }catch(Exception){}
                    Console.WriteLine("Own test control="+direct+" selected text matched="+found);
                    try{f.BeginInvoke((Action)delegate{f.Close();});}catch(InvalidOperationException){}
                });
            };
            using(var limit=new System.Windows.Forms.Timer(){Interval=2600}){
                limit.Tick+=delegate{f.Close();};limit.Start();Application.Run(f);
            }
        }
    }
}
