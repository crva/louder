using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Louder")]
[assembly: AssemblyProduct("Louder")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace Louder
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool isFirstInstance;
            using (new Mutex(true, "Louder", out isFirstInstance))
            {
                if (!isFirstInstance)
                {
                    MessageBox.Show("Louder is already running.", "Louder");
                    return;
                }

                Application.EnableVisualStyles();
                using (var form = new MainForm()) Application.Run(form);
            }
        }
    }
}
