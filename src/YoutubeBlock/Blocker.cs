using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace YoutubeBlock
{
    /// <summary>
    /// YouTube ni ikki yo'l bilan bloklaydi:
    ///  1) hosts fayli — barcha brauzer va dasturlar uchun;
    ///  2) brauzer siyosatlari (Chrome, Edge, Brave, Yandex, Chromium, Firefox) — hosts ni chetlab
    ///     o'tish (masalan, DNS-over-HTTPS) ishlamasligi uchun.
    /// Faqat o'zimiz qo'shgan qiymatlarga tegamiz.
    /// </summary>
    public static class Blocker
    {
        private static readonly string[] ChromiumPolicyKeys =
        {
            @"SOFTWARE\Policies\Google\Chrome",
            @"SOFTWARE\Policies\Microsoft\Edge",
            @"SOFTWARE\Policies\BraveSoftware\Brave",
            @"SOFTWARE\Policies\YandexBrowser",
            @"SOFTWARE\Policies\Chromium",
        };

        private const string FirefoxKey = @"SOFTWARE\Policies\Mozilla\Firefox";

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
        private static extern bool DnsFlushResolverCache();

        /// <param name="block">YouTube hozir bloklansinmi (hosts + "taqiqlangan saytlar").</param>
        /// <param name="harden">
        /// Bloklash rejimi yoqiqmi ("+5 daqiqa" paytida ham). Shunda brauzerlar QUIC va o'z DNS'ini
        /// ishlatmaydi: 5 daqiqa tugaganda ulanishlarni darhol uzish va hosts faylini chetlab o'tmaslik uchun.
        /// </param>
        public static void Apply(bool block, bool harden)
        {
            try { ApplyHosts(block); } catch (Exception e) { Log.Write("hosts: " + e.Message); }
            policiesChanged = false;
            try { ApplyPolicies(block, harden); } catch (Exception e) { Log.Write("policies: " + e.Message); }
            if (policiesChanged) NotifyPolicyChange();
        }

        private static bool policiesChanged;

        [DllImport("userenv.dll", SetLastError = true)]
        private static extern bool RefreshPolicyEx(bool isMachine, uint options);

        private const uint RP_FORCE = 1;

        /// <summary>
        /// Chrome va Edge siyosatlarni registrdan faqat ishga tushganda, har 15 daqiqada yoki Windows
        /// "guruh siyosati yangilandi" signalini berganda qayta o'qiydi. Registrni o'zimiz o'zgartirganimiz
        /// uchun signalni o'zimiz chaqiramiz — shunda o'zgarish bir necha soniyada kuchga kiradi.
        /// </summary>
        private static void NotifyPolicyChange()
        {
            try
            {
                if (RefreshPolicyEx(true, RP_FORCE)) return;
                Log.Write("RefreshPolicyEx: " + Marshal.GetLastWin32Error());
            }
            catch (Exception e)
            {
                Log.Write("RefreshPolicyEx: " + e.Message);
            }
            // Zaxira yo'l: gpupdate
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("gpupdate.exe", "/target:computer /force")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                })?.Dispose();
            }
            catch (Exception e)
            {
                Log.Write("gpupdate: " + e.Message);
            }
        }

        /// <summary>Tekshiruv: hosts faylida bloklash bo'limi bormi.</summary>
        public static bool HostsBlocked()
        {
            try { return File.Exists(Paths.HostsFile) && HostsEditor.IsBlocked(File.ReadAllText(Paths.HostsFile)); }
            catch { return false; }
        }

        /// <summary>Tekshiruv: Chrome ning URLBlocklist ro'yxatida (1, 2, 3...) youtube.com bormi.</summary>
        public static bool ChromePolicyBlocked()
        {
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey list = hklm.OpenSubKey(ChromiumPolicyKeys[0] + @"\URLBlocklist"))
                {
                    if (list == null) return false;
                    for (int i = 1; ; i++)
                    {
                        if (!(list.GetValue(i.ToString()) is string v)) return false;
                        if (string.Equals(v, "youtube.com", StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ApplyHosts(bool block)
        {
            string path = Paths.HostsFile;
            string current = File.Exists(path) ? File.ReadAllText(path) : "";
            string updated = HostsEditor.Apply(current, block);
            if (updated == current) return;

            var info = new FileInfo(path);
            if (info.Exists && info.IsReadOnly) info.IsReadOnly = false;
            File.WriteAllText(path, updated, new UTF8Encoding(false));
            try { DnsFlushResolverCache(); } catch { /* muhim emas */ }
            Log.Write(block ? "hosts: bloklandi" : "hosts: ochildi");
        }

        private static void ApplyPolicies(bool block, bool harden)
        {
            bool any = block || harden;
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                foreach (string key in ChromiumPolicyKeys)
                {
                    using (RegistryKey root = any ? hklm.CreateSubKey(key) : hklm.OpenSubKey(key, true))
                    {
                        if (root == null) continue;
                        SetList(root, "URLBlocklist", Config.ChromiumBlockList, block);
                        SetString(root, "DnsOverHttpsMode", "off", harden);
                        // Brauzer o'z DNS mijozidan emas, Windows'nikidan foydalansin: hosts fayli chetlab o'tilmaydi
                        SetDword(root, "BuiltInDnsClientEnabled", 0, harden);
                        // QUIC (UDP) ulanishlarni uzib bo'lmaydi; TCP ni esa 5 daqiqa tugaganda uzamiz
                        SetDword(root, "QuicAllowed", 0, harden);
                    }
                }

                using (RegistryKey ff = any ? hklm.CreateSubKey(FirefoxKey) : hklm.OpenSubKey(FirefoxKey, true))
                {
                    if (ff == null) return;
                    // Firefox siyosatlarni faqat ishga tushganda o'qiydi: "+5 daqiqa" ishlashi uchun Firefox da
                    // saytni faqat hosts fayli bloklaydi. Oldingi versiya qo'shgan qoidalarni tozalaymiz.
                    using (RegistryKey filter = ff.OpenSubKey("WebsiteFilter", true))
                    {
                        if (filter != null) SetList(filter, "Block", Config.FirefoxBlockList, false);
                    }
                    using (RegistryKey doh = harden ? ff.CreateSubKey("DNSOverHTTPS") : ff.OpenSubKey("DNSOverHTTPS", true))
                    {
                        if (doh != null)
                        {
                            SetDword(doh, "Enabled", 0, harden);
                            SetDword(doh, "Locked", 1, harden);
                        }
                    }
                }
            }
        }

        private static void SetList(RegistryKey parent, string name, string[] items, bool block)
        {
            using (RegistryKey list = block ? parent.CreateSubKey(name) : parent.OpenSubKey(name, true))
            {
                if (list == null) return;
                var values = new Dictionary<string, string>();
                foreach (string valueName in list.GetValueNames())
                {
                    if (PolicyList.IsIndex(valueName)) values[valueName] = list.GetValue(valueName) as string ?? "";
                }
                List<string> wanted = PolicyList.Merge(values, items, block);
                if (PolicyList.IsWrittenAs(values, wanted)) return;

                policiesChanged = true;
                foreach (string valueName in values.Keys) list.DeleteValue(valueName, false);
                for (int i = 0; i < wanted.Count; i++)
                    list.SetValue((i + 1).ToString(), wanted[i], RegistryValueKind.String);
            }
        }

        private static void SetString(RegistryKey key, string name, string value, bool block)
        {
            object current = key.GetValue(name);
            if (block)
            {
                if (!(current is string s) || s != value) { key.SetValue(name, value, RegistryValueKind.String); policiesChanged = true; }
            }
            else if (current is string s && s == value)
            {
                key.DeleteValue(name, false);
                policiesChanged = true;
            }
        }

        private static void SetDword(RegistryKey key, string name, int value, bool block)
        {
            object current = key.GetValue(name);
            if (block)
            {
                if (!(current is int v) || v != value) { key.SetValue(name, value, RegistryValueKind.DWord); policiesChanged = true; }
            }
            else if (current is int v && v == value)
            {
                key.DeleteValue(name, false);
                policiesChanged = true;
            }
        }
    }

    /// <summary>Oddiy jurnal: %ProgramData%\YoutubeBlock\log.txt (100 KB dan oshsa tozalanadi).</summary>
    public static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    string path = Path.Combine(Paths.DataDir, "log.txt");
                    if (File.Exists(path) && new FileInfo(path).Length > 100 * 1024) File.Delete(path);
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n");
                }
            }
            catch { /* jurnal yozilmasa ham ishlayveramiz */ }
        }
    }
}
