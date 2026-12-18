using System;

namespace YoutubeBlock
{
    /// <summary>
    /// Xizmatga kelgan so'rovlarni bajaradi. Windows'ga bog'liq emas (test qilsa bo'ladi).
    ///  STATUS                 → OK|blocking=1|graceLeft=4|graceSec=0
    ///  GRACE                  → "+5 daqiqa" (parolsiz, kuniga 4 marta)
    ///  DISABLE|parol          → bloklashni o'chiradi
    ///  ENABLE                 → bloklashni yoqadi (parol shart emas)
    ///  CHANGEPW|eski|yangi    → parolni almashtiradi
    /// Parollar Base64 da keladi.
    /// </summary>
    public sealed class Commands
    {
        public const int MinPasswordLength = 4;

        private readonly State state;
        private int wrongTries;
        private DateTime lockedUntilUtc = DateTime.MinValue;

        public Commands(State state)
        {
            this.state = state;
        }

        public string Handle(string line, DateTime nowUtc, DateTime nowLocal, out bool changed)
        {
            changed = false;
            string[] p = (line ?? "").Trim().Split('|');
            try
            {
                switch (p[0])
                {
                    case "STATUS":
                        return Status(nowUtc, nowLocal);

                    case "GRACE":
                        if (!state.Blocking) return "ERR|Bloklash o'chiq";
                        if (state.InGrace(nowUtc)) return "ERR|YouTube allaqachon ochiq";
                        if (!state.StartGrace(nowUtc, nowLocal)) return "ERR|Bugungi limit tugadi";
                        changed = true;
                        return "OK";

                    case "ENABLE":
                        if (!state.Blocking)
                        {
                            state.Blocking = true;
                            state.GraceUntilUtc = DateTime.MinValue;
                            changed = true;
                        }
                        return "OK";

                    case "DISABLE":
                    {
                        string err = CheckPassword(p.Length > 1 ? Ipc.Decode(p[1]) : "", nowUtc);
                        if (err != null) return err;
                        state.Blocking = false;
                        changed = true;
                        return "OK";
                    }

                    case "CHANGEPW":
                    {
                        if (p.Length < 3) return "ERR|Noto'g'ri so'rov";
                        string err = CheckPassword(Ipc.Decode(p[1]), nowUtc);
                        if (err != null) return err;
                        string fresh = Ipc.Decode(p[2]);
                        if (fresh.Length < MinPasswordLength) return "ERR|Parol kamida " + MinPasswordLength + " ta belgi bo'lsin";
                        state.SetPassword(fresh);
                        changed = true;
                        return "OK";
                    }

                    default:
                        return "ERR|Noma'lum so'rov";
                }
            }
            catch (FormatException)
            {
                return "ERR|Noto'g'ri so'rov";
            }
        }

        private string Status(DateTime nowUtc, DateTime nowLocal)
        {
            int sec = (int)Math.Ceiling(state.GraceRemaining(nowUtc).TotalSeconds);
            return "OK|blocking=" + (state.Blocking ? "1" : "0")
                   + "|graceLeft=" + state.GraceLeftToday(nowLocal)
                   + "|graceSec=" + sec;
        }

        /// <summary>To'g'ri bo'lsa null, aks holda xato javobi. 5 xatodan keyin 30 soniya kutish.</summary>
        private string CheckPassword(string password, DateTime nowUtc)
        {
            if (nowUtc < lockedUntilUtc)
            {
                int wait = (int)Math.Ceiling((lockedUntilUtc - nowUtc).TotalSeconds);
                return "ERR|Juda ko'p noto'g'ri urinish. " + wait + " soniya kuting";
            }
            if (state.CheckPassword(password))
            {
                wrongTries = 0;
                return null;
            }
            wrongTries++;
            if (wrongTries >= Config.MaxWrongTries)
            {
                wrongTries = 0;
                lockedUntilUtc = nowUtc.AddSeconds(Config.LockoutSeconds);
                return "ERR|Juda ko'p noto'g'ri urinish. " + Config.LockoutSeconds + " soniya kuting";
            }
            return "ERR|Parol noto'g'ri (" + (Config.MaxWrongTries - wrongTries) + " ta urinish qoldi)";
        }
    }
}
