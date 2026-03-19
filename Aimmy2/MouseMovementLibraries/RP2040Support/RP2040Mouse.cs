using System.Runtime.InteropServices;

namespace Discord2.MouseMovementLibraries.RP2040Support
{
    internal readonly record struct RP2040MouseReport(
        int ReportId,
        int Buttons,
        int X,
        int Y,
        int Wheel,
        DateTime TimestampUtc
    );

    internal static class RP2040Mouse
    {
        public const ushort DefaultVid = 0x046D;
        public const ushort DefaultPid = 0xC53F;

        public const byte Left = 0x01;
        public const byte Right = 0x02;
        public const byte Middle = 0x04;
        public const byte Back = 0x08;
        public const byte Forward = 0x10;

        private static readonly object SyncRoot = new();
        private static CancellationTokenSource? readerCancellationTokenSource;
        private static Task? readerTask;
        private static bool isOpen;
        private static RP2040MouseReport latestReport;
        private static int accumulatedX;
        private static int accumulatedY;
        private static int accumulatedWheel;
        private static int latestButtons;

        public static bool IsOpen
        {
            get
            {
                lock (SyncRoot)
                {
                    return isOpen;
                }
            }
        }

        public static bool Open(ushort vid = DefaultVid, ushort pid = DefaultPid)
        {
            lock (SyncRoot)
            {
                if (isOpen)
                {
                    return true;
                }

                try
                {
                    if (!NativeMethods.HID_Open(vid, pid))
                    {
                        return false;
                    }
                }
                catch (DllNotFoundException)
                {
                    return false;
                }
                catch (EntryPointNotFoundException)
                {
                    return false;
                }

                latestReport = default;
                accumulatedX = 0;
                accumulatedY = 0;
                accumulatedWheel = 0;
                latestButtons = 0;

                readerCancellationTokenSource = new CancellationTokenSource();
                readerTask = Task.Run(() => ReadLoop(readerCancellationTokenSource.Token));
                isOpen = true;
                return true;
            }
        }

        public static void Close()
        {
            CancellationTokenSource? cts;
            Task? backgroundTask;

            lock (SyncRoot)
            {
                if (!isOpen)
                {
                    return;
                }

                cts = readerCancellationTokenSource;
                backgroundTask = readerTask;
                readerCancellationTokenSource = null;
                readerTask = null;
                isOpen = false;
            }

            try
            {
                cts?.Cancel();
                backgroundTask?.Wait(250);
            }
            catch
            {
                // Ignore cancellation and shutdown race exceptions.
            }
            finally
            {
                cts?.Dispose();
            }

            try
            {
                _ = NativeMethods.HID_ReleaseAll();
            }
            catch
            {
                // Best-effort shutdown.
            }

            try
            {
                NativeMethods.HID_Close();
            }
            catch
            {
                // Best-effort shutdown.
            }
        }

        public static bool Move(int x, int y)
        {
            if (!IsOpen)
            {
                return false;
            }

            try
            {
                return NativeMethods.Mouse_Move(x, y);
            }
            catch
            {
                return false;
            }
        }

        public static bool Wheel(int scroll, int pan = 0)
        {
            if (!IsOpen)
            {
                return false;
            }

            try
            {
                return NativeMethods.Mouse_Wheel(scroll, pan);
            }
            catch
            {
                return false;
            }
        }

        public static bool Press(byte button = Left)
        {
            if (!IsOpen)
            {
                return false;
            }

            try
            {
                return NativeMethods.Mouse_Press(button);
            }
            catch
            {
                return false;
            }
        }

        public static bool Release(byte button = Left)
        {
            if (!IsOpen)
            {
                return false;
            }

            try
            {
                return NativeMethods.Mouse_Release(button);
            }
            catch
            {
                return false;
            }
        }

        public static bool TryGetLatestReport(out RP2040MouseReport report)
        {
            lock (SyncRoot)
            {
                report = latestReport;
                return latestReport.TimestampUtc != DateTime.MinValue;
            }
        }

        public static bool TryDequeueInputForAim(out int x, out int y, out int buttons, out int wheel)
        {
            lock (SyncRoot)
            {
                x = accumulatedX;
                y = accumulatedY;
                wheel = accumulatedWheel;
                buttons = latestButtons;

                accumulatedX = 0;
                accumulatedY = 0;
                accumulatedWheel = 0;

                return x != 0 || y != 0 || wheel != 0;
            }
        }

        private static void ReadLoop(CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[64];

            while (!cancellationToken.IsCancellationRequested)
            {
                int readSize;
                try
                {
                    readSize = NativeMethods.HID_Read(buffer, buffer.Length);
                }
                catch
                {
                    break;
                }

                if (readSize <= 0)
                {
                    Thread.Sleep(1);
                    continue;
                }

                bool parsed;
                int reportId;
                int buttons;
                int x;
                int y;
                int wheel;

                try
                {
                    parsed = NativeMethods.HID_ParseMouseReport(buffer, readSize, out reportId, out buttons, out x, out y, out wheel);
                }
                catch
                {
                    parsed = false;
                    reportId = 0;
                    buttons = 0;
                    x = 0;
                    y = 0;
                    wheel = 0;
                }

                if (!parsed)
                {
                    continue;
                }

                lock (SyncRoot)
                {
                    latestReport = new RP2040MouseReport(
                        reportId,
                        buttons,
                        x,
                        y,
                        wheel,
                        DateTime.UtcNow
                    );
                    accumulatedX += x;
                    accumulatedY += y;
                    accumulatedWheel += wheel;
                    latestButtons = buttons;
                }
            }
        }

        private static class NativeMethods
        {
            private const string LibraryName = "rp2040_host_dll";

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool HID_Open(ushort vid, ushort pid);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void HID_Close();

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool HID_ReleaseAll();

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool Mouse_Move(int x, int y);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool Mouse_Wheel(int scroll, int pan);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool Mouse_Press(byte button);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool Mouse_Release(byte button);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int HID_Read([Out] byte[] buffer, int bufferSize);

            [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool HID_ParseMouseReport(
                [In] byte[] data,
                int dataSize,
                out int reportId,
                out int buttons,
                out int x,
                out int y,
                out int wheel
            );
        }
    }
}
