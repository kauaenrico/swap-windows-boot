namespace SwapWindows
{
    /// <summary>Resultado de um processo já finalizado.</summary>
    public sealed class ProcessResult
    {
        public ProcessResult(int exitCode, string stdOut, string stdErr)
        {
            ExitCode = exitCode;
            StdOut = stdOut ?? string.Empty;
            StdErr = stdErr ?? string.Empty;
        }

        public int ExitCode { get; }

        public string StdOut { get; }

        public string StdErr { get; }

        public bool Success
        {
            get { return ExitCode == 0; }
        }
    }

    /// <summary>
    /// Executa um programa do sistema e devolve código de saída e saídas já decodificadas.
    /// Existe para que o <see cref="BcdService"/> possa ser testado com um dublê.
    /// </summary>
    public interface IProcessRunner
    {
        ProcessResult Run(string fileName, string arguments);
    }
}
