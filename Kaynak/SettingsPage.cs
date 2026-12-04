using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Nova360;

namespace NovaLight
{
    public sealed partial class MainWindow
    {
        SettingsPage settingsPage;
        readonly Timer profileSave = new Timer { Interval = 700 };

        void AddSettingsPage(Panel pages)
        {
            settingsPage = new SettingsPage { Visible = false };
            settingsPage.LoadProfiles(settings.Profiles, settings.ActiveProfile, settings.Notifications);
            settingsPage.Changed += ProfilesChanged;
            settingsPage.NotificationsChanged += SaveNotifications;
            settingsPage.LanguageChanged += ChangeLanguage;
            pages.Controls.Add(settingsPage);
            profileSave.Tick += delegate { profileSave.Stop(); SaveProfilesNow(); };
            ApplyProfile();
        }

        // Live: the virtual pad uses the new values at once; the file is written shortly after the last change.
        void ProfilesChanged()
        {
            Settings updated = settings.Copy();
            updated.Profiles = settingsPage.Profiles.Select(p => p.Clone()).ToList();
            updated.ActiveProfile = settingsPage.ActiveName;
            settings = updated;
            ApplyProfile();
            profileSave.Stop(); profileSave.Start();
        }

        void ApplyProfile()
        {
            Profile active = settings.Active().Clone();
            xboxPage.Transform = active.IsNeutral ? null : (Func<XboxReport, XboxReport>)active.Apply;
        }

        void SaveProfilesNow()
        {
            try { Storage.Save(settings); Storage.Log("Kol ayarları kaydedildi · profil: " + settings.ActiveProfile + "."); }
            catch (Exception ex) { ShowError(ex); }
        }

        void SaveNotifications(bool enabled)
        {
            try
            {
                Settings updated = settings.Copy();
                updated.Notifications = enabled;
                Storage.Save(updated);
                settings = updated;
            }
            catch (Exception ex) { ShowError(ex); }
        }

        // Texts are built once with the window, so a new language takes effect after a restart.
        void ChangeLanguage(string language)
        {
            if (language == L.Current && settings.Language == language) return;
            try
            {
                Settings updated = settings.Copy();
                updated.Language = language;
                Storage.Save(updated);
                settings = updated;
                Storage.Log("Dil: " + language + ".");
            }
            catch (Exception ex) { ShowError(ex); return; }
            if (language == L.Current) return;
            bool english = language == L.English;
            var answer = MessageBox.Show(this,
                english ? "NOVA Control will restart to switch to English. The Xbox 360 output pauses for a few seconds. Restart now?"
                        : "Türkçeye geçmek için NOVA Control yeniden başlayacak. Xbox 360 çıkışı birkaç saniye durur. Şimdi yeniden başlatılsın mı?",
                "NOVA Control", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            try { System.Diagnostics.Process.Start(Application.ExecutablePath, Program.RestartArgument); }
            catch (Exception ex) { ShowError(ex); return; }
            quitting = true;
            Close();
        }
    }

    // "Kol ayarları": profiles, stick dead zones and curve, trigger start point, button remapping, notifications.
    internal sealed class SettingsPage : UserControl
    {
        List<Profile> profiles = new List<Profile>();
        Profile current;
        bool loading;
        internal event Action Changed;
        internal event Action<bool> NotificationsChanged;
        internal event Action<string> LanguageChanged;

        readonly DevicePicker profileBox = new DevicePicker(), languageBox = new DevicePicker();
        readonly ActionButton addButton = new ActionButton(), renameButton = new ActionButton(), deleteButton = new ActionButton();
        readonly ToggleSwitch notify = new ToggleSwitch();
        readonly LightSlider leftZone = new LightSlider(), rightZone = new LightSlider(), triggerZone = new LightSlider();
        readonly Label leftValue = new Label(), rightValue = new Label(), triggerValue = new Label(), curveHint = new Label();
        readonly ActionButton[] curveButtons = new ActionButton[3];
        readonly StickPreview preview = new StickPreview();
        readonly DevicePicker[] targets = new DevicePicker[15];
        static string[] CurveNames { get { return L.IsEnglish ? new[] { "Linear", "Precise", "Fast" } : new[] { "Doğrusal", "Hassas", "Hızlı" }; } }
        static string[] CurveHints { get { return L.IsEnglish ? new[] {
            "Stick movement is passed on as it is.",
            "Small movements are slower: aiming gets easier.",
            "Small movements are stronger: for quick turns." } : new[] {
            "Analog hareketi olduğu gibi iletilir.",
            "Küçük hareketler daha yavaş: nişan almak kolaylaşır.",
            "Küçük hareketler daha güçlü: hızlı dönüşler için." }; } }
        static string Off { get { return L.T("Kapalı", "Off"); } }

        internal List<Profile> Profiles { get { return profiles; } }
        internal string ActiveName { get { return current.Name; } }

        internal SettingsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            var rows = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background, Margin = Padding.Empty, ColumnCount = 1, RowCount = 6 };
            foreach (int h in new[] { 66, 74, 12, 186, 12 }) rows.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(rows);

            var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Background };
            var h1 = new Label { Text = L.T("Kol ayarları", "Controller settings"), Font = Theme.Title(21), ForeColor = Theme.Text, AutoSize = false, BackColor = Theme.Background };
            h1.SetBounds(0, 0, 600, 38);
            var h2 = new Label { Text = L.T("Analog, tetik ve tuş ayarları. Değişiklikler hemen uygulanır ve profile kaydedilir.", "Stick, trigger and button settings. Changes apply at once and are saved to the profile."), Font = Theme.UI(10), ForeColor = Theme.Muted, AutoSize = false, BackColor = Theme.Background };
            h2.SetBounds(2, 38, 700, 22);
            header.Controls.Add(h1); header.Controls.Add(h2);
            // Language: always shown in both languages so anyone can find it.
            var langTitle = new Label { Text = "DİL · LANGUAGE", Font = new Font("Segoe UI", 8, FontStyle.Bold), ForeColor = Theme.Faint, AutoSize = false, BackColor = Theme.Background, TextAlign = ContentAlignment.MiddleLeft };
            languageBox.Items.AddRange(new object[] { "Türkçe", "English" });
            languageBox.SelectedIndex = L.IsEnglish ? 1 : 0;
            languageBox.AccessibleName = "Dil / Language";
            languageBox.SelectionChangeCommitted += delegate {
                if (LanguageChanged != null) LanguageChanged(languageBox.SelectedIndex == 1 ? L.English : L.Turkish);
            };
            header.Controls.Add(langTitle); header.Controls.Add(languageBox);
            langTitle.BringToFront(); languageBox.BringToFront(); // the wide title labels must never cover the picker
            header.Resize += delegate {
                int w = header.ClientSize.Width;
                langTitle.SetBounds(w - 150, 2, 150, 16);
                languageBox.SetBounds(w - 150, 22, 150, 32);
                h1.Width = h2.Width = Math.Max(200, w - 170);
            };
            rows.Controls.Add(header, 0, 0);
            rows.Controls.Add(BuildProfileCard(), 0, 1);
            rows.Controls.Add(BuildAnalogCard(), 0, 3);
            rows.Controls.Add(BuildRemapCard(), 0, 5);
        }

        // ---- Profile card: pick / add / rename / delete, plus the notification switch ----
        Control BuildProfileCard()
        {
            var card = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            card.Controls.Add(Lbl(L.T("PROFİL", "PROFILE"), 8, true, Theme.Faint, 22, 10, 120, 16));
            profileBox.AccessibleName = L.T("Profil", "Profile");
            profileBox.SetBounds(22, 30, 200, 32);
            profileBox.SelectedIndexChanged += delegate {
                if (loading || profileBox.SelectedIndex < 0) return;
                current = profiles[profileBox.SelectedIndex];
                ShowProfile();
                Raise();
            };
            card.Controls.Add(profileBox);
            Setup(addButton, L.T("Yeni", "New"), 232, 74, delegate { AddProfile(); });
            Setup(renameButton, L.T("Adını değiştir", "Rename"), 314, 116, delegate { RenameProfile(); });
            Setup(deleteButton, L.T("Sil", "Delete"), 438, 56, delegate { DeleteProfile(); });
            card.Controls.Add(addButton); card.Controls.Add(renameButton); card.Controls.Add(deleteButton);

            var nTitle = Lbl(L.T("Bildirimler", "Notifications"), 10, true, Theme.Text, 0, 14, 130, 20);
            var nDesc = Lbl(L.T("Bağlantı ve düşük pil", "Connection, low battery"), 8.5f, false, Theme.Muted, 0, 36, 140, 18);
            notify.AccessibleName = L.T("Bildirimler", "Notifications");
            notify.BackColor = Theme.Card;
            notify.CheckedChanged += delegate { if (!loading && NotificationsChanged != null) NotificationsChanged(notify.Checked); };
            card.Controls.Add(nTitle); card.Controls.Add(nDesc); card.Controls.Add(notify);
            card.Resize += delegate {
                int w = card.ClientSize.Width;
                notify.Location = new Point(w - 70, 23);
                nTitle.Left = nDesc.Left = w - 216;
            };
            return card;
        }

        static void Setup(ActionButton b, string text, int x, int w, Action click)
        {
            b.Text = text; b.Font = Theme.UI(9, FontStyle.Bold); b.BackColor = Theme.Card;
            b.SetBounds(x, 30, w, 32);
            b.Click += delegate { click(); };
        }

        // ---- Analog card: dead zones and trigger start on the left, curve and preview on the right ----
        Control BuildAnalogCard()
        {
            var card = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            AddSlider(card, L.T("Sol analog ölü bölge", "Left stick dead zone"), leftZone, leftValue, 40, 12);
            AddSlider(card, L.T("Sağ analog ölü bölge", "Right stick dead zone"), rightZone, rightValue, 40, 68);
            AddSlider(card, L.T("Tetik başlangıcı (LT / RT)", "Trigger start (LT / RT)"), triggerZone, triggerValue, 60, 124);

            var right = new Panel { BackColor = Theme.Card, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            right.SetBounds(0, 12, 292, 166);
            card.Controls.Add(right);
            right.Controls.Add(Lbl(L.T("Tepki eğrisi", "Response curve"), 9.5f, true, Theme.Text, 0, 0, 160, 20));
            var reset = new LinkLabel { Text = L.T("Varsayılana dön", "Reset to default"), AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Font = Theme.UI(8.5f),
                LinkColor = Theme.Muted, ActiveLinkColor = Theme.Text, VisitedLinkColor = Theme.Muted, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Card };
            reset.SetBounds(160, 0, 132, 20);
            reset.LinkClicked += delegate { current.LeftDeadzone = current.RightDeadzone = current.TriggerDeadzone = current.Curve = 0; ShowProfile(); Raise(); };
            right.Controls.Add(reset);
            for (int i = 0; i < 3; i++)
            {
                int curve = i;
                var b = new ActionButton { Text = CurveNames[i], Font = Theme.UI(9, FontStyle.Bold), BackColor = Theme.Card };
                b.SetBounds(i * 98, 24, 92, 30);
                b.Click += delegate { current.Curve = curve; ShowProfile(); Raise(); };
                curveButtons[i] = b;
                right.Controls.Add(b);
            }
            curveHint.Font = Theme.UI(8.5f); curveHint.ForeColor = Theme.Muted; curveHint.BackColor = Theme.Card; curveHint.AutoEllipsis = true;
            curveHint.SetBounds(0, 58, 292, 18);
            right.Controls.Add(curveHint);
            preview.SetBounds(0, 82, 292, 84);
            preview.AccessibleName = L.T("Analog önizlemesi", "Stick preview");
            right.Controls.Add(preview);
            card.Resize += delegate { right.Left = card.ClientSize.Width - 22 - right.Width; };
            return card;
        }

        void AddSlider(Control card, string title, LightSlider slider, Label value, int max, int y)
        {
            card.Controls.Add(Lbl(title, 9.5f, true, Theme.Text, 22, y, 260, 20));
            value.Font = Theme.UI(9.5f, FontStyle.Bold); value.ForeColor = Theme.Muted; value.BackColor = Theme.Card; value.TextAlign = ContentAlignment.MiddleRight;
            value.SetBounds(306, y, 60, 20);
            card.Controls.Add(value);
            slider.Maximum = max; slider.BackColor = Theme.Card; slider.AccessibleName = title;
            slider.SetBounds(10, y + 22, 368, 28);
            slider.ValueChanged += delegate {
                value.Text = slider.Value == 0 ? L.T("Kapalı", "Off") : L.Pct(slider.Value);
                if (loading) return;
                current.LeftDeadzone = leftZone.Value; current.RightDeadzone = rightZone.Value; current.TriggerDeadzone = triggerZone.Value;
                preview.Profile = current;
                Raise();
            };
            card.Controls.Add(slider);
        }

        // ---- Remap card: for each physical button, what the game receives ----
        Control BuildRemapCard()
        {
            var card = new RoundedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(22, 12, 22, 12) };
            var top = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Card };
            top.Controls.Add(Lbl(L.T("Tuş atama", "Button remap"), 10.5f, true, Theme.Text, 0, 0, 300, 22));
            top.Controls.Add(Lbl(L.T("Soldaki tuşa basınca oyuna sağda seçilen tuş gider.", "Pressing a button on the left sends the button chosen on the right."), 8.5f, false, Theme.Muted, 0, 22, 420, 18));
            var reset = new ActionButton { Text = L.T("Tuşları sıfırla", "Reset buttons"), Font = Theme.UI(9, FontStyle.Bold), BackColor = Theme.Card, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            reset.Size = new Size(120, 30);
            reset.Click += delegate { current.Remap = Profile.Identity(); ShowProfile(); Raise(); };
            top.Controls.Add(reset);
            top.Resize += delegate { reset.Location = new Point(top.ClientSize.Width - reset.Width, 4); };

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = Padding.Empty, ColumnCount = 3, RowCount = 5, Padding = new Padding(0, 6, 0, 0) };
            for (int c = 0; c < 3; c++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int r = 0; r < 5; r++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            string[] choices = Profile.Bits.Select(b => Profile.BitNames[b]).Concat(new[] { Off }).ToArray();
            for (int i = 0; i < Profile.Bits.Length; i++)
            {
                int index = i;
                var cell = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, i % 3 == 2 ? 0 : 14, 0), BackColor = Theme.Card };
                var chip = new ButtonChip { Text = Profile.BitNames[Profile.Bits[i]] };
                chip.SetBounds(0, 3, 58, 30);
                cell.Controls.Add(chip);
                cell.Controls.Add(Lbl("→", 11, false, Theme.Faint, 62, 3, 22, 30));
                var box = new DevicePicker { ItemHeight = 22, Font = Theme.UI(9.5f), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
                box.Items.AddRange(choices);
                box.AccessibleName = L.F("{0} tuşunun yeni görevi", "New action for {0}", Profile.BitNames[Profile.Bits[i]]);
                box.SetBounds(86, 4, 120, 28);
                box.SelectedIndexChanged += delegate {
                    if (loading || box.SelectedIndex < 0) return;
                    current.Remap[Profile.Bits[index]] = box.SelectedIndex >= Profile.Bits.Length ? -1 : Profile.Bits[box.SelectedIndex];
                    chip.Changed = !IsIdentity(index);
                    chip.Invalidate();
                    Raise();
                };
                targets[i] = box;
                cell.Controls.Add(box);
                cell.Resize += delegate { box.Width = Math.Max(80, cell.ClientSize.Width - 86); };
                grid.Controls.Add(cell, i % 3, i / 3);
            }
            card.Controls.Add(grid);
            card.Controls.Add(top);
            return card;
        }

        bool IsIdentity(int index) { int bit = Profile.Bits[index]; return current.Remap[bit] == bit; }

        static Label Lbl(string text, float size, bool bold, Color color, int x, int y, int w, int h)
        {
            var l = new Label { Text = text, AutoSize = false, ForeColor = color, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), AutoEllipsis = true };
            l.SetBounds(x, y, w, h);
            return l;
        }

        // ---- State ----
        internal void LoadProfiles(List<Profile> list, string activeName, bool notifications)
        {
            profiles = (list ?? new List<Profile>()).Where(p => p != null).Select(p => p.Clone()).ToList();
            if (profiles.Count == 0) profiles.Add(new Profile());
            current = profiles.Find(p => String.Equals(p.Name, activeName, StringComparison.OrdinalIgnoreCase)) ?? profiles[0];
            loading = true;
            try { notify.Checked = notifications; }
            finally { loading = false; }
            ShowProfile();
        }

        void ShowProfile()
        {
            loading = true;
            try
            {
                profileBox.Items.Clear();
                profileBox.Items.AddRange(profiles.Select(p => (object)p.Name).ToArray());
                profileBox.SelectedIndex = profiles.IndexOf(current);
                deleteButton.Enabled = profiles.Count > 1;
                leftZone.Value = current.LeftDeadzone; rightZone.Value = current.RightDeadzone; triggerZone.Value = current.TriggerDeadzone;
                foreach (var pair in new[] { Tuple.Create(leftZone, leftValue), Tuple.Create(rightZone, rightValue), Tuple.Create(triggerZone, triggerValue) })
                    pair.Item2.Text = pair.Item1.Value == 0 ? L.T("Kapalı", "Off") : L.Pct(pair.Item1.Value);
                for (int i = 0; i < 3; i++) { curveButtons[i].Selected = current.Curve == i; curveButtons[i].Invalidate(); }
                curveHint.Text = CurveHints[current.Curve];
                for (int i = 0; i < Profile.Bits.Length; i++)
                {
                    int target = current.Remap[Profile.Bits[i]];
                    targets[i].SelectedIndex = target < 0 ? Profile.Bits.Length : Array.IndexOf(Profile.Bits, target);
                    var chip = targets[i].Parent.Controls.OfType<ButtonChip>().First();
                    chip.Changed = !IsIdentity(i); chip.Invalidate();
                }
                preview.Profile = current;
            }
            finally { loading = false; }
        }

        void Raise() { if (Changed != null) Changed(); }

        // Called by the input loop with the pad's raw state (before the profile).
        internal void ShowInput(XboxReport raw) { if (Visible) preview.Show(raw); }
        internal void ClearInput() { preview.Clear(); }

        void AddProfile()
        {
            string name = NameDialog.Ask(FindForm(), L.T("Yeni profil", "New profile"), L.T("Yeni profil şu anki ayarlardan kopyalanır.", "The new profile is copied from the current settings."), UniqueName(L.T("Profil ", "Profile ") + (profiles.Count + 1)));
            if (name == null) return;
            var copy = current.Clone();
            copy.Name = UniqueName(name);
            profiles.Add(copy);
            current = copy;
            ShowProfile();
            Raise();
        }

        void RenameProfile()
        {
            string name = NameDialog.Ask(FindForm(), L.T("Profilin adını değiştir", "Rename profile"), L.T("Yeni adı yaz.", "Type the new name."), current.Name);
            if (name == null || name == current.Name) return;
            current.Name = UniqueName(name);
            ShowProfile();
            Raise();
        }

        void DeleteProfile()
        {
            if (profiles.Count < 2) return;
            if (MessageBox.Show(FindForm(), L.F("“{0}” profili silinsin mi? Bu geri alınamaz.", "Delete the profile “{0}”? This cannot be undone.", current.Name), "NOVA Control",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            int index = profiles.IndexOf(current);
            profiles.Remove(current);
            current = profiles[Math.Min(index, profiles.Count - 1)];
            ShowProfile();
            Raise();
        }

        string UniqueName(string wanted)
        {
            string name = wanted.Trim();
            if (name.Length == 0) name = L.T("Profil", "Profile");
            if (name.Length > 32) name = name.Substring(0, 32);
            string candidate = name;
            for (int n = 2; profiles.Any(p => p != current && String.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)); n++)
                candidate = name + " " + n;
            return candidate;
        }
    }

    // Small rounded label for a physical button name; highlighted when that button is remapped.
    internal sealed class ButtonChip : Control
    {
        internal bool Changed;
        internal ButtonChip() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Theme.Card; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var p = Theme.Round(rect, 8))
            {
                using (var b = new SolidBrush(Changed ? Theme.Mix(Theme.Inset, Theme.Accent, .35f) : Theme.Inset)) g.FillPath(b, p);
                using (var pen = new Pen(Changed ? Theme.Accent : Theme.Border)) g.DrawPath(pen, p);
            }
            using (var font = Theme.UI(9, FontStyle.Bold))
                TextRenderer.DrawText(g, Text, font, ClientRectangle, Changed ? Color.White : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // Both sticks with their dead zone ring (grey dot = raw position, blue dot = what the game gets) and both triggers.
    internal sealed class StickPreview : Control
    {
        XboxReport raw;
        bool hasData;
        Profile profile = new Profile();
        internal Profile Profile { set { profile = value ?? new Profile(); Invalidate(); } }
        internal StickPreview() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Theme.Card; }
        internal void Show(XboxReport report) { raw = report; hasData = true; Invalidate(); }
        internal void Clear() { if (!hasData) return; raw = new XboxReport(); hasData = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
            XboxReport output = profile.Apply(raw);
            float r = Math.Min(34, (Height - 4) / 2f), cy = Height / 2f;
            Stick(g, r + 1, cy, r, raw.LX, raw.LY, output.LX, output.LY, profile.LeftDeadzone, "L");
            Stick(g, 3 * r + 14, cy, r, raw.RX, raw.RY, output.RX, output.RY, profile.RightDeadzone, "R");
            float tx = 4 * r + 34, tw = Math.Max(40, Width - tx - 2);
            Trigger(g, tx, cy - 26, tw, "LT", raw.LT, output.LT);
            Trigger(g, tx, cy + 6, tw, "RT", raw.RT, output.RT);
        }

        void Stick(Graphics g, float cx, float cy, float r, short x, short y, short ox, short oy, int deadzone, string label)
        {
            using (var b = new SolidBrush(Theme.Inset)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
            using (var pen = new Pen(Theme.Border)) g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            float reach = r - 6;
            if (deadzone > 0)
            {
                float dz = reach * deadzone / 100f;
                using (var b = new SolidBrush(Color.FromArgb(36, Theme.Amber))) g.FillEllipse(b, cx - dz, cy - dz, 2 * dz, 2 * dz);
                using (var pen = new Pen(Color.FromArgb(150, Theme.Amber)) { DashStyle = DashStyle.Dash }) g.DrawEllipse(pen, cx - dz, cy - dz, 2 * dz, 2 * dz);
            }
            using (var font = Theme.UI(7.5f, FontStyle.Bold))
                TextRenderer.DrawText(g, label, font, new Point((int)(cx - r), (int)(cy - r)), Theme.Faint);
            if (!hasData) return;
            float rx = cx + x / 32768f * reach, ry = cy - y / 32768f * reach;
            float px = cx + ox / 32768f * reach, py = cy - oy / 32768f * reach;
            using (var pen = new Pen(Theme.Muted, 1.5f)) g.DrawEllipse(pen, rx - 5, ry - 5, 10, 10);
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, px - 4, py - 4, 8, 8);
        }

        void Trigger(Graphics g, float x, float y, float w, string label, byte value, byte output)
        {
            using (var font = Theme.UI(7.5f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, label, font, new Point((int)x, (int)y), Theme.Muted);
                if (hasData) TextRenderer.DrawText(g, L.Pct((output * 100 + 127) / 255), font, new Rectangle((int)(x + w - 40), (int)y, 40, 14), Theme.Text, TextFormatFlags.Right);
            }
            var track = new RectangleF(x, y + 15, w, 6);
            using (var p = Theme.Round(track, 3)) using (var b = new SolidBrush(Theme.Inset)) g.FillPath(b, p);
            if (profile.TriggerDeadzone > 0)
                using (var b = new SolidBrush(Color.FromArgb(70, Theme.Amber))) g.FillRectangle(b, x, y + 15, w * profile.TriggerDeadzone / 100f, 6);
            if (hasData && value > 0)
                using (var pen = new Pen(Theme.Muted, 1.5f)) g.DrawLine(pen, x + w * value / 255f, y + 12, x + w * value / 255f, y + 24);
            if (hasData && output > 0)
            {
                var fill = new RectangleF(x, y + 15, Math.Max(6, w * output / 255f), 6);
                using (var p = Theme.Round(fill, 3)) using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
            }
        }
    }

    // Themed single-line text prompt (profile names).
    internal sealed class NameDialog : Form
    {
        readonly TextBox box = new TextBox();
        NameDialog(string title, string hint, string initial)
        {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; BackColor = Theme.Card; ForeColor = Theme.Text; Font = Theme.UI(10);
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 150);
            var label = new Label { Text = hint, AutoSize = false, ForeColor = Theme.Muted, BackColor = Theme.Card, Font = Theme.UI(9) };
            label.SetBounds(20, 16, 340, 20);
            var frame = new Panel { BackColor = Theme.Inset };
            frame.SetBounds(20, 42, 340, 34);
            box.BorderStyle = BorderStyle.None; box.BackColor = Theme.Inset; box.ForeColor = Theme.Text; box.Font = Theme.UI(11);
            box.MaxLength = 32; box.Text = initial; box.SetBounds(10, 7, 320, 24);
            frame.Controls.Add(box);
            var ok = new ActionButton { Text = L.T("Tamam", "OK"), Primary = true, DialogResult = DialogResult.OK, BackColor = Theme.Card };
            ok.SetBounds(160, 96, 96, 36);
            var cancel = new ActionButton { Text = L.T("Vazgeç", "Cancel"), DialogResult = DialogResult.Cancel, BackColor = Theme.Card };
            cancel.SetBounds(264, 96, 96, 36);
            Controls.Add(label); Controls.Add(frame); Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            Shown += delegate { box.SelectAll(); box.Focus(); };
        }

        internal static string Ask(IWin32Window owner, string title, string hint, string initial)
        {
            using (var dialog = new NameDialog(title, hint, initial))
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return null;
                string name = dialog.box.Text.Trim();
                return name.Length == 0 ? null : name;
            }
        }
    }
}
