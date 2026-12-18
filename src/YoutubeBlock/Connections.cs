using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace YoutubeBlock
{
    /// <summary>
    /// Brauzerlarning ochiq HTTPS/HTTP ulanishlarini uzadi. "+5 daqiqa" tugaganda ochiq turgan
    /// YouTube sahifasi eski ulanishlar orqali ishlashda davom etmasligi uchun kerak: uzilgandan keyin
    /// brauzer qayta ulanmoqchi bo'ladi, lekin hosts fayli va siyosatlar bunga yo'l qo'ymaydi.
    /// Boshqa saytlar avtomatik qayta ulanadi (ochiq yuklab olishlar uzilishi mumkin).
    /// Administrator/SYSTEM huquqi kerak. Faqat IPv4 TCP ni uzish mumkin (Windows cheklovi).
    /// </summary>
    public static class Connections
    {
        private static readonly string[] BrowserProcesses =
        {
            "chrome", "msedge", "firefox", "brave", "browser", "opera", "vivaldi", "chromium", "yandex",
        };

        private const int AF_INET = 2;
        private const int TCP_TABLE_OWNER_PID_ALL = 5;
        private const uint MIB_TCP_STATE_ESTAB = 5;
        private const uint MIB_TCP_STATE_DELETE_TCB = 12;

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRowOwnerPid
        {
            public uint State;
            public uint LocalAddr;
            public uint LocalPort;
            public uint RemoteAddr;
            public uint RemotePort;
            public uint OwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRow
        {
            public uint State;
            public uint LocalAddr;
            public uint LocalPort;
            public uint RemoteAddr;
            public uint RemotePort;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int af, int tableClass, uint reserved);

        [DllImport("iphlpapi.dll")]
        private static extern uint SetTcpEntry(ref MibTcpRow row);

        /// <summary>Brauzerlarning 443/80 portlarga ochiq ulanishlarini uzadi. Nechtasi uzilganini qaytaradi.</summary>
        public static int ResetBrowserConnections()
        {
            var pids = new HashSet<uint>();
            foreach (string name in BrowserProcesses)
            {
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    pids.Add((uint)p.Id);
                    p.Dispose();
                }
            }
            if (pids.Count == 0) return 0;

            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
            IntPtr buffer = Marshal.AllocHGlobal(size);
            int closed = 0;
            try
            {
                if (GetExtendedTcpTable(buffer, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0) != 0) return 0;
                int count = Marshal.ReadInt32(buffer);
                int rowSize = Marshal.SizeOf(typeof(MibTcpRowOwnerPid));
                IntPtr rowPtr = buffer + 4;
                for (int i = 0; i < count; i++, rowPtr += rowSize)
                {
                    var row = (MibTcpRowOwnerPid)Marshal.PtrToStructure(rowPtr, typeof(MibTcpRowOwnerPid));
                    int remotePort = Port(row.RemotePort);
                    if (row.State != MIB_TCP_STATE_ESTAB || !pids.Contains(row.OwningPid)) continue;
                    if (remotePort != 443 && remotePort != 80) continue;

                    var kill = new MibTcpRow
                    {
                        State = MIB_TCP_STATE_DELETE_TCB,
                        LocalAddr = row.LocalAddr,
                        LocalPort = row.LocalPort,
                        RemoteAddr = row.RemoteAddr,
                        RemotePort = row.RemotePort,
                    };
                    if (SetTcpEntry(ref kill) == 0) closed++;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return closed;
        }

        /// <summary>Port tarmoq tartibida (big-endian) quyi 16 bitda saqlanadi.</summary>
        private static int Port(uint raw) => (int)(((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF));
    }
}
