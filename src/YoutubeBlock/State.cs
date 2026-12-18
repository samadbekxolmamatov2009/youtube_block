using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace YoutubeBlock
{
    /// <summary>
    /// Saqlanadigan holat: parol (tuzli PBKDF2 xesh), bloklash yoqilganmi va "+5 daqiqa" hisobi.
    /// Fayl oddiy "kalit=qiymat" ko'rinishida. Vaqt manbai tashqaridan beriladi (test uchun).
    /// </summary>
    public sealed class State
    {
        public string PasswordHash = "";
        public string PasswordSalt = "";
        public bool Blocking = true;

        /// <summary>"+5 daqiqa" tugaydigan vaqt (UTC).</summary>
        public DateTime GraceUntilUtc = DateTime.MinValue;
        /// <summary>"+5 daqiqa" hisobi qaysi kunga tegishli (mahalliy sana, yyyyMMdd).</summary>
        public string GraceDay = "";
        public int GraceCount;

        // ------------------------------------------------------------ Parol

        public bool HasPassword => PasswordHash.Length > 0;

        public void SetPassword(string password)
        {
            byte[] salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            PasswordSalt = Convert.ToBase64String(salt);
            PasswordHash = Hash(password, salt);
        }

        public bool CheckPassword(string password)
        {
            if (!HasPassword || password == null) return false;
            string actual = Hash(password, Convert.FromBase64String(PasswordSalt));
            // Doimiy vaqtli taqqoslash
            if (actual.Length != PasswordHash.Length) return false;
            int diff = 0;
            for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ PasswordHash[i];
            return diff == 0;
        }

        private static string Hash(string password, byte[] salt)
        {
            using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, 100000))
                return Convert.ToBase64String(kdf.GetBytes(32));
        }

        // ------------------------------------------------------------ +5 daqiqa

        public static string DayOf(DateTime local) => local.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        public int GraceUsedToday(DateTime nowLocal) => GraceDay == DayOf(nowLocal) ? GraceCount : 0;

        public int GraceLeftToday(DateTime nowLocal) => Math.Max(0, Config.GracePerDay - GraceUsedToday(nowLocal));

        /// <summary>Qolgan ochiq vaqt. Soat orqaga surilgan bo'lsa (5 daqiqadan ko'p qolgan) — bekor.</summary>
        public TimeSpan GraceRemaining(DateTime nowUtc)
        {
            TimeSpan left = GraceUntilUtc - nowUtc;
            if (left <= TimeSpan.Zero || left > TimeSpan.FromMinutes(Config.GraceMinutes)) return TimeSpan.Zero;
            return left;
        }

        public bool InGrace(DateTime nowUtc) => GraceRemaining(nowUtc) > TimeSpan.Zero;

        /// <summary>"+5 daqiqa" ni boshlaydi. Limit tugagan yoki allaqachon ochiq bo'lsa — false.</summary>
        public bool StartGrace(DateTime nowUtc, DateTime nowLocal)
        {
            if (InGrace(nowUtc)) return false;
            int used = GraceUsedToday(nowLocal);
            if (used >= Config.GracePerDay) return false;
            GraceDay = DayOf(nowLocal);
            GraceCount = used + 1;
            GraceUntilUtc = nowUtc.AddMinutes(Config.GraceMinutes);
            return true;
        }

        /// <summary>Hozir YouTube bloklanishi kerakmi.</summary>
        public bool ShouldBlock(DateTime nowUtc) => Blocking && !InGrace(nowUtc);

        // ------------------------------------------------------------ Fayl

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("hash=").Append(PasswordHash).Append('\n');
            sb.Append("salt=").Append(PasswordSalt).Append('\n');
            sb.Append("blocking=").Append(Blocking ? "1" : "0").Append('\n');
            sb.Append("graceUntil=").Append(GraceUntilUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("graceDay=").Append(GraceDay).Append('\n');
            sb.Append("graceCount=").Append(GraceCount.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }

        public static State Parse(string text)
        {
            var map = new Dictionary<string, string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq > 0) map[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
            var s = new State();
            if (map.TryGetValue("hash", out var h)) s.PasswordHash = h;
            if (map.TryGetValue("salt", out var salt)) s.PasswordSalt = salt;
            if (map.TryGetValue("blocking", out var b)) s.Blocking = b != "0";
            if (map.TryGetValue("graceUntil", out var gu) && long.TryParse(gu, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
                && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
                s.GraceUntilUtc = new DateTime(ticks, DateTimeKind.Utc);
            if (map.TryGetValue("graceDay", out var gd)) s.GraceDay = gd;
            if (map.TryGetValue("graceCount", out var gc) && int.TryParse(gc, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
                s.GraceCount = count;
            return s;
        }

        public static State Load(string path)
        {
            if (!File.Exists(path)) return null;
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        public void Save(string path)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Serialize(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
