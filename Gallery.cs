using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;

// The gallery previews the same frame on screen and on the keyboard.
// Closing without Apply restores the previous mode. Language changes are immediate.
sealed class Gallery : Form {
    const int W=744,H=666;
    static readonly Color Ink=Color.FromArgb(242,247,251),Muted=Color.FromArgb(167,181,203),Mint=Color.FromArgb(104,239,205);
    static readonly Color Bg=Color.FromArgb(14,18,26),Panel=Color.FromArgb(27,34,46),Hover=Color.FromArgb(38,48,64);
    static readonly string[] EnglishSpeeds={"Slow","Normal","Fast"};
    static readonly string[] ArabicSpeeds={"هادئة","عادية","سريعة"};
    readonly Font h1=new Font("Segoe UI",24,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font face=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font small=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Timer animate=new Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    public Action<int,int> Preview;
    public Action<int,int> Apply;
    public Func<int[]> Current;
    public Func<int> Power;
    public Func<bool> AudioUnavailable;
    public Func<bool> MusicOnHold;
    public Func<bool> VoiceLive;
    public Action<int> VoiceChanged;
    public Action ToggleLanguage;
    public int VoiceStyle=VoiceWave.Center;
    public bool Accepted;
    public int Selection,Speed;
    int hovered=-1;
    long tourStart=-1;
    int tourReturn,tourStep;
    readonly float scale;
    // Both drawing and hit testing use the current reading direction.
    // The four zones inside a preview always follow the physical keyboard.
    static RectangleF LayoutRect(float x,float y,float width,float height){
        return new RectangleF(Ui.Arabic?W-x-width:x,y,width,height);
    }
    static RectangleF Auto {get{return LayoutRect(338,21,142,36);}}
    static RectangleF Tour {get{return LayoutRect(490,21,130,36);}}
    static RectangleF Language {get{return LayoutRect(630,21,94,36);}}
    static RectangleF SaveButton {get{return LayoutRect(557,602,167,43);}}
    static RectangleF CancelArea {get{return LayoutRect(463,602,82,43);}}
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int len);
    public Gallery(int selected,int speed,Icon icon){
        Text="Legion Lights";BackColor=Bg;DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;MinimizeBox=false;
        KeyPreview=true;ShowInTaskbar=true;
        if(icon!=null)Icon=(Icon)icon.Clone();
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Min(Math.Max(1f,g.DpiX/96f),Math.Min((area.Width-25f)/W,(area.Height-90f)/H));
        ClientSize=new Size((int)Math.Round(W*scale),(int)Math.Round(H*scale));
        Selection=selected;Speed=speed;
        animate.Interval=85;animate.Tick+=delegate{
            if(tourStart>=0){
                int step=(int)((clock.ElapsedMilliseconds-tourStart)/3600);
                if(step>=8)EndTour(true);
                else if(step!=tourStep){tourStep=step;SelectEffect(step+1);}
            }
            Invalidate();
        };
        Shown+=delegate{animate.Start();};
        FormClosed+=delegate{animate.Stop();};
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);
    }
    static RectangleF Tile(int n){
        int col=(n-1)%3,row=(n-1)/3;return LayoutRect(20+col*238,158+row*92,228,82);
    }
    static RectangleF SpeedButton(int i){return LayoutRect(85+i*78,605,74,37);}
    static RectangleF VoiceButton(int i){return LayoutRect(211+i*130,537,123,37);}
    static Color RGB(int c){return Color.FromArgb(255,(c>>16)&255,(c>>8)&255,c&255);}
    static GraphicsPath Round(RectangleF r,float radius){
        float d=radius*2;var p=new GraphicsPath();
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    static void Block(Graphics g,RectangleF r,Color fill,float radius,bool border=false){
        using(var p=Round(r,radius))using(var b=new SolidBrush(fill)){
            g.FillPath(b,p);
            if(border)using(var pen=new Pen(Mint,1.5f))g.DrawPath(pen,p);
        }
    }
    static void Label(Graphics g,string text,Font font,Color color,RectangleF r,bool center=false){
        var flags=StringFormatFlags.NoWrap;
        if(Ui.Arabic)flags|=StringFormatFlags.DirectionRightToLeft;
        using(var format=new StringFormat(flags))
        using(var brush=new SolidBrush(color)){
            format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            format.LineAlignment=StringAlignment.Center;format.Trimming=StringTrimming.EllipsisCharacter;
            g.DrawString(text,font,brush,r,format);
        }
    }
    void Btn(Graphics g,RectangleF rect,string text,int idx,bool active=false,bool solid=false){
        Color fill=solid?(idx==hovered?Color.FromArgb(145,255,219):Mint):active?Color.FromArgb(25,65,64):idx==hovered?Hover:Panel;
        Block(g,rect,fill,9,active&&!solid);
        Label(g,text,solid?face:small,solid?Bg:active?Mint:Ink,rect,true);
    }
    public void Render(Graphics g,double seconds){
        g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Label(g,Ui.T("Lighting effects","تأثيرات الإضاءة"),h1,Ink,LayoutRect(20,13,306,52));
        Btn(g,Auto,Effects.Names[0],20,Selection==0);
        Btn(g,Tour,tourStart<0?Ui.T("Auto tour","جولة تلقائية"):Ui.T("Stop tour","إيقاف الجولة"),21,tourStart>=0);
        Btn(g,Language,Ui.T("العربية","English"),24);
        Block(g,new RectangleF(20,76,704,67),Color.FromArgb(19,26,37),12);
        int power=Power!=null?Power():PowerColor.Fast;
        int[] live=Current!=null?Current():null;
        float previewLeft=LayoutRect(540,89,167,42).Left;
        for(int i=0;i<4;i++){
            int c=live!=null?live[i]:Effects.Swatch(Math.Max(0,Selection),i,seconds,power);
            for(int j=0;j<3;j++)for(int k=0;k<4;k++){
                var r=new RectangleF(previewLeft+i*43+j*13,89+k*11,10.6f,8.5f);
                Block(g,r,RGB(Lights.Mix(0x263344,c,.90)),2.3f);
            }
        }
        string name=Selection<0?Ui.T("Previous mode","الوضع السابق"):Effects.Names[Selection];
        string note=Selection<0?Ui.T("Choose an effect to preview it on your keyboard.","اختر تأثيراً لمعاينته على لوحة المفاتيح"):Effects.Notes[Selection];
        if(Selection==Effects.Music && VoiceStyle!=0){
            note=Ui.T("On AC power, lights react to media and your voice.","على الشاحن، يتفاعل الضوء مع صوت الكمبيوتر وصوتك معاً");
            if(VoiceLive!=null&&VoiceLive()){
                name=Effects.Names[Effects.Music]+"  ·  "+VoiceWave.Names[VoiceStyle];
                note=Ui.T("Your voice adds a layer of light over music and video.","يظهر صوتك فوق إضاءة الموسيقى والفيديو");
            }
        }
        if(Selection==Effects.Music && AudioUnavailable!=null&&AudioUnavailable())
            note=Ui.T("Audio level unavailable. Check your output device.","تعذّرت قراءة مستوى الصوت. تأكد من توصيل السماعات.");
        if(Selection==Effects.Music && MusicOnHold!=null&&MusicOnHold())
            note=Ui.T("Paused on battery. Plug in to resume automatically.","متوقّف على البطارية. يعود تلقائياً عند توصيل الشاحن.");
        Label(g,name,face,Mint,LayoutRect(39,80,487,28));
        Label(g,note,small,Muted,LayoutRect(39,107,487,27));
        for(int n=1;n<=Effects.Count;n++){
            RectangleF r=Tile(n);bool active=n==Selection;
            Block(g,r,active?Color.FromArgb(24,56,56):hovered==n?Hover:Panel,12,active);
            Label(g,Effects.Names[n],face,active?Mint:Ink,new RectangleF(r.X+(Ui.Arabic?35:14),r.Y+6,r.Width-49,31));
            if(active)using(var pen=new Pen(Mint,2f)){
                float x=Ui.Arabic?r.Left+15:r.Right-27;
                g.DrawLines(pen,new[]{new PointF(x,r.Y+22),new PointF(x+4,r.Y+26),new PointF(x+12,r.Y+17)});
            }
            for(int i=0;i<4;i++){
                int c=Effects.Swatch(n,i,seconds*Effects.Rate(Speed),power);
                Block(g,new RectangleF(r.X+14+i*51,r.Y+44,47,24),RGB(c),5);
            }
        }
        using(var p=new Pen(Color.FromArgb(42,53,70)))g.DrawLine(p,20,525,724,525);
        Label(g,Ui.T("Microphone effect","تأثير الميكروفون"),face,Ink,LayoutRect(20,535,184,39));
        for(int i=0;i<4;i++)Btn(g,VoiceButton(i),VoiceWave.Names[i],40+i,VoiceStyle==i && (Selection==Effects.Music||i==0));
        using(var p=new Pen(Color.FromArgb(42,53,70)))g.DrawLine(p,20,586,724,586);
        Btn(g,SaveButton,Ui.T("Apply & save","تطبيق وحفظ"),22,false,true);
        Btn(g,CancelArea,Ui.T("Cancel","إلغاء"),23);
        Label(g,Ui.T("Speed","السرعة"),small,Muted,LayoutRect(20,599,60,47));
        var speeds=Ui.Arabic?ArabicSpeeds:EnglishSpeeds;
        for(int i=0;i<3;i++)Btn(g,SpeedButton(i),speeds[i],30+i,Speed==i);
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.ScaleTransform(scale,scale);Render(e.Graphics,clock.ElapsedMilliseconds*.001);
    }
    int Hit(Point pt){
        var p=new PointF(pt.X/scale,pt.Y/scale);
        for(int i=1;i<=Effects.Count;i++)if(Tile(i).Contains(p))return i;
        if(Auto.Contains(p))return 20;if(Tour.Contains(p))return 21;
        if(SaveButton.Contains(p))return 22;if(CancelArea.Contains(p))return 23;
        if(Language.Contains(p))return 24;
        for(int i=0;i<3;i++)if(SpeedButton(i).Contains(p))return 30+i;
        for(int i=0;i<4;i++)if(VoiceButton(i).Contains(p))return 40+i;
        return -1;
    }
    void SelectEffect(int value){
        Selection=value;if(Preview!=null)Preview(value,Speed);Invalidate();
    }
    void EndTour(bool restore){
        if(tourStart<0)return;tourStart=-1;
        if(restore)SelectEffect(tourReturn);
    }
    void Choose(int n){
        if(n==24){
            if(ToggleLanguage!=null)ToggleLanguage();
            hovered=-1;Cursor=Cursors.Default;Invalidate();return;
        }
        if(n==21){
            if(tourStart>=0){EndTour(false);return;}
            tourStart=clock.ElapsedMilliseconds;tourReturn=Selection;tourStep=0;SelectEffect(1);return;
        }
        if(n<0)return;
        EndTour(false);
        if(n>=1&&n<=Effects.Count)SelectEffect(n);
        else if(n==20)SelectEffect(0);
        else if(n==22){if(Apply!=null)Apply(Selection,Speed);Accepted=true;Close();}
        else if(n==23)Close();
        else if(n>=30&&n<=32){Speed=n-30;SelectEffect(Selection);}
        else if(n>=40&&n<=43){
            VoiceStyle=n-40;
            if(VoiceChanged!=null)VoiceChanged(VoiceStyle);
            SelectEffect(VoiceStyle==0?Selection:Effects.Music);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        int n=Hit(e.Location);if(hovered!=n){hovered=n;Cursor=n>=0?Cursors.Hand:Cursors.Default;Invalidate();}
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e){hovered=-1;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseClick(MouseEventArgs e){
        if(e.Button==MouseButtons.Left)Choose(Hit(e.Location));
        base.OnMouseClick(e);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if(key==(Keys.Control|Keys.G)){Choose(24);return true;}
        if(key==Keys.Escape){Close();return true;}
        if(key==Keys.Enter){Choose(22);return true;}
        if(key==Keys.Space){Choose(21);return true;}
        if(key==Keys.Home){Choose(20);return true;}
        int forward=Ui.Arabic?-1:1;
        int d=key==Keys.Left?-forward:key==Keys.Right?forward:key==Keys.Down?3:key==Keys.Up?-3:0;
        if(d!=0){Choose(Selection<1?1:1+(Selection-1+d+Effects.Count)%Effects.Count);return true;}
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void Dispose(bool disposing){
        if(disposing){animate.Dispose();h1.Dispose();face.Dispose();small.Dispose();}
        base.Dispose(disposing);
    }
}
