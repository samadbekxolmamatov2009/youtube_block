namespace YoutubeBlock
{
    /// <summary>Barcha sozlamalar bir joyda.</summary>
    public static class Config
    {
        public const string AppName = "YouTube Block";
        public const string ServiceName = "YoutubeBlock";
        public const string PipeName = "YoutubeBlockPipe";

        /// <summary>O'rnatilganda avtomatik qo'yiladigan parol.</summary>
        public const string DefaultPassword = "hechkim";

        /// <summary>"+5 daqiqa": bir martada necha daqiqa ochiladi.</summary>
        public const int GraceMinutes = 5;

        /// <summary>"+5 daqiqa": kuniga necha marta.</summary>
        public const int GracePerDay = 4;

        /// <summary>Parol necha marta noto'g'ri kiritilsa kutish boshlanadi.</summary>
        public const int MaxWrongTries = 5;
        public const int LockoutSeconds = 30;

        /// <summary>hosts faylida bloklanadigan manzillar.</summary>
        public static readonly string[] HostsDomains =
        {
            "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
            "studio.youtube.com", "tv.youtube.com", "gaming.youtube.com",
            "youtu.be", "www.youtu.be",
            "youtube-nocookie.com", "www.youtube-nocookie.com",
            "youtubei.googleapis.com", "youtube.googleapis.com",
        };

        /// <summary>Chrome / Edge / Brave / Yandex "URLBlocklist" siyosatiga yoziladigan qoidalar.</summary>
        public static readonly string[] ChromiumBlockList =
        {
            "youtube.com", "youtu.be", "youtube-nocookie.com",
        };

        /// <summary>Firefox "WebsiteFilter" qoidalari.</summary>
        public static readonly string[] FirefoxBlockList =
        {
            "*://youtube.com/*", "*://*.youtube.com/*",
            "*://youtu.be/*", "*://*.youtu.be/*",
            "*://youtube-nocookie.com/*", "*://*.youtube-nocookie.com/*",
        };
    }
}
