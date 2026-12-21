using System;

// Four LED intensities calculated from Windows' normalized input level.
// Short-lived envelope values drive the delayed light; no audio samples are requested.
sealed class VoiceWave {
    public const int Disabled=0,Center=1,Travel=2,Bar=3;
    static readonly string[] EnglishNames={"Off","Center pulse","Traveling wave","Level meter"};
    static readonly string[] ArabicNames={"إيقاف","من الوسط","موجة عابرة","مؤشر الصوت"};
    public static string[] Names {get{return Ui.Arabic?ArabicNames:EnglishNames;}}
    static readonly int[] gradient={0x39F7E5,0x299DFF,0x9362FF,0xFF5EB3};
    static readonly int[] meter={0x12F78A,0x83FB4D,0xFFBD17,0xFF3D28};
    const int Dim=0x060925;
    readonly long[] ticks=new long[18];
    readonly double[] brightness=new double[18];
    int head=-1;
    double envelope,held;
    long holdUntil,last;
    public bool Active {get;private set;}
    public void Reset(){
        if(!Active)return;
        Active=false;head=-1;last=0;envelope=held=0;holdUntil=0;
        Array.Clear(ticks,0,ticks.Length);Array.Clear(brightness,0,brightness.Length);
    }
    public static double Strength(double peak){
        if(peak<=.006 || Double.IsNaN(peak) || Double.IsInfinity(peak))return 0;
        return Effects.Clamp(Math.Log(1+Math.Max(0,peak-.006)*40)/Math.Log(23));
    }
    public void Feed(long ms,double peak){
        if(Active && (ms<last||ms-last>450))Reset();
        double dt=Active?Math.Max(1,ms-last):38;
        Active=true;last=ms;
        double target=Strength(peak);
        envelope+=(target-envelope)*(1-Math.Exp(-dt/(target>envelope?30.0:134.0)));
        if(envelope<.003)envelope=0;
        if(envelope>=held){held=envelope;holdUntil=ms+90;}
        else if(ms>holdUntil)held=Math.Max(envelope,held-dt/400);
        head=(head+1)%ticks.Length;
        ticks[head]=ms+1;brightness[head]=envelope;
    }
    double Delayed(long ms){
        if(!Active||ms<0)return 0;
        int j=head;
        for(int step=0;step<ticks.Length;step++){
            if(ticks[j]==0)return 0;
            long time=ticks[j]-1;
            if(time<=ms){
                if(j==head)return brightness[j];
                int k=(j+1)%ticks.Length;
                double u=Effects.Clamp((ms-time)/(double)Math.Max(1,ticks[k]-ticks[j]));
                return brightness[j]+(brightness[k]-brightness[j])*u;
            }
            j=(j+ticks.Length-1)%ticks.Length;
        }
        return 0;
    }
    // Apply this zone's delayed intensity directly to the live background.
    // An open but quiet mic must pass through the playback color unchanged.
    public int Zone(int i,int style,long now,int background,bool blend){
        if(!Active||style==Disabled||now-last>450)return background;
        int color;double v;
        if(style==Bar){
            v=Effects.Clamp(4*envelope-i);
            if(held>.05 && i==Math.Min(3,(int)(4*held)))v=Math.Max(v,.36);
            color=meter[i];
        }else if(style==Travel){
            v=Delayed(now-85*i);color=gradient[i];
        }else{
            bool middle=i==1||i==2;
            double x=middle?envelope:Delayed(now-100);
            v=middle?Effects.Clamp(x*1.35):Effects.Clamp((x-.08)*1.23);
            color=middle?Lights.Mix(0x10E9BB,0xB9FCFF,x*x):Lights.Mix(0x6251FF,0xE643FB,x);
        }
        return blend?Lights.Mix(background,color,.71*v):Lights.Mix(Dim,color,v);
    }
    public int[] Frame(int style,long now){
        int[] rgb=new int[4];
        for(int i=0;i<4;i++)rgb[i]=Zone(i,style,now,0,false);
        return rgb;
    }
}
