using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SwapWindows
{
    /// <summary>
    /// Interpreta a saída textual do bcdedit (<c>/enum ... /v</c>), em qualquer idioma que use os
    /// mesmos separadores. Classe pura: sem UI, sem processos, sem I/O.
    /// </summary>
    /// <remarks>
    /// Formato: cada bloco tem um título, uma linha de traços e linhas "chave   valor".
    /// Só o rótulo do identificador e o da descrição são traduzidos (identifier/identificador,
    /// description/descrição); as demais chaves (device, path, winpe...) não são.
    /// </remarks>
    public static class BcdParser
    {
        private const RegexOptions Opcoes = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static readonly Regex LinhaDeTracos = new Regex(@"^\s*-{3,}\s*$", RegexOptions.CultureInvariant);

        // chave = primeiro token; valor = resto da linha (opcional, p.ex. linhas de continuação só com um GUID).
        private static readonly Regex ChaveValor =
            new Regex(@"^\s*(?<chave>\S+)(?:\s+(?<valor>.*?))?\s*$", RegexOptions.CultureInvariant);

        private static readonly Regex ChaveIdentificador =
            new Regex(@"^(identifier|identificador|identificateur|bezeichner)$", Opcoes);

        // "description", "descrição" e também a forma corrompida por codepage errada ("descri‡Æo").
        private static readonly Regex ChaveDescricao = new Regex(@"^(descri\S*|beschreibung)$", Opcoes);

        private static readonly Regex ChaveDevice = new Regex(@"^(device|dispositivo)$", Opcoes);
        private static readonly Regex ChaveCaminho = new Regex(@"^(path|caminho)$", Opcoes);
        private static readonly Regex ChaveWinPe = new Regex(@"^winpe$", Opcoes);
        private static readonly Regex ValorVerdadeiro = new Regex(@"^(yes|sim|ja|oui|si|sí|true|1)$", Opcoes);

        private static readonly Regex PadraoGuid =
            new Regex(@"^\{[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\}\z", Opcoes);

        /// <summary>Verdadeiro se <paramref name="valor"/> é um GUID com chaves (aliases como {current} não são).</summary>
        public static bool IsValidGuid(string valor)
        {
            return valor != null && PadraoGuid.IsMatch(valor);
        }

        /// <summary>
        /// Extrai as entradas da saída do bcdedit. Blocos sem identificador em formato de GUID
        /// são ignorados; entradas repetidas (mesmo GUID) aparecem uma só vez; a ordem original é mantida.
        /// </summary>
        public static IReadOnlyList<BootEntry> Parse(string saida)
        {
            var entradas = new List<BootEntry>();
            if (string.IsNullOrWhiteSpace(saida))
            {
                return entradas;
            }

            string[] linhas = saida.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var bloco = new List<string>();

            for (int i = 0; i < linhas.Length; i++)
            {
                if (EhTitulo(linhas, i))
                {
                    AdicionarBloco(bloco, entradas, vistos);
                    bloco.Clear();
                    i++; // pula a linha de traços
                    continue;
                }

                bloco.Add(linhas[i]);
            }

            AdicionarBloco(bloco, entradas, vistos);
            return entradas;
        }

        private static bool EhTitulo(string[] linhas, int i)
        {
            return i + 1 < linhas.Length
                && linhas[i].Trim().Length > 0
                && !LinhaDeTracos.IsMatch(linhas[i])
                && LinhaDeTracos.IsMatch(linhas[i + 1]);
        }

        private static void AdicionarBloco(List<string> bloco, List<BootEntry> entradas, HashSet<string> vistos)
        {
            string id = null;
            string descricao = null;
            string device = null;
            string caminho = null;
            bool winPe = false;

            foreach (string linha in bloco)
            {
                Match m = ChaveValor.Match(linha);
                if (!m.Success)
                {
                    continue;
                }

                string chave = m.Groups["chave"].Value;
                string valor = m.Groups["valor"].Success ? m.Groups["valor"].Value.Trim() : string.Empty;

                if (id == null && ChaveIdentificador.IsMatch(chave))
                {
                    id = valor;
                }
                else if (string.IsNullOrEmpty(descricao) && ChaveDescricao.IsMatch(chave))
                {
                    descricao = valor;
                }
                else if (device == null && ChaveDevice.IsMatch(chave))
                {
                    device = valor;
                }
                else if (caminho == null && ChaveCaminho.IsMatch(chave))
                {
                    caminho = valor;
                }
                else if (ChaveWinPe.IsMatch(chave))
                {
                    winPe = ValorVerdadeiro.IsMatch(valor);
                }
            }

            if (!IsValidGuid(id) || !vistos.Add(id))
            {
                return;
            }

            string nome = string.IsNullOrWhiteSpace(descricao) ? id : descricao;
            entradas.Add(new BootEntry(id, nome, device, caminho, winPe));
        }
    }
}
