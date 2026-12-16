using System;
using System.Collections.Generic;
using System.Linq;

namespace SwapWindows
{
    /// <summary>
    /// Fala com o bcdedit.exe e o shutdown.exe (através de <see cref="IProcessRunner"/>).
    /// Todo comando tem o código de saída conferido; se for diferente de 0, nada é reiniciado.
    /// </summary>
    public sealed class BcdService : IBcdService
    {
        internal const string Bcdedit = "bcdedit.exe";
        internal const string Shutdown = "shutdown.exe";

        // Descrição gravada na NVRAM pelo instalador do Windows (não é traduzida).
        private const string DescricaoBootManagerWindows = "Windows Boot Manager";

        private readonly IProcessRunner runner;

        public BcdService(IProcessRunner runner)
        {
            if (runner == null)
            {
                throw new ArgumentNullException("runner");
            }

            this.runner = runner;
        }

        public BcdState Load()
        {
            // 1) Todas as entradas de Windows do BCD atual (sem o ambiente de recuperação).
            string osloader = ExecutarOuFalhar(Bcdedit, "/enum osloader /v").StdOut;
            List<BootEntry> entradas = BcdParser.Parse(osloader).Where(e => !e.IsWinPE).ToList();

            // 2) GUID real do Windows atual ({current} só vira GUID com /v).
            string saidaAtual = ExecutarOuFalhar(Bcdedit, "/enum {current} /v").StdOut;
            BootEntry atual = BcdParser.Parse(saidaAtual).FirstOrDefault();
            string idAtual = atual == null ? null : atual.Id;

            if (atual != null && !atual.IsWinPE && !entradas.Any(e => MesmoId(e.Id, atual.Id)))
            {
                entradas.Insert(0, atual);
            }

            // 3) Só uma entrada no BCD: o outro Windows pode ter o bootloader em outra EFI.
            if (entradas.Count <= 1)
            {
                entradas.AddRange(CarregarEntradasDeFirmware(entradas));
            }

            return new BcdState(entradas, idAtual);
        }

        public void RestartInto(BootEntry entry, bool permanent)
        {
            if (entry == null)
            {
                throw new ArgumentNullException("entry");
            }

            if (!BcdParser.IsValidGuid(entry.Id))
            {
                throw new BcdException("Identificador de boot inválido: " + entry.Id);
            }

            if (entry.Source == BootEntrySource.Firmware)
            {
                if (permanent)
                {
                    throw new BcdException(
                        "Entradas \"via firmware\" só podem ser usadas no próximo boot. "
                        + "Desmarque \"Definir como padrão (permanente)\" e tente de novo.");
                }

                ExecutarOuFalhar(Bcdedit, "/set \"{fwbootmgr}\" bootsequence " + entry.Id);
            }
            else if (permanent)
            {
                ExecutarOuFalhar(Bcdedit, "/default " + entry.Id);
            }
            else
            {
                ExecutarOuFalhar(Bcdedit, "/bootsequence " + entry.Id);
            }

            // Só chega aqui se o bcdedit terminou com código 0.
            try
            {
                ExecutarOuFalhar(Shutdown, "/r /t 0");
            }
            catch (BcdException ex)
            {
                // O BCD já foi alterado e o PC não reiniciou: desfaz o "próximo boot" para o usuário
                // não cair no Windows errado numa reinicialização manual (o permanente só dá para avisar).
                throw new BcdException(ex.Message + Environment.NewLine + Environment.NewLine + DesfazerAlteracao(entry, permanent));
            }
        }

        private string DesfazerAlteracao(BootEntry entry, bool permanent)
        {
            if (permanent)
            {
                return "Atenção: o Windows padrão já foi alterado para \"" + entry.Nome + "\" (bcdedit /default). "
                    + "Para voltar, use: bcdedit /default {GUID do Windows anterior}";
            }

            string alvo = entry.Source == BootEntrySource.Firmware ? "{fwbootmgr}" : "{bootmgr}";
            ProcessResult r = Tentar(Bcdedit, "/deletevalue " + alvo + " bootsequence");
            return r != null && r.Success
                ? "O próximo boot que havia sido definido foi desfeito."
                : "Atenção: o próximo boot já foi definido para este Windows e não pôde ser desfeito automaticamente. "
                    + "Para desfazer: bcdedit /deletevalue " + alvo + " bootsequence";
        }

        private List<BootEntry> CarregarEntradasDeFirmware(List<BootEntry> jaConhecidas)
        {
            var resultado = new List<BootEntry>();

            // Em BIOS legado (ou sem acesso ao firmware) o comando falha: não é erro, só não há entradas extras.
            ProcessResult firmware = Tentar(Bcdedit, "/enum firmware /v");
            if (firmware == null || !firmware.Success)
            {
                return resultado;
            }

            // O Windows atual também aparece no firmware; descarta o que estiver na mesma partição EFI do {bootmgr}.
            string deviceBootmgr = ObterDeviceDoBootmgr();

            var ids = new HashSet<string>(jaConhecidas.Select(e => e.Id), StringComparer.OrdinalIgnoreCase);
            var locais = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (BootEntry entrada in BcdParser.Parse(firmware.StdOut))
            {
                if (!string.Equals(entrada.Nome.Trim(), DescricaoBootManagerWindows, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (ids.Contains(entrada.Id))
                {
                    continue;
                }

                if (deviceBootmgr != null && entrada.Device != null
                    && string.Equals(entrada.Device, deviceBootmgr, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if ((entrada.Device != null || entrada.Path != null)
                    && !locais.Add((entrada.Device ?? string.Empty) + "|" + (entrada.Path ?? string.Empty)))
                {
                    continue; // duas entradas de NVRAM apontando para o mesmo arquivo
                }

                resultado.Add(entrada.WithSource(BootEntrySource.Firmware));
            }

            return resultado;
        }

        private string ObterDeviceDoBootmgr()
        {
            ProcessResult r = Tentar(Bcdedit, "/enum {bootmgr} /v");
            if (r == null || !r.Success)
            {
                return null;
            }

            BootEntry bootmgr = BcdParser.Parse(r.StdOut).FirstOrDefault();
            return bootmgr == null ? null : bootmgr.Device;
        }

        private ProcessResult Tentar(string programa, string argumentos)
        {
            try
            {
                return runner.Run(programa, argumentos);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private ProcessResult ExecutarOuFalhar(string programa, string argumentos)
        {
            ProcessResult resultado;
            try
            {
                resultado = runner.Run(programa, argumentos);
            }
            catch (Exception ex)
            {
                throw new BcdException(
                    "Não foi possível executar \"" + programa + " " + argumentos + "\": " + ex.Message);
            }

            if (resultado == null || !resultado.Success)
            {
                throw new BcdException(MontarMensagemDeFalha(programa, argumentos, resultado));
            }

            return resultado;
        }

        private static string MontarMensagemDeFalha(string programa, string argumentos, ProcessResult r)
        {
            string mensagem = "O comando \"" + programa + " " + argumentos + "\" falhou";
            if (r == null)
            {
                return mensagem + ".";
            }

            mensagem += " (código de saída " + r.ExitCode + ").";
            string detalhe = (r.StdErr.Trim() + Environment.NewLine + r.StdOut.Trim()).Trim();
            if (detalhe.Length > 0)
            {
                mensagem += Environment.NewLine + Environment.NewLine + detalhe;
            }

            return mensagem;
        }

        private static bool MesmoId(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
