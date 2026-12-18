using System;
using System.Collections.Generic;
using System.Text;

namespace YoutubeBlock
{
    /// <summary>
    /// hosts faylidagi o'z bo'limimizni ("# YoutubeBlock start" ... "# YoutubeBlock end") qo'shadi
    /// yoki olib tashlaydi. Faylning qolgan qismiga tegmaydi.
    /// </summary>
    public static class HostsEditor
    {
        public const string StartMarker = "# YoutubeBlock start (o'zgartirmang)";
        public const string EndMarker = "# YoutubeBlock end";

        public static string Apply(string hosts, bool block)
        {
            string newline = hosts.Contains("\r\n") || hosts.Length == 0 ? "\r\n" : "\n";
            var kept = new List<string>();
            bool inside = false;
            foreach (string raw in hosts.Replace("\r\n", "\n").Split('\n'))
            {
                string t = raw.Trim();
                if (t.StartsWith("# YoutubeBlock start", StringComparison.Ordinal)) { inside = true; continue; }
                if (inside)
                {
                    if (t.StartsWith(EndMarker, StringComparison.Ordinal)) inside = false;
                    continue;
                }
                kept.Add(raw);
            }
            // Oxiridagi bo'sh qatorlarni tozalaymiz, keyin bitta qo'yamiz
            while (kept.Count > 0 && kept[kept.Count - 1].Trim().Length == 0) kept.RemoveAt(kept.Count - 1);

            var sb = new StringBuilder();
            foreach (string line in kept) sb.Append(line).Append(newline);
            if (block)
            {
                if (kept.Count > 0) sb.Append(newline);
                sb.Append(StartMarker).Append(newline);
                foreach (string d in Config.HostsDomains)
                {
                    sb.Append("0.0.0.0 ").Append(d).Append(newline);
                    sb.Append(":: ").Append(d).Append(newline);
                }
                sb.Append(EndMarker).Append(newline);
            }
            return sb.ToString();
        }

        public static bool IsBlocked(string hosts) =>
            hosts.Contains("# YoutubeBlock start") && hosts.Contains(EndMarker);
    }
}
