using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SwapWindows
{
    /// <summary>
    /// Executa <c>bcdedit.exe</c> e <c>shutdown.exe</c> a partir da pasta do sistema, sem janela e sem shell.
    /// Qualquer outro programa é recusado: o SwapWindows só chama essas duas ferramentas.
    /// </summary>
    public sealed class ProcessRunner : IProcessRunner
    {
        private static readonly string[] Permitidos = { "bcdedit.exe", "shutdown.exe" };

        private readonly int timeoutMs;

        public ProcessRunner(int timeoutMs = 30000)
        {
            this.timeoutMs = timeoutMs;
        }

        public ProcessResult Run(string fileName, string arguments)
        {
            if (Array.IndexOf(Permitidos, (fileName ?? string.Empty).ToLowerInvariant()) < 0)
            {
                throw new InvalidOperationException("Programa não permitido: " + fileName);
            }

            var info = new ProcessStartInfo(Path.Combine(PastaDoSistema(), fileName), arguments ?? string.Empty)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Environment.SystemDirectory
            };

            using (Process processo = Process.Start(info))
            {
                if (processo == null)
                {
                    throw new InvalidOperationException("Não foi possível iniciar " + fileName + ".");
                }

                // Lê os bytes crus (a decodificação usa a codepage OEM) e as duas saídas em paralelo,
                // para que nenhum buffer encha e trave o processo.
                Task<byte[]> saida = LerTudo(processo.StandardOutput.BaseStream);
                Task<byte[]> erro = LerTudo(processo.StandardError.BaseStream);

                if (!processo.WaitForExit(timeoutMs))
                {
                    try
                    {
                        processo.Kill();
                    }
                    catch (Exception)
                    {
                        // o processo pode ter terminado entre o timeout e o Kill
                    }

                    throw new TimeoutException(fileName + " não respondeu em " + (timeoutMs / 1000) + " segundos.");
                }

                processo.WaitForExit();
                int codepage = OemDecoder.GetSystemOemCodePage();
                return new ProcessResult(
                    processo.ExitCode,
                    OemDecoder.Decode(saida.Result, codepage),
                    OemDecoder.Decode(erro.Result, codepage));
            }
        }

        private static Task<byte[]> LerTudo(Stream stream)
        {
            return Task.Run(() =>
            {
                using (var memoria = new MemoryStream())
                {
                    stream.CopyTo(memoria);
                    return memoria.ToArray();
                }
            });
        }

        private static string PastaDoSistema()
        {
            // Um processo de 32 bits num Windows de 64 bits veria System32 redirecionada para SysWOW64.
            if (!Environment.Is64BitProcess && Environment.Is64BitOperatingSystem)
            {
                string windir = Environment.GetEnvironmentVariable("windir") ?? @"C:\Windows";
                return Path.Combine(windir, "Sysnative");
            }

            return Environment.SystemDirectory;
        }
    }
}
