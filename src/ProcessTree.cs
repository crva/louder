using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Louder
{
    class ProcessTree
    {
        const uint ProcessSnapshot = 2;
        static readonly IntPtr InvalidHandle = new IntPtr(-1);

        readonly Dictionary<int, ProcessEntry> processes = new Dictionary<int, ProcessEntry>();

        public ProcessTree()
        {
            IntPtr snapshot = CreateToolhelp32Snapshot(ProcessSnapshot, 0);
            if (snapshot == InvalidHandle) throw new Win32Exception();
            try
            {
                var entry = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
                for (bool found = Process32First(snapshot, ref entry); found; found = Process32Next(snapshot, ref entry))
                {
                    processes[entry.ProcessId] = entry;
                }
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        public string GetName(int processId)
        {
            ProcessEntry entry;
            return processes.TryGetValue(processId, out entry) ? Path.GetFileNameWithoutExtension(entry.FileName) : null;
        }

        // Multi-process apps play audio from a child: the root is the topmost ancestor with the same name.
        public int FindRoot(int processId)
        {
            string name = GetName(processId);
            int root = processId;
            foreach (int ancestor in GetAncestors(processId))
            {
                if (GetName(ancestor) != name) break;
                root = ancestor;
            }
            return root;
        }

        public bool IsInTree(int processId, int rootId)
        {
            return processId == rootId || GetAncestors(processId).Contains(rootId);
        }

        List<int> GetAncestors(int processId)
        {
            var ancestors = new List<int>();
            ProcessEntry entry;
            while (processes.TryGetValue(processId, out entry))
            {
                processId = entry.ParentProcessId;
                if (processId == 0 || ancestors.Contains(processId)) break;
                ancestors.Add(processId);
            }
            return ancestors;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ProcessEntry
        {
            public int Size;
            public int Usage;
            public int ProcessId;
            public IntPtr DefaultHeapId;
            public int ModuleId;
            public int Threads;
            public int ParentProcessId;
            public int BasePriority;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string FileName;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint flags, int processId);

        [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode)]
        static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode)]
        static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
    }
}
