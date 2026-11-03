using System;
using System.Windows.Forms;

namespace PipetWarna
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Store.Load();
            Loc.Init();
            MainForm main = null;
            using (var splash = new SplashForm())
            {
                splash.Ready += () => { main = new MainForm(); };
                Application.Run(splash);
            }
            if (main == null) main = new MainForm();
            Application.Run(main);
        }
    }
}
