using System;
using System.Runtime.InteropServices;

// Original four-zone animations, calculated from monotonic elapsed time.
static class Effects {
    public const int Aurora=1, Ocean=2, Ember=3, Stars=4, Meteor=5, Scanner=6, Rainbow=7, Breath=8, Heat=9, Spot=10, Music=11, Cpu=12, Count=12;
    static readonly string[] EnglishNames={"Power colors","Aurora","Ocean waves","Embers","Starlight","Meteor","Red scanner","Rainbow","Breathe","Typing heat","Single zone","Audio sync","CPU load"};
    static readonly string[] ArabicNames={"ألوان الطاقة","الشفق القطبي","موج البحر","الجمر","ضوء النجوم","الشهاب","الماسح الأحمر","قوس قزح","تنفّس هادئ","حرارة الكتابة","منطقة واحدة","إيقاع الصوت","حمل المعالج"};
    static readonly string[] EnglishNotes={
        "Your power plan sets the color. Each key sends a ripple.",
        "Purple, green and turquoise slowly blend together.",
        "Blue crests move across a deep blue background.",
        "The glow shifts from deep red to amber.",
        "Cool flashes fade in and out across the keyboard.",
        "A bright white streak leaves a fading trail.",
        "A red beam sweeps from side to side.",
        "Colors roll from left to right.",
        "Your power plan color gently brightens and dims.",
        "Type in one zone to make its color warmer.",
        "Press a key to light its zone, then watch it fade.",
        "Plug in to see the left and right audio channels.",
        "More zones light up as CPU usage rises."
    };
    static readonly string[] ArabicNotes={
        "يتبع اللون خطة الطاقة وتتبع الموجة ضغطاتك",
        "يتدرّج الضوء ببطء بين البنفسجي والأخضر والفيروزي",
        "تتحرّك قمم زرقاء مضيئة فوق خلفية بحرية داكنة",
        "يتغيّر وهج الجمر بين الأحمر الداكن والعنبري",
        "تظهر نقاط ضوء باردة وتخفت في مناطق متفرقة",
        "يعبر شهاب أبيض وتتبعه ألوان متلاشية",
        "يتنقّل شريط أحمر بين طرفي لوحة المفاتيح",
        "تنتقل ألوان الطيف من اليسار إلى اليمين",
        "يعلو سطوع لون الطاقة وينخفض بهدوء",
        "جرّب الكتابة مراراً في المنطقة نفسها لتتحول إلى لون دافئ",
        "اضغط مفتاحاً لتضيء منطقته وحدها ثم تخفت",
        "يتبع اليمين واليسار صوت الكمبيوتر عند توصيل الشاحن",
        "تضيء المناطق تدريجياً حسب نسبة استخدام المعالج"
    };
    public static string[] Names {get{return Ui.Arabic?ArabicNames:EnglishNames;}}
    public static string[] Notes {get{return Ui.Arabic?ArabicNotes:EnglishNotes;}}
    public static readonly int[] Aura={0x302178,0x854AFF,0x1259BC,0x00E4C0,0x4FF28B,0x067C9A};
    static readonly int[] Spectrum={0xFF293C,0xFF850D,0xFFE633,0x41ED77,0x00CBE4,0x4064FF,0xB33AFF,0xFF388A};
    static readonly int[] Meter={0x18F4A8,0x9FEB32,0xFFAC18,0xFF2C40};
    static readonly double[] SwatchHeat={0.21,0.98,0.66,0.38};
    public static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
    static double Ease(double x){x=Clamp(x);return x*x*(3-2*x);}
    static double Bell(double d){return Math.Exp(-d*d);}
    static double Cyc(double x){return x-Math.Floor(x);}
    static double Cos(double x){return 0.5+0.5*Math.Cos(2*Math.PI*x);}
    static int Blend(int a,int b,double t){return Lights.Mix(a,b,t);}
    static int Palette(int[] p,double x){
        double f=Cyc(x)*p.Length;int k=(int)f%p.Length;
        return Blend(p[k],p[(k+1)%p.Length],Ease(f-Math.Floor(f)));
    }
    public static double Rate(int speed){return speed==0?0.57:speed==2?1.58:1;}
    public static int Zone(int fx,int i,double t,int power,double heat,double level){
        switch(fx){
            case Aurora:{
                double phase=t/13-i*0.153+0.054*Math.Sin(t*0.92+i*1.65);
                return Blend(0x04031A,Palette(Aura,phase),0.60+0.34*Cos(t/6.7+i*0.18));
            }
            case Ocean:{
                double crest=Math.Pow(Cos(t/4.2-i*.19),2);
                double swell=Cos(t/8+i*.27);
                return Blend(Blend(0x031345,0x0458E9,swell),0x38F1FF,crest*.90);
            }
            case Ember:{
                double v=.42+.17*Math.Sin(t*2.7+i*2.54)+.21*Math.Sin(t*4.3-i*1.46)+.085*Math.Sin(t*7.8+i*4.1)+.09*Math.Cos(t*1.6-i);
                return v<.52?Blend(0x3D0301,0xF33805,v/.52):Blend(0xF33805,0xFFB32D,(v-.52)/.43);
            }
            case Stars:{
                double peak=Math.Pow(Cos(t/(4.8+.41*i)+i*.371),8);
                return Blend(0x0C0D3B,i%2==0?0x9DEFFF:0xDFBFFF,peak);
            }
            case Meteor:{
                double x=Cyc(t/3.6)*8-1.6,tail=x-i;
                double amount=tail>=0?Math.Exp(-tail*1.08):Bell(2*tail);
                return Blend(0x080521,Blend(0x8B2CFF,0xCAFFFA,Bell(tail*1.6)),amount);
            }
            case Scanner:{
                double center=3*Cos(t/3.8);
                return Blend(0x200006,0xFF1910,Bell(1.38*(i-center)));
            }
            case Rainbow:return Palette(Spectrum,t/9.6-i*.185);
            case Breath:return Blend(0,power,.115+.76*Cos(t/6.6));
            case Heat:{
                double v=Clamp(heat);
                return v<.5?Blend(0x090D36,0xC241FF,v*2):Blend(0xC241FF,0xFF7508,(v-.5)*2);
            }
            case Spot:return 0;
            case Music:return Playback.Color(i,power,level,.35);
            case Cpu:return Blend(0x07121C,Meter[i],Clamp(4*level-i));
            default:return Blend(0,power,.23);
        }
    }
    // Gallery swatches are illustrations. They never poll the audio device or sample input.
    public static int Swatch(int fx,int i,double t,int power){
        if(fx==Spot)return i==1?0x58F1CD:0x202C39;
        return Zone(fx,i,t,power,SwatchHeat[i],fx==Music?.78:.88);
    }
}
sealed class LoadMeter {
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
    ulong oldIdle,oldSum;
    long next;
    double load;
    public double Read(long now){
        if(now<next)return load;
        ulong idle,kernel,user;
        if(GetSystemTimes(out idle,out kernel,out user)){
            ulong sum=kernel+user;
            if(oldSum>0 && sum>oldSum && idle>=oldIdle)load=Effects.Clamp(1.0-(idle-oldIdle)/(double)(sum-oldSum));
            oldSum=sum;oldIdle=idle;
        }
        next=now+480;return load;
    }
    public void Reset(){oldSum=0;next=0;load=0;}
}
