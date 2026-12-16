using System;
using System.IO;
using System.Text;

namespace SwapWindows.Tests
{
    /// <summary>Lê os arquivos de tests/fixtures (copiados para a pasta de saída dos testes).</summary>
    internal static class Fixture
    {
        public static string Read(string nome)
        {
            string caminho = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", nome);
            // Normaliza para LF: o git pode entregar CRLF ou LF conforme o sistema.
            return File.ReadAllText(caminho, new UTF8Encoding(false)).Replace("\r\n", "\n");
        }
    }
}
