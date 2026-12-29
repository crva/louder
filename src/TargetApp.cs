using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

namespace Louder
{
    class TargetApp
    {
        static readonly int OwnProcessId = Process.GetCurrentProcess().Id;

        public readonly string Name;
        public readonly Bitmap Icon;
        volatile int rootId;
        string label;

        TargetApp(string name, int rootId)
        {
            Name = name;
            label = name;
            this.rootId = rootId;
            Icon = AppIcon.Get(rootId);
        }

        public static List<TargetApp> FindAll()
        {
            var apps = new List<TargetApp>();
            var tree = new ProcessTree();
            foreach (AudioSession session in AudioSession.GetAll())
            {
                string name = tree.GetName(session.ProcessId);
                if (session.ProcessId == 0 || name == null) continue;

                int root = tree.FindRoot(session.ProcessId);
                if (IsSelectable(tree, root) && !apps.Exists(app => app.rootId == root)) apps.Add(new TargetApp(name, root));
            }

            foreach (TargetApp app in apps)
            {
                if (apps.FindAll(other => other.Name == app.Name).Count > 1) app.label = app.Name + " (" + app.rootId + ")";
            }
            apps.Sort((a, b) => string.Compare(a.label, b.label, StringComparison.CurrentCultureIgnoreCase));
            return apps;
        }

        public bool IsSameAs(TargetApp other)
        {
            return other != null && Name == other.Name && rootId == other.rootId;
        }

        // Finds the app again if it has restarted.
        public int? FindRootProcessId()
        {
            var tree = new ProcessTree();
            if (tree.GetName(rootId) == Name) return rootId;

            foreach (AudioSession session in AudioSession.GetAll())
            {
                if (tree.GetName(session.ProcessId) != Name) continue;
                int root = tree.FindRoot(session.ProcessId);
                if (!IsSelectable(tree, root)) continue;
                rootId = root;
                return root;
            }
            return null;
        }

        // Covers the whole process tree, like the audio capture does.
        public int SetChannelVolume(float volume, out bool changed)
        {
            changed = false;
            int found = 0;
            var tree = new ProcessTree();
            foreach (AudioSession session in AudioSession.GetAll())
            {
                if (!tree.IsInTree(session.ProcessId, rootId)) continue;
                found++;
                changed |= session.SetChannelVolume(volume);
            }
            return found;
        }

        public override string ToString()
        {
            return label;
        }

        // Boosting a parent of this process would capture its own output and cause feedback.
        static bool IsSelectable(ProcessTree tree, int root)
        {
            return !tree.IsInTree(OwnProcessId, root);
        }
    }
}
