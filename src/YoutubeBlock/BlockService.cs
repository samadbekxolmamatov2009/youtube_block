using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace YoutubeBlock
{
    /// <summary>
    /// Windows xizmati (SYSTEM huquqida). Har 2 soniyada bloklash holatini tekshiradi va tiklaydi
    /// (kimdir hosts faylini yoki siyosatlarni qo'lda o'zgartirsa ham), oynadan kelgan so'rovlarni bajaradi.
    /// Oddiy foydalanuvchi bu xizmatni to'xtata olmaydi.
    /// </summary>
    public sealed class BlockService : ServiceBase
    {
        private readonly object gate = new object();
        private State state;
        private Commands commands;
        private Timer timer;
        private Thread pipeThread;
        private volatile bool running;

        public BlockService()
        {
            ServiceName = Config.ServiceName;
            CanStop = true;
            CanShutdown = true;
            AutoLog = true;
        }

        protected override void OnStart(string[] args)
        {
            Installer.EnsureDataDir();
            Installer.DeleteOldCopy();
            state = State.Load(Paths.StateFile) ?? Installer.CreateDefaultState();
            commands = new Commands(state);
            running = true;

            timer = new Timer(_ => Enforce(), null, 0, 2_000);
            pipeThread = new Thread(PipeLoop) { IsBackground = true, Name = "pipe" };
            pipeThread.Start();
            Log.Write("Xizmat ishga tushdi");
        }

        protected override void OnStop()
        {
            // Bloklash olib tashlanmaydi: xizmat to'xtatilsa ham YouTube bloklangan qoladi.
            running = false;
            timer?.Dispose();
            Log.Write("Xizmat to'xtadi");
        }

        protected override void OnShutdown() => OnStop();

        /// <summary>YouTube oldingi tekshiruvda bloklanganmi (ochiqdan yopiqqa o'tishni aniqlash uchun).</summary>
        private bool? wasBlocked;
        /// <summary>Shu vaqtgacha brauzer ulanishlari har tekshiruvda uziladi.</summary>
        private DateTime resetUntilUtc = DateTime.MinValue;
        private DateTime lastResetUtc = DateTime.MinValue;

        private void Enforce()
        {
            lock (gate)
            {
                EnforceLocked();
            }
        }

        private void EnforceLocked()
        {
            DateTime now = DateTime.UtcNow;
            bool block = state.ShouldBlock(now);
            Blocker.Apply(block, state.Blocking);

            // YouTube ochiq edi va endi yopildi ("+5 daqiqa" tugadi yoki bloklash qayta yoqildi):
            // ochiq YouTube sahifasi eski ulanishlar orqali ishlashda davom etmasin.
            // Brauzer DNS keshida eski manzil ~1 daqiqa qolishi mumkin, shuning uchun 90 soniya davomida takrorlaymiz.
            if (block && wasBlocked == false)
            {
                resetUntilUtc = now.AddSeconds(90);
                lastResetUtc = DateTime.MinValue;
                Log.Write("YouTube yopildi: brauzer ulanishlari uziladi");
            }
            wasBlocked = block;

            // O'tish paytida darhol, keyin 90 soniya davomida har 10 soniyada uzamiz
            if (block && now < resetUntilUtc && (now - lastResetUtc).TotalSeconds >= 10)
            {
                lastResetUtc = now;
                try
                {
                    int closed = Connections.ResetBrowserConnections();
                    if (closed > 0) Log.Write("Uzilgan ulanishlar: " + closed);
                }
                catch (Exception e)
                {
                    Log.Write("connections: " + e.Message);
                }
            }
        }

        private void PipeLoop()
        {
            while (running)
            {
                try
                {
                    using (var server = CreatePipe())
                    {
                        server.WaitForConnection();
                        var utf8 = new UTF8Encoding(false);
                        var reader = new StreamReader(server, utf8, false, 4096, true);
                        var writer = new StreamWriter(server, utf8, 4096, true) { AutoFlush = true };
                        string request = reader.ReadLine();
                        writer.WriteLine(Handle(request));
                        server.WaitForPipeDrain();
                    }
                }
                catch (Exception e)
                {
                    Log.Write("pipe: " + e.Message);
                    Thread.Sleep(500);
                }
            }
        }

        private string Handle(string request)
        {
            lock (gate)
            {
                string reply = commands.Handle(request, DateTime.UtcNow, DateTime.Now, out bool changed);
                if (changed)
                {
                    try { state.Save(Paths.StateFile); } catch (Exception e) { Log.Write("save: " + e.Message); }
                    EnforceLocked();
                }
                // Tekshiruv uchun: bloklash haqiqatan joyidami
                if (request != null && request.Trim() == "STATUS")
                {
                    reply += "|hosts=" + (Blocker.HostsBlocked() ? "1" : "0")
                             + "|chrome=" + (Blocker.ChromePolicyBlocked() ? "1" : "0");
                }
                return reply;
            }
        }

        private static NamedPipeServerStream CreatePipe()
        {
            var security = new PipeSecurity();
            // Kompyuterga kirgan har qanday foydalanuvchi oynadan so'rov yubora oladi
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                PipeAccessRights.ReadWrite, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                PipeAccessRights.FullControl, AccessControlType.Allow));
            return new NamedPipeServerStream(Config.PipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, security);
        }
    }
}
