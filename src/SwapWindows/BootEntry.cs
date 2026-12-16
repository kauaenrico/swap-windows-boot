namespace SwapWindows
{
    /// <summary>De onde vem a entrada de boot.</summary>
    public enum BootEntrySource
    {
        /// <summary>Entrada do BCD atual (<c>bcdedit /enum osloader</c>).</summary>
        Bcd,

        /// <summary>Entrada de firmware (<c>bcdedit /enum firmware</c>): outro bootloader em outra EFI.</summary>
        Firmware
    }

    /// <summary>Uma entrada de boot reconhecida na saída do bcdedit.</summary>
    public sealed class BootEntry
    {
        public BootEntry(
            string id,
            string nome,
            string device = null,
            string path = null,
            bool isWinPE = false,
            BootEntrySource source = BootEntrySource.Bcd)
        {
            Id = id;
            Nome = nome;
            Device = device;
            Path = path;
            IsWinPE = isWinPE;
            Source = source;
        }

        /// <summary>GUID com chaves, por exemplo <c>{11111111-2222-3333-4444-555555555555}</c>.</summary>
        public string Id { get; }

        /// <summary>Descrição do BCD (ou o próprio GUID quando a descrição não existe).</summary>
        public string Nome { get; }

        /// <summary>Valor do campo <c>device</c>, quando presente.</summary>
        public string Device { get; }

        /// <summary>Valor do campo <c>path</c>, quando presente.</summary>
        public string Path { get; }

        /// <summary>Verdadeiro para entradas com <c>winpe Yes</c> (ambiente de recuperação, não é um Windows "normal").</summary>
        public bool IsWinPE { get; }

        public BootEntrySource Source { get; }

        public BootEntry WithSource(BootEntrySource source)
        {
            return new BootEntry(Id, Nome, Device, Path, IsWinPE, source);
        }

        public override string ToString()
        {
            return Nome + " " + Id;
        }
    }
}
