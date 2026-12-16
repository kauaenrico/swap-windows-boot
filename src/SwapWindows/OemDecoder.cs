using System;
using System.Text;

namespace SwapWindows
{
    /// <summary>
    /// A saída do bcdedit usa a codepage OEM do console (p.ex. 850), não UTF-8.
    /// Decodificar com a codepage errada corrompe acentos ("descrição" vira "descri‡Æo").
    /// </summary>
    public static class OemDecoder
    {
        /// <summary>Codepage OEM do sistema atual (via GetOEMCP).</summary>
        public static int GetSystemOemCodePage()
        {
            try
            {
                return (int)NativeMethods.GetOEMCP();
            }
            catch (Exception)
            {
                return Console.OutputEncoding.CodePage;
            }
        }

        public static Encoding GetEncoding(int codePage)
        {
            try
            {
                return Encoding.GetEncoding(codePage);
            }
            catch (Exception)
            {
                return Encoding.Default;
            }
        }

        public static string Decode(byte[] bytes, int codePage)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return string.Empty;
            }

            return GetEncoding(codePage).GetString(bytes).TrimStart('﻿');
        }

        /// <summary>Decodifica com a codepage OEM do sistema.</summary>
        public static string Decode(byte[] bytes)
        {
            return Decode(bytes, GetSystemOemCodePage());
        }
    }
}
