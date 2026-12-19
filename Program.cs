using System;
using System.IO;
using System.Windows.Forms;
using YMH219_Chatbot.Forms;

namespace YMH219_Chatbot
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            var form = new MainForm();

            if (args.Length > 0 && args[0] == "--capture-screenshots")
            {
                string outDir = args.Length > 1
                    ? args[1]
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screenshots");
                form.CaptureVerificationScreenshots(outDir);
                return;
            }

            Application.Run(form);
        }
    }
}
