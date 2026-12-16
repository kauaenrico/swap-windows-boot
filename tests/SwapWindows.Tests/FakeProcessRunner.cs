using System;
using System.Collections.Generic;

namespace SwapWindows.Tests
{
    /// <summary>
    /// Dublê do <see cref="IProcessRunner"/>: devolve respostas pré-configuradas por "programa argumentos"
    /// e registra todas as chamadas. Comandos sem resposta configurada falham (código 1).
    /// </summary>
    internal sealed class FakeProcessRunner : IProcessRunner
    {
        private readonly Dictionary<string, ProcessResult> respostas =
            new Dictionary<string, ProcessResult>(StringComparer.Ordinal);

        private readonly HashSet<string> quebram = new HashSet<string>(StringComparer.Ordinal);

        public List<string> Chamadas { get; } = new List<string>();

        public FakeProcessRunner Responde(string programa, string argumentos, string stdout, int codigo = 0, string stderr = "")
        {
            respostas[programa + " " + argumentos] = new ProcessResult(codigo, stdout, stderr);
            return this;
        }

        /// <summary>Faz o runner lançar exceção (p.ex. bcdedit.exe inexistente) neste comando.</summary>
        public FakeProcessRunner Quebra(string programa, string argumentos)
        {
            quebram.Add(programa + " " + argumentos);
            return this;
        }

        public ProcessResult Run(string fileName, string arguments)
        {
            string chave = fileName + " " + arguments;
            Chamadas.Add(chave);

            if (quebram.Contains(chave))
            {
                throw new InvalidOperationException("falha simulada em " + chave);
            }

            ProcessResult resultado;
            return respostas.TryGetValue(chave, out resultado)
                ? resultado
                : new ProcessResult(1, string.Empty, "sem resposta configurada para: " + chave);
        }
    }
}
