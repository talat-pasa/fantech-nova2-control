using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Nova360;
using NovaLight;

internal class VerifyIntegration
{
    [StructLayout(LayoutKind.Sequential)]
    struct VirtualDesc
    {
        public uint Size;
        public ushort Type, Reserved, Vendor, Product, Axes, Buttons, Balls, Hats, Touchpads, Sensors, Pad1, Pad2;
        public uint ButtonsMask, AxesMask;
        public IntPtr Name, Touch, SensorsPtr, Data, Update, Player, Rumble, RumbleTriggers, Led, Send, Enable, Cleanup;
    }
    const CallingConvention C = CallingConvention.Cdecl;
    [DllImport("SDL3", CallingConvention=C)] static extern uint SDL_AttachVirtualJoystick(ref VirtualDesc desc);
    [DllImport("SDL3", CallingConvention=C)] static extern byte SDL_DetachVirtualJoystick(uint id);
    [DllImport("SDL3", CallingConvention=C)] static extern IntPtr SDL_GetGamepadJoystick(IntPtr pad);
    [DllImport("SDL3", CallingConvention=C)] static extern byte SDL_SetJoystickVirtualButton(IntPtr stick, int button, byte down);
    [DllImport("SDL3", CallingConvention=C)] static extern byte SDL_SetJoystickVirtualAxis(IntPtr stick, int axis, short value);
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Call(object target, string method) { target.GetType().GetMethod(method, Private).Invoke(target, null); }
    static T Field<T>(object target,string name) { return (T)target.GetType().GetField(name, Private).GetValue(target); }
    static void Require(bool result,string what) { if (!result) throw new Exception(what); }
    sealed class Capture : IXboxOutput
    {
        internal XboxReport Last;
        internal bool Disposed;
        public void Send(XboxReport report) { Require(!Disposed, "send after dispose"); Last=report; }
        public void Dispose() { Disposed=true; }
    }

    [STAThread] static void Main(string[] args)
    {
        VerifyUsb();
        Require(Marshal.SizeOf(typeof(XboxReport))==12, "XUSB ABI");
        string cached=VirtualXbox.PrepareLibrary(args[0]);
        Require(File.Exists(cached) && VirtualXbox.PrepareLibrary(args[0])==cached,"embedded client");
        Require(Sdl.LoadLibraryEx(cached,IntPtr.Zero,0x1100)!=IntPtr.Zero,"load embedded client");
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var window=new MainWindow(new Settings{Brightness=5},signal,false))
        {
            var page=Field<XboxPage>(window,"xboxPage");
            Require(!Field<bool>(page,"initialized"),"lighting is independent of SDL");
            var level=Field<CleanNumberInput>(window,"amount");
            Require(level.Value==5,"existing brightness");
            var wired=WiredPad();
            var pads=Field<System.Collections.Generic.List<Pad>>(window,"pads");
            pads.Add(wired);
            var picker=Field<DevicePicker>(window,"device");
            picker.Items.Add(wired);picker.SelectedIndex=0;
            Call(window,"UpdateSelection");
            Require(Field<ActionButton>(window,"apply").Enabled,"Apply enabled for actual wired Nova II profile");
            pads.Clear();Call(window,"UpdateSelection");
            Require(!Field<ActionButton>(window,"apply").Enabled,"Disconnected wired pad cannot receive a light command");
            var controls=All(window).OfType<ActionButton>().ToList();
            RaiseClick(controls.Single(b=>b.Text=="Xbox 360"));
            Require(Field<bool>(page,"selectedPage"),"Xbox navigation");
            RaiseClick(controls.Single(b=>b.Text=="Aydınlatma"));
            Require(!Field<bool>(page,"selectedPage") && level.Value==5,"back to lighting");
        }
        Capture capture=null;
        using (var page=new XboxPage(delegate{return "";},delegate{},delegate{return capture=new Capture();},delegate{return new System.Collections.Generic.List<Pad>();}))
        {
            page.SelectPage(true);
            var desc=new VirtualDesc{Size=(uint)Marshal.SizeOf(typeof(VirtualDesc)),Type=1, Vendor=0x1234,Product=0x23,
                Axes=6, Buttons=15,ButtonsMask=0x7fff,AxesMask=0x3f,Name=Marshal.StringToHGlobalAnsi("Nova test pad")};
            try
            {
                uint id=SDL_AttachVirtualJoystick(ref desc);
                Require(id!=0,"SDL test input");
                page.SelectPage(true);
                var selector=Field<DevicePicker>(page,"devices");
                selector.SelectedItem=selector.Items.Cast<Device>().Single(d=>d.Id==id);
                IntPtr stick=SDL_GetGamepadJoystick(Field<IntPtr>(page,"pad"));
                Require(stick!=IntPtr.Zero,"open selected source");
                Call(page,"ToggleOutput");
                Require(page.Active && !selector.Enabled,"start output");
                ushort[] masks={4096,8192,16384,32768,32,1024,16,64,128,256,512,1,2,4,8};
                for(int i=0;i<masks.Length;i++)
                {
                    SDL_SetJoystickVirtualButton(stick,i,1);
                    Call(page,"Poll");
                    Require(capture.Last.Buttons==masks[i],"press "+i);
                    SDL_SetJoystickVirtualButton(stick,i,0);
                    Call(page,"Poll");
                    Require(capture.Last.Buttons==0,"release "+i);
                }
                page.SelectPage(false);
                short[] axes={32767,-32768,-15000,32767,-32768,32767};
                for(int i=0;i<6;i++) SDL_SetJoystickVirtualAxis(stick,i,axes[i]);
                Call(page,"Poll");
                XboxReport q=capture.Last;
                Require(page.Active && q.LX==32767 && q.LY==32767 && q.RX==-15000 && q.RY==-32768 && q.LT==0 && q.RT==255,"background forwarding");
                page.SelectPage(true);
                Call(page,"ToggleOutput");
                Require(capture.Disposed && selector.Enabled && !page.Active,"manual stop");
                page.SelectPage(false);
                Require(Field<IntPtr>(page,"pad")==IntPtr.Zero,"release idle HID");
                page.SelectPage(true);
                Call(page,"ToggleOutput");
                Require(page.Active,"restart");
                SDL_DetachVirtualJoystick(id);
                Call(page,"Poll");
                Require(!page.Active && capture.Disposed && !selector.Items.Cast<Device>().Any(d=>d.Id==id),"disconnect cleanup");
            }
            finally { Marshal.FreeHGlobal(desc.Name); }
        }
        Console.WriteLine("PASS: lighting/Xbox navigation, saved brightness, lazy SDL, embedded x64 client, all 15 buttons, axes, independent triggers, background forwarding, stop/restart and hot unplug.");
    }

    static Pad WiredPad()
    {
        return new Pad{Path=@"\\?\HID#VID_054C&PID_09CC&MI_03#a",Vid=0x054c,Pid=0x09cc,UsagePage=1,Usage=5,InputLength=64,OutputLength=32};
    }
    static void VerifyUsb()
    {
        var data=new byte[64];
        data[0]=1;data[1]=0;data[2]=0;data[3]=255;data[4]=255;
        data[5]=8;data[8]=42;data[9]=201;
        XboxReport state;
        Require(UsbInput.Decode(data,64,out state) && state.LX==-32768 && state.LY==32767 &&
            state.RX==32767 && state.RY==-32768 && state.LT==42 && state.RT==201 && state.Buttons==0,"USB axes");
        int[] hats={1,9,8,10,2,6,4,5,0};
        for(int i=0;i<hats.Length;i++){data[5]=(byte)i; UsbInput.Decode(data,64,out state);Require(state.Buttons==hats[i],"USB D-pad "+i);}
        int[] bytes={5,5,5,5,6,6,6,6,6,6,7};
        int[] flags={16,32,64,128,1,2,16,32,64,128,1};
        int[] masks={0x4000,0x1000,0x2000,0x8000,0x100,0x200,0x20,0x10,0x40,0x80,0x400};
        for(int i=0;i<bytes.Length;i++) {
            data[5]=8;data[6]=data[7]=0;data[bytes[i]]|=(byte)flags[i];
            UsbInput.Decode(data,64,out state);Require(state.Buttons==masks[i],"USB button "+i);
        }
        Require(!UsbInput.Decode(data,32,out state),"short USB report");data[0]=0x11;
        Require(!UsbInput.Decode(data,64,out state),"wrong report ID");
        var usb=WiredPad();
        var bt=new Pad{Path=@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#b",Vid=usb.Vid,Pid=usb.Pid,UsagePage=1,Usage=5,OutputLength=547};
        var settings=new Settings{DevicePath=bt.Path};settings.Remember(usb);
        Require(settings.Saved(bt) && settings.Saved(usb),"preserve Bluetooth identity on USB save");
        var devices=new System.Collections.Generic.List<Device>{new Device{Id=123,Path=usb.Path.ToLowerInvariant()}};
        var physical=new System.Collections.Generic.List<Pad>{bt,usb};
        XboxPage.MergeUsb(devices,physical);Require(devices.Count==1 && devices[0].Wired==usb && devices[0].Id==123,"no duplicate SDL/USB endpoints");
        devices.Clear();XboxPage.MergeUsb(devices,physical);Require(devices.Count==1 && devices[0].Wired==usb && devices[0].Id==0,"USB fallback without SDL mapping");
        Console.WriteLine("PASS: wired identity, transport-specific settings, USB decoder, SDL/HID discovery.");
    }
    static System.Collections.Generic.IEnumerable<Control> All(Control c)
    {
        foreach(Control child in c.Controls){yield return child;foreach(var item in All(child))yield return item;}
    }
    static void RaiseClick(Button b) { typeof(Button).GetMethod("OnClick",Private).Invoke(b,new object[]{EventArgs.Empty}); }
}
