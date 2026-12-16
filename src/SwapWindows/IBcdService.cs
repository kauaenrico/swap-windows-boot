using System;
using System.Collections.Generic;
using System.Linq;

namespace SwapWindows
{
    /// <summary>Falha ao executar o bcdedit/shutdown. A mensagem já está pronta para uma MessageBox.</summary>
    public sealed class BcdException : Exception
    {
        public BcdException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Entradas de boot encontradas e o GUID real do Windows em execução.</summary>
    public sealed class BcdState
    {
        public BcdState(IReadOnlyList<BootEntry> entries, string currentId)
        {
            Entries = entries ?? new List<BootEntry>();
            CurrentId = currentId;
        }

        public IReadOnlyList<BootEntry> Entries { get; }

        /// <summary>GUID real de <c>{current}</c>, ou null se não foi possível identificar.</summary>
        public string CurrentId { get; }

        public bool IsCurrent(BootEntry entry)
        {
            return entry != null
                && entry.Source == BootEntrySource.Bcd
                && CurrentId != null
                && string.Equals(entry.Id, CurrentId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Entradas para as quais faz sentido reiniciar (todas menos o Windows atual).</summary>
        public IReadOnlyList<BootEntry> Others
        {
            get { return Entries.Where(e => !IsCurrent(e)).ToList(); }
        }
    }

    public interface IBcdService
    {
        /// <summary>Lista as entradas de Windows e identifica a atual. Lança <see cref="BcdException"/> se o bcdedit falhar.</summary>
        BcdState Load();

        /// <summary>
        /// Define o próximo boot (ou o padrão, se <paramref name="permanent"/>) e reinicia o PC.
        /// Se qualquer bcdedit falhar, lança <see cref="BcdException"/> e NÃO reinicia.
        /// </summary>
        void RestartInto(BootEntry entry, bool permanent);
    }
}
