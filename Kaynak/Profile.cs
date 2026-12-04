using System;
using System.Collections.Generic;
using Nova360;

namespace NovaLight
{
    // One set of pad tuning: stick dead zones, response curve, trigger start point and button remapping.
    // Applied to every report before it reaches the virtual Xbox 360 pad.
    public sealed class Profile
    {
        public string Name = L.T("Varsayılan", "Default");
        public int LeftDeadzone, RightDeadzone; // % of stick travel ignored around the centre
        public int TriggerDeadzone;             // % of LT/RT travel ignored at the start
        public int Curve;                       // 0 doğrusal, 1 hassas (fine control), 2 hızlı (quick response)
        public int[] Remap = Identity();         // source button bit → target bit, -1 = disabled

        // Xbox 360 button bits in XboxReport.Buttons (bit 11 is unused).
        public static readonly int[] Bits = { 12, 13, 14, 15, 8, 9, 5, 4, 10, 6, 7, 0, 1, 2, 3 };
        public static readonly string[] BitNames = BuildNames();
        static string[] BuildNames()
        {
            var names = new string[16];
            string[] labels = { "A", "B", "X", "Y", "LB", "RB", "Back", "Start", "Guide", "LS", "RS", "↑", "↓", "←", "→" };
            for (int i = 0; i < Bits.Length; i++) names[Bits[i]] = labels[i];
            return names;
        }

        public static int[] Identity()
        {
            var map = new int[16];
            for (int i = 0; i < 16; i++) map[i] = i;
            map[11] = -1;
            return map;
        }

        public Profile Clone()
        {
            var copy = (Profile)MemberwiseClone();
            copy.Remap = (int[])Valid().Remap.Clone();
            return copy;
        }

        // Settings files from older versions (or hand edits) may lack or break the remap table.
        public Profile Valid()
        {
            if (Remap == null || Remap.Length != 16) Remap = Identity();
            for (int i = 0; i < 16; i++) if (Remap[i] < -1 || Remap[i] > 15 || Remap[i] == 11) Remap[i] = i == 11 ? -1 : i;
            LeftDeadzone = Clamp(LeftDeadzone, 0, 40); RightDeadzone = Clamp(RightDeadzone, 0, 40);
            TriggerDeadzone = Clamp(TriggerDeadzone, 0, 60); Curve = Clamp(Curve, 0, 2);
            if (String.IsNullOrWhiteSpace(Name)) Name = L.T("Profil", "Profile");
            return this;
        }

        public bool IsNeutral
        {
            get
            {
                if (LeftDeadzone != 0 || RightDeadzone != 0 || TriggerDeadzone != 0 || Curve != 0) return false;
                int[] id = Identity();
                for (int i = 0; i < 16; i++) if (Remap[i] != id[i]) return false;
                return true;
            }
        }

        internal XboxReport Apply(XboxReport input)
        {
            var output = input;
            Stick(input.LX, input.LY, LeftDeadzone, out output.LX, out output.LY);
            Stick(input.RX, input.RY, RightDeadzone, out output.RX, out output.RY);
            output.LT = Trigger(input.LT);
            output.RT = Trigger(input.RT);
            ushort buttons = 0;
            for (int i = 0; i < 16; i++)
                if ((input.Buttons & (1 << i)) != 0 && Remap[i] >= 0) buttons |= (ushort)(1 << Remap[i]);
            output.Buttons = buttons;
            return output;
        }

        // Radial dead zone (keeps diagonals round), rescaled so full tilt still reaches 100 %.
        void Stick(short x, short y, int deadzone, out short ox, out short oy)
        {
            if (deadzone == 0 && Curve == 0) { ox = x; oy = y; return; } // untouched by default
            double fx = x / 32767.0, fy = y / 32767.0;
            double m = Math.Min(1.0, Math.Sqrt(fx * fx + fy * fy)); // square-gate corners count as full tilt
            double dz = deadzone / 100.0;
            if (m <= dz || m == 0) { ox = 0; oy = 0; return; }
            double scaled = (m - dz) / (1.0 - dz);
            if (Curve == 1) scaled = Math.Pow(scaled, 1.7);
            else if (Curve == 2) scaled = Math.Pow(scaled, 0.65);
            double k = scaled / m;
            ox = ToShort(fx * k); oy = ToShort(fy * k);
        }

        byte Trigger(byte value)
        {
            double t = value / 255.0, dz = TriggerDeadzone / 100.0;
            if (t <= dz) return 0;
            return (byte)Math.Round(Math.Min(1.0, (t - dz) / (1.0 - dz)) * 255);
        }

        static short ToShort(double v) { return (short)Math.Round(Math.Max(-1.0, Math.Min(1.0, v)) * 32767); }
        static int Clamp(int v, int min, int max) { return Math.Max(min, Math.Min(max, v)); }
    }
}
