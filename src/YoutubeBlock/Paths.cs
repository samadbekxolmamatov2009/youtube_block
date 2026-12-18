using System;
using System.IO;

namespace YoutubeBlock
{
    public static class Paths
    {
        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "YoutubeBlock");

        public static string StateFile => Path.Combine(DataDir, "state.txt");

        public static string InstallDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "YoutubeBlock");

        public static string InstalledExe => Path.Combine(InstallDir, "YoutubeBlock.exe");

        public static string HostsFile => Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");

        public static string CurrentExe => System.Reflection.Assembly.GetExecutingAssembly().Location;
    }
}
