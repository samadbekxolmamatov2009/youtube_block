using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace YoutubeBlock
{
    /// <summary>
    /// Brauzerlar ro'yxat siyosatlarini (masalan, URLBlocklist) faqat "1", "2", "3"... ketma-ket
    /// nomlangan qiymatlardan o'qiydi: birinchi bo'sh raqamda to'xtaydi. Shu sababli ro'yxatni
    /// har doim 1 dan boshlab, oraliqsiz yozamiz. Boshqa dasturlar qo'shgan qoidalar saqlanadi.
    /// </summary>
    public static class PolicyList
    {
        /// <summary>
        /// Registrdagi qiymatlar (nom → matn) dan yangi ro'yxatni hisoblaydi: bizning qoidalarni
        /// olib tashlaydi, bloklashda oxiriga qo'shadi. Raqamli bo'lmagan nomlar e'tiborga olinmaydi.
        /// </summary>
        public static List<string> Merge(IDictionary<string, string> values, string[] ours, bool block)
        {
            var result = values
                .Where(kv => IsIndex(kv.Key))
                .OrderBy(kv => long.Parse(kv.Key, CultureInfo.InvariantCulture))
                .Select(kv => kv.Value)
                .Where(v => !ours.Contains(v, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (block) result.AddRange(ours);
            return result;
        }

        /// <summary>Registrda hozir aynan shu ro'yxat 1..N ko'rinishida yozilganmi.</summary>
        public static bool IsWrittenAs(IDictionary<string, string> values, List<string> list)
        {
            int numeric = values.Keys.Count(IsIndex);
            if (numeric != list.Count) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (!values.TryGetValue((i + 1).ToString(CultureInfo.InvariantCulture), out var v) || v != list[i])
                    return false;
            }
            return true;
        }

        public static bool IsIndex(string name) =>
            name.Length > 0 && name.Length < 10 && name.All(char.IsDigit);
    }
}
