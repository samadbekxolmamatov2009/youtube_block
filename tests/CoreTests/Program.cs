using System;
using YoutubeBlock;

internal static class Program
{
    private static int failed;

    private static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + name);
        if (!ok) failed++;
    }

    private static int Main()
    {
        Console.WriteLine("Parol");
        var s = new State();
        s.SetPassword("hechkim");
        Check(s.CheckPassword("hechkim"), "to'g'ri parol qabul qilinadi");
        Check(!s.CheckPassword("hechkim1"), "noto'g'ri parol rad etiladi");
        Check(!s.CheckPassword(""), "bo'sh parol rad etiladi");

        Console.WriteLine("Saqlash / o'qish");
        s.Blocking = true;
        s.GraceDay = "20261218"; s.GraceCount = 2;
        s.GraceUntilUtc = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        var r = State.Parse(s.Serialize());
        Check(r.CheckPassword("hechkim") && r.Blocking && r.GraceDay == "20261218" && r.GraceCount == 2
              && r.GraceUntilUtc == s.GraceUntilUtc, "barcha maydonlar qayta tiklanadi");
        Check(State.Parse("blocking=0").Blocking == false, "blocking=0 o'qiladi");
        Check(State.Parse("garbage\ngraceUntil=abc").GraceUntilUtc == DateTime.MinValue, "buzilgan qiymat xato bermaydi");

        Console.WriteLine("+5 daqiqa");
        var g = new State { Blocking = true };
        var utc = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
        var local = new DateTime(2026, 12, 18, 14, 0, 0, DateTimeKind.Local);
        Check(g.GraceLeftToday(local) == 4, "kun boshida 4 ta");
        Check(g.ShouldBlock(utc), "boshida bloklangan");
        Check(g.StartGrace(utc, local), "1-marta ochiladi");
        Check(!g.ShouldBlock(utc.AddMinutes(4)), "4 daqiqadan keyin hali ochiq");
        Check(g.ShouldBlock(utc.AddMinutes(5).AddSeconds(1)), "5 daqiqadan keyin yana bloklanadi");
        Check(!g.StartGrace(utc.AddMinutes(1), local), "ochiq paytda qayta bosib bo'lmaydi");
        for (int i = 1; i < 4; i++) g.StartGrace(utc.AddMinutes(10 * i), local);
        Check(g.GraceLeftToday(local) == 0, "4 martadan keyin 0 qoladi");
        Check(!g.StartGrace(utc.AddHours(2), local.AddHours(2)), "5-marta rad etiladi");
        Check(g.GraceLeftToday(local.AddDays(1)) == 4, "ertasi kuni yana 4 ta");
        Check(g.StartGrace(utc.AddDays(1), local.AddDays(1)), "ertasi kuni ochiladi");
        var back = new State { Blocking = true, GraceUntilUtc = utc.AddHours(3) };
        Check(back.ShouldBlock(utc), "soat orqaga surilsa ochiq vaqt bekor");
        Check(!new State { Blocking = false }.ShouldBlock(utc), "bloklash o'chiq bo'lsa bloklamaydi");

        Console.WriteLine("hosts fayli");
        string original = "# Copyright\r\n127.0.0.1 localhost\r\n";
        string blocked = HostsEditor.Apply(original, true);
        Check(HostsEditor.IsBlocked(blocked), "bloklash bo'limi qo'shildi");
        Check(blocked.Contains("0.0.0.0 www.youtube.com\r\n") && blocked.Contains(":: youtu.be\r\n"), "manzillar bor (CRLF)");
        Check(blocked.StartsWith(original), "eski qatorlar saqlandi");
        Check(HostsEditor.Apply(blocked, true) == blocked, "ikki marta qo'shilmaydi");
        Check(HostsEditor.Apply(blocked, false) == original, "olib tashlansa asl holiga qaytadi");
        Check(HostsEditor.Apply("", true).Contains("youtube.com"), "bo'sh fayl ham ishlaydi");
        string withExtra = HostsEditor.Apply(original, true) + "10.0.0.1 my.local\r\n";
        Check(HostsEditor.Apply(withExtra, false) == original + "10.0.0.1 my.local\r\n" || HostsEditor.Apply(withExtra, false).Contains("10.0.0.1 my.local"),
              "keyin qo'shilgan qatorlar yo'qolmaydi");

        Console.WriteLine("So'rovlar (xizmat)");
        var st = new State { Blocking = true };
        st.SetPassword("hechkim");
        var c = new Commands(st);
        bool changed;
        Check(c.Handle("STATUS", utc, local, out changed) == "OK|blocking=1|graceLeft=4|graceSec=0", "STATUS");
        Check(c.Handle("GRACE", utc, local, out changed) == "OK" && changed, "GRACE ochadi");
        Check(c.Handle("STATUS", utc, local, out changed) == "OK|blocking=1|graceLeft=3|graceSec=300", "STATUS: 3 qoldi, 300 soniya");
        Check(c.Handle("GRACE", utc, local, out changed).StartsWith("ERR"), "ochiq paytda GRACE rad");
        Check(c.Handle("DISABLE|" + Ipc.Encode("xato"), utc, local, out changed).StartsWith("ERR|Parol noto'g'ri"), "noto'g'ri parol");
        Check(c.Handle("DISABLE|" + Ipc.Encode("hechkim"), utc, local, out changed) == "OK" && !st.Blocking, "to'g'ri parol bilan o'chadi");
        Check(c.Handle("GRACE", utc, local, out changed).StartsWith("ERR"), "o'chiq paytda GRACE rad");
        Check(c.Handle("ENABLE", utc, local, out changed) == "OK" && st.Blocking, "ENABLE yoqadi");
        Check(st.ShouldBlock(utc), "ENABLE ochiq vaqtni bekor qiladi");
        Check(c.Handle("CHANGEPW|" + Ipc.Encode("hechkim") + "|" + Ipc.Encode("ab"), utc, local, out changed).StartsWith("ERR"), "qisqa yangi parol rad");
        Check(c.Handle("CHANGEPW|" + Ipc.Encode("hechkim") + "|" + Ipc.Encode("yangi123"), utc, local, out changed) == "OK"
              && st.CheckPassword("yangi123"), "parol almashadi");
        string last = "";
        for (int i = 0; i < 5; i++) last = c.Handle("DISABLE|" + Ipc.Encode("x"), utc, local, out changed);
        Check(last.Contains("30 soniya"), "5 xatodan keyin kutish");
        Check(c.Handle("DISABLE|" + Ipc.Encode("yangi123"), utc.AddSeconds(10), local, out changed).Contains("kuting"), "kutish paytida to'g'ri parol ham rad");
        Check(c.Handle("DISABLE|" + Ipc.Encode("yangi123"), utc.AddSeconds(31), local, out changed) == "OK", "30 soniyadan keyin ishlaydi");
        Check(c.Handle("DISABLE|@@@", utc.AddSeconds(31), local, out changed).StartsWith("ERR"), "buzilgan so'rov xato bermaydi");
        Check(c.Handle("NIMADIR", utc, local, out changed).StartsWith("ERR"), "noma'lum so'rov");

        Console.WriteLine("Brauzer ro'yxat siyosati (1, 2, 3... ketma-ket)");
        var ours = new[] { "youtube.com", "youtu.be" };
        var empty = new System.Collections.Generic.Dictionary<string, string>();
        var l1 = PolicyList.Merge(empty, ours, true);
        Check(string.Join(",", l1) == "youtube.com,youtu.be", "bo'sh ro'yxatga qo'shiladi");
        var other = new System.Collections.Generic.Dictionary<string, string> { ["1"] = "example.com", ["2"] = "tiktok.com" };
        var l2 = PolicyList.Merge(other, ours, true);
        Check(string.Join(",", l2) == "example.com,tiktok.com,youtube.com,youtu.be", "boshqa qoidalar saqlanadi, biznikilar oxirida");
        var old = new System.Collections.Generic.Dictionary<string, string> { ["9001"] = "youtube.com", ["9002"] = "youtu.be", ["Foo"] = "x" };
        var l3 = PolicyList.Merge(old, ours, true);
        Check(string.Join(",", l3) == "youtube.com,youtu.be", "eski 9001 raqamli qoidalar takrorlanmaydi");
        Check(!PolicyList.IsWrittenAs(old, l3), "eski 9001 yozuvlar qayta yoziladi");
        var good = new System.Collections.Generic.Dictionary<string, string> { ["1"] = "youtube.com", ["2"] = "youtu.be" };
        Check(PolicyList.IsWrittenAs(good, l1), "to'g'ri yozilgan bo'lsa qayta yozilmaydi");
        var mixed = new System.Collections.Generic.Dictionary<string, string> { ["1"] = "example.com", ["2"] = "youtube.com", ["3"] = "youtu.be" };
        var l4 = PolicyList.Merge(mixed, ours, false);
        Check(string.Join(",", l4) == "example.com", "ochishda faqat biznikilar olib tashlanadi");
        var gap = new System.Collections.Generic.Dictionary<string, string> { ["1"] = "a.com", ["3"] = "b.com" };
        Check(!PolicyList.IsWrittenAs(gap, PolicyList.Merge(gap, ours, false)), "oraliq bo'lsa qayta raqamlanadi");

        Console.WriteLine(failed == 0 ? "\nHammasi o'tdi" : "\n" + failed + " ta xato");
        return failed == 0 ? 0 : 1;
    }
}
