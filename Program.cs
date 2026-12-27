using System;
using System.Threading;
using System.Windows.Forms;

namespace Tembr
{
    static class Program
    {
        const string MutexName = "Tembr_SingleInstance";
        const string SignalName = "Tembr_ShowWindow";

        [STAThread]
        static void Main(string[] args)
        {
            bool tray = Array.IndexOf(args, "--tray") >= 0;
            if (!tray && Store.IsPackaged && Store.StartedAtLogon()) tray = true;     // автозапуск версії з магазину — одразу в трей
            bool handover = Array.IndexOf(args, "--handover") >= 0;
            bool updated = Array.IndexOf(args, "--updated") >= 0;
            bool installed = Array.IndexOf(args, "--installed") >= 0;
            bool created;
            using (var mutex = new Mutex(true, MutexName, out created))
            {
                if (!created && handover)
                {
                    // Після оновлення чекаємо, доки стара копія закриється
                    try { created = mutex.WaitOne(15000); }
                    catch (AbandonedMutexException) { created = true; }
                }
                if (!created)
                {
                    // Програма вже працює: просимо її показати вікно налаштувань
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(SignalName)) ev.Set();
                    }
                    catch
                    {
                        MessageBox.Show("Тембр уже працює. Його значок — біля годинника.", "Тембр",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;
                }
                bool createdNew;
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName, out createdNew))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new App(tray, updated, installed, signal));
                }
            }
        }
    }
}
