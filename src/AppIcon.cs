using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Louder
{
    static class AppIcon
    {
        const uint QueryLimitedInformation = 0x1000;

        static readonly Bitmap Fallback = SystemIcons.Application.ToBitmap();
        static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();

        public static Bitmap Get(int processId)
        {
            string path = GetExecutablePath(processId);
            if (path == null) return Fallback;

            Bitmap icon;
            if (!Cache.TryGetValue(path, out icon)) Cache[path] = icon = Load(path);
            return icon;
        }

        static Bitmap Load(string path)
        {
            try
            {
                using (Icon icon = Icon.ExtractAssociatedIcon(path)) return icon.ToBitmap();
            }
            catch (ArgumentException)
            {
                return Fallback;
            }
            catch (IOException)
            {
                return Fallback;
            }
        }

        static string GetExecutablePath(int processId)
        {
            IntPtr process = OpenProcess(QueryLimitedInformation, false, processId);
            if (process == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(1024);
                int length = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
            }
            finally
            {
                CloseHandle(process);
            }
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
    }
}
