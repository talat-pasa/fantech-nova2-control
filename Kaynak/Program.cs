using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace NovaLight {
    public sealed class Settings {
        public int Brightness = 5;
        public string DevicePath = "";
        public string UsbDevicePath = "";
        public bool Automatic;
        public bool AutoXbox = true; // Nova II connected → Xbox 360 output starts by itself
        public int ColorR = 0, ColorG = 0, ColorB = 255; // light bar colour at 100 %; Brightness scales it
        public bool Rumble = true;   // forward game rumble to the Nova II
        public int RumbleLevel = 100; // %
        public bool Notifications = true; // Windows notifications: connect, disconnect, low battery
        public List<Profile> Profiles = new List<Profile>();
        public string ActiveProfile = "Varsayılan";
        public string Language = ""; // "tr", "en" or empty: installer choice, then Windows language
        public string Model = "Fantech NOVA II WGP16";
        public Settings Copy() {
            var copy=(Settings)MemberwiseClone();
            copy.Profiles=(Profiles??new List<Profile>()).Where(p=>p!=null).Select(p=>p.Clone()).ToList();
            return copy;
        }
        // The active profile; creates the default one for settings from older versions.
        public Profile Active() {
            if(Profiles==null) Profiles=new List<Profile>();
            if(Profiles.Count==0) Profiles.Add(new Profile());
            Profile found=Profiles.Find(p=>p!=null && String.Equals(p.Name,ActiveProfile,StringComparison.OrdinalIgnoreCase));
            if(found==null) { found=Profiles[0]; ActiveProfile=found.Name; }
            return found.Valid();
        }
        public void Remember(Pad pad) { if(pad.Usb) UsbDevicePath=pad.Path; else DevicePath=pad.Path; }
        public bool Saved(Pad pad) { return pad!=null && LightReport.IsSelected(pad,pad.Usb?UsbDevicePath:DevicePath); }
    }

    public static class Storage {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaII_Isik_V2");
        public static readonly string FileName = Path.Combine(Folder,"ayarlar.xml");
        public static readonly string LogName = Path.Combine(Folder,"uygulama.log");
        public const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        public const string RunName = "FantechNovaII_Light_V2";
        static readonly object LogLock = new object();
        public static string LoadError;
        public static Settings Load() {
            string path = FileName; // No sidecar files: the executable is portable.
            if (!File.Exists(path)) return new Settings();
            try {
                // Settings are local data. Prohibit DTDs/external XML entities.
                var readerSettings = new System.Xml.XmlReaderSettings { DtdProcessing=System.Xml.DtdProcessing.Prohibit, XmlResolver=null };
                using (var reader = System.Xml.XmlReader.Create(path, readerSettings)) {
                    Settings settings = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
                    if (settings.Brightness < 0 || settings.Brightness > 100) throw new InvalidDataException("Brightness must be 0–100 / Parlaklık 0–100 aralığında olmalı.");
                    return settings;
                }
            } catch (Exception ex) { LoadError=ex.Message; Log("Ayarlar okunamadı. Otomatik kontrol kapalı: "+ex.Message); return new Settings(); }
        }
        public static void Save(Settings settings) {
            Directory.CreateDirectory(Folder);
            string temp = FileName+".tmp";
            using (var stream = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) {
                new XmlSerializer(typeof(Settings)).Serialize(stream,settings);
                stream.Flush(true);
            }
            if (File.Exists(FileName)) File.Replace(temp,FileName,null); else File.Move(temp,FileName);
        }
        public static void SetStartup(bool enabled) {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey)) {
                if (enabled) key.SetValue(RunName,"\""+Application.ExecutablePath+"\" --background",RegistryValueKind.String);
                else key.DeleteValue(RunName,false);
            }
        }
        public static bool StartupMatches() {
            using (RegistryKey key=Registry.CurrentUser.OpenSubKey(RunKey)) {
                return key != null && String.Equals(key.GetValue(RunName) as string,"\""+Application.ExecutablePath+"\" --background",StringComparison.OrdinalIgnoreCase);
            }
        }
        public static void Log(string message) {
            try { lock (LogLock) {
                Directory.CreateDirectory(Folder);
                if (File.Exists(LogName) && new FileInfo(LogName).Length > 256000) File.WriteAllText(LogName,"");
                File.AppendAllText(LogName,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+message+Environment.NewLine,Encoding.UTF8);
            } } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }

    internal static class Program {
        public const string InstanceName="Local\\FantechNovaII_Light_V2_Instance";
        public const string ShowName="Local\\FantechNovaII_Light_V2_Show";
        public const string RestartArgument="--yeniden";
        [STAThread] static void Main(string[] args) {
            bool background=Array.IndexOf(args,"--background")>=0;
            bool restart=Array.IndexOf(args,RestartArgument)>=0;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Settings loaded=Storage.Load();
            L.Initialize(loaded.Language);
            // A brand-new settings file gets its first profile named in the interface language.
            if(loaded.Profiles==null || loaded.Profiles.Count==0) loaded.ActiveProfile=new Profile().Name;
            // Elevated, windowless HidHide step (scheduled task or first-time setup); skips the single-instance mutex.
            if(args.Length>0 && args[0]==Deneme.Argument) { Environment.ExitCode=Deneme.Run(args);return; }
            if(args.Length>0 && (args[0]==Gizleme.TaskArgument || args[0]==Gizleme.SetupArgument)) { Environment.ExitCode=Gizleme.RunElevated(args[0]==Gizleme.SetupArgument);return; }
            if(args.Length>0 && args[0]==Gizleme.UninstallArgument) { Environment.ExitCode=Gizleme.Uninstall();return; }
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) {
                Storage.Log(e.Exception.ToString());
                MessageBox.Show(L.T("İşlem tamamlanamadı: ","The action could not be completed: ")+e.Exception.Message,"Nova II",MessageBoxButtons.OK,MessageBoxIcon.Error);
            };
            bool created;
            using(Mutex mutex=new Mutex(true,InstanceName,out created)) {
                // After a language change the previous window is still closing: wait for it to let go.
                if(!created && restart) {
                    try { created=mutex.WaitOne(15000); } catch(AbandonedMutexException) { created=true; }
                }
                if(!created) {
                    if(!background) {
                        try { using(EventWaitHandle show=EventWaitHandle.OpenExisting(ShowName)) show.Set(); } catch(WaitHandleCannotBeOpenedException) {}
                        foreach(Process app in Process.GetProcessesByName("NOVA Control").Concat(Process.GetProcessesByName("NovaControl"))) using(app) {
                            try {
                                FileVersionInfo ver=app.MainModule.FileVersionInfo;
                                if(ver.FileMajorPart==2 && ver.FileMinorPart<4) {
                                    MessageBox.Show(L.T("Önceki NOVA Control sürümü açık. Bildirim alanındaki simgesine sağ tıkla, “Bu oturum için çık”ı seç ve yeni sürümü tekrar aç.",
                                        "An older NOVA Control is running. Right-click its notification area icon, choose “Quit for this session” and open the new version again."),"NOVA Control 2.5");
                                    break;
                                }
                            } catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {}
                        }
                    }
                    return;
                }
                try {
                    using(EventWaitHandle show=new EventWaitHandle(false,EventResetMode.AutoReset,ShowName)) {
                        Settings settings=loaded;
                        if(background && !restart && !settings.Automatic && !settings.AutoXbox) return;
                        Application.Run(new MainWindow(settings,show,background));
                    }
                } finally { mutex.ReleaseMutex(); }
            }
        }
    }

    public sealed partial class MainWindow : Form {
        Settings settings;
        readonly EventWaitHandle showSignal;
        readonly bool background;
        readonly WatchState watcher = new WatchState();
        readonly DevicePicker device = new DevicePicker();
        readonly LightSlider slider = new LightSlider();
        readonly CleanNumberInput amount = new CleanNumberInput();
        readonly ToggleSwitch automatic = new ToggleSwitch();
        readonly Label status = new Label(), connection = new Label();
        readonly ActionButton apply = new ActionButton(), refresh = new ActionButton();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        List<Pad> pads = new List<Pad>();
        bool busy, changing, quitting, hiddenHint;
        IntPtr notification;
        DateTime nextPoll = DateTime.MinValue;
        string watchedPath="";
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr RegisterDeviceNotification(IntPtr recipient,IntPtr filter,uint flags);
        [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);

        public MainWindow(Settings current,EventWaitHandle signal,bool startHidden) {
            settings=current; showSignal=signal; background=startHidden;
            BuildInterface();
            tray.Icon=Icon;tray.Text="NOVA Control · Nova II";tray.Visible=true;
            var menu=new ContextMenuStrip();menu.Items.Add(L.T("NOVA Control’ü aç","Open NOVA Control"),null,delegate { ShowWindow(); });
            menu.Items.Add(L.T("Bu oturum için çık","Quit for this session"),null,delegate { quitting=true;Close(); });tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate { ShowWindow(); };
            device.SelectionChangeCommitted+=delegate { UpdateSelection();nextPoll=DateTime.MinValue; };
            timer.Interval=500;timer.Tick+=async delegate {
                if(showSignal.WaitOne(0)) ShowWindow();
                if(!busy && DateTime.UtcNow>=nextPoll) { nextPoll=DateTime.UtcNow.AddSeconds(2);await Scan(true); }
            };
            Shown+=async delegate {
                if(background) Hide();
                if(settings.Automatic || settings.AutoXbox) {
                    try { if(!Storage.StartupMatches()){Storage.SetStartup(true);Storage.Log("Windows başlangıcı yeni uygulama konumuna güncellendi.");} }
                    catch(Exception ex) { settings.Automatic=false;changing=true;automatic.Checked=false;changing=false;SetStatus(L.T("Windows ile başlatma güncellenemedi: ","Could not update Windows startup: ")+ex.Message,true); }
                }
                Storage.Log("NOVA Control 2.5.1 açıldı. Otomatik ışık="+settings.Automatic+", otomatik Xbox 360="+settings.AutoXbox+".");
                await Scan(true);timer.Start();
                xboxPage.Auto=settings.AutoXbox;
                if(settings.AutoXbox) showXboxPage(true); // Xbox status is the home screen when it runs by itself
            };
            FormClosing+=delegate(object sender,FormClosingEventArgs e) {
                if(!quitting && e.CloseReason==CloseReason.UserClosing && (settings.Automatic || settings.AutoXbox || xboxPage.Active)) {
                    e.Cancel=true;Hide();
                    if(!hiddenHint) { tray.ShowBalloonTip(2500,"NOVA Control",L.T("Bildirim alanındaki simgeye çift tıklayarak geri dönebilirsin.","Double-click the notification area icon to come back."),ToolTipIcon.Info);hiddenHint=true; }
                }
            };
            // Without NOVA Control running there is no virtual pad, so give the physical pad back to games.
            FormClosed+=delegate { Gizleme.RevealOnExit(); };
        }

        void SafeLaunch(string exe,string args) { try { Process.Start(exe,args); } catch(Exception ex) { MessageBox.Show(this,ex.Message,L.T("Açılamadı","Could not open")); } }
        void ShowWindow() { Show();WindowState=FormWindowState.Normal;Activate(); }
        void SetBusy(bool value) { busy=value;apply.Enabled=!value && SelectedIsCurrent(Selected());refresh.Enabled=!value;device.Enabled=!value;automatic.Enabled=!value; }
        Pad Selected() { return device.SelectedItem as Pad; }
        bool SelectedIsCurrent(Pad pad) { return pad!=null && pads.Any(delegate(Pad p){return LightReport.IsSelected(p,pad.Path);}); }
        void UpdateSelection() {
            Pad selected=Selected();
            string target=settings.Saved(selected)?selected.Path:"";
            if(!String.Equals(target,watchedPath,StringComparison.OrdinalIgnoreCase)) {
                watchedPath=target;watcher.Reset(DateTime.UtcNow);
            }
            watcher.Observe(target.Length>0,DateTime.UtcNow);
            RefreshConnection(selected,pads.Count);
            apply.Enabled=!busy && SelectedIsCurrent(selected);
            if(selected!=null && !selected.Supported) SetStatus(L.T("USB kolu bağlı. Bu arayüz aydınlatma komutunu desteklemiyor. Oyun girişini Xbox 360 sekmesinden kontrol edebilirsin.","USB controller connected. This interface does not support the light command. You can check game input on the Xbox 360 page."),false);
        }
        void SetStatus(string text,bool error) { if(IsDisposed) return;status.Text=text;status.ForeColor=error?Color.FromArgb(255,143,151):Theme.Muted; }
        void ShowError(Exception ex) { Storage.Log(ex.ToString());SetStatus(ex.Message,true);if(Visible) MessageBox.Show(this,ex.Message,L.T("İşlem tamamlanamadı","Could not complete the action"),MessageBoxButtons.OK,MessageBoxIcon.Warning); }

        async Task Scan(bool allowWrite) {
            if(busy || IsDisposed) return;
            SetBusy(true);
            try {
                List<Pad> found=await Task.Run(delegate { return HidControl.Enumerate(); });
                if(IsDisposed) return;
                foreach(Pad added in found.Where(p=>p.Usb && !pads.Any(old=>String.Equals(p.Path,old.Path,StringComparison.OrdinalIgnoreCase))))
                    Storage.Log("USB oyun kolu bulundu. Girdi="+added.InputLength+" bayt, çıktı="+added.OutputLength+" bayt. Işık desteği: "+
                        (added.UsbLedReport?"bildirilen USB raporu":added.NovaWiredProfile?"Nova II kablolu profili":"tanınmadı")+".");
                string preferred=Selected()!=null?Selected().Path:"";
                int choice=found.FindIndex(p=>String.Equals(p.Path,preferred,StringComparison.OrdinalIgnoreCase));
                if(choice<0) choice=found.FindIndex(p=>p.Usb && settings.Saved(p));
                if(choice<0) choice=found.FindIndex(p=>settings.Saved(p));
                if(choice<0 && found.Count==1) choice=0;
                pads=found;device.BeginUpdate();device.Items.Clear();foreach(Pad pad in found) device.Items.Add(pad);
                device.SelectedIndex=choice;device.EndUpdate();
                UpdateSelection();
                if(Selected()!=null && Selected().Supported && !String.Equals(preferred,Selected().Path,StringComparison.OrdinalIgnoreCase))
                    SetStatus(L.F("{0} kolu bağlı. Parlaklık için Kaydet ve uygula’ya basabilirsin.","{0} controller connected. Press Save and apply to set the brightness.",Selected().Transport),false);
                if(preferred.Length>0 && Selected()==null) SetStatus(L.T("Kolun yeniden bağlanması bekleniyor.","Waiting for the controller to reconnect."),false);
                if(allowWrite && watcher.Ready(settings.Automatic,DateTime.UtcNow)) await Send(false);
            } catch(Exception ex) { Storage.Log("Tarama: "+ex.Message);SetStatus(L.T("Kol taranamadı: ","Could not scan for controllers: ")+ex.Message,true); }
            finally { if(!IsDisposed) SetBusy(false); }
        }

        async Task Send(bool manual) {
            string path=watchedPath;int value=settings.Brightness;long revision=watcher.Revision;
            int r=settings.ColorR,g=settings.ColorG,b=settings.ColorB;
            try {
                int written=await Task.Run(delegate { return HidControl.WriteOnce(path,value,false,r,g,b); });
                if(IsDisposed) return;
                watcher.Success(revision);
                SetStatus(L.F("Kaydedilen ışık: {0}, %{1}. Ayar kola gönderildi.","Saved light: {0}, {1}%. Sent to the controller.",ColorName(Color.FromArgb(r,g,b)),value),false);
                Storage.Log((manual?"Elle":"Otomatik")+" %"+value+" · renk "+r+","+g+","+b+" · "+(Pad.IsUsbPath(path)?"USB":"Bluetooth")+" · "+written+" bayt.");
            } catch(Exception ex) {
                watcher.Failure(revision,DateTime.UtcNow);Storage.Log("Işık komutu başarısız ("+watcher.Attempts+"/3): "+ex.Message);
                SetStatus(L.T("Komut gönderilemedi: ","Command not sent: ")+ex.Message+(watcher.Attempts>=3?L.T(" Yeniden denemek için Kaydet ve uygula'ya bas."," Press Save and apply to try again."):""),true);
                if(manual && Visible) MessageBox.Show(this,ex.Message,L.T("Işık komutu gönderilemedi","Light command not sent"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }

        async Task ManualApply() {
            if(busy) return;
            Pad chosen=Selected();
            if(!SelectedIsCurrent(chosen)) { MessageBox.Show(this,L.T("Önce ışık ayarını destekleyen bağlı kolu seç.","First select a connected controller that supports lighting."),L.T("Kol seçilmedi","No controller selected"));return; }
            SetBusy(true);
            try {
                Settings updated=settings.Copy();updated.Remember(chosen);updated.Brightness=(int)amount.Value;
                updated.ColorR=palette.Value.R;updated.ColorG=palette.Value.G;updated.ColorB=palette.Value.B;
                Storage.Save(updated);settings=updated;UpdateSelection();watcher.Reset(DateTime.UtcNow);
                await Send(true);
            } catch(Exception ex) { ShowError(ex); }
            finally { if(!IsDisposed) SetBusy(false); }
        }

        async Task ToggleAutomatic() {
            if(busy) return;
            bool enabled=automatic.Checked;
            Pad chosen=Selected();
            if(enabled && !SelectedIsCurrent(chosen)) {
                changing=true;automatic.Checked=settings.Automatic;changing=false;
                MessageBox.Show(this,L.T("Önce bağlı kolu listeden seç ve Kaydet ve uygula’ya bas.","First select the connected controller and press Save and apply."),L.T("Kol gerekli","Controller needed"));return;
            }
            SetBusy(true);
            Settings previous=settings.Copy();
            try {
                Settings updated=settings.Copy();updated.Automatic=enabled;
                if(enabled) { updated.Remember(chosen);updated.Brightness=(int)amount.Value;updated.ColorR=palette.Value.R;updated.ColorG=palette.Value.G;updated.ColorB=palette.Value.B; }
                Storage.SetStartup(enabled || updated.AutoXbox);
                try { Storage.Save(updated); } catch { Storage.SetStartup(previous.Automatic || previous.AutoXbox);throw; }
                settings=updated;RefreshAutomation();UpdateSelection();watcher.Reset(DateTime.UtcNow);
                SetStatus(enabled?L.T("Otomatik kontrol açık. Windows'a girişte ve kol yeniden bağlanınca uygulanır.","Automatic control on. Applied at Windows sign-in and when the controller reconnects."):
                    updated.AutoXbox?L.T("Otomatik ışık kapatıldı.","Automatic light turned off."):L.T("Otomatik kontrol ve Windows ile başlatma kapatıldı.","Automatic control and Windows startup turned off."),false);
                Storage.Log("Otomatik kontrol "+(enabled?"açıldı":"kapatıldı")+".");
            } catch(Exception ex) { changing=true;automatic.Checked=previous.Automatic;changing=false;ShowError(ex); }
            finally { if(!IsDisposed) SetBusy(false); }
            if(enabled) await Scan(true);
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            IntPtr filter=Marshal.AllocHGlobal(32);
            try {
                Marshal.Copy(new byte[32],0,filter,32);Marshal.WriteInt32(filter,32);Marshal.WriteInt32(filter,4,5);
                byte[] guid=new Guid("4d1e55b2-f16f-11cf-88cb-001111000030").ToByteArray();Marshal.Copy(guid,0,IntPtr.Add(filter,12),16);
                notification=RegisterDeviceNotification(Handle,filter,0);
                if(notification==IntPtr.Zero) Storage.Log("Aygıt bildirimleri kaydedilemedi; 2 saniyelik tarama kullanılacak.");
            } finally { Marshal.FreeHGlobal(filter); }
        }
        protected override void WndProc(ref Message message) {
            if(message.Msg==0x0219 && message.LParam!=IntPtr.Zero && (message.WParam.ToInt64()==0x8000 || message.WParam.ToInt64()==0x8004)) {
                int size=Marshal.ReadInt32(message.LParam),type=Marshal.ReadInt32(message.LParam,4);
                if(type==5 && size>=30 && size<65536) {
                    string path=Marshal.PtrToStringUni(IntPtr.Add(message.LParam,28),(size-28)/2).TrimEnd('\0');
                    if(String.Equals(path,watchedPath,StringComparison.OrdinalIgnoreCase)) {
                        if(message.WParam.ToInt64()==0x8004) watcher.Observe(false,DateTime.UtcNow);else watcher.Arrival(DateTime.UtcNow);
                        nextPoll=DateTime.UtcNow.AddMilliseconds(900);
                    }
                }
            }
            if(message.Msg==0x0218 && (message.WParam.ToInt64()==7 || message.WParam.ToInt64()==18)) { watcher.Reset(DateTime.UtcNow);nextPoll=DateTime.UtcNow.AddSeconds(2); }
            base.WndProc(ref message);
        }
        protected override void OnHandleDestroyed(EventArgs e) { if(notification!=IntPtr.Zero){UnregisterDeviceNotification(notification);notification=IntPtr.Zero;}base.OnHandleDestroyed(e); }
        protected override void Dispose(bool disposing) { if(disposing){timer.Stop();timer.Dispose();tray.Visible=false;tray.Dispose();}base.Dispose(disposing); }
    }
}
