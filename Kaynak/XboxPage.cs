using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nova360;

namespace NovaLight
{
    public sealed partial class MainWindow
    {
        XboxPage xboxPage;
        Action<bool> showXboxPage;

        void AddXboxPage(Panel side, Panel pages, Control lighting)
        {
            xboxPage = new XboxPage(delegate { return Selected()!=null?Selected().Path:settings.DevicePath; },
                delegate { SafeLaunch("control.exe", "joy.cpl"); }, delegate { return new VirtualXbox(xboxPage.OnRumble); }, delegate { return pads; },
                PrepareSinglePad, ToggleAutoXbox, settings.AutoXbox);
            xboxPage.RumbleLevel = delegate { return settings.Rumble ? settings.RumbleLevel : 0; };
            xboxPage.LightColor = CurrentLight;
            xboxPage.SetRumble(settings.Rumble, settings.RumbleLevel);
            xboxPage.RumbleChanged += SaveRumble;
            xboxPage.Visible = false;
            pages.Controls.Add(xboxPage);
            var xboxTab = new ActionButton { Text = "Xbox 360", Nav = true, Glyph = "", BackColor = Theme.Sidebar };
            var lightTab = new ActionButton { Text = L.T("Aydınlatma", "Lighting"), Nav = true, Glyph = "", BackColor = Theme.Sidebar, Selected = true };
            var settingsTab = new ActionButton { Text = L.T("Kol ayarları", "Controller"), Nav = true, Glyph = "", BackColor = Theme.Sidebar };
            AddSettingsPage(pages);
            xboxPage.RawInput = settingsPage.ShowInput;
            xboxPage.PadChanged += PadChanged;
            xboxTab.SetBounds(16, 124, 192, 44);
            lightTab.SetBounds(16, 172, 192, 44);
            settingsTab.SetBounds(16, 220, 192, 44);
            side.Controls.Add(xboxTab);
            side.Controls.Add(lightTab);
            side.Controls.Add(settingsTab);
            // 0 = lighting, 1 = Xbox 360, 2 = pad settings
            Action<int> switchTo = delegate(int page) {
                lightTab.Selected = page == 0;
                xboxTab.Selected = page == 1;
                settingsTab.Selected = page == 2;
                lightTab.Invalidate(); xboxTab.Invalidate(); settingsTab.Invalidate();
                lighting.Visible = page == 0;
                xboxPage.Visible = page == 1;
                settingsPage.Visible = page == 2;
                if (page != 2) settingsPage.ClearInput();
                xboxPage.SelectPage(page != 0); // both pages show live input
            };
            lightTab.Click += delegate { switchTo(0); };
            xboxTab.Click += delegate { switchTo(1); };
            settingsTab.Click += delegate { switchTo(2); };
            showXboxPage = delegate(bool xbox) { switchTo(xbox ? 1 : 0); };
            xboxPage.OutputChanged += delegate { RefreshAutomation(); };
        }

        // Battery row in the sidebar plus tray notifications (connect, disconnect, low battery).
        readonly Stopwatch sinceStart = Stopwatch.StartNew();
        string shownTransport;
        bool lowBatteryShown;

        void PadChanged(bool notify)
        {
            RefreshBattery();
            string transport = xboxPage.Transport;
            bool show = notify && settings.Notifications && tray.Visible;
            if (transport != shownTransport)
            {
                bool startup = shownTransport == null && sinceStart.ElapsedMilliseconds < 20000; // pad already there at launch
                if (show && !startup)
                {
                    if (transport != null) tray.ShowBalloonTip(3000, L.T("Nova II bağlandı", "Nova II connected"), L.F("{0} ile bağlandı.", "Connected via {0}.", transport) + (settings.AutoXbox ? L.T(" Xbox 360 çıkışı başlıyor.", " Starting Xbox 360 output.") : ""), ToolTipIcon.Info);
                    else tray.ShowBalloonTip(3000, "Nova II", L.T("Kolun bağlantısı kesildi.", "Controller disconnected."), ToolTipIcon.Warning);
                }
                shownTransport = transport;
                if (transport == null) lowBatteryShown = false;
            }
            int battery = xboxPage.Battery;
            if (battery > 25 || xboxPage.Charging) lowBatteryShown = false;
            else if (battery >= 0 && battery <= 20 && !lowBatteryShown && transport != null)
            {
                lowBatteryShown = true;
                if (show) tray.ShowBalloonTip(5000, L.T("Nova II pili azaldı", "Nova II battery low"), L.F("Pil %{0}. Kolu şarja takmayı unutma.", "Battery {0}%. Remember to charge the controller.", battery), ToolTipIcon.Warning);
                Storage.Log("Düşük pil: %" + battery + ".");
            }
        }

        // Before the virtual pad starts: hide the physical Nova II from games so they see one controller.
        // Returns null when done, otherwise a warning (the Xbox output still starts).
        async Task<string> PrepareSinglePad(string devicePath, bool manual)
        {
            var paths = new List<string> { devicePath, settings.UsbDevicePath, settings.DevicePath };
            paths.AddRange(pads.Select(p => p.Path));
            string error = await Gizleme.Hide(paths, manual);
            if (error == null) return null;
            Storage.Log("Fiziksel kol gizlenemedi: " + error);
            return L.T("Xbox 360 çıkışı etkin. Oyunlar kolu iki kez görebilir: ","Xbox 360 output active. Games may see the controller twice: ") + error;
        }

        void SaveRumble(bool enabled, int level)
        {
            try
            {
                Settings updated = settings.Copy();
                updated.Rumble = enabled;
                updated.RumbleLevel = level;
                Storage.Save(updated);
                settings = updated;
                Storage.Log("Titreşim " + (enabled ? "açık, %" + level : "kapalı") + ".");
            }
            catch (Exception ex) { ShowError(ex); }
            xboxPage.SetRumble(settings.Rumble, settings.RumbleLevel);
        }

        void ToggleAutoXbox(bool enabled)
        {
            try
            {
                Settings updated = settings.Copy();
                updated.AutoXbox = enabled;
                Storage.SetStartup(enabled || updated.Automatic);
                Storage.Save(updated);
                settings = updated;
                Storage.Log("Otomatik Xbox 360 " + (enabled ? "açıldı" : "kapatıldı") + ".");
            }
            catch (Exception ex) { ShowError(ex); }
            xboxPage.Auto = settings.AutoXbox;
            RefreshAutomation();
        }
    }

    internal sealed class XboxPage : UserControl
    {
        readonly Func<string> preferredPath;
        readonly Func<IXboxOutput> createOutput;
        readonly Func<List<Pad>> wiredPads;
        readonly DevicePicker devices = new DevicePicker();
        readonly Label status, title;
        readonly StatusBadge badge = new StatusBadge();
        readonly InputView live = new InputView();
        readonly ActionButton start = new ActionButton();
        readonly ToggleSwitch autoSwitch = new ToggleSwitch(), rumbleSwitch = new ToggleSwitch();
        readonly ActionButton[] rumbleButtons = new ActionButton[3];
        static readonly int[] RumbleSteps = { 35, 65, 100 };
        static string[] RumbleNames { get { return L.IsEnglish ? new[] { "Light", "Medium", "Strong" } : new[] { "Hafif", "Orta", "Güçlü" }; } }
        volatile int rumbleLarge, rumbleSmall; // latest motor values from the game (ViGEm thread)
        int sentLarge, sentSmall, rumbleStep = 2;
        long nextRumble, previewUntil;
        HidControl.EffectWriter writer;
        string writerPath;
        internal Func<int> RumbleLevel;       // 0 = off
        internal Func<Color> LightColor;      // keeps the light bar unchanged in rumble reports
        internal event Action<bool, int> RumbleChanged;
        internal Func<XboxReport, XboxReport> Transform; // active profile (dead zones, curve, remap); null = untouched
        internal Action<XboxReport> RawInput;            // pad state before the profile, for the settings preview
        internal event Action<bool> PadChanged;          // connection or battery changed; true = worth a notification
        internal string Transport { get { return reportedTransport; } } // "USB", "Bluetooth" or null
        internal int Battery = -1;                        // percent, -1 = unknown
        internal bool Charging;
        string reportedTransport;
        long nextBattery;
        readonly Func<string, bool, Task<string>> prepare;
        readonly Timer tick = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool initialized, selectedPage, listing, auto, autoHold, starting, syncing;
        IntPtr pad;
        UsbInput usb;
        string sdlProblem;
        IXboxOutput output;
        Device lastDevice;
        bool HasInput { get { return usb!=null || pad!=IntPtr.Zero; } }
        long nextScan, nextPreview;
        internal event EventHandler OutputChanged;
        internal bool Active { get { return output != null; } }

        // DS4Windows-style: when on, a connected Nova II is opened and the Xbox 360 output starts by itself,
        // also while the window is hidden; it restarts after reconnecting.
        internal bool Auto
        {
            get { return auto; }
            set
            {
                auto = value;
                syncing = true; autoSwitch.Checked = value; syncing = false;
                if (value) EnsureRunning();
                else if (!selectedPage && !Active) { tick.Stop(); ClosePad(); ReportPad(false); }
            }
        }

        internal XboxPage(Func<string> preferred, Action test, Func<IXboxOutput> create, Func<List<Pad>> wired,
            Func<string, bool, Task<string>> prepareStart = null, Action<bool> autoChanged = null, bool autoStart = false)
        {
            preferredPath = preferred;
            createOutput = create;
            wiredPads = wired;
            prepare = prepareStart;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            var rows = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background,
                Margin = Padding.Empty, ColumnCount = 1, RowCount = 8 };
            Controls.Add(rows);
            foreach (int height in new[] { 66, 196, 14, 74, 12, 74, 12 })
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Header
            var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Background };
            var h1 = new Label { Text = "Xbox 360", Font = Theme.Title(21), ForeColor = Theme.Text, AutoSize = false, BackColor = Theme.Background };
            h1.SetBounds(0, 0, 600, 38);
            var h2 = new Label { Text = L.T("Nova II’yi oyunlara Xbox 360 kolu olarak tanıtır. Oyunlar tek kol görür.", "Presents the Nova II to games as an Xbox 360 controller. Games see a single controller."), Font = Theme.UI(10), ForeColor = Theme.Muted, AutoSize = false, BackColor = Theme.Background };
            h2.SetBounds(2, 38, 700, 22);
            header.Controls.Add(h1); header.Controls.Add(h2);
            rows.Controls.Add(header, 0, 0);

            // Status card: badge · state · actions, then the source pad picker
            var hero = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(22, 18, 22, 18) };
            rows.Controls.Add(hero, 0, 1);
            var heroRows = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = Padding.Empty, ColumnCount = 1, RowCount = 4 };
            foreach (int height in new[] { 84, 12, 20 }) heroRows.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            heroRows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            hero.Controls.Add(heroRows);
            var top = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = Padding.Empty, ColumnCount = 3, RowCount = 1 };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 222));
            badge.Size = new Size(70, 70); badge.Margin = new Padding(0, 7, 0, 0);
            top.Controls.Add(badge, 0, 0);
            var texts = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0), BackColor = Theme.Card };
            title = new Label { Text = L.T("Kol bekleniyor", "Waiting for controller"), Font = Theme.Title(15), ForeColor = Theme.Text, AutoSize = false, BackColor = Theme.Card, Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.BottomLeft };
            status = new Label { Text = L.T("Kol bekleniyor.", "Waiting for the controller."), Font = Theme.UI(9.5f), ForeColor = Theme.Muted, AutoSize = false, BackColor = Theme.Card, Dock = DockStyle.Fill, Padding = new Padding(1, 4, 0, 0), AutoEllipsis = true };
            status.AccessibleName = L.T("Xbox çıkış durumu", "Xbox output status");
            texts.Controls.Add(status); texts.Controls.Add(title);
            top.Controls.Add(texts, 1, 0);
            var actions = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Card };
            start.Text = L.T("Xbox 360 olarak başlat", "Start as Xbox 360");
            start.Primary = true;
            start.Enabled = false;
            start.SetBounds(0, 0, 222, 42);
            start.Click += delegate { ToggleOutput(); };
            var windows = new ActionButton { Text = L.T("Windows’ta test et", "Test in Windows"), Font = Theme.UI(9.5f, FontStyle.Bold) };
            windows.SetBounds(0, 48, 222, 36);
            windows.Click += delegate { test(); };
            actions.Controls.Add(start);
            actions.Controls.Add(windows);
            top.Controls.Add(actions, 2, 0);
            heroRows.Controls.Add(top, 0, 0);
            heroRows.Controls.Add(Caption(L.T("FİZİKSEL OYUN KOLU", "PHYSICAL CONTROLLER"), 8, true, Theme.Faint), 0, 2);
            devices.Dock = DockStyle.Fill;
            devices.AccessibleName = L.T("Xbox çıkışı için fiziksel oyun kolu", "Physical controller for Xbox output");
            devices.Margin = new Padding(0, 2, 0, 0);
            devices.Format += delegate(object sender, ListControlConvertEventArgs e) {
                var d = e.ListItem as Device;
                if (d != null && devices.Items.Cast<Device>().Count(p => p.ToString() == d.ToString()) > 1)
                    e.Value = d.ToString() + " · " + (devices.Items.IndexOf(d)+1);
            };
            devices.FormattingEnabled = true;
            devices.SelectedIndexChanged += delegate { if (!listing) OpenSelection(); };
            heroRows.Controls.Add(devices, 0, 3);

            // Automatic card
            var autoPanel = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var autoTitle = Caption(L.T("Otomatik Xbox 360", "Automatic Xbox 360"), 10.5f, true, Theme.Text);
            autoTitle.Dock = DockStyle.None; autoTitle.SetBounds(22, 14, 420, 22);
            var autoDesc = Caption(L.T("Kol USB ya da Bluetooth ile bağlanınca kendiliğinden başlar, Windows ile birlikte açılır.", "Starts by itself when the controller connects over USB or Bluetooth, and opens with Windows."), 8.5f, false, Theme.Muted);
            autoDesc.Dock = DockStyle.None; autoDesc.SetBounds(22, 37, 560, 20);
            autoPanel.Controls.Add(autoTitle);
            autoPanel.Controls.Add(autoDesc);
            autoSwitch.AccessibleName = L.T("Otomatik Xbox 360", "Automatic Xbox 360");
            autoSwitch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            autoSwitch.BackColor = Theme.Card;
            autoPanel.Controls.Add(autoSwitch);
            autoPanel.Resize += delegate { autoSwitch.Location = new Point(autoPanel.ClientSize.Width - 70, 23); };
            autoSwitch.Checked = auto = autoStart;
            autoSwitch.CheckedChanged += delegate {
                if (syncing) return;
                if (autoChanged != null) autoChanged(autoSwitch.Checked); else Auto = autoSwitch.Checked;
            };
            autoPanel.Visible = autoChanged != null;
            rows.Controls.Add(autoPanel, 0, 3);

            // Rumble card: forward the game's vibration to the Nova II
            var rumblePanel = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var rumbleTitle = Caption(L.T("Titreşim", "Rumble"), 10.5f, true, Theme.Text);
            rumbleTitle.Dock = DockStyle.None; rumbleTitle.SetBounds(22, 14, 300, 22);
            var rumbleDesc = Caption(L.T("Oyundaki titreşimi (şut, çarpışma…) Nova II’ye iletir.", "Sends in-game rumble (shots, crashes…) to the Nova II."), 8.5f, false, Theme.Muted);
            rumbleDesc.Dock = DockStyle.None; rumbleDesc.SetBounds(22, 37, 330, 20);
            rumblePanel.Controls.Add(rumbleTitle);
            rumblePanel.Controls.Add(rumbleDesc);
            for (int i = 0; i < 3; i++)
            {
                int step = i;
                var b = new ActionButton { Text = RumbleNames[i], Font = Theme.UI(9, FontStyle.Bold), Size = new Size(72, 32), BackColor = Theme.Card };
                b.Click += delegate {
                    rumbleStep = step;
                    if (RumbleChanged != null) RumbleChanged(true, RumbleSteps[step]);
                    previewUntil = clock.ElapsedMilliseconds + 450; // short pulse so the strength can be felt
                };
                rumbleButtons[i] = b;
                rumblePanel.Controls.Add(b);
            }
            rumbleSwitch.AccessibleName = L.T("Titreşim", "Rumble");
            rumbleSwitch.BackColor = Theme.Card;
            rumbleSwitch.CheckedChanged += delegate {
                if (syncing) return;
                if (RumbleChanged != null) RumbleChanged(rumbleSwitch.Checked, RumbleSteps[rumbleStep]);
            };
            rumblePanel.Controls.Add(rumbleSwitch);
            rumblePanel.Resize += delegate {
                int w = rumblePanel.ClientSize.Width;
                rumbleSwitch.Location = new Point(w - 70, 23);
                for (int i = 0; i < 3; i++) rumbleButtons[i].Location = new Point(w - 96 - (3 - i) * 80, 21);
            };
            rumblePanel.Visible = autoChanged != null;
            rows.Controls.Add(rumblePanel, 0, 5);

            // Live input card
            var liveCard = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(22, 14, 22, 16) };
            var liveRows = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = Padding.Empty, ColumnCount = 1, RowCount = 2 };
            liveRows.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            liveRows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            liveCard.Controls.Add(liveRows);
            liveRows.Controls.Add(Caption(L.T("Canlı giriş", "Live input"), 10.5f, true, Theme.Text), 0, 0);
            live.Dock = DockStyle.Fill; live.Margin = new Padding(0, 6, 0, 0);
            live.AccessibleName = L.T("Canlı giriş: tuşlar, tetikler ve analoglar", "Live input: buttons, triggers and sticks");
            liveRows.Controls.Add(live, 0, 1);
            rows.Controls.Add(liveCard, 0, 7);
            Status(L.T("Kol bekleniyor.", "Waiting for the controller."), false);
            tick.Interval = 8;
            tick.Tick += delegate { Poll(); };
        }

        static Label Caption(string title, float size, bool bold, Color color)
        {
            return new Label { Dock = DockStyle.Fill, Margin = Padding.Empty, Text = title, BackColor = Theme.Card,
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = color,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular) };
        }

        // Detail line plus the big title and badge, derived from the current state.
        void Status(string text, bool error)
        {
            status.Text = text;
            status.ForeColor = error ? (Active ? Theme.Amber : Theme.Danger) : Theme.Muted;
            if (Active) { title.Text = L.T("Xbox 360 çıkışı etkin", "Xbox 360 output active"); badge.Set(error ? Theme.Amber : Theme.Green, ""); }
            else if (error) { title.Text = L.T("Bir sorun var", "Something is wrong"); badge.Set(Theme.Danger, ""); }
            else if (starting) { title.Text = L.T("Hazırlanıyor", "Getting ready"); badge.Set(Theme.Accent, ""); }
            else if (HasInput) { title.Text = L.T("Kol bağlı", "Controller connected"); badge.Set(Theme.Accent, ""); }
            else { title.Text = L.T("Kol bekleniyor", "Waiting for controller"); badge.Set(Theme.Faint, ""); }
        }

        internal void SetRumble(bool enabled, int level)
        {
            int step = Array.IndexOf(RumbleSteps, level);
            rumbleStep = step < 0 ? 2 : step;
            syncing = true; rumbleSwitch.Checked = enabled; syncing = false;
            for (int i = 0; i < 3; i++) { rumbleButtons[i].Selected = enabled && i == rumbleStep; rumbleButtons[i].Enabled = true; rumbleButtons[i].Invalidate(); }
        }

        // ViGEm thread: the game changed the virtual pad's motors.
        internal void OnRumble(byte large, byte small) { rumbleLarge = large; rumbleSmall = small; }

        // UI thread (Poll): send the scaled motor values to the physical pad when they change.
        void ApplyRumble(long now)
        {
            int level = RumbleLevel == null ? 0 : RumbleLevel();
            bool preview = now < previewUntil;
            int large = preview ? 255 * level / 100 : Active ? rumbleLarge * level / 100 : 0;
            int small = preview ? 255 * level / 100 : Active ? rumbleSmall * level / 100 : 0;
            bool changed = large != sentLarge || small != sentSmall;
            if (!changed && ((large == 0 && small == 0) || now < nextRumble)) return;
            sentLarge = large; sentSmall = small; nextRumble = now + 1500; // refresh keeps long rumbles alive
            try
            {
                // Own DS4 effects report on USB and Bluetooth (SDL does not rumble this pad over Bluetooth).
                Pad target = EffectsPad();
                if (target != null)
                {
                    if (writer != null && writerPath != target.Path) { writer.Dispose(); writer = null; }
                    if (writer == null) { writer = new HidControl.EffectWriter(target); writerPath = target.Path; }
                    Color c = LightColor != null ? LightColor() : Color.FromArgb(0, 0, 255);
                    writer.Post(LightReport.BuildEffects(target, c.R, c.G, c.B, (byte)large, (byte)small));
                }
                else if (pad != IntPtr.Zero) Sdl.SDL_RumbleGamepad(pad, (ushort)(small * 257), (ushort)(large * 257), 3000);
            }
            catch (Exception ex) { Storage.Log("Titreşim gönderilemedi: " + ex.Message); nextRumble = now + 5000; }
        }

        Pad EffectsPad()
        {
            if (lastDevice == null || lastDevice.NativeXbox) return null;
            if (lastDevice.Wired != null) return lastDevice.Wired.Supported ? lastDevice.Wired : null;
            if (reportedTransport != "Bluetooth") return null;
            List<Pad> all = wiredPads();
            return all == null ? null : all.FirstOrDefault(p => p.Bluetooth && p.Supported);
        }

        internal void SelectPage(bool selected)
        {
            selectedPage = selected;
            if (!selected)
            {
                if (!Active && !auto) { tick.Stop(); ClosePad(); ReportPad(false); }
                return;
            }
            EnsureRunning();
            Poll();
        }

        void EnsureRunning()
        {
            if (!initialized)
            {
                try { Sdl.Initialize(); initialized = true; sdlProblem=null; }
                catch (Exception ex) { sdlProblem=ex.Message; }
            }
            nextScan = 0;
            tick.Start();
        }

        void Scan()
        {
            var found = initialized ? Sdl.Devices() : new List<Device>();
            MergeUsb(found,wiredPads());
            bool changed = found.Count != devices.Items.Count;
            for (int i = 0; !changed && i < found.Count; i++)
            {
                var previous = (Device)devices.Items[i];
                changed = !previous.SameAs(found[i]) || previous.NativeXbox != found[i].NativeXbox || previous.Id!=found[i].Id;
            }
            if (changed)
            {
                var pick = found.Find(p => p.SameAs(lastDevice));
                if (pick == null && !String.IsNullOrEmpty(preferredPath()))
                    pick = found.Find(p => String.Equals(p.Path, preferredPath(), StringComparison.OrdinalIgnoreCase));
                if (pick == null && found.Count(p=>p.Wired!=null)==1) pick=found.Find(p=>p.Wired!=null);
                if (pick == null && found.Count == 1) pick = found[0];
                if (pick == null && found.Count(p=>!p.NativeXbox)==1) pick=found.Find(p=>!p.NativeXbox);
                listing = true;
                try
                {
                    devices.Items.Clear();
                    devices.Items.AddRange(found.ToArray());
                    devices.SelectedIndex = pick == null ? -1 : found.IndexOf(pick);
                }
                finally { listing = false; }
                if (!HasInput || pick == null || !pick.SameAs(lastDevice)) OpenSelection();
                else start.Enabled = !pick.NativeXbox;
            }
            else if (!HasInput && devices.SelectedIndex >= 0) OpenSelection();
            if (found.Count == 0)
            {
                Status(XInput.Connected() ? L.T("Windows bir XInput kolu görüyor. Bu Nova II ise oyunu doğrudan açabilirsin.", "Windows sees an XInput controller. If this is the Nova II, you can open the game directly.")
                    : !initialized ? L.T("USB kolu bekleniyor. ", "Waiting for a USB controller. ")+sdlProblem
                    : Sdl.HasJoystick() ? L.T("Kolun tuş düzeni tanınmadı. Nova II’yi PS4 modunda yeniden bağla.", "Button layout not recognized. Reconnect the Nova II in PS4 mode.")
                    : L.T("Kol bekleniyor. USB ile bağla veya Windows Bluetooth ayarlarında eşleştir.", "Waiting for the controller. Connect it over USB or pair it in Windows Bluetooth settings."), false);
            }
        }

        internal static void MergeUsb(List<Device> list, List<Pad> pads) {
            foreach (Pad wired in pads.Where(p=>p.UsbInput)) {
                var item=list.Find(p=>String.Equals(p.Path,wired.Path,StringComparison.OrdinalIgnoreCase));
                if(item==null) {
                    item=new Device{Id=0,Path=wired.Path,Name="Nova II",Wired=wired};
                    list.Add(item);
                } else {item.Wired=wired;item.NativeXbox=false;}
            }
        }

        void OpenSelection()
        {
            ClosePad();
            var device = devices.SelectedItem as Device;
            if (device == null) { Status(L.T("Listeden kullanacağın fiziksel oyun kolunu seç.", "Select the physical controller to use from the list."), false); return; }
            lastDevice = device;
            if (device.Id!=0 && initialized) pad=Sdl.SDL_OpenGamepad(device.Id);
            if(pad==IntPtr.Zero && device.Wired!=null) {
                try {usb=new UsbInput(device.Wired);}
                catch(Exception ex) {Status(L.T("USB kolu bulundu ancak giriş açılamadı. ", "USB controller found but its input could not be opened. ")+ex.Message,true);return;}
            }
            if (!HasInput) { Status(L.T("Kol açılamadı. ", "Could not open the controller. ") + Sdl.Error(), true); return; }
            start.Enabled = !device.NativeXbox;
            Status(device.NativeXbox ? L.T("Xbox girişi hazır. Oyunu doğrudan açabilirsin.", "Xbox input ready. You can open the game directly.")
                : L.T("Kol bağlı. Oyunu açmadan önce Xbox 360 çıkışını başlat.", "Controller connected. Start the Xbox 360 output before opening the game."), false);
        }

        void ToggleOutput()
        {
            if (Active)
            {
                StopOutput();
                autoHold = auto; // a manual stop keeps auto off until the pad reconnects
                Status(auto ? L.T("Xbox 360 çıkışı durduruldu. Kol yeniden bağlanınca otomatik başlar.", "Xbox 360 output stopped. It starts again when the controller reconnects.") : L.T("Xbox 360 çıkışı durduruldu.", "Xbox 360 output stopped."), false);
                return;
            }
            autoHold = false;
            BeginOutput(true);
        }

        // Hide the physical pad from games (if possible), then start the virtual Xbox 360 pad.
        async void BeginOutput(bool manual)
        {
            if (starting || !HasInput || (pad!=IntPtr.Zero && Sdl.SDL_GamepadConnected(pad)==0)) return;
            var device = devices.SelectedItem as Device;
            string warning = null;
            starting = true;
            try
            {
                if (prepare != null && device != null)
                {
                    start.Enabled = false;
                    Status(L.T("Kol hazırlanıyor…", "Preparing the controller…"), false);
                    warning = await prepare(device.Path, manual);
                    if (IsDisposed || !HasInput || Active || devices.SelectedItem != device) return;
                }
                output = createOutput();
                devices.Enabled = false;
                start.Text = L.T("Çıkışı durdur", "Stop output");
                Status(warning ?? L.T("Oyunu açabilirsin. Oyunlar yalnızca Xbox 360 kolunu görür.", "You can open the game. Games only see the Xbox 360 controller."), warning != null);
                Storage.Log((manual ? "Elle" : "Otomatik") + " Xbox 360 çıkışı başladı · " + device + ".");
                NotifyOutput();
            }
            catch (Exception ex) { Status(ex.Message, true); if (!manual) autoHold = true; }
            finally
            {
                starting = false;
                if (!IsDisposed && HasInput && device != null) start.Enabled = !device.NativeXbox;
            }
        }

        void NotifyOutput()
        {
            if (OutputChanged != null) OutputChanged(this, EventArgs.Empty);
        }

        void StopOutput()
        {
            if (!Active) return;
            output.Dispose();
            output = null;
            rumbleLarge = rumbleSmall = 0;
            if (sentLarge != 0 || sentSmall != 0) ApplyRumble(clock.ElapsedMilliseconds); // stop the motors
            devices.Enabled = true;
            start.Text = L.T("Xbox 360 olarak başlat", "Start as Xbox 360");
            NotifyOutput();
            if (!selectedPage && !auto) { tick.Stop(); ClosePad(); ReportPad(false); }
        }

        void ClosePad()
        {
            if(writer!=null){writer.Dispose();writer=null;}
            sentLarge=sentSmall=0;
            if(usb!=null){usb.Dispose();usb=null;}
            if (pad != IntPtr.Zero) { Sdl.SDL_CloseGamepad(pad); pad = IntPtr.Zero; }
            start.Enabled = false;
            live.Clear();
        }

        void Poll()
        {
            try
            {
                if(initialized) Sdl.Update();
                if (pad != IntPtr.Zero && Sdl.SDL_GamepadConnected(pad) == 0)
                {
                    StopOutput();
                    ClosePad();
                    autoHold = false;
                    Status(auto ? L.T("Kolun bağlantısı kesildi. Yeniden bağlanınca otomatik başlar.", "Controller disconnected. Output starts again when it reconnects.") : L.T("Kolun bağlantısı kesildi. Yeniden bağlayınca çıkışı başlatabilirsin.", "Controller disconnected. Reconnect it to start the output again."), false);
                    nextScan = 0;
                }
                long now = clock.ElapsedMilliseconds;
                if (!Active && !starting && (selectedPage || auto) && now >= nextScan && !devices.DroppedDown)
                {
                    nextScan = now + 750;
                    Scan();
                }
                ReportPad(true);
                if (!HasInput) return;
                if (now >= nextBattery) { nextBattery = now + 5000; ReadBattery(); }
                if (auto && !autoHold && !Active && !starting && start.Enabled) BeginOutput(false);
                XboxReport raw, report;
                if(usb!=null) {if(!usb.TryRead(out raw))return;}
                else raw=Sdl.Read(pad);
                report = Transform != null ? Transform(raw) : raw;
                if (Active) output.Send(report);
                ApplyRumble(now);
                if (selectedPage && now >= nextPreview)
                {
                    nextPreview = now + 33;
                    if (Visible) live.Show(report);
                    if (RawInput != null) RawInput(raw);
                }
            }
            catch (Exception ex)
            {
                StopOutput();
                ClosePad();
                autoHold = false;
                Status(ex.Message, true);
                nextScan = clock.ElapsedMilliseconds + 1200;
            }
        }

        // Tells the window when the pad appears, disappears or switches between USB and Bluetooth.
        void ReportPad(bool notify)
        {
            string transport = !HasInput || lastDevice == null || lastDevice.NativeXbox ? null : lastDevice.Wired != null ? "USB" : "Bluetooth";
            if (transport == reportedTransport) return;
            reportedTransport = transport;
            Battery = -1; Charging = false; nextBattery = 0;
            if (PadChanged != null) PadChanged(notify);
        }

        // Bluetooth only: over USB the Nova II reports a fixed value, so the sidebar just says it is wired.
        void ReadBattery()
        {
            int percent = -1; bool charging = false;
            if (pad != IntPtr.Zero && reportedTransport == "Bluetooth")
            {
                int state = Sdl.SDL_GetGamepadPowerInfo(pad, out percent);
                charging = state == 3 || state == 4;
                if (state < 1 || state == 2) percent = -1;
            }
            if (percent == Battery && charging == Charging) return;
            Battery = percent; Charging = charging;
            if (PadChanged != null) PadChanged(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                tick.Stop();
                PadChanged = null;
                OutputChanged = null;
                StopOutput();
                ClosePad();
                if (initialized) { Sdl.SDL_Quit(); initialized = false; }
                tick.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Live view of what the virtual pad receives: both sticks, triggers and every button.
    internal sealed class InputView : Control
    {
        XboxReport state;
        bool hasData;
        static readonly string[][] Rows = {
            new[] { "A", "B", "X", "Y", "LB", "RB" },
            new[] { "Back", "Start", "Guide", "LS", "RS" },
            new[] { "↑", "↓", "←", "→" } };
        static readonly ushort[][] Masks = {
            new ushort[] { 0x1000, 0x2000, 0x4000, 0x8000, 0x100, 0x200 },
            new ushort[] { 0x20, 0x10, 0x400, 0x40, 0x80 },
            new ushort[] { 0x1, 0x2, 0x4, 0x8 } };

        internal InputView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }
        internal void Show(XboxReport report) { state = report; hasData = true; Invalidate(); }
        internal void Clear() { if (!hasData) return; state = new XboxReport(); hasData = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
            float r = Math.Max(30, Math.Min(56, (Height - 40) / 2f));
            float cy = Math.Max(r + 2, (Height - 24) / 2f);
            Stick(g, r + 2, cy, r, state.LX, state.LY, (state.Buttons & 0x40) != 0, L.T("Sol analog", "Left stick"));
            Stick(g, 3 * r + 26, cy, r, state.RX, state.RY, (state.Buttons & 0x80) != 0, L.T("Sağ analog", "Right stick"));
            float tx = 4 * r + 52, tw = 124;
            Trigger(g, tx, cy - 30, tw, "LT", state.LT);
            Trigger(g, tx, cy + 10, tw, "RT", state.RT);
            float bx = tx + tw + 28, chip = Math.Max(30, Math.Min(52, (Width - bx) / 6f - 6));
            float by = cy - (3 * 36 - 8) / 2f;
            using (var font = Theme.UI(8, FontStyle.Bold))
                for (int row = 0; row < Rows.Length; row++)
                    for (int i = 0; i < Rows[row].Length; i++)
                    {
                        bool on = (state.Buttons & Masks[row][i]) != 0;
                        var rect = new RectangleF(bx + i * (chip + 6), by + row * 36, chip, 30);
                        using (var p = Theme.Round(rect, 8))
                        {
                            if (on) using (var b = new LinearGradientBrush(rect, Theme.Accent, Theme.Accent2, 0f)) g.FillPath(b, p);
                            else using (var b = new SolidBrush(Theme.Inset)) g.FillPath(b, p);
                            if (!on) using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
                        }
                        TextRenderer.DrawText(g, Rows[row][i], font, Rectangle.Round(rect), on ? Color.White : (hasData ? Theme.Muted : Theme.Faint),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
            if (!hasData)
                using (var font = Theme.UI(8.5f))
                    TextRenderer.DrawText(g, L.T("Kol bağlanınca bastığın tuşlar burada görünür.", "Buttons you press appear here once the controller connects."), font, new Point((int)bx, (int)(by + 3 * 36 + 4)), Theme.Faint);
        }

        void Stick(Graphics g, float cx, float cy, float r, short x, short y, bool pressed, string label)
        {
            using (var b = new SolidBrush(Theme.Inset)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
            using (var pen = new Pen(pressed ? Theme.Accent : Theme.Border, pressed ? 2 : 1)) g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            using (var pen = new Pen(Color.FromArgb(40, 47, 61))) { g.DrawLine(pen, cx - r + 8, cy, cx + r - 8, cy); g.DrawLine(pen, cx, cy - r + 8, cx, cy + r - 8); }
            float reach = r - 11, dx = cx + x / 32768f * reach, dy = cy - y / 32768f * reach;
            Color tone = hasData ? Theme.Accent : Theme.Faint;
            using (var b = new SolidBrush(Color.FromArgb(50, tone))) g.FillEllipse(b, dx - 13, dy - 13, 26, 26);
            using (var b = new SolidBrush(hasData ? Color.White : Color.FromArgb(70, 78, 96))) g.FillEllipse(b, dx - 7, dy - 7, 14, 14);
            using (var font = Theme.UI(8))
                TextRenderer.DrawText(g, label, font, new Rectangle((int)(cx - r - 10), (int)(cy + r + 6), (int)(2 * r + 20), 18), Theme.Muted, TextFormatFlags.HorizontalCenter);
        }

        void Trigger(Graphics g, float x, float y, float w, string label, byte value)
        {
            using (var font = Theme.UI(8.5f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, label, font, new Point((int)x, (int)y - 1), Theme.Muted);
                TextRenderer.DrawText(g, L.Pct((value * 100 + 127) / 255), font, new Rectangle((int)(x + w - 44), (int)y - 1, 44, 18), hasData ? Theme.Text : Theme.Faint, TextFormatFlags.Right);
            }
            var track = new RectangleF(x, y + 18, w, 8);
            using (var p = Theme.Round(track, 4)) using (var b = new SolidBrush(Theme.Inset)) g.FillPath(b, p);
            if (value > 0)
            {
                var fill = new RectangleF(x, y + 18, Math.Max(8, w * value / 255f), 8);
                using (var p = Theme.Round(fill, 4)) using (var b = new LinearGradientBrush(new RectangleF(x, 0, w, 1), Theme.Accent, Theme.Accent2, 0f)) g.FillPath(b, p);
            }
        }
    }
}
