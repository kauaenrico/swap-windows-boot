using System.Runtime.InteropServices;

namespace SwapWindows
{
    internal static class NativeMethods
    {
        /// <summary>Codepage OEM do sistema (a usada pelos programas de console, p.ex. 850 ou 437).</summary>
        [DllImport("kernel32.dll")]
        internal static extern uint GetOEMCP();
    }
}
