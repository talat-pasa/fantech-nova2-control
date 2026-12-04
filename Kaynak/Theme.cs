using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NovaLight {
    public static class Theme {
        // Graphite surfaces with the Nova II light-bar blue as accent (violet only in gradients).
        public static readonly Color Background=Color.FromArgb(11,13,18), Sidebar=Color.FromArgb(15,18,25), Card=Color.FromArgb(21,25,34), Inset=Color.FromArgb(28,33,44);
        public static readonly Color Border=Color.FromArgb(37,43,56), Text=Color.FromArgb(242,244,248), Muted=Color.FromArgb(142,151,171), Faint=Color.FromArgb(92,101,120);
        public static readonly Color Accent=Color.FromArgb(79,125,255), Accent2=Color.FromArgb(138,92,255), Blue=Color.FromArgb(79,125,255);
        public static readonly Color Green=Color.FromArgb(61,214,140), Amber=Color.FromArgb(240,180,85), Danger=Color.FromArgb(255,118,132);
        public static Font UI(float size,FontStyle style=FontStyle.Regular){return new Font("Segoe UI",size,style);}
        public static Font Title(float size){return new Font("Segoe UI Semibold",size);}
        public static Font Glyphs(float size){return new Font("Segoe MDL2 Assets",size);}
        public static GraphicsPath Round(RectangleF r,float radius) {
            float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        public static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}

        // App icon: blue→violet tile, white gamepad with a glowing light bar.
        public static void Logo(Graphics g,RectangleF area) {
            var saved=g.Save();g.TranslateTransform(area.X,area.Y);g.ScaleTransform(area.Width/100,area.Height/100);g.SmoothingMode=SmoothingMode.AntiAlias;
            bool small=area.Width<=24;
            using(var p=Round(new RectangleF(2,2,96,96),small?20:26)) {
                using(var brush=new LinearGradientBrush(new PointF(0,0),new PointF(100,100),Color.FromArgb(92,140,255),Color.FromArgb(132,82,246)))g.FillPath(brush,p);
                if(!small)using(var shine=new LinearGradientBrush(new PointF(0,2),new PointF(0,52),Color.FromArgb(46,255,255,255),Color.FromArgb(0,255,255,255))){
                    var clip=g.Save();g.SetClip(p);g.FillRectangle(shine,0,0,100,52);g.Restore(clip);}
            }
            using(var body=new GraphicsPath()) {
                body.AddBezier(22,38,31,29,69,29,78,38);body.AddBezier(78,38,83,45,92,72,83,77);
                body.AddBezier(83,77,76,82,67,66,61,65);body.AddLine(61,65,39,65);body.AddBezier(39,65,33,66,24,82,17,77);
                body.AddBezier(17,77,8,72,17,45,22,38);body.CloseFigure();
                using(var fill=new SolidBrush(Color.White))g.FillPath(fill,body);
            }
            Color ink=Color.FromArgb(98,96,246);
            float w=small?6:4.5f;
            using(var pen=new Pen(ink,w)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,27,51,39,51);g.DrawLine(pen,33,45,33,57);}
            using(var brush=new SolidBrush(ink)){float r=small?7:5.5f;g.FillEllipse(brush,64-r/2,46-r/2,r,r);g.FillEllipse(brush,72-r/2,53-r/2,r,r);}
            if(!small){
                using(var glow=new Pen(Color.FromArgb(70,110,231,255),9)){glow.StartCap=glow.EndCap=LineCap.Round;g.DrawLine(glow,41,37,59,37);}
                using(var bar=new Pen(Color.FromArgb(70,200,255),3.2f)){bar.StartCap=bar.EndCap=LineCap.Round;g.DrawLine(bar,41,37,59,37);}
            }
            g.Restore(saved);
        }
    }

    public sealed class RoundedPanel : Panel {
        public Color FillColor=Theme.Card;
        public float Radius=16;
        public RoundedPanel() {DoubleBuffered=true;BackColor=Theme.Card;ResizeRedraw=true;}
        protected override void OnPaintBackground(PaintEventArgs e) {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.Clear(Parent==null?Theme.Background:Parent.BackColor);
            using(var p=Theme.Round(new RectangleF(.5f,.5f,Width-1,Height-1),Radius)) {
                using(var brush=new SolidBrush(FillColor))e.Graphics.FillPath(brush,p);
                using(var pen=new Pen(Theme.Border))e.Graphics.DrawPath(pen,p);
            }
        }
    }
    public sealed class BrandMark : Control {
        public BrandMark(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);}
        protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Parent==null?Theme.Background:Parent.BackColor);Theme.Logo(e.Graphics,new RectangleF(0,0,Width,Height));}
    }
    public sealed class CleanNumberInput : TextBox {
        decimal current;
        public decimal Minimum=0,Maximum=100;
        public event EventHandler ValueChanged;
        public decimal Value {
            get{return current;}
            set{decimal next=Math.Max(Minimum,Math.Min(Maximum,value));bool changed=current!=next;current=next;string text=next.ToString("0");if(Text!=text)Text=text;if(changed&&ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}
        }
        public CleanNumberInput(){MaxLength=3;BorderStyle=BorderStyle.None;}
        protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);int number;if(Int32.TryParse(Text,out number)&&number>=Minimum&&number<=Maximum&&current!=number){current=number;if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
        void ValidateEntry(){int n;if(Int32.TryParse(Text,out n))Value=n;else Text=current.ToString("0");}
        protected override void OnLeave(EventArgs e){ValidateEntry();base.OnLeave(e);}
        protected override void OnKeyPress(KeyPressEventArgs e){if(!Char.IsControl(e.KeyChar)&&!Char.IsDigit(e.KeyChar))e.Handled=true;base.OnKeyPress(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){Value+=e.KeyCode==Keys.Up?1:-1;e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Enter){ValidateEntry();e.SuppressKeyPress=true;}base.OnKeyDown(e);}
    }
    public sealed class DevicePicker : ComboBox {
        public DevicePicker(){DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=26;DropDownStyle=ComboBoxStyle.DropDownList;FlatStyle=FlatStyle.Flat;BackColor=Theme.Inset;ForeColor=Theme.Text;Font=Theme.UI(10);}
        protected override void OnDrawItem(DrawItemEventArgs e){
            bool hot=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
            using(var b=new SolidBrush(hot?Theme.Mix(Theme.Inset,Theme.Accent,.28f):Theme.Inset))e.Graphics.FillRectangle(b,e.Bounds);
            string text=e.Index>=0?GetItemText(Items[e.Index]):L.T("Kol seçilmedi","No controller selected");
            TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(e.Bounds.X+9,e.Bounds.Y,e.Bounds.Width-36,e.Bounds.Height),e.Index>=0?Theme.Text:Theme.Faint,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr hwnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        protected override void WndProc(ref Message message){
            base.WndProc(ref message);
            if(message.Msg==0x000f||message.Msg==0x0085){
                // Window DC: the flat combo's own light frame sits partly outside the client area.
                IntPtr dc=GetWindowDC(Handle);
                try{using(var g=Graphics.FromHdc(dc)){
                    var arrow=new Rectangle(Width-28,1,27,Height-2);using(var b=new SolidBrush(Theme.Inset))g.FillRectangle(b,arrow);
                    using(var inner=new Pen(Theme.Inset,2))g.DrawRectangle(inner,1.5f,1.5f,Width-3,Height-3);
                    using(var pen=new Pen(Focused?Theme.Accent:Theme.Border))g.DrawRectangle(pen,0,0,Width-1,Height-1);
                    g.SmoothingMode=SmoothingMode.AntiAlias;float x=Width-15,y=Height/2f;
                    using(var pen=new Pen(Theme.Muted,1.6f))g.DrawLines(pen,new PointF[]{new PointF(x-4,y-2),new PointF(x,y+2),new PointF(x+4,y-2)});
                }}finally{ReleaseDC(Handle,dc);}
            }
        }
    }
    public sealed class ActionButton : Button {
        public bool Primary, Selected, Nav;
        public string Glyph;
        bool hovering;
        public ActionButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;ForeColor=Theme.Text;Font=Theme.UI(10,FontStyle.Bold);}
        protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hovering=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Card:Parent.BackColor);
            var r=new RectangleF(.5f,.5f,Width-1,Height-1);
            if(Nav){PaintNav(g,r);return;}
            using(var p=Theme.Round(r,10)) {
                if(Primary&&Enabled) {
                    using(var b=new LinearGradientBrush(new PointF(0,0),new PointF(Width,Height),hovering?Theme.Mix(Theme.Accent,Color.White,.12f):Theme.Accent,hovering?Theme.Mix(Theme.Accent2,Color.White,.12f):Theme.Accent2))g.FillPath(b,p);
                } else {
                    Color fill=!Enabled?Color.FromArgb(31,35,45):Selected?Theme.Mix(Theme.Inset,Theme.Accent,.22f):hovering?Theme.Mix(Theme.Inset,Color.White,.05f):Theme.Inset;
                    using(var b=new SolidBrush(fill))g.FillPath(b,p);
                    using(var pen=new Pen(Selected?Theme.Accent:Theme.Border))g.DrawPath(pen,p);
                }
                if(Focused&&ShowFocusCues)using(var pen=new Pen(Color.FromArgb(150,Theme.Text))){pen.DashStyle=DashStyle.Dot;g.DrawRectangle(pen,5,5,Width-11,Height-11);}
            }
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Theme.Faint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        void PaintNav(Graphics g,RectangleF r) {
            if(Selected||hovering)using(var p=Theme.Round(r,10))using(var b=new SolidBrush(Selected?Theme.Mix(Theme.Sidebar,Theme.Accent,.18f):Theme.Mix(Theme.Sidebar,Color.White,.04f)))g.FillPath(b,p);
            if(Selected)using(var p=Theme.Round(new RectangleF(0,10,3.5f,Height-20),2))using(var b=new SolidBrush(Theme.Accent))g.FillPath(b,p);
            Color ink=Selected?Theme.Text:Theme.Muted;
            if(Glyph!=null)using(var f=Theme.Glyphs(13))TextRenderer.DrawText(g,Glyph,f,new Rectangle(14,0,24,Height),Selected?Theme.Accent:ink,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            using(var f=Theme.UI(10.5f,Selected?FontStyle.Bold:FontStyle.Regular))TextRenderer.DrawText(g,Text,f,new Rectangle(48,0,Width-52,Height),ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
            if(Focused&&ShowFocusCues)using(var pen=new Pen(Color.FromArgb(150,Theme.Text))){pen.DashStyle=DashStyle.Dot;g.DrawRectangle(pen,3,3,Width-7,Height-7);}
        }
    }
    public sealed class ToggleSwitch : CheckBox {
        public ToggleSwitch(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);AutoSize=false;Size=new Size(48,28);Cursor=Cursors.Hand;AccessibleName=L.T("Otomatik uygula","Apply automatically");}
        protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Card:Parent.BackColor);
            var track=new RectangleF(1,3,Width-2,Height-6);
            using(var p=Theme.Round(track,12)) {
                if(Checked)using(var b=new LinearGradientBrush(track,Theme.Accent,Theme.Accent2,0f))g.FillPath(b,p);
                else using(var b=new SolidBrush(Color.FromArgb(48,54,68)))g.FillPath(b,p);
            }
            using(var b=new SolidBrush(Enabled?Color.White:Color.Silver))g.FillEllipse(b,Checked?Width-23:5,6,18,18);
            if(Focused&&ShowFocusCues)using(var p=new Pen(Theme.Muted)){p.DashStyle=DashStyle.Dot;g.DrawRectangle(p,0,0,Width-1,Height-1);}
        }
    }
    public sealed class LightSlider : Control {
        int value;
        public int Maximum=100;
        public event EventHandler ValueChanged;
        public int Value {get{return value;}set{int v=Math.Max(0,Math.Min(Maximum,value));if(this.value==v)return;this.value=v;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);}}
        public LightSlider(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;AccessibleName=L.T("Parlaklık sürgüsü","Brightness slider");AccessibleRole=AccessibleRole.Slider;}
        protected override AccessibleObject CreateAccessibilityInstance(){return new SliderAccessible(this);}
        sealed class SliderAccessible:ControlAccessibleObject {
            readonly LightSlider owner;public SliderAccessible(LightSlider control):base(control){owner=control;}
            public override string Value {get{return owner.Value.ToString();}set{int n;if(Int32.TryParse(value,out n))owner.Value=n;}}
            public override AccessibleRole Role {get{return AccessibleRole.Slider;}}
        }
        void SetFromX(int x){Value=(int)Math.Round((double)Maximum*(x-12)/Math.Max(1,Width-24));}
        protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;SetFromX(e.X);}base.OnMouseDown(e);}
        protected override void OnMouseMove(MouseEventArgs e){if(Capture)SetFromX(e.X);base.OnMouseMove(e);}
        protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
        protected override bool IsInputKey(Keys key){return key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e){switch(e.KeyCode){case Keys.Left:case Keys.Down:Value--;break;case Keys.Right:case Keys.Up:Value++;break;case Keys.Home:Value=0;break;case Keys.End:Value=Maximum;break;case Keys.PageDown:Value-=10;break;case Keys.PageUp:Value+=10;break;default:base.OnKeyDown(e);return;}e.Handled=true;}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);float y=Height/2f,x=12+(Width-24)*Value/(float)Math.Max(1,Maximum);
            using(var pen=new Pen(Color.FromArgb(40,46,60),6)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,12,y,Width-12,y);}
            if(Value>0)using(var b=new LinearGradientBrush(new PointF(12,0),new PointF(Math.Max(13,x),0),Theme.Accent,Theme.Mix(Theme.Accent,Color.FromArgb(110,220,255),.6f)))using(var pen=new Pen(b,6)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,12,y,x,y);}
            using(var b=new SolidBrush(Color.FromArgb(40,Theme.Accent)))g.FillEllipse(b,x-15,y-15,30,30);
            using(var b=new SolidBrush(Theme.Text))g.FillEllipse(b,x-8,y-8,16,16);
            if(Focused)using(var pen=new Pen(Theme.Accent,1.5f))g.DrawEllipse(pen,x-11,y-11,22,22);
        }
    }

    // Round badge with a glyph; color tells the state at a glance.
    public sealed class StatusBadge : Control {
        Color tone=Theme.Faint;string glyph="";
        public StatusBadge(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        public void Set(Color color,string symbol){tone=color;glyph=symbol;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Card:Parent.BackColor);
            float s=Math.Min(Width,Height)-2;
            using(var b=new SolidBrush(Color.FromArgb(34,tone)))g.FillEllipse(b,1,1,s,s);
            using(var pen=new Pen(Color.FromArgb(120,tone),1.5f))g.DrawEllipse(pen,1,1,s,s);
            using(var f=Theme.Glyphs(s*0.34f))TextRenderer.DrawText(g,glyph,f,new Rectangle(1,1,(int)s,(int)s),tone,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }

    public sealed class Dot : Control {
        Color tone=Theme.Faint;
        public Color Tone{get{return tone;}set{tone=value;Invalidate();}}
        public Dot(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Size=new Size(10,10);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.Clear(Parent==null?Theme.Card:Parent.BackColor);
            using(var b=new SolidBrush(Color.FromArgb(50,tone)))e.Graphics.FillEllipse(b,0,0,Width-1,Height-1);
            using(var b=new SolidBrush(tone))e.Graphics.FillEllipse(b,2,2,Width-5,Height-5);
        }
    }

    // Light bar colour picker: preset dots plus a "custom" dot that opens the Windows colour dialog.
    public sealed class ColorSwatches : Control {
        public static readonly Color[] Presets={Color.FromArgb(0,0,255),Color.FromArgb(0,190,255),Color.FromArgb(130,0,255),Color.FromArgb(255,0,170),
            Color.FromArgb(255,0,0),Color.FromArgb(255,90,0),Color.FromArgb(255,200,0),Color.FromArgb(0,255,70),Color.FromArgb(255,255,255)};
        public static string[] Names{get{return L.IsEnglish?new[]{"blue","ice blue","purple","pink","red","orange","yellow","green","white"}:new[]{"mavi","buz mavisi","mor","pembe","kırmızı","turuncu","sarı","yeşil","beyaz"};}}
        Color value=Color.FromArgb(0,0,255);int hover=-1;
        const int D=26,Gap=11;
        public event EventHandler ValueChanged;
        public ColorSwatches(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;AccessibleName=L.T("Işık rengi","Light colour");}
        public Color Value{get{return value;}set{Color v=Color.FromArgb(value.R,value.G,value.B);if(Same(v,this.value))return;this.value=v;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
        public static bool Same(Color a,Color b){return a.R==b.R&&a.G==b.G&&a.B==b.B;}
        public static int IndexOf(Color c){for(int i=0;i<Presets.Length;i++)if(Same(Presets[i],c))return i;return -1;}
        Rectangle Slot(int i){return new Rectangle(4+i*(D+Gap),(Height-D)/2,D,D);}
        int HitTest(Point p){for(int i=0;i<=Presets.Length;i++){var r=Slot(i);r.Inflate(4,4);if(r.Contains(p))return i;}return -1;}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Card:Parent.BackColor);
            int selected=IndexOf(value);
            for(int i=0;i<=Presets.Length;i++){
                var r=Slot(i);bool custom=i==Presets.Length;
                if(custom){
                    Color[] wheel={Color.FromArgb(255,60,60),Color.FromArgb(255,210,0),Color.FromArgb(0,220,120),Color.FromArgb(0,150,255),Color.FromArgb(170,60,255),Color.FromArgb(255,60,180)};
                    for(int k=0;k<wheel.Length;k++)using(var b=new SolidBrush(wheel[k]))g.FillPie(b,r,k*60-90,60);
                    if(selected<0){using(var b=new SolidBrush(Theme.Card))g.FillEllipse(b,r.X+6,r.Y+6,D-12,D-12);using(var b=new SolidBrush(value))g.FillEllipse(b,r.X+8,r.Y+8,D-16,D-16);}
                } else using(var b=new SolidBrush(Presets[i]))g.FillEllipse(b,r);
                using(var pen=new Pen(Color.FromArgb(60,255,255,255)))g.DrawEllipse(pen,r);
                bool on=custom?selected<0:selected==i;
                if(on||hover==i){var ring=r;ring.Inflate(4,4);using(var pen=new Pen(on?Theme.Text:Theme.Faint,on?2f:1.5f))g.DrawEllipse(pen,ring);}
            }
            if(Focused&&ShowFocusCues)using(var p=new Pen(Theme.Muted)){p.DashStyle=DashStyle.Dot;g.DrawRectangle(p,0,0,Width-1,Height-1);}
        }
        protected override void OnMouseMove(MouseEventArgs e){int h=HitTest(e.Location);if(h!=hover){hover=h;Cursor=h>=0?Cursors.Hand:Cursors.Default;Invalidate();}base.OnMouseMove(e);}
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseClick(MouseEventArgs e){int h=HitTest(e.Location);if(h>=0){Focus();Pick(h);}base.OnMouseClick(e);}
        protected override bool IsInputKey(Keys key){return key==Keys.Left||key==Keys.Right||base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e){
            int i=IndexOf(value);
            if(e.KeyCode==Keys.Right){Pick(Math.Min(Presets.Length-1,i+1));e.Handled=true;}
            else if(e.KeyCode==Keys.Left){Pick(Math.Max(0,i<0?Presets.Length-1:i-1));e.Handled=true;}
            else if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){Pick(Presets.Length);e.Handled=true;}
            base.OnKeyDown(e);
        }
        void Pick(int i){
            if(i<Presets.Length){Value=Presets[i];return;}
            using(var dialog=new ColorDialog{Color=value,FullOpen=true,AnyColor=true})if(dialog.ShowDialog(FindForm())==DialogResult.OK)Value=dialog.Color;
        }
    }

    public sealed class ControllerArt : Control {
        int brightness=5;Color light=Color.FromArgb(0,0,255);
        public int Brightness{get{return brightness;}set{brightness=value;Invalidate();}}
        public Color LightColor{get{return light;}set{light=value;Invalidate();}}
        public ControllerArt(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);BackColor=Theme.Card;}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
            float scale=Math.Min(Width/320f,Height/230f);g.TranslateTransform((Width-320*scale)/2,(Height-230*scale)/2);g.ScaleTransform(scale,scale);
            if(brightness>0)using(var halo=new GraphicsPath()){
                halo.AddEllipse(40,-40,240,190);
                using(var b=new PathGradientBrush(halo){CenterColor=Color.FromArgb(18+brightness*60/100,light),SurroundColors=new[]{Color.FromArgb(0,light)}})g.FillPath(b,halo);
            }
            using(var b=new SolidBrush(Color.FromArgb(70,0,0,0)))g.FillEllipse(b,42,185,237,28);
            using(var trigger=new SolidBrush(Color.FromArgb(44,49,62))){g.FillRectangle(trigger,67,39,42,15);g.FillRectangle(trigger,211,39,42,15);}
            using(var path=new GraphicsPath()) {
                path.AddBezier(67,55,92,37,113,48,133,48);path.AddLine(133,48,187,48);path.AddBezier(187,48,207,48,228,37,253,55);
                path.AddBezier(253,55,274,75,292,161,284,190);path.AddBezier(284,190,275,214,249,184,225,157);
                path.AddBezier(225,157,213,147,204,151,194,154);path.AddLine(194,154,126,154);path.AddBezier(126,154,116,151,107,147,95,157);
                path.AddBezier(95,157,71,184,45,214,36,190);path.AddBezier(36,190,28,161,46,75,67,55);path.CloseFigure();
                using(var b=new LinearGradientBrush(new PointF(0,46),new PointF(0,204),Color.FromArgb(62,69,86),Color.FromArgb(24,28,38)))g.FillPath(b,path);
                using(var pen=new Pen(Color.FromArgb(84,93,114),1.5f))g.DrawPath(pen,path);
            }
            using(var touch=Theme.Round(new RectangleF(114,57,92,48),8)) {
                using(var b=new LinearGradientBrush(new PointF(114,57),new PointF(206,105),Color.FromArgb(28,33,45),Color.FromArgb(45,51,65)))g.FillPath(b,touch);
                using(var pen=new Pen(Color.FromArgb(70,78,96)))g.DrawPath(pen,touch);
            }
            Color bar=brightness==0?Color.FromArgb(57,66,85):Theme.Mix(Color.FromArgb(57,66,85),light,.45f+.55f*brightness/100f);
            if(brightness>0)for(int i=6;i>=1;i--)using(var pen=new Pen(Color.FromArgb(8+brightness/10,bar),i*4)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,128,53,192,53);}
            using(var pen=new Pen(bar,3)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,128,53,192,53);}
            using(var b=new SolidBrush(Color.FromArgb(17,20,28))){g.FillRectangle(b,72,78,14,40);g.FillRectangle(b,59,91,40,14);}
            Stick(g,121,139);Stick(g,199,139);
            FaceButton(g,237,78,"△");FaceButton(g,254,96,"○");FaceButton(g,220,96,"□");FaceButton(g,237,114,"×");
            using(var b=new SolidBrush(Color.FromArgb(18,21,29)))g.FillEllipse(b,153,116,14,14);
            using(var pen=new Pen(Color.FromArgb(111,121,145),1)){g.DrawLine(pen,157,123,163,123);g.DrawLine(pen,160,120,160,126);}
        }
        static void Stick(Graphics g,int x,int y){
            using(var b=new SolidBrush(Color.FromArgb(17,20,28)))g.FillEllipse(b,x-22,y-22,44,44);
            using(var pen=new Pen(Color.FromArgb(67,76,94)))g.DrawEllipse(pen,x-22,y-22,44,44);
            using(var b=new LinearGradientBrush(new Point(x-17,y-17),new Point(x+17,y+17),Color.FromArgb(63,69,84),Color.FromArgb(27,31,41)))g.FillEllipse(b,x-16,y-16,32,32);
            using(var pen=new Pen(Color.FromArgb(83,93,115)))g.DrawArc(pen,x-16,y-16,32,32,205,115);
        }
        static void FaceButton(Graphics g,int x,int y,string text){
            using(var b=new SolidBrush(Color.FromArgb(24,28,38)))g.FillEllipse(b,x-10,y-10,20,20);
            using(var pen=new Pen(Color.FromArgb(65,74,92)))g.DrawEllipse(pen,x-10,y-10,20,20);
            using(var font=new Font("Segoe UI Symbol",11))using(var b=new SolidBrush(Color.FromArgb(167,180,209)))using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString(text,font,b,new RectangleF(x-11,y-11,22,22),f);
        }
    }
}
