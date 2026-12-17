using System;
using System.Collections.Generic;
using System.Linq;

namespace SwapWindows
{
    /// <summary>Decide o texto de cada entrada: apelido (config.json) &gt; descrição do BCD &gt; GUID.</summary>
    public static class EntryNaming
    {
        public const string SufixoFirmware = " (via firmware)";

        /// <summary>
        /// Nomes na mesma ordem de <paramref name="entries"/>. Entradas de firmware ganham o sufixo
        /// "(via firmware)"; nomes repetidos são desambiguados com os 8 primeiros caracteres do GUID.
        /// </summary>
        public static IReadOnlyList<string> ResolveNames(IReadOnlyList<BootEntry> entries, Config config)
        {
            var bases = new List<string>(entries.Count);
            foreach (BootEntry entry in entries)
            {
                bases.Add(NomeBase(entry, config));
            }

            var nomes = new List<string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                string nome = bases[i];
                bool repetido = bases.Count(b => string.Equals(b, nome, StringComparison.OrdinalIgnoreCase)) > 1;
                nomes.Add(repetido ? nome + " [" + ShortId(entries[i].Id) + "]" : nome);
            }

            return nomes;
        }

        private static string NomeBase(BootEntry entry, Config config)
        {
            string apelido = config == null ? null : config.GetAlias(entry.Id);
            string nome = string.IsNullOrWhiteSpace(apelido) ? entry.Nome : apelido;
            return entry.Source == BootEntrySource.Firmware ? nome + SufixoFirmware : nome;
        }

        /// <summary>Primeiros 8 caracteres do GUID, sem chaves.</summary>
        public static string ShortId(string id)
        {
            string limpo = (id ?? string.Empty).Trim('{', '}');
            return limpo.Length > 8 ? limpo.Substring(0, 8) : limpo;
        }
    }
}
