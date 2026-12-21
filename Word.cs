using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed class WordKeys {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    public static bool German(){
        uint pid;
        return (GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(),out pid)).ToInt64()&1023)==7;
    }
    // Called only on the explicit global shortcut. No clipboard access or text log.
    public static string Selection(){
        try{
            IntPtr h=GetForegroundWindow();uint pid;GetWindowThreadProcessId(h,out pid);
            var el=AutomationElement.FocusedElement;
            string result=FromElement(el,pid);
            return h==GetForegroundWindow()?result:"";
        } catch(Exception){return "";}
    }
    public static string FromElement(AutomationElement el,uint pid){
        try{
            for(int i=0;i<8 && el!=null;i++){
                if(el.Current.IsPassword || el.Current.ProcessId!=(int)pid)return "";
                object obj;
                if(el.TryGetCurrentPattern(TextPattern.Pattern,out obj)){
                    var ranges=((TextPattern)obj).GetSelection();
                    if(ranges.Length==1){
                        string text=ranges[0].GetText(40);
                        if(!String.IsNullOrWhiteSpace(text))return text;
                    }
                }
                el=TreeWalker.ControlViewWalker.GetParent(el);
            }
        } catch(Exception){}
        return "";
    }
    static readonly string[] latin={"1234567890-=","QWERTYUIOP[]","ASDFGHJKL;'","ZXCVBNM,./"};
    static readonly string[] de={"1234567890ß´","QWERTZUIOPÜ+","ASDFGHJKLÖÄ","YXCVBNM,.-"};
    static readonly string[] ar={"1234567890-=","ضصثقفغعهخحجد","شسيبلاتنمكط","ئءؤر~ىةوزظ"};
    public readonly string[] rows;
    public readonly int[] ids,zones;
    public readonly bool arabic;
    public WordKeys(string word,bool german){
        word=(word??"").Trim();
        foreach(char c in word)if(c>='\u0621'&&c<='\u064a')arabic=true;
        rows=arabic?ar:(german?de:latin);
        var a=new List<int>();var z=new List<int>();
        foreach(char raw in word){
            if(a.Count>=20 || (a.Count>0 && Char.IsWhiteSpace(raw)))break;
            char ch=raw=='ß'?'ß':Char.ToUpperInvariant(raw);
            if("أإآٱ".IndexOf(ch)>=0)ch='ا';
            if(ch>='٠'&&ch<='٩')ch=(char)('0'+ch-'٠');
            if(ch=='ذ'){a.Add(98);z.Add(0);continue;}
            if(ch=='~')continue;
            for(int r=0;r<4;r++){
                int k=rows[r].IndexOf(ch);if(k<0)continue;
                a.Add(r*16+k);z.Add(Zone(r,k));break;
            }
        }
        ids=a.ToArray();zones=z.ToArray();
    }
    static int Zone(int r,int k){
        switch(r){
            case 0:return k<4?0:k<9?1:2;
            case 1:return k<3?0:k<8?1:2;
            case 2:return k<3?0:k<8?1:2;
            default:return k<2?0:k<8?1:2;
        }
    }
    public static int ScanZone(int scan,int flags){
        if((flags&2)!=0){
            if(scan==0x35||scan==0x1c)return 3;
            if(scan==0x5b)return 0;
            if(scan==0x38)return 1;
            return 2;
        }
        if(scan>=2&&scan<=13)return Zone(0,scan-2);
        if(scan>=16&&scan<=27)return Zone(1,scan-16);
        if(scan>=30&&scan<=40)return Zone(2,scan-30);
        if(scan>=44&&scan<=53)return Zone(3,scan-44);
        if(scan>=71&&scan<=83||scan==55||scan==69)return 3;
        if(scan==57 || (scan>=63&&scan<=68))return 1;
        if(scan==14||scan==28||scan==43||scan==54||scan==87||scan==88)return 2;
        if(scan==1||scan==15||scan==29||scan==41||scan==42||scan==56||scan==58||(scan>=59&&scan<=62))return 0;
        return -1;
    }
}

sealed class KeyCard:Form {
    WordKeys word;
    int index;
    public KeyCard(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;DoubleBuffered=true;Opacity=0.98;
        BackColor=Color.FromArgb(15,21,32);
        AutoScaleMode=AutoScaleMode.None;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80|0x20|0x80000;return p;}}
    public void Set(WordKeys w,int pos){
        if(word==w && index==pos)return;
        word=w;index=pos;
        if(word==null){Hide();return;}
        Rectangle bounds=Screen.FromPoint(Cursor.Position).WorkingArea;
        int width=Math.Min(620,(int)(bounds.Width*0.84));
        int height=(int)(width*246.0/620);
        Bounds=new Rectangle(bounds.Left+(bounds.Width-width)/2,bounds.Bottom-height-30,width,height);
        if(!Visible)Show();
        Invalidate();
    }
    static void Fill(Graphics g,Brush b,float x,float y,float w,float h,float r){
        using(var path=new GraphicsPath()){
            path.AddArc(x,y,r,r,180,90);path.AddArc(x+w-r,y,r,r,270,90);
            path.AddArc(x+w-r,y+h-r,r,r,0,90);path.AddArc(x,y+h-r,r,r,90,90);
            path.CloseFigure();g.FillPath(b,path);
        }
    }
    public void PaintCard(Graphics g,WordKeys w,int pos){
        if(w==null)return;
        g.Clear(BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var strong=new SolidBrush(Color.FromArgb(89,249,206)))
        using(var dim=new SolidBrush(Color.FromArgb(35,47,63)))
        using(var faint=new SolidBrush(Color.FromArgb(154,172,192)))
        using(var accent=new SolidBrush(Color.FromArgb(23,87,87)))
        using(var ink=new SolidBrush(BackColor))
        using(var face=new Font("Segoe UI",18,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var title=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.DrawString("LEGION   /   "+Math.Min(w.ids.Length,pos+1)+"  ·  "+w.ids.Length,title,strong,19,12);
            g.DrawString(Ui.T("Word guide","حروف الكلمة"),title,Brushes.White,new RectangleF(453,7,160,32),fmt);
            int[] offsets={16,37,49,72};
            for(int row=0;row<4;row++){
                for(int k=w.arabic&&row==0?-1:0;k<w.rows[row].Length;k++){
                    int id=k<0?98:row*16+k;
                    string label=k<0?"ذ":w.rows[row][k].ToString();
                    if(label=="~")label="لا";
                    bool lit=pos<w.ids.Length&&w.ids[pos]==id;
                    bool included=Array.IndexOf(w.ids,id)>=0;
                    float x=offsets[row]+45*k+(row==0&&w.arabic?45:0);
                    var box=new RectangleF(x,48+45*row,40,39);
                    Fill(g,lit?strong:included?accent:dim,box.X,box.Y,40,39,12);
                    g.DrawString(label,face,lit?ink:included?Brushes.White:faint,box,fmt);
                }
            }
            Fill(g,dim,17,232,586,3,3);
            Fill(g,strong,17,232,586f*Math.Min(pos+1,w.ids.Length)/Math.Max(1,w.ids.Length),3,3);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.ScaleTransform(Width/620f,Height/246f);PaintCard(e.Graphics,word,index);
    }
}
