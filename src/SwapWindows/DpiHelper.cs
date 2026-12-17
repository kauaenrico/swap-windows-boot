using System;
using System.Drawing;
using System.Windows.Forms;

namespace SwapWindows
{
    internal static class DpiHelper
    {
        /// <summary>
        /// O WinForms só aplica a escala de DPI (AutoScaleMode.Dpi) uma vez, na primeira exibição do formulário.
        /// Controles criados depois (ao reconstruir a janela) chegam com tamanhos/margens em pixels de 96 dpi
        /// e precisam ser escalados à mão; antes da primeira exibição isso NÃO deve ser feito (o formulário escala).
        /// </summary>
        public static void ScaleIfShown(Form form, Control controle)
        {
            if (!form.IsHandleCreated)
            {
                return;
            }

            float fator = form.DeviceDpi / 96f;
            if (Math.Abs(fator - 1f) > 0.01f)
            {
                controle.Scale(new SizeF(fator, fator));
            }
        }
    }
}
