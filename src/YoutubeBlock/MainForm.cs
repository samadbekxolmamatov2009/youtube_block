using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace YoutubeBlock
{
    /// <summary>
    /// Asosiy oyna. Oddiy foydalanuvchi huquqida ishlaydi va xizmat bilan Ipc orqali gaplashadi.
    /// </summary>
    public sealed class MainForm : Form
    {
        private static readonly Color Red = Color.FromArgb(0xE5, 0x2D, 0x27);
        private static readonly Color Dark = Color.FromArgb(0x1C, 0x1C, 0x1E);
        private static readonly Color Muted = Color.FromArgb(0x6E, 0x6E, 0x73);
        private static readonly Color Orange = Color.FromArgb(0xFF, 0x95, 0x00);

        private readonly Label statusLabel = new Label();
        private readonly Label detailLabel = new Label();
        private readonly Label graceLabel = new Label();
        private readonly Label checkLabel = new Label();
        private readonly Button installButton;
        private readonly Button updateButton;
        private readonly Button graceButton;
        private readonly Button disableButton;
        private readonly Button enableButton;
        private readonly Button changeButton;
        private readonly LinkLabel uninstallLink = new LinkLabel();
        private readonly Timer timer = new Timer { Interval = 2000 };

        public MainForm()
        {
            Text = Config.AppName;
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.FromArgb(0xF2, 0xF2, 0xF7);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(420, 470);
            try { Icon = Icon.ExtractAssociatedIcon(Paths.CurrentExe); } catch { }

            var layout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(24, 20, 24, 20),
                AutoScroll = true,
            };
            Controls.Add(layout);

            var title = new Label
            {
                Text = "YouTube Block",
                Font = new Font("Segoe UI Semibold", 20f),
                ForeColor = Dark,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
            };
            layout.Controls.Add(title);

            Setup(statusLabel, 14f, Dark, true);
            Setup(detailLabel, 10f, Muted, false);
            Setup(graceLabel, 10f, Orange, false);
            layout.Controls.Add(statusLabel);
            layout.Controls.Add(detailLabel);
            layout.Controls.Add(graceLabel);
            Setup(checkLabel, 9f, Muted, false);
            layout.Controls.Add(checkLabel);

            installButton = MakeButton("O'rnatish va bloklash", true, (s, e) => RunElevated("--install"));
            updateButton = MakeButton("Yangilash (yangi versiyani o'rnatish)", true, (s, e) => RunElevated("--install"));
            graceButton = MakeButton("+5 daqiqa", false, (s, e) => DoGrace());
            disableButton = MakeButton("Bloklashni o'chirish (parol)", false, (s, e) => DoDisable());
            enableButton = MakeButton("Bloklashni yoqish", true, (s, e) => DoSimple("ENABLE", "YouTube bloklandi"));
            changeButton = MakeButton("Parolni o'zgartirish", false, (s, e) => DoChangePassword());
            foreach (var b in new[] { installButton, updateButton, graceButton, disableButton, enableButton, changeButton })
                layout.Controls.Add(b);

            uninstallLink.Text = "Dasturni o'chirib tashlash";
            uninstallLink.AutoSize = true;
            uninstallLink.Margin = new Padding(0, 14, 0, 0);
            uninstallLink.LinkClicked += (s, e) => RunElevated("--uninstall");
            layout.Controls.Add(uninstallLink);

            timer.Tick += (s, e) => UpdateStatus();
            timer.Start();
            Shown += (s, e) => UpdateStatus();
        }

        private static void Setup(Label label, float size, Color color, bool bold)
        {
            label.AutoSize = true;
            label.MaximumSize = new Size(370, 0);
            label.Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
            label.ForeColor = color;
            label.Margin = new Padding(0, 4, 0, 4);
        }

        private Button MakeButton(string text, bool filled, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                Width = 370,
                Height = 44,
                FlatStyle = FlatStyle.Flat,
                BackColor = filled ? Red : Color.White,
                ForeColor = filled ? Color.White : Red,
                Font = new Font("Segoe UI Semibold", 11f),
                Margin = new Padding(0, 12, 0, 0),
                Cursor = Cursors.Hand,
            };
            b.FlatAppearance.BorderColor = Red;
            b.FlatAppearance.BorderSize = filled ? 0 : 2;
            b.Click += onClick;
            return b;
        }

        // ---------------------------------------------------------------- Holatni yangilash

        private void UpdateStatus()
        {
            Status status = Status.Parse(Ipc.Send("STATUS", 800));
            bool installed = status != null || SafeIsInstalled();

            installButton.Visible = !installed;
            updateButton.Visible = installed && IsNewerCopy();
            graceButton.Visible = status != null && status.Blocking;
            disableButton.Visible = status != null && status.Blocking;
            enableButton.Visible = status != null && !status.Blocking;
            changeButton.Visible = status != null;
            uninstallLink.Visible = status != null && !status.Blocking;
            graceLabel.Visible = false;
            checkLabel.Visible = false;

            if (!installed)
            {
                statusLabel.Text = "Dastur hali o'rnatilmagan";
                statusLabel.ForeColor = Dark;
                detailLabel.Text = "\"O'rnatish va bloklash\" tugmasini bosing. Windows administrator ruxsatini so'raydi. "
                                   + "O'rnatilgach YouTube darhol bloklanadi.";
                return;
            }
            if (status == null)
            {
                statusLabel.Text = "Xizmat javob bermayapti";
                statusLabel.ForeColor = Dark;
                detailLabel.Text = "Bir oz kuting. Muammo davom etsa, kompyuterni qayta ishga tushiring.";
                return;
            }

            if (status.Blocking)
            {
                statusLabel.Text = "YouTube bloklangan";
                statusLabel.ForeColor = Red;
                detailLabel.Text = "YouTube barcha brauzerlarda ochilmaydi. O'chirish uchun parol kerak.";
            }
            else
            {
                statusLabel.Text = "Bloklash o'chirilgan";
                statusLabel.ForeColor = Dark;
                detailLabel.Text = "YouTube ochiq. Qayta bloklash uchun \"Bloklashni yoqish\" ni bosing.";
            }

            graceButton.Text = "+" + Config.GraceMinutes + " daqiqa  (qoldi: " + status.GraceLeft + "/" + Config.GracePerDay + ")";
            bool inGrace = status.GraceSeconds > 0;
            graceButton.Enabled = status.GraceLeft > 0 && !inGrace;
            if (status.Blocking && inGrace)
            {
                graceLabel.Visible = true;
                graceLabel.Text = "YouTube vaqtinchalik ochiq: yana " + FormatTime(status.GraceSeconds);
            }
            else if (status.Blocking && status.GraceLeft == 0)
            {
                graceLabel.Visible = true;
                graceLabel.Text = "Bugungi +" + Config.GraceMinutes + " daqiqalar tugadi. Ertaga yana " + Config.GracePerDay + " ta bo'ladi.";
            }
            graceLabel.ForeColor = inGrace ? Orange : Muted;

            // Tekshiruv: bloklash haqiqatan joyidami (YouTube ochilib qolsa sababini topish uchun)
            if (status.Blocking && !inGrace && status.HostsOk.HasValue)
            {
                checkLabel.Visible = true;
                checkLabel.Text = "Tekshiruv:  hosts fayli — " + (status.HostsOk == true ? "bor" : "YO'Q")
                                  + ",  Chrome qoidasi — " + (status.ChromeOk == true ? "bor" : "YO'Q");
                checkLabel.ForeColor = status.HostsOk == true && status.ChromeOk == true ? Muted : Red;
            }
        }

        private static string FormatTime(int seconds) => (seconds / 60) + ":" + (seconds % 60).ToString("00");

        /// <summary>Hozir ochilgan .exe o'rnatilganidan farq qiladimi (yangi versiya yuklab olingan).</summary>
        private static bool IsNewerCopy()
        {
            try
            {
                string current = Path.GetFullPath(Paths.CurrentExe);
                if (string.Equals(current, Path.GetFullPath(Paths.InstalledExe), StringComparison.OrdinalIgnoreCase)) return false;
                if (!File.Exists(Paths.InstalledExe)) return true;
                return !File.ReadAllBytes(current).SequenceEqual(File.ReadAllBytes(Paths.InstalledExe));
            }
            catch
            {
                return false;
            }
        }

        private static bool SafeIsInstalled()
        {
            try { return Installer.IsServiceInstalled(); } catch { return false; }
        }

        // ---------------------------------------------------------------- Amallar

        private void DoGrace()
        {
            string reply = Ipc.Send("GRACE");
            if (reply == "OK")
                Info("YouTube " + Config.GraceMinutes + " daqiqaga ochildi.\n\n5-10 soniya kutib, brauzerda sahifani yangilang (F5).");
            else
                ShowReply(reply);
            UpdateStatus();
        }

        private void DoDisable()
        {
            string password = PasswordDialog.Ask(this, "Bloklashni o'chirish", "Parolni kiriting:");
            if (password == null) return;
            string reply = Ipc.Send("DISABLE|" + Ipc.Encode(password));
            if (reply == "OK") Info("Bloklash o'chirildi. YouTube ochiq.");
            else ShowReply(reply);
            UpdateStatus();
        }

        private void DoSimple(string command, string success)
        {
            string reply = Ipc.Send(command);
            if (reply == "OK") Info(success);
            else ShowReply(reply);
            UpdateStatus();
        }

        private void DoChangePassword()
        {
            string old = PasswordDialog.Ask(this, "Parolni o'zgartirish", "Joriy parol:");
            if (old == null) return;
            string fresh = PasswordDialog.Ask(this, "Parolni o'zgartirish", "Yangi parol (kamida " + Commands.MinPasswordLength + " ta belgi):", true);
            if (fresh == null) return;
            string reply = Ipc.Send("CHANGEPW|" + Ipc.Encode(old) + "|" + Ipc.Encode(fresh));
            if (reply == "OK") Info("Parol o'zgartirildi.");
            else ShowReply(reply);
        }

        private void RunElevated(string argument)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(Paths.CurrentExe, argument)
                       {
                           Verb = "runas",
                           UseShellExecute = true,
                       }))
                {
                    p?.WaitForExit();
                }
            }
            catch (Win32Exception)
            {
                // Foydalanuvchi UAC oynasida "Yo'q" ni bosdi
            }
            UpdateStatus();
            if (argument == "--uninstall" && !SafeIsInstalled()) Close();
        }

        private void ShowReply(string reply)
        {
            if (reply == null)
            {
                Warn("Xizmat javob bermadi. Bir oz kutib qayta urinib ko'ring.");
                return;
            }
            int bar = reply.IndexOf('|');
            Warn(bar >= 0 ? reply.Substring(bar + 1) : reply);
        }

        private void Info(string text) =>
            MessageBox.Show(this, text, Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);

        private void Warn(string text) =>
            MessageBox.Show(this, text, Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    /// <summary>Parol so'raydigan kichik oyna.</summary>
    internal sealed class PasswordDialog : Form
    {
        private readonly TextBox box = new TextBox();

        private PasswordDialog(string title, string prompt, bool visible)
        {
            Text = title;
            Font = new Font("Segoe UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(340, 140);

            var label = new Label { Text = prompt, AutoSize = true, Location = new Point(16, 14) };
            box.Location = new Point(16, 42);
            box.Width = 308;
            box.UseSystemPasswordChar = !visible;
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(148, 92), Width = 84, Height = 32 };
            var cancel = new Button { Text = "Bekor qilish", DialogResult = DialogResult.Cancel, Location = new Point(240, 92), Width = 84, Height = 32 };
            Controls.AddRange(new Control[] { label, box, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        /// <summary>Kiritilgan matn yoki bekor qilinsa null.</summary>
        public static string Ask(IWin32Window owner, string title, string prompt, bool visible = false)
        {
            using (var d = new PasswordDialog(title, prompt, visible))
                return d.ShowDialog(owner) == DialogResult.OK ? d.box.Text : null;
        }
    }
}
