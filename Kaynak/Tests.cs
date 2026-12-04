using System;
using System.Text;

namespace NovaLight {
    static class Tests {
        static int checks;
        static void Check(bool value,string label) { checks++;if(!value)throw new Exception(label); }
        static Pad Known() {return new Pad{Path="\\\\?\\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#selected",Vid=0x054c,Pid=0x09cc,UsagePage=1,Usage=5,OutputLength=547};}
        static void Main() {
            Check(LightReport.Crc32(Encoding.ASCII.GetBytes("123456789"))==0xcbf43926,"Independent standard CRC32 vector");
            for(int pct=0;pct<=100;pct++) {
                byte[] p=LightReport.Build(pct,false);
                Check(p.Length==78 && p[0]==0x11 && p[1]==0x80 && p[3]==2,"Report shape and LED-only flag");
                Check(p[10]==(byte)Math.Round(255.0*pct/100.0,MidpointRounding.ToEven),"Blue brightness mapping");
                for(int i=0;i<74;i++) if(i!=0 && i!=1 && i!=3 && i!=10) Check(p[i]==0,"No other output values");
            }
            // Independent fixtures generated with Python's zlib; not this implementation.
            Check(BitConverter.ToString(LightReport.Build(5,false),74)=="3D-AC-69-02","5% CRC fixture");
            bool rejected=false;try{LightReport.Build(-1,false);}catch(ArgumentOutOfRangeException){rejected=true;}Check(rejected,"Reject negative brightness");
            rejected=false;try{LightReport.Build(101,false);}catch(ArgumentOutOfRangeException){rejected=true;}Check(rejected,"Reject excessive brightness");
            Pad pad=Known();Check(LightReport.IsSelected(pad,pad.Path.ToUpperInvariant()),"Windows path case handling");
            Check(!LightReport.IsSelected(pad,""),"No blank identity fallback");
            Check(!LightReport.IsSelected(pad,pad.Path+"other"),"No same-model fallback");
            pad.Path=@"\\?\HID#VID_054C&PID_09CC&MI_03#selected";
            pad.InputLength=64;pad.OutputLength=32;
            Check(pad.Usb && pad.UsbInput && !pad.Bluetooth && !pad.UsbLedReport && pad.Supported,"Nova II wired profile when report initialization fails");
            Check(LightReport.IsSelected(pad,pad.Path),"Wired light can be selected");
            for(int pct=0;pct<=100;pct++){
                var packet=LightReport.ForDevice(pad,pct,false);
                Check(packet.Length==32 && packet[0]==5 && packet[1]==7 && packet[8]==(byte)Math.Round(255.0*pct/100),"Nova II wired brightness");
                for(int i=0;i<packet.Length;i++) if(i!=0 && i!=1 && i!=8)Check(packet[i]==0,"Wired motors and blink stay zero");
            }
            pad.InputLength=63;Check(!pad.Supported,"Wrong wired input length");pad.InputLength=64;
            pad.OutputLength=33;Check(!pad.Supported,"Wrong wired output length");pad.OutputLength=32;
            pad.Usage=6;Check(!pad.Supported,"Non-gamepad USB usage");pad.Usage=5;
            pad.Pid=0x05c4;Check(!pad.Supported,"Other USB product");pad.Pid=0x09cc;
            pad.Path=pad.Path.Replace("MI_03","MI_02");Check(!pad.Supported,"Other USB interface needs declared LED report");
            pad.UsbLedReport=true;Check(pad.Supported && LightReport.IsSelected(pad,pad.Path),"Wired output descriptor validated");
            Check(LightReport.ForDevice(pad,100,false)[1]==2,"Explicit report uses LED-only flag on other interface");
            Check(BitConverter.ToString(LightReport.ForDevice(Known(),5,false),74)=="3D-AC-69-02","Bluetooth uses original packet");
            Check(!Pad.IsUsbPath(@"\\?\hid#vid_054c&pid_09cc0#other"),"Reject prefix-only PID match");
            for(int pct=0;pct<=100;pct++){
                var usb=LightReport.BuildUsb(pct);
                Check(usb.Length==32 && usb[0]==5 && usb[1]==2 && usb[8]==(byte)Math.Round(pct*255.0/100),"USB LED packet");
                for(int i=0;i<usb.Length;i++) if(i!=0 && i!=1 && i!=8)Check(usb[i]==0,"USB unselected effect bytes");
            }
            pad=Known();pad.Usage=6;Check(!pad.Supported,"Keyboard usage rejected");
            pad=Known();pad.Pid=0x05c4;Check(!pad.Supported,"Unverified product rejected");
            pad=Known();pad.OutputLength=64;Check(!pad.Supported,"Incompatible report size rejected");
            DateTime now=new DateTime(2026,10,23,12,0,0,DateTimeKind.Utc);
            var state=new WatchState();state.Observe(true,now);
            Check(!state.Ready(true,now),"Appearance debounce");
            Check(!state.Ready(false,now.AddSeconds(2)),"Disabled watcher sends nothing");
            Check(state.Ready(true,now.AddSeconds(2)),"First appearance writes");
            state.Success(state.Revision);Check(!state.Ready(true,now.AddHours(1)),"Stable connection never repeatedly writes");
            state.Arrival(now.AddHours(1));Check(state.Ready(true,now.AddHours(1).AddSeconds(2)),"Fast reconnect event rearms even between polls");
            long old=state.Revision;state.Observe(false,now);state.Observe(true,now);state.Success(old);Check(!state.Applied,"Stale write does not swallow reconnect");
            for(int i=0;i<3;i++)state.Failure(state.Revision,now.AddSeconds(i*6));
            Check(!state.Ready(true,now.AddDays(1)),"Retry bound");
            state.Arrival(now);Check(state.Ready(true,now.AddSeconds(2)),"Reconnect resets retry bound");
            // The elevated task may only point at an exe that normal programs cannot replace.
            string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), pf86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            Check(Gizleme.ProtectedLocation(pf+@"\NOVA Control\NovaControl.exe"),"Program Files install is protected");
            Check(Gizleme.ProtectedLocation(pf86+@"\NOVA Control\NovaControl.exe"),"Program Files (x86) install is protected");
            Check(!Gizleme.ProtectedLocation(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)+@"\NovaControl.exe"),"Desktop copy is not protected");
            Check(!Gizleme.ProtectedLocation(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+@"\NovaControl.exe"),"Local app data is not protected");
            Check(!Gizleme.ProtectedLocation(pf+@"Evil\NovaControl.exe"),"Sibling folder with Program Files prefix is not protected");
            Check(!Gizleme.ProtectedLocation(pf+@"\..\Users\NovaControl.exe"),"Path traversal out of Program Files is not protected");
            Console.WriteLine("PASS: "+checks+" assertions. No HID writes or input reads in tests.");
        }
    }
}
