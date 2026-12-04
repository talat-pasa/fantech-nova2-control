using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NovaLight {
    public sealed partial class MainWindow {
        readonly ControllerArt controllerArt=new ControllerArt();
        readonly ColorSwatches palette=new ColorSwatches();
        readonly Dot connectionDot=new Dot(), xboxDot=new Dot(), batteryDot=new Dot();
        readonly Label levelHint=new Label(), automationState=new Label(), xboxState=new Label(), batteryState=new Label();
        readonly ActionButton[] presets=new ActionButton[5];
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

        Label TextLabel(string text,float size,Color color,FontStyle style) {
            return new Label{Text=text,AutoSize=false,ForeColor=color,Font=new Font("Segoe UI",size,style),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0),BackColor=Color.Transparent};
        }
        static Label At(Label label,int x,int y,int w,int h){label.Dock=DockStyle.None;label.SetBounds(x,y,w,h);return label;}

        void BuildInterface() {
            Text="NOVA Control";
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font=new Font("Segoe UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(1000,680);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;BackColor=Theme.Background;ForeColor=Theme.Text;
            DoubleBuffered=true;
            HandleCreated+=delegate {
                try{int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);           // dark title bar
                    int caption=ColorTranslator.ToWin32(Theme.Sidebar);DwmSetWindowAttribute(Handle,35,ref caption,4);}
                catch(DllNotFoundException){} };

            // ---- Content area (pages) ----
            var content=new Panel{Dock=DockStyle.Fill,Padding=new Padding(30,24,30,22),BackColor=Theme.Background};
            var pages=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Background};content.Controls.Add(pages);
            Controls.Add(content);

            // ---- Sidebar ----
            var side=new Panel{Dock=DockStyle.Left,Width=224,BackColor=Theme.Sidebar};Controls.Add(side);
            side.Controls.Add(new Panel{Dock=DockStyle.Right,Width=1,BackColor=Theme.Border});
            var mark=new BrandMark{BackColor=Theme.Sidebar};mark.SetBounds(22,24,42,42);side.Controls.Add(mark);
            var word=At(TextLabel("NOVA",16,Theme.Text,FontStyle.Bold),74,21,140,30);side.Controls.Add(word);
            var sub=At(TextLabel("CONTROL",8,Theme.Muted,FontStyle.Bold),75,49,140,16);side.Controls.Add(sub);
            side.Controls.Add(At(TextLabel(L.T("MENÜ","MENU"),8,Theme.Faint,FontStyle.Bold),26,100,120,18));

            var card=new RoundedPanel{FillColor=Theme.Card,Radius=14,Anchor=AnchorStyles.Left|AnchorStyles.Bottom};card.SetBounds(16,680-238,192,176);side.Controls.Add(card);
            card.Controls.Add(At(TextLabel("NOVA II",11,Theme.Text,FontStyle.Bold),16,14,160,22));
            card.Controls.Add(At(TextLabel(L.T("WGP16  ·  PS4 modu","WGP16  ·  PS4 mode"),8,Theme.Muted,FontStyle.Regular),16,36,160,18));
            card.Controls.Add(new Panel{BackColor=Theme.Border,Bounds=new Rectangle(16,64,160,1)});
            connectionDot.Location=new Point(16,82);card.Controls.Add(connectionDot);
            connection.Text=L.T("Kol aranıyor","Looking for controller");connection.Font=Theme.UI(9.5f);connection.ForeColor=Theme.Text;connection.BackColor=Color.Transparent;connection.TextAlign=ContentAlignment.MiddleLeft;connection.SetBounds(32,76,150,22);card.Controls.Add(connection);
            xboxDot.Location=new Point(16,112);card.Controls.Add(xboxDot);
            xboxState.Font=Theme.UI(9.5f);xboxState.ForeColor=Theme.Text;xboxState.BackColor=Color.Transparent;xboxState.TextAlign=ContentAlignment.MiddleLeft;xboxState.SetBounds(32,106,150,22);card.Controls.Add(xboxState);
            batteryDot.Location=new Point(16,142);batteryDot.Tone=Theme.Faint;card.Controls.Add(batteryDot);
            batteryState.Text=L.T("Pil: —","Battery: —");batteryState.Font=Theme.UI(9.5f);batteryState.ForeColor=Theme.Text;batteryState.BackColor=Color.Transparent;batteryState.TextAlign=ContentAlignment.MiddleLeft;batteryState.SetBounds(32,136,150,22);card.Controls.Add(batteryState);
            automationState.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;automationState.SetBounds(22,680-48,190,34);automationState.ForeColor=Theme.Faint;automationState.Font=Theme.UI(8);automationState.BackColor=Theme.Sidebar;side.Controls.Add(automationState);

            // ---- Lighting page ----
            var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0),BackColor=Theme.Background};
            body.RowStyles.Add(new RowStyle(SizeType.Absolute,66));body.RowStyles.Add(new RowStyle(SizeType.Absolute,190));body.RowStyles.Add(new RowStyle(SizeType.Absolute,14));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            pages.Controls.Add(body);
            body.Controls.Add(PageHeader(L.T("Aydınlatma","Lighting"),L.T("Nova II’nin ışık çubuğunun rengini ve parlaklığını seç.","Choose the colour and brightness of the Nova II light bar.")),0,0);

            var hero=new RoundedPanel{Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(18,14,22,16)};body.Controls.Add(hero,0,1);
            var heroGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Theme.Card,Margin=new Padding(0)};hero.Controls.Add(heroGrid);
            heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
            controllerArt.Dock=DockStyle.Fill;controllerArt.Margin=new Padding(0);controllerArt.AccessibleName=L.T("Nova II ışık önizlemesi","Nova II light preview");heroGrid.Controls.Add(controllerArt,0,0);
            var pick=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=Theme.Card,Margin=new Padding(16,6,0,0)};heroGrid.Controls.Add(pick,1,0);
            foreach(float h in new float[]{22,38,10,38})pick.RowStyles.Add(new RowStyle(SizeType.Absolute,h));pick.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            pick.Controls.Add(TextLabel(L.T("SEÇİLİ CİHAZ","SELECTED DEVICE"),8,Theme.Faint,FontStyle.Bold),0,0);
            device.Dock=DockStyle.Fill;device.Margin=new Padding(0,4,0,0);device.AccessibleName=L.T("USB veya Bluetooth kolu","USB or Bluetooth controller");
            device.FormattingEnabled=true;device.Format+=delegate(object sender,ListControlConvertEventArgs e){Pad p=e.ListItem as Pad;if(p!=null)e.Value="Nova II · "+p.Transport+(device.Items.Count>1?" · "+(device.Items.IndexOf(p)+1):"");};pick.Controls.Add(device,0,1);
            refresh.Text=L.T("Cihazı yenile","Refresh devices");refresh.Dock=DockStyle.Fill;refresh.Font=Theme.UI(9.5f,FontStyle.Bold);refresh.Margin=new Padding(0);refresh.Click+=async delegate{await Scan(false);};pick.Controls.Add(refresh,0,3);
            var meta=TextLabel(L.T("USB veya Bluetooth ile bağlayabilirsin.\nKol PS4 modunda olmalı.","Connect over USB or Bluetooth.\nThe controller must be in PS4 mode."),8.5f,Theme.Muted,FontStyle.Regular);meta.TextAlign=ContentAlignment.TopLeft;meta.Padding=new Padding(0,12,0,0);pick.Controls.Add(meta,0,4);

            var lightCard=new RoundedPanel{Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(24,14,24,12)};body.Controls.Add(lightCard,0,3);
            var light=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=10,BackColor=Theme.Card,Margin=new Padding(0)};lightCard.Controls.Add(light);
            foreach(float h in new float[]{58,36,36,46,6,44,8,60})light.RowStyles.Add(new RowStyle(SizeType.Absolute,h));light.RowStyles.Add(new RowStyle(SizeType.Percent,100));light.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
            var numberRow=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Card};
            numberRow.Controls.Add(At(TextLabel(L.T("Parlaklık","Brightness"),12,Theme.Text,FontStyle.Bold),0,8,240,26));
            levelHint.Font=Theme.UI(9);levelHint.ForeColor=Theme.Muted;levelHint.BackColor=Color.Transparent;levelHint.SetBounds(0,34,260,20);numberRow.Controls.Add(levelHint);
            var valuePanel=new Panel{Dock=DockStyle.Right,Width=120,BackColor=Theme.Card};numberRow.Controls.Add(valuePanel);
            var percent=TextLabel("%",18,Theme.Faint,FontStyle.Regular);percent.Dock=DockStyle.Left;percent.Width=30;percent.TextAlign=ContentAlignment.MiddleRight;valuePanel.Controls.Add(percent);
            amount.Minimum=0;amount.Maximum=100;amount.Value=settings.Brightness;amount.Font=new Font("Segoe UI Semibold",28);amount.BackColor=Theme.Card;amount.ForeColor=Theme.Text;amount.BorderStyle=BorderStyle.None;amount.TextAlign=HorizontalAlignment.Center;amount.SetBounds(33,6,86,50);amount.AccessibleName=L.T("Parlaklık yüzdesi","Brightness percentage");valuePanel.Controls.Add(amount);light.Controls.Add(numberRow,0,0);
            slider.Value=settings.Brightness;slider.BackColor=Theme.Card;slider.Dock=DockStyle.Fill;slider.Margin=new Padding(0);slider.ValueChanged+=delegate{amount.Value=slider.Value;RefreshPreview();};
            amount.ValueChanged+=delegate{slider.Value=(int)amount.Value;RefreshPreview();};light.Controls.Add(slider,0,1);
            var quick=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(0),BackColor=Theme.Card};int[] values={0,5,10,25,50};
            for(int i=0;i<values.Length;i++){int n=values[i];quick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));var b=new ActionButton{Text=L.Pct(n),Dock=DockStyle.Fill,Margin=new Padding(i==0?0:8,2,0,2),Font=Theme.UI(9.5f,FontStyle.Bold)};b.Click+=delegate{amount.Value=n;};presets[i]=b;quick.Controls.Add(b,i,0);}light.Controls.Add(quick,0,2);
            var colorRow=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Card};
            colorRow.Controls.Add(At(TextLabel(L.T("Renk","Colour"),10,Theme.Text,FontStyle.Bold),0,12,64,22));
            palette.Value=Color.FromArgb(settings.ColorR,settings.ColorG,settings.ColorB);palette.BackColor=Theme.Card;palette.SetBounds(70,4,420,38);palette.ValueChanged+=delegate{RefreshPreview();};colorRow.Controls.Add(palette);
            light.Controls.Add(colorRow,0,3);
            apply.Text=L.T("Kaydet ve uygula","Save and apply");apply.Primary=true;apply.Dock=DockStyle.Fill;apply.Margin=new Padding(0);apply.Click+=async delegate{await ManualApply();};light.Controls.Add(apply,0,5);
            var autoPanel=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Card};
            autoPanel.Controls.Add(new Panel{Dock=DockStyle.Top,Height=1,BackColor=Theme.Border});
            autoPanel.Controls.Add(At(TextLabel(L.T("Otomatik uygula","Apply automatically"),10.5f,Theme.Text,FontStyle.Bold),0,12,300,22));
            autoPanel.Controls.Add(At(TextLabel(L.T("Windows açılınca ve kol yeniden bağlanınca kayıtlı parlaklık uygulanır.","The saved brightness is applied when Windows starts and when the controller reconnects."),8.5f,Theme.Muted,FontStyle.Regular),0,34,520,20));
            automatic.Checked=settings.Automatic;automatic.Anchor=AnchorStyles.Top|AnchorStyles.Right;automatic.Location=new Point(488,16);autoPanel.Controls.Add(automatic);
            autoPanel.Resize+=delegate{automatic.Location=new Point(autoPanel.ClientSize.Width-50,16);};automatic.CheckedChanged+=async delegate{RefreshAutomation();if(!changing)await ToggleAutomatic();};light.Controls.Add(autoPanel,0,7);
            var foot=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Card};
            var links=new FlowLayoutPanel{Dock=DockStyle.Right,Width=170,Margin=new Padding(0),BackColor=Theme.Card,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
            var logs=Link(L.T("İşlem kaydı","Activity log"),delegate{Storage.Log("İşlem kaydı açıldı.");SafeLaunch("notepad.exe","\""+Storage.LogName+"\"");});
            var joy=Link(L.T("Tuş testi","Button test"),delegate{SafeLaunch("control.exe","joy.cpl");});joy.Margin=new Padding(0,4,18,0);
            links.Controls.Add(logs);links.Controls.Add(joy);foot.Controls.Add(links);
            status.Dock=DockStyle.Fill;status.Margin=new Padding(0);status.Text=Storage.LoadError!=null?L.T("Ayarlar okunamadı. Otomatik kontrol kapalı: ","Settings could not be read. Automatic control is off: ")+Storage.LoadError:L.T("Hazır. Bir parlaklık seçip ayarı uygulayabilirsin.","Ready. Pick a brightness and apply it.");status.ForeColor=Theme.Muted;status.Font=Theme.UI(9);status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;foot.Controls.Add(status);
            light.Controls.Add(foot,0,9);

            AddXboxPage(side,pages,body);
            RefreshPreview();RefreshAutomation();
        }

        Control PageHeader(string title,string subtitle){
            var p=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Background};
            var t=new Label{Text=title,Font=Theme.Title(21),ForeColor=Theme.Text,AutoSize=false,BackColor=Theme.Background};t.SetBounds(0,0,600,38);p.Controls.Add(t);
            var s=new Label{Text=subtitle,Font=Theme.UI(10),ForeColor=Theme.Muted,AutoSize=false,BackColor=Theme.Background};s.SetBounds(2,38,700,22);p.Controls.Add(s);
            return p;
        }
        static LinkLabel Link(string text,Action open){
            var l=new LinkLabel{Text=text,AutoSize=true,Font=Theme.UI(9),LinkColor=Theme.Muted,ActiveLinkColor=Theme.Text,VisitedLinkColor=Theme.Muted,LinkBehavior=LinkBehavior.HoverUnderline,Margin=new Padding(0,4,0,0),BackColor=Theme.Card};
            l.LinkClicked+=delegate{open();};return l;
        }
        void RefreshPreview(){
            int value=(int)amount.Value;controllerArt.Brightness=value;controllerArt.LightColor=palette.Value;
            levelHint.Text=(value==0?L.T("Işık kapalı","Light off"):value<=10?L.T("Düşük parlaklık","Low brightness"):value<=50?L.T("Orta parlaklık","Medium brightness"):L.T("Yüksek parlaklık","High brightness"))+(value==0?"":"  ·  "+ColorName(palette.Value));
            int[] values={0,5,10,25,50};for(int i=0;i<presets.Length;i++)if(presets[i]!=null){presets[i].Selected=values[i]==value;presets[i].Invalidate();}
        }
        static string ColorName(Color c){int i=ColorSwatches.IndexOf(c);return i>=0?ColorSwatches.Names[i]:L.T("özel renk","custom colour");}
        // Colour the pad currently shows (saved colour × saved brightness), used with rumble reports.
        Color CurrentLight(){return Color.FromArgb(LightReport.Scale(settings.ColorR,settings.Brightness),LightReport.Scale(settings.ColorG,settings.Brightness),LightReport.Scale(settings.ColorB,settings.Brightness));}
        void RefreshConnection(Pad selected,int found){
            connection.Text=selected!=null?L.F("{0} ile bağlı","Connected via {0}",selected.Transport):found==0?L.T("Bağlantı bekleniyor","Waiting for connection"):L.T("Kol seçimi bekleniyor","Select a controller");
            connectionDot.Tone=selected!=null?Theme.Green:Theme.Amber;
        }
        void RefreshBattery(){
            string transport=xboxPage.Transport;int battery=xboxPage.Battery;
            batteryState.Text=transport==null?L.T("Pil: —","Battery: —"):transport=="USB"?L.T("Pil: kablolu","Battery: wired"):battery<0?(xboxPage.Charging?L.T("Pil: şarj oluyor","Battery: charging"):L.T("Pil bilgisi yok","No battery info")):L.F("Pil %{0}","Battery {0}%",battery)+(xboxPage.Charging?L.T(" · şarjda"," · charging"):"");
            batteryDot.Tone=battery<0?(transport==null?Theme.Faint:Theme.Accent):battery<=20?Theme.Danger:battery<=50?Theme.Amber:Theme.Green;
        }
        void RefreshAutomation(){
            bool active=xboxPage!=null && xboxPage.Active;
            xboxState.Text=active?L.T("Xbox 360 etkin","Xbox 360 active"):settings.AutoXbox?L.T("Xbox 360 otomatik","Xbox 360 automatic"):L.T("Xbox 360 kapalı","Xbox 360 off");
            xboxDot.Tone=active?Theme.Green:settings.AutoXbox?Theme.Accent:Theme.Faint;
            automationState.Text=(automatic.Checked?L.T("Otomatik ışık açık","Auto light on"):L.T("Işık elle kontrol","Manual light"))+"\nv2.5.1";
        }
    }
}
