using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NovaLight;
using Microsoft.Win32;

namespace Nova360
{
    [StructLayout(LayoutKind.Sequential)]
    public struct XboxReport
    {
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;

        internal static short UpPositive(short value)
        {
            if (value == short.MinValue) return short.MaxValue;
            if (value == short.MaxValue) return short.MinValue;
            return (short)-value;
        }

        internal static byte Trigger(short value)
        {
            return (byte)((Math.Max(0, (int)value) * 255 + 16383) / 32767);
        }
    }

    internal sealed class Device
    {
        internal int Id;
        internal string Name;
        internal string Path;
        internal bool NativeXbox;
        internal Pad Wired;
        internal bool SameAs(Device other) {
            if(other == null) return false;
            return Wired != null || other.Wired != null
                ? Wired != null && other.Wired != null && String.Equals(Path,other.Path,StringComparison.OrdinalIgnoreCase)
                : Id == other.Id;
        }
        public override string ToString() { return Wired != null ? "Nova II · USB" : Name; }
    }

    internal sealed class UsbInput : IDisposable
    {
        readonly FileStream stream;
        readonly object sync = new object();
        bool closed, received;
        XboxReport latest;
        string error;
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(Microsoft.Win32.SafeHandles.SafeFileHandle file, IntPtr overlapped);
        static short Axis(byte value) {
            int n=value-128;
            return (short)(n<0 ? n*256 : n*32767/127);
        }
        internal static bool Decode(byte[] data, int count, out XboxReport report) {
            report = new XboxReport();
            if (count < 64 || count > data.Length || data[0] != 1) return false;
            report.LX=Axis(data[1]); report.LY=XboxReport.UpPositive(Axis(data[2]));
            report.RX=Axis(data[3]); report.RY=XboxReport.UpPositive(Axis(data[4]));
            int face=data[5], extra=data[6];
            int hat=face & 15;
            ushort buttons=hat<8 ? Directions[hat] : (ushort)0;
            if ((face & 16)!=0) buttons|=0x4000; // square / X
            if ((face & 32)!=0) buttons|=0x1000; // cross / A
            if ((face & 64)!=0) buttons|=0x2000; // circle / B
            if ((face & 128)!=0) buttons|=0x8000;
            if ((extra & 1)!=0) buttons|=0x100;
            if ((extra & 2)!=0) buttons|=0x200;
            if ((extra & 16)!=0) buttons|=0x20;
            if ((extra & 32)!=0) buttons|=0x10;
            if ((extra & 64)!=0) buttons|=0x40;
            if ((extra & 128)!=0) buttons|=0x80;
            if ((data[7] & 1)!=0) buttons|=0x400;
            report.Buttons=buttons; report.LT=data[8]; report.RT=data[9];
            return true;
        }
        static readonly ushort[] Directions={1,9,8,10,2,6,4,5};
        internal UsbInput(Pad pad) {
            stream=HidControl.OpenUsbInput(pad);
            Task.Run(() => ReadLoop(pad.InputLength));
        }
        async Task ReadLoop(int length) {
            byte[] data=new byte[length];
            try {
                while(true) {
                    Task<int> read;
                    lock(sync) {
                        if(closed) return;
                        read=stream.ReadAsync(data,0,data.Length);
                    }
                    int count=await read.ConfigureAwait(false);
                    if(count==0) throw new EndOfStreamException(L.T("USB bağlantısı kesildi.","USB connection lost."));
                    XboxReport next;
                    if(Decode(data,count,out next)) lock(sync){latest=next;received=true;}
                }
            } catch(Exception ex){lock(sync){if(!closed)error=ex.Message;}}
        }
        internal bool TryRead(out XboxReport state) {
            lock(sync) {
                if(error!=null) throw new IOException(L.T("USB girişi kesildi. ","USB input lost. ")+error);
                state=latest;
                return received;
            }
        }
        public void Dispose() {
            lock(sync){if(closed)return;closed=true;}
            CancelIoEx(stream.SafeFileHandle,IntPtr.Zero);
            stream.Dispose();
        }
    }

    internal static class Sdl
    {
        const string Dll = "SDL3.dll";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        internal static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport(Dll, CallingConvention=C)] internal static extern int SDL_GetVersion();
        [DllImport(Dll, CallingConvention=C)] static extern byte SDL_SetHint(string name, string value);
        [DllImport(Dll, CallingConvention=C)] static extern byte SDL_Init(uint flags);
        [DllImport(Dll, CallingConvention=C)] internal static extern void SDL_Quit();
        [DllImport(Dll, CallingConvention=C)] internal static extern void SDL_PumpEvents();
        [DllImport(Dll, CallingConvention=C)] static extern void SDL_FlushEvents(uint first, uint last);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr SDL_GetGamepads(out int count);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr SDL_GetJoysticks(out int count);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr SDL_GetGamepadNameForID(int id);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr SDL_GetGamepadPathForID(int id);
        [DllImport(Dll, CallingConvention=C)] static extern int SDL_GetGamepadTypeForID(int id);
        [DllImport(Dll, CallingConvention=C)] static extern ushort SDL_GetGamepadVendorForID(int id);
        [DllImport(Dll, CallingConvention=C)] static extern ushort SDL_GetGamepadProductForID(int id);
        [DllImport(Dll, CallingConvention=C)] internal static extern IntPtr SDL_OpenGamepad(int id);
        [DllImport(Dll, CallingConvention=C)] internal static extern void SDL_CloseGamepad(IntPtr pad);
        [DllImport(Dll, CallingConvention=C)] internal static extern byte SDL_GamepadConnected(IntPtr pad);
        [DllImport(Dll, CallingConvention=C)] static extern byte SDL_GetGamepadButton(IntPtr pad, int button);
        [DllImport(Dll, CallingConvention=C)] static extern short SDL_GetGamepadAxis(IntPtr pad, int axis);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr SDL_GetError();
        [DllImport(Dll, CallingConvention=C)] internal static extern byte SDL_RumbleGamepad(IntPtr pad, ushort low, ushort high, uint durationMs);
        [DllImport(Dll, CallingConvention=C)] static extern void SDL_free(IntPtr memory);
        // Returns SDL_PowerState: -1 error, 0 unknown, 1 on battery, 2 no battery, 3 charging, 4 charged.
        [DllImport(Dll, CallingConvention=C)] internal static extern int SDL_GetGamepadPowerInfo(IntPtr pad, out int percent);

        static readonly ushort[] XboxMasks = {
            0x1000,0x2000,0x4000,0x8000, 0x20,0x400,0x10, 0x40,0x80,
            0x100,0x200, 0x01,0x02,0x04,0x08
        };

        static string Utf8(IntPtr text)
        {
            if (text == IntPtr.Zero) return "";
            int length = 0;
            while (Marshal.ReadByte(text, length) != 0) length++;
            byte[] bytes = new byte[length];
            Marshal.Copy(text, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        internal static void Initialize(bool enhanced = false)
        {
            string steam = null;
            try { steam = (string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null); }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            string embedded = null;
            try { embedded = PrepareEmbedded(NovaLight.Storage.Folder); }
            catch (Exception ex) { NovaLight.Storage.Log("Gömülü SDL3 hazırlanamadı: " + ex.Message); }
            // A SDL3.dll next to the exe wins (lets users try a newer SDL), then the embedded copy, then Steam's.
            foreach (string candidate in new[] { AppDomain.CurrentDomain.BaseDirectory, embedded, steam, installed })
            {
                if (String.IsNullOrWhiteSpace(candidate)) continue;
                string path = candidate.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? candidate : Path.GetFullPath(Path.Combine(candidate, Dll));
                if (!File.Exists(path) || LoadLibraryEx(path, IntPtr.Zero, 0x1100) == IntPtr.Zero) continue;
                if (SDL_GetVersion() < 3002000) throw new Exception(L.T("SDL 3.2 veya üstü gerekiyor.","SDL 3.2 or newer is required."));
                SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
                SDL_SetHint("SDL_JOYSTICK_ENHANCED_REPORTS", enhanced ? "1" : "0");
                if (SDL_Init(0x2000) == 0) throw new Exception(Error());
                return;
            }
            throw new Exception(L.T("64 bit SDL3.dll yüklenemedi. Resmi SDL3.dll dosyasını uygulamanın yanına koyabilirsin.","Could not load the 64-bit SDL3.dll. You can put the official SDL3.dll next to the app."));
        }

        // The official SDL3.dll ships inside NovaControl.exe; it is written once to a folder named after its SHA-256.
        static string PrepareEmbedded(string cacheRoot)
        {
            byte[] binary;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SDL3.x64"))
            {
                if (stream == null) return null;
                binary = new byte[stream.Length];
                int read = 0;
                while (read < binary.Length) { int n = stream.Read(binary, read, binary.Length - read); if (n == 0) break; read += n; }
            }
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(binary)).Replace("-", "");
            string folder = Path.Combine(cacheRoot, "native", "SDL3-" + hash.Substring(0, 16));
            string path = Path.Combine(folder, Dll);
            if (File.Exists(path))
            {
                using (var sha = SHA256.Create())
                using (var file = File.OpenRead(path))
                    if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") == hash) return path;
                File.Delete(path);
            }
            Directory.CreateDirectory(folder);
            string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temp, binary);
                try { File.Move(temp, path); }
                catch (IOException) { if (!File.Exists(path)) throw; }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return path;
        }

        internal static string Error() { return Utf8(SDL_GetError()); }

        internal static void Update()
        {
            SDL_PumpEvents();
            SDL_FlushEvents(0, 0xffff);
        }

        internal static List<Device> Devices()
        {
            var result = new List<Device>();
            int count;
            IntPtr ids = SDL_GetGamepads(out count);
            if (ids == IntPtr.Zero) throw new Exception(Error());
            try
            {
                for (int i = 0; i < count; i++)
                {
                    int id = Marshal.ReadInt32(ids, i * 4);
                    string path = Utf8(SDL_GetGamepadPathForID(id));
                    int type = SDL_GetGamepadTypeForID(id);
                    bool confirmedPath = path.IndexOf("&IG_", StringComparison.OrdinalIgnoreCase) >= 0
                        || path.StartsWith("XInput", StringComparison.OrdinalIgnoreCase);
                    string name = Utf8(SDL_GetGamepadNameForID(id));
                    bool xbox360Id = SDL_GetGamepadVendorForID(id) == 0x045e && SDL_GetGamepadProductForID(id) == 0x028e;
                    bool xbox = confirmedPath || xbox360Id || (count == 1 && (type == 2 || type == 3) && XInput.Connected());
                    result.Add(new Device { Id = id, Name = name.Length == 0 ? L.T("Oyun kolu ", "Controller ") + id : name, Path = path, NativeXbox = xbox });
                }
            }
            finally { SDL_free(ids); }
            return result;
        }

        internal static bool HasJoystick()
        {
            int count;
            IntPtr ids = SDL_GetJoysticks(out count);
            SDL_free(ids);
            return count > 0;
        }

        internal static XboxReport Read(IntPtr pad)
        {
            var state = new XboxReport();
            for (int button = 0; button < XboxMasks.Length; button++)
                if (SDL_GetGamepadButton(pad, button) != 0) state.Buttons |= XboxMasks[button];
            state.LX = SDL_GetGamepadAxis(pad, 0);
            state.LY = XboxReport.UpPositive(SDL_GetGamepadAxis(pad, 1));
            state.RX = SDL_GetGamepadAxis(pad, 2);
            state.RY = XboxReport.UpPositive(SDL_GetGamepadAxis(pad, 3));
            state.LT = XboxReport.Trigger(SDL_GetGamepadAxis(pad, 4));
            state.RT = XboxReport.Trigger(SDL_GetGamepadAxis(pad, 5));
            return state;
        }
    }

    internal static class XInput
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct State { public uint Packet; public XboxReport Report; }
        [DllImport("xinput1_4.dll")] internal static extern uint XInputGetState(uint index, out State state);
        internal static bool Connected()
        {
            State state;
            for (uint i = 0; i < 4; i++) if (XInputGetState(i, out state) == 0) return true;
            return false;
        }
    }

    internal interface IXboxOutput : IDisposable
    {
        void Send(XboxReport report);
    }

    internal sealed class VirtualXbox : IXboxOutput
    {
        const string Dll = "ViGEmClient.dll";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr vigem_alloc();
        [DllImport(Dll, CallingConvention=C)] static extern uint vigem_connect(IntPtr bus);
        [DllImport(Dll, CallingConvention=C)] static extern void vigem_disconnect(IntPtr bus);
        [DllImport(Dll, CallingConvention=C)] static extern void vigem_free(IntPtr bus);
        [DllImport(Dll, CallingConvention=C)] static extern IntPtr vigem_target_x360_alloc();
        [DllImport(Dll, CallingConvention=C)] static extern void vigem_target_free(IntPtr target);
        [DllImport(Dll, CallingConvention=C)] static extern uint vigem_target_add(IntPtr bus, IntPtr target);
        [DllImport(Dll, CallingConvention=C)] static extern uint vigem_target_remove(IntPtr bus, IntPtr target);
        [DllImport(Dll, CallingConvention=C)] static extern uint vigem_target_x360_update(IntPtr bus, IntPtr target, XboxReport report);
        // Game → virtual pad feedback (rumble motors, player LED). Called on a ViGEm worker thread.
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void X360Notification(IntPtr client, IntPtr target, byte largeMotor, byte smallMotor, byte ledNumber, IntPtr userData);
        [DllImport(Dll, CallingConvention=C)] static extern uint vigem_target_x360_register_notification(IntPtr bus, IntPtr target, X360Notification callback, IntPtr userData);
        [DllImport(Dll, CallingConvention=C)] static extern void vigem_target_x360_unregister_notification(IntPtr target);
        IntPtr bus, target;
        Mutex instance;
        bool connected, attached, notifying;
        X360Notification notification; // kept alive while registered
        internal static string PrepareLibrary(string cacheRoot)
        {
            const string hash = "E024FA8D2B0AE2262DD1B33170BF66735EBC721541666CFB421ED8B63D985805";
            string folder = Path.Combine(cacheRoot, "native", hash);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, Dll);
            if (!File.Exists(path))
            {
                string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    using (var binary = Assembly.GetExecutingAssembly().GetManifestResourceStream("ViGEmClient.x64"))
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        binary.CopyTo(file);
                    try { File.Move(temp, path); }
                    catch (IOException) { if (!File.Exists(path)) throw; }
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path))
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != hash)
                    throw new InvalidDataException(L.T("Xbox bileşeni doğrulanamadı: ","Could not verify the Xbox component: ") + path);
            return path;
        }
        static readonly Lazy<IntPtr> Library = new Lazy<IntPtr>(delegate {
            var path = PrepareLibrary(NovaLight.Storage.Folder);
            var module = Sdl.LoadLibraryEx(path, IntPtr.Zero, 0x1100);
            if (module == IntPtr.Zero) throw new Exception(L.T("Xbox bileşeni yüklenemedi. ","Could not load the Xbox component. ") + new Win32Exception(Marshal.GetLastWin32Error()).Message);
            return module;
        });

        static void Check(uint status)
        {
            if (status == 0x20000000) return;
            string message = L.T("Sanal Xbox 360 kolu oluşturulamadı.","Could not create the virtual Xbox 360 controller.");
            if (status == 0xe0000001) message = L.T("ViGEmBus sürücüsü bulunamadı.","ViGEmBus driver not found.");
            if (status == 0xe0000009) message = L.T("ViGEmBus sürücüsüne erişilemedi.","Could not access the ViGEmBus driver.");
            if (status == 0xe0000002) message = L.T("Boş sanal kol yuvası bulunamadı.","No free virtual controller slot.");
            throw new Exception(message + " (" + status.ToString("X8") + ")");
        }

        internal VirtualXbox() : this(null) { }

        internal VirtualXbox(Action<byte, byte> rumble)
        {
            try
            {
                bool first;
                instance = new Mutex(false, @"Local\Nova360.WGP16", out first);
                if (!first) throw new InvalidOperationException(L.T("Ayrı Nova 360 uygulamasını kapatıp tekrar başlat.","Close the separate Nova 360 app and start again."));
                GC.KeepAlive(Library.Value);
                bus = vigem_alloc();
                if (bus == IntPtr.Zero) throw new OutOfMemoryException();
                Check(vigem_connect(bus));
                connected = true;
                target = vigem_target_x360_alloc();
                if (target == IntPtr.Zero) throw new OutOfMemoryException();
                Check(vigem_target_add(bus, target));
                attached = true;
                Send(new XboxReport());
                if (rumble != null)
                {
                    notification = delegate(IntPtr c, IntPtr t, byte large, byte small, byte led, IntPtr user) {
                        try { rumble(large, small); } catch { }
                    };
                    notifying = vigem_target_x360_register_notification(bus, target, notification, IntPtr.Zero) == 0x20000000;
                }
            }
            catch { Dispose(); throw; }
        }

        public void Send(XboxReport report) { Check(vigem_target_x360_update(bus, target, report)); }
        public void Dispose()
        {
            if (notifying) { vigem_target_x360_unregister_notification(target); notifying = false; }
            if (attached)
            {
                vigem_target_x360_update(bus, target, new XboxReport());
                vigem_target_remove(bus, target);
                attached = false;
            }
            if (target != IntPtr.Zero) { vigem_target_free(target); target = IntPtr.Zero; }
            if (connected) { vigem_disconnect(bus); connected = false; }
            if (bus != IntPtr.Zero) { vigem_free(bus); bus = IntPtr.Zero; }
            if (instance != null) { instance.Dispose(); instance = null; }
        }
    }
}
