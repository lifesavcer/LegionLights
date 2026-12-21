using System;

// Left and right keep independent light envelopes, never audio buffers.
// A quick attack lights the center. A slower average separates short accents
// from sustained tones, so the outside pair still moves during loud music.
sealed class Playback {
    sealed class Side {
        public double strength, average, accent;
        public void Clear(){strength=average=accent=0;}
        public void Step(double dt,double peak){
            double target=Scale(peak);
            double rise=Effects.Clamp((target-Math.Max(strength,average)-.04)*2.8);
            strength+=(target-strength)*(1-Math.Exp(-dt/(target>strength?24:148)));
            average+=(target-average)*(1-Math.Exp(-dt/430));
            accent=Math.Max(rise,accent*Math.Exp(-dt/112));
            if(strength<.004){strength=0;accent=0;}
        }
    }
    readonly Side left=new Side(),right=new Side();
    long last=-1;
    public bool Active {get{return left.strength>0||right.strength>0;}}
    public static double Scale(double peak){
        if(peak<=.00035 || Double.IsNaN(peak) || Double.IsInfinity(peak))return 0;
        return Effects.Clamp(Math.Log(1+120*(peak-.00035))/Math.Log(121));
    }
    public void Feed(long ms,double l,double r){
        if(last>=0 && (ms<last||ms-last>500))Reset();
        double dt=last<0?35:Math.Max(1,ms-last);
        left.Step(dt,l);right.Step(dt,r);last=ms;
    }
    public void Reset(){last=-1;left.Clear();right.Clear();}
    public static int Color(int i,int power,double strength,double accent){
        int idle=Lights.Mix(0,power,power==PowerColor.Quiet?.17:.23);
        bool middle=i==1||i==2;
        double amount=middle?Effects.Clamp(Math.Sqrt(strength)*.96+.12*accent)
                            :Effects.Clamp((strength-.16)*1.12+.55*accent);
        int hue=middle?Lights.Mix(0x057FEE,0x24FFCF,strength)
                      :Lights.Mix(0x8041FF,0xFF3DAD,accent);
        if(middle)hue=Lights.Mix(hue,0xBEFFF9,.46*accent);
        return Lights.Mix(idle,hue,amount);
    }
    public int Zone(int i,int power){
        Side s=i<2?left:right;
        return Color(i,power,s.strength,s.accent);
    }
}
