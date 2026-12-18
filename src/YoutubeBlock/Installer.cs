using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Windows.Forms;

namespace YoutubeBlock
{
    /// <summary>
    /// O'rnatish ("--install") va o'chirib tashlash ("--uninstall"). Ikkalasi ham administrator huquqida
    /// ishga tushiriladi (oyna buni UAC orqali so'raydi).
    /// </summary>
    public static class Installer
    {
        public static bool IsAdmin() =>
            new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        public static bool IsServiceInstalled() =>
            ServiceController.GetServices().Any(s => s.ServiceName == Config.ServiceName);

        /// <summary>Ma'lumotlar papkasi: faqat SYSTEM va administratorlar o'qiy/yoza oladi.</summary>
        public static void EnsureDataDir()
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            foreach (var sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            {
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null),
                    FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            }
            if (!Directory.Exists(Paths.DataDir)) Directory.CreateDirectory(Paths.DataDir, security);
            else Directory.SetAccessControl(Paths.DataDir, security);
        }

        /// <summary>Birinchi o'rnatishda: parol "hechkim", bloklash yoqilgan.</summary>
        public static State CreateDefaultState()
        {
            var state = new State { Blocking = true };
            state.SetPassword(Config.DefaultPassword);
            state.Save(Paths.StateFile);
            return state;
        }

        public static int Install()
        {
            if (!IsAdmin())
            {
                Error("O'rnatish uchun administrator huquqi kerak.");
                return 1;
            }
            try
            {
                EnsureDataDir();
                if (!File.Exists(Paths.StateFile)) CreateDefaultState();

                bool exists = IsServiceInstalled();
                if (exists) StopService();

                Directory.CreateDirectory(Paths.InstallDir);
                if (!string.Equals(Path.GetFullPath(Paths.CurrentExe), Path.GetFullPath(Paths.InstalledExe),
                        StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(Paths.CurrentExe, Paths.InstalledExe, true);
                }

                string binPath = "\"\\\"" + Paths.InstalledExe + "\\\" --service\"";
                if (!exists)
                    Sc("create " + Config.ServiceName + " binPath= " + binPath + " start= auto DisplayName= \"" + Config.AppName + "\"");
                else
                    Sc("config " + Config.ServiceName + " binPath= " + binPath + " start= auto");
                Sc("description " + Config.ServiceName + " \"YouTube saytini bloklaydi. To'xtatish uchun YouTube Block dasturida parol kerak.\"");
                Sc("failure " + Config.ServiceName + " reset= 0 actions= restart/5000/restart/5000/restart/5000");

                using (var sc = new ServiceController(Config.ServiceName))
                {
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                }

                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

                MessageBox.Show("YouTube Block o'rnatildi va YouTube bloklandi.\n\n"
                                + "Dasturni Ish stolidagi yoki Pusk menyusidagi \"YouTube Block\" yorlig'idan ochasiz.",
                    Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception e)
            {
                Error("O'rnatishda xato: " + e.Message);
                return 1;
            }
        }

        public static int Uninstall()
        {
            if (!IsAdmin())
            {
                Error("O'chirib tashlash uchun administrator huquqi kerak.");
                return 1;
            }
            // Bloklash yoqiq bo'lsa, o'chirib tashlashga ruxsat yo'q: avval parol bilan o'chirish kerak.
            Status status = Status.Parse(Ipc.Send("STATUS"));
            bool blocking = status != null ? status.Blocking : (State.Load(Paths.StateFile)?.Blocking ?? false);
            if (blocking)
            {
                Error("Avval YouTube Block oynasida parol bilan bloklashni o'chiring.");
                return 1;
            }
            try
            {
                if (IsServiceInstalled())
                {
                    StopService();
                    Sc("delete " + Config.ServiceName);
                }
                Blocker.Apply(false, false);
                foreach (var folder in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.CommonDesktopDirectory })
                {
                    string lnk = Path.Combine(Environment.GetFolderPath(folder), Config.AppName + ".lnk");
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
                if (Directory.Exists(Paths.DataDir)) Directory.Delete(Paths.DataDir, true);

                // Ishlab turgan .exe o'zini o'chira olmaydi: papkani bir necha soniyadan keyin cmd o'chiradi.
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 4 > nul & rmdir /s /q \"" + Paths.InstallDir + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                });

                MessageBox.Show("YouTube Block o'chirib tashlandi.", Config.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception e)
            {
                Error("O'chirishda xato: " + e.Message);
                return 1;
            }
        }

        private static void StopService()
        {
            using (var sc = new ServiceController(Config.ServiceName))
            {
                if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
            }
        }

        private static void Sc(string arguments)
        {
            var psi = new ProcessStartInfo("sc.exe", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
            };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException("sc " + arguments.Split(' ')[0] + ": " + output.Trim());
            }
        }

        private static void CreateShortcut(string folder)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic link = shell.CreateShortcut(Path.Combine(folder, Config.AppName + ".lnk"));
                link.TargetPath = Paths.InstalledExe;
                link.WorkingDirectory = Paths.InstallDir;
                link.Description = "YouTube ni bloklash";
                link.Save();
            }
            catch (Exception e)
            {
                Log.Write("shortcut: " + e.Message);
            }
        }

        private static void Error(string message) =>
            MessageBox.Show(message, Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
