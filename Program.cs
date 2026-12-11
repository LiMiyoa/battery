using System;
using System.Windows.Forms;

namespace WirelessBatteryMonitor
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            ApplicationContext context = new ApplicationContext();

            MainForm mainForm = new MainForm(context);

            mainForm.Show();

            Application.Run(context);
        }
    }
}
