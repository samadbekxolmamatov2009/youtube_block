using System;
using System.ServiceProcess;
using System.Windows.Forms;

namespace YoutubeBlock
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            switch (mode)
            {
                case "--service":
                    ServiceBase.Run(new BlockService());
                    return 0;
                case "--install":
                    Application.EnableVisualStyles();
                    return Installer.Install();
                case "--uninstall":
                    Application.EnableVisualStyles();
                    return Installer.Uninstall();
                default:
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainForm());
                    return 0;
            }
        }
    }
}
