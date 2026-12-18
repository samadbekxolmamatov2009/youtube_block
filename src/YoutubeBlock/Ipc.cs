using System;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace YoutubeBlock
{
    /// <summary>
    /// Oyna (oddiy foydalanuvchi huquqida) va xizmat (SYSTEM) o'rtasidagi aloqa.
    /// Har bir so'rov — bitta qator, javob — bitta qator. Maydonlar '|' bilan ajratiladi,
    /// parollar Base64 qilib yuboriladi.
    /// </summary>
    public static class Ipc
    {
        public static string Encode(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
        public static string Decode(string s) => Encoding.UTF8.GetString(Convert.FromBase64String(s ?? ""));

        /// <summary>Xizmatga so'rov yuboradi. Xizmat javob bermasa — null.</summary>
        public static string Send(string request, int timeoutMs = 2000)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".", Config.PipeName, PipeDirection.InOut))
                {
                    pipe.Connect(timeoutMs);
                    var utf8 = new UTF8Encoding(false);
                    var writer = new StreamWriter(pipe, utf8, 4096, true) { AutoFlush = true };
                    var reader = new StreamReader(pipe, utf8, false, 4096, true);
                    writer.WriteLine(request);
                    return reader.ReadLine();
                }
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Xizmatdan kelgan "STATUS" javobi.</summary>
    public sealed class Status
    {
        public bool Blocking;
        public int GraceLeft;
        public int GraceSeconds;
        /// <summary>Tekshiruv: null — xizmat ma'lumot bermadi (eski versiya).</summary>
        public bool? HostsOk;
        public bool? ChromeOk;

        public static Status Parse(string reply)
        {
            if (reply == null || !reply.StartsWith("OK")) return null;
            var s = new Status();
            foreach (string part in reply.Split('|'))
            {
                int eq = part.IndexOf('=');
                if (eq < 0) continue;
                string k = part.Substring(0, eq), v = part.Substring(eq + 1);
                if (k == "blocking") s.Blocking = v == "1";
                else if (k == "graceLeft") int.TryParse(v, out s.GraceLeft);
                else if (k == "graceSec") int.TryParse(v, out s.GraceSeconds);
                else if (k == "hosts") s.HostsOk = v == "1";
                else if (k == "chrome") s.ChromeOk = v == "1";
            }
            return s;
        }
    }
}
