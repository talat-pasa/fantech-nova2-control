using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace NovaLight {
    public sealed class Pad {
        public string Path, Name;
        public ushort Vid, Pid, UsagePage, Usage, InputLength, OutputLength;
        public bool Bluetooth { get { return Path != null && Path.IndexOf("{00001124-0000-1000-8000-00805f9b34fb}", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public static bool IsUsbPath(string path) {
            const string prefix = @"\\?\hid#vid_054c&pid_09cc";
            return path != null && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && path.Length > prefix.Length && (path[prefix.Length] == '&' || path[prefix.Length] == '#');
        }
        public bool Usb { get { return IsUsbPath(Path); } }
        public string Transport { get { return Usb ? "USB" : "Bluetooth"; } }
        public bool UsbLedReport;
        public bool KnownGamepad { get { return Vid == 0x054c && Pid == 0x09cc && UsagePage == 1 && Usage == 5; } }
        public bool UsbInput { get { return KnownGamepad && Usb && InputLength >= 64 && InputLength <= 4096; } }
        public bool NovaWiredProfile {
            get {
                // The WGP16 on this PC presents MI_03, 64-byte input and 32-byte output.
                // The Windows report initializer did not recognize ID 5 on this interface.
                return KnownGamepad && InputLength == 64 && OutputLength == 32 && Path != null &&
                    Path.StartsWith(@"\\?\hid#vid_054c&pid_09cc&mi_03#", StringComparison.OrdinalIgnoreCase);
            }
        }
        public bool Supported { get { return KnownGamepad && ((Bluetooth && (OutputLength == 78 || OutputLength == 547)) ||
            (Usb && UsbLedReport && OutputLength >= 32 && OutputLength <= 4096) || NovaWiredProfile); } }
        public override string ToString() { return (Name ?? "Wireless Controller") + "  |  " + Transport + "  |  " + Vid.ToString("X4") + ":" + Pid.ToString("X4"); }
    }

    public static class LightReport {
        // Colour channel scaled by brightness (the Nova II light bar is RGB).
        public static byte Scale(int channel, int percent) {
            return (byte)Math.Round(Math.Max(0, Math.Min(255, channel)) * percent / 100.0, MidpointRounding.ToEven);
        }
        public static byte[] BuildUsb(int percent, bool combinedEffects = false, int r = 0, int g = 0, int b = 255) {
            if (percent < 0 || percent > 100) throw new ArgumentOutOfRangeException("percent");
            byte[] data = new byte[32];
            data[0] = 0x05;
            // Some third-party pads accept wired colour changes only in a combined
            // effects report. Both motor and blink fields remain zero (steady light).
            data[1] = combinedEffects ? (byte)0x07 : (byte)0x02;
            data[6] = Scale(r, percent); data[7] = Scale(g, percent); data[8] = Scale(b, percent);
            return data;
        }
        // DS4 Bluetooth, 78 bytes. CRC32 covers the HID output prefix A2 and bytes 0..73.
        // Keep the working project's 0x80 hardware header; no feature/full-mode request.
        // 0x02 selects LED colour only; legacy 0xFF is available only as an explicit option.
        public static byte[] Build(int percent, bool legacy, int r = 0, int g = 0, int b = 255) {
            if (percent < 0 || percent > 100) throw new ArgumentOutOfRangeException("percent");
            byte[] data = new byte[78];
            data[0] = 0x11; data[1] = 0x80; data[3] = legacy ? (byte)0xff : (byte)0x02;
            data[8] = Scale(r, percent); data[9] = Scale(g, percent); data[10] = Scale(b, percent);
            byte[] signed = new byte[75]; signed[0] = 0xa2;
            Array.Copy(data, 0, signed, 1, 74);
            uint crc = Crc32(signed);
            for (int i = 0; i < 4; i++) data[74 + i] = (byte)(crc >> (8 * i));
            return data;
        }
        // Full DS4 effects report: RGB light bar plus both rumble motors (strong = left, weak = right).
        public static byte[] BuildEffects(Pad pad, byte r, byte g, byte b, byte strong, byte weak) {
            if (pad.Usb) {
                byte[] data = new byte[32];
                data[0] = 0x05; data[1] = 0x07; data[4] = weak; data[5] = strong; data[6] = r; data[7] = g; data[8] = b;
                return data;
            }
            byte[] bt = new byte[78];
            bt[0] = 0x11; bt[1] = 0x80; bt[3] = 0x07; bt[6] = weak; bt[7] = strong; bt[8] = r; bt[9] = g; bt[10] = b;
            byte[] signed = new byte[75]; signed[0] = 0xa2;
            Array.Copy(bt, 0, signed, 1, 74);
            uint crc = Crc32(signed);
            for (int i = 0; i < 4; i++) bt[74 + i] = (byte)(crc >> (8 * i));
            return bt;
        }
        public static uint Crc32(byte[] data) {
            uint crc = 0xffffffff;
            foreach (byte value in data) {
                crc ^= value;
                for (int i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
            }
            return ~crc;
        }
        public static bool IsSelected(Pad pad, string selectedPath) {
            return pad != null && pad.Supported && !String.IsNullOrWhiteSpace(selectedPath) && String.Equals(pad.Path, selectedPath, StringComparison.OrdinalIgnoreCase);
        }
        public static byte[] ForDevice(Pad pad, int percent, bool legacy, int r = 0, int g = 0, int b = 255) {
            if(pad==null || !pad.Supported) throw new InvalidOperationException(L.T("Seçilen kolun ışık raporu tanınmadı.","The selected controller's light report was not recognized."));
            return pad.Usb ? BuildUsb(percent, pad.NovaWiredProfile && !pad.UsbLedReport, r, g, b) : Build(percent, legacy, r, g, b);
        }
    }

    public static class HidControl {
        [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid ClassGuid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort Vendor, Product, Version; }
        [StructLayout(LayoutKind.Sequential)] struct Caps {
            public ushort Usage, UsagePage, InputLength, OutputLength, FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst=17)] public ushort[] Reserved;
            public ushort LinkNodes, InputButtons, InputValues, InputIndices, OutputButtons, OutputValues, OutputIndices, FeatureButtons, FeatureValues, FeatureIndices;
        }
        [StructLayout(LayoutKind.Sequential)] struct Overlap { public IntPtr Internal, InternalHigh; public uint Offset, OffsetHigh; public IntPtr Event; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetAttributes(SafeFileHandle file, ref Attributes attributes);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out Caps caps);
        [DllImport("hid.dll")] static extern int HidP_InitializeReportForID(int type, byte id, IntPtr data, [Out] byte[] report, uint length);
        [DllImport("hid.dll", CharSet=CharSet.Unicode)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetProductString(SafeFileHandle file, byte[] buffer, int length);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, uint index, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, uint size, out uint required, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, uint length, out uint written, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr overlapped, out uint transferred, bool wait);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);

        static Pad Describe(SafeFileHandle file, string path) {
            Attributes a = new Attributes(); a.Size = Marshal.SizeOf(typeof(Attributes));
            if (!HidD_GetAttributes(file, ref a)) return null;
            IntPtr pp;
            if (!HidD_GetPreparsedData(file, out pp)) return null;
            Caps caps;
            bool usbLed=false;
            try {
                if (HidP_GetCaps(pp, out caps) != 0x00110000) return null;
                if (Pad.IsUsbPath(path) && caps.OutputLength >= 32 && caps.OutputLength <= 4096)
                    usbLed=HidP_InitializeReportForID(1,0x05,pp,new byte[caps.OutputLength],caps.OutputLength)==0x00110000;
            }
            finally { HidD_FreePreparsedData(pp); }
            byte[] text = new byte[256];
            string product = HidD_GetProductString(file, text, text.Length) ? Encoding.Unicode.GetString(text).TrimEnd('\0') : "Wireless Controller";
            return new Pad { Path=path, Name=product, Vid=a.Vendor, Pid=a.Product, UsagePage=caps.UsagePage, Usage=caps.Usage, InputLength=caps.InputLength, OutputLength=caps.OutputLength, UsbLedReport=usbLed };
        }

        public static List<Pad> Enumerate() {
            Guid guid; HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
            List<Pad> pads = new List<Pad>();
            try {
                for (uint i=0; ; i++) {
                    InterfaceData d = new InterfaceData(); d.Size = Marshal.SizeOf(typeof(InterfaceData));
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref d)) {
                        int err = Marshal.GetLastWin32Error(); if (err == 259) break; throw new Win32Exception(err);
                    }
                    uint needed;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed < 8 || needed > 65536) continue;
                    IntPtr detail = Marshal.AllocHGlobal((int)needed);
                    try {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, detail, needed, out needed, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                        // Only inspect the previously observed DS4 identity, never keyboards/mice.
                        if (!Pad.IsUsbPath(path) && path.IndexOf("vid&0002054c_pid&09cc", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        using (SafeFileHandle file = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) {
                            if (file.IsInvalid) continue;
                            Pad pad = Describe(file, path);
                            if (pad != null && (pad.Supported || (pad.KnownGamepad && pad.Usb))) pads.Add(pad);
                        }
                    } finally { Marshal.FreeHGlobal(detail); }
                }
            } finally { SetupDiDestroyDeviceInfoList(set); }
            pads.Sort(delegate(Pad a, Pad b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path); });
            return pads;
        }

        // Probe only: any transport, no report check (Bluetooth raw input).
        internal static System.IO.FileStream OpenRawInput(Pad pad) {
            var handle=CreateFile(pad.Path,0x80000000u,3,IntPtr.Zero,3,0x40000000u,IntPtr.Zero);
            if(handle.IsInvalid) { int error=Marshal.GetLastWin32Error(); handle.Dispose(); throw new Win32Exception(error); }
            return new System.IO.FileStream(handle,System.IO.FileAccess.Read,pad.InputLength,true);
        }
        internal static System.IO.FileStream OpenUsbInput(Pad pad) {
            var handle=CreateFile(pad.Path,0x80000000u,3,IntPtr.Zero,3,0x40000000u,IntPtr.Zero);
            try {
                if(handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                Pad current=Describe(handle,pad.Path);
                if(current==null || !current.UsbInput || current.InputLength!=pad.InputLength)
                    throw new InvalidOperationException(L.T("USB oyun kolunun giriş raporu doğrulanamadı.","Could not verify the USB controller's input report."));
                return new System.IO.FileStream(handle,System.IO.FileAccess.Read,pad.InputLength,true);
            } catch { handle.Dispose();throw; }
        }

        public static int WriteOnce(string selectedPath, int percent, bool legacy, int r = 0, int g = 0, int b = 255) {
            return WriteReport(selectedPath, delegate(Pad current) { return LightReport.ForDevice(current, percent, legacy, r, g, b); });
        }

        // Long-lived output handle for frequent reports (game rumble). Only the newest packet
        // is kept; a background thread writes it, so the UI and ViGEm threads never block.
        public sealed class EffectWriter : IDisposable {
            readonly SafeFileHandle file;
            readonly int length;
            readonly object sync = new object();
            readonly AutoResetEvent signal = new AutoResetEvent(false);
            readonly Thread worker;
            byte[] pending;
            bool closed;
            public EffectWriter(Pad pad) {
                file = CreateFile(pad.Path, 0x40000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (file.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                length = Math.Max((int)pad.OutputLength, 32);
                worker = new Thread(Loop) { IsBackground = true, Name = "Nova rumble" };
                worker.Start();
            }
            public void Post(byte[] packet) { lock (sync) { if (closed) return; pending = packet; } signal.Set(); }
            void Loop() {
                while (true) {
                    signal.WaitOne();
                    byte[] packet;
                    lock (sync) { packet = pending; pending = null; if (packet == null && closed) return; }
                    if (packet == null) continue;
                    byte[] buffer = new byte[length];
                    Array.Copy(packet, buffer, Math.Min(packet.Length, length));
                    uint written;
                    try { WriteBytes(file, buffer, (uint)buffer.Length, out written, IntPtr.Zero); } catch { }
                    lock (sync) { if (closed && pending == null) return; }
                }
            }
            public void Dispose() {
                lock (sync) { if (closed) return; closed = true; }
                signal.Set();
                worker.Join(500);
                file.Dispose();
            }
        }
        [DllImport("kernel32.dll", EntryPoint="WriteFile", SetLastError=true)] static extern bool WriteBytes(SafeFileHandle file, byte[] buffer, uint length, out uint written, IntPtr overlapped);

        public static int WriteReport(string selectedPath, Func<Pad, byte[]> build) {
            Pad found = Enumerate().Find(delegate(Pad p) { return LightReport.IsSelected(p, selectedPath); });
            if (found == null) throw new InvalidOperationException(L.T("Seçili kolun bağlantısı kesildi. Kolu yeniden bağla.","The selected controller disconnected. Reconnect it."));
            using (SafeFileHandle file = CreateFile(found.Path, 0x40000000u, 3, IntPtr.Zero, 3, 0x40000000u, IntPtr.Zero)) {
                if (file.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                // Recheck attributes and caps on the actual output handle before writing.
                Pad current = Describe(file, found.Path);
                if (!LightReport.IsSelected(current, selectedPath)) throw new InvalidOperationException(L.T("HID kimliği doğrulanamadı; komut gönderilmedi.","Could not verify the HID identity; command not sent."));
                byte[] packet = build(current);
                byte[] buffer = new byte[current.OutputLength];
                Array.Copy(packet, buffer, packet.Length); // Windows expects the longest advertised output length (hidapi behavior).
                using (EventWaitHandle done = new EventWaitHandle(false, EventResetMode.ManualReset)) {
                    Overlap ov = new Overlap(); ov.Event = done.SafeWaitHandle.DangerousGetHandle();
                    IntPtr ol = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Overlap)));
                    IntPtr mem = Marshal.AllocHGlobal(buffer.Length);
                    try {
                        Marshal.StructureToPtr(ov, ol, false); Marshal.Copy(buffer, 0, mem, buffer.Length);
                        uint written;
                        if (!WriteFile(file, mem, (uint)buffer.Length, out written, ol)) {
                            int err = Marshal.GetLastWin32Error();
                            if (err != 997) throw new Win32Exception(err);
                            if (!done.WaitOne(1500)) {
                                // Drain the cancelled request before releasing its native buffers.
                                CancelIoEx(file, ol); GetOverlappedResult(file, ol, out written, true);
                                throw new TimeoutException(L.T("Kol ışık komutuna 1,5 saniye içinde yanıt vermedi.","The controller did not answer the light command within 1.5 seconds."));
                            }
                            if (!GetOverlappedResult(file, ol, out written, false)) throw new Win32Exception(Marshal.GetLastWin32Error());
                        }
                        if (written != buffer.Length) throw new InvalidOperationException(L.T("HID raporunun tamamı gönderilemedi.","Could not send the whole HID report."));
                        return (int)written;
                    } finally { Marshal.FreeHGlobal(mem); Marshal.FreeHGlobal(ol); }
                }
            }
        }
    }
}
