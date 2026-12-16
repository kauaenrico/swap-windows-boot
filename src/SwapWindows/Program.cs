using System;
using System.Windows.Forms;

namespace SwapWindows
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var servico = new BcdService(new ProcessRunner());
            BcdState estado;
            try
            {
                estado = servico.Load();
            }
            catch (BcdException ex)
            {
                MessageBox.Show(ex.Message, "SwapWindows", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Application.Run(new MainForm(servico, estado, Config.Load(Config.CaminhoPadrao)));
        }
    }
}
