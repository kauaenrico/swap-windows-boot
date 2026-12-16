using System.Linq;
using Xunit;

namespace SwapWindows.Tests
{
    public class BcdServiceTests
    {
        private const string IdA = "{11111111-2222-3333-4444-555555555555}";
        private const string IdB = "{66666666-7777-8888-9999-aaaaaaaaaaaa}";
        private const string IdFirmwareOutro = "{aaaaaaaa-0000-0000-0000-000000000002}";

        private const string Osloader = "/enum osloader /v";
        private const string Atual = "/enum {current} /v";
        private const string Firmware = "/enum firmware /v";
        private const string BootMgr = "/enum {bootmgr} /v";

        private static BootEntry EntradaBcd(string id)
        {
            return new BootEntry(id, "Windows");
        }

        private static BootEntry EntradaFirmware(string id)
        {
            return new BootEntry(id, "Windows Boot Manager", source: BootEntrySource.Firmware);
        }

        // ---------------------------------------------------------------- Load

        [Fact]
        public void Load_DuasEntradas_NaoConsultaOFirmware()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-ptbr-2.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-ptbr.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Equal(new[] { IdA, IdB }, estado.Entries.Select(e => e.Id).ToArray());
            Assert.Equal(IdA, estado.CurrentId);
            Assert.True(estado.IsCurrent(estado.Entries[0]));
            Assert.False(estado.IsCurrent(estado.Entries[1]));
            Assert.Equal(new[] { IdB }, estado.Others.Select(e => e.Id).ToArray());
            Assert.Equal(new[] { "bcdedit.exe " + Osloader, "bcdedit.exe " + Atual }, runner.Chamadas.ToArray());
        }

        [Fact]
        public void Load_UmaEntrada_AdicionaWindowsBootManagerDoFirmware()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Responde("bcdedit.exe", Firmware, Fixture.Read("firmware-enus.txt"))
                .Responde("bcdedit.exe", BootMgr, Fixture.Read("bootmgr-enus.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Equal(2, estado.Entries.Count);
            Assert.Equal(IdA, estado.Entries[0].Id);
            Assert.Equal(BootEntrySource.Bcd, estado.Entries[0].Source);

            // Do firmware: descarta o pendrive (não é Windows Boot Manager), o boot manager atual
            // (mesma partição do {bootmgr}) e a entrada duplicada (mesmo device e path).
            BootEntry extra = estado.Entries[1];
            Assert.Equal(IdFirmwareOutro, extra.Id);
            Assert.Equal(BootEntrySource.Firmware, extra.Source);
            Assert.Equal(@"partition=\Device\HarddiskVolume5", extra.Device);
            Assert.Equal(new[] { IdFirmwareOutro }, estado.Others.Select(e => e.Id).ToArray());
        }

        [Fact]
        public void Load_UmaEntrada_FirmwarePtBr()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Responde("bcdedit.exe", Firmware, Fixture.Read("firmware-ptbr.txt"))
                .Responde("bcdedit.exe", BootMgr, Fixture.Read("bootmgr-enus.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Equal(new[] { IdA, IdFirmwareOutro }, estado.Entries.Select(e => e.Id).ToArray());
        }

        [Fact]
        public void Load_UmaEntrada_SemBootmgr_NaoDescartaPorDevice()
        {
            // Se o {bootmgr} não puder ser lido, nada é descartado por device (só por duplicidade).
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Responde("bcdedit.exe", Firmware, Fixture.Read("firmware-enus.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Equal(
                new[] { IdA, "{aaaaaaaa-0000-0000-0000-000000000001}", IdFirmwareOutro },
                estado.Entries.Select(e => e.Id).ToArray());
        }

        [Fact]
        public void Load_FalhaNoFirmware_NaoEFatal()
        {
            // Ex.: PC com BIOS legado, onde "bcdedit /enum firmware" devolve erro.
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Responde("bcdedit.exe", Firmware, string.Empty, 1, "O armazenamento de dados de configuração de inicialização não pôde ser aberto.");

            BcdState estado = new BcdService(runner).Load();

            BootEntry unica = Assert.Single(estado.Entries);
            Assert.Equal(IdA, unica.Id);
            Assert.Empty(estado.Others);
        }

        [Fact]
        public void Load_ExcecaoNoFirmware_NaoEFatal()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Quebra("bcdedit.exe", Firmware);

            BcdState estado = new BcdService(runner).Load();

            Assert.Single(estado.Entries);
        }

        [Fact]
        public void Load_IgnoraAmbienteDeRecuperacao()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-winre.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.DoesNotContain(estado.Entries, e => e.IsWinPE);
            Assert.Equal(IdA, Assert.Single(estado.Entries).Id);
        }

        [Fact]
        public void Load_AtualForaDaListaDoOsloader_EhIncluido()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-2.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("osloader-ptbr-3.txt").Split(new[] { "\n\n" }, System.StringSplitOptions.None)[2]);

            BcdState estado = new BcdService(runner).Load();

            // O atual ({bbbbbbbb-...}) não estava no osloader; entra no topo da lista.
            Assert.Equal("{bbbbbbbb-cccc-dddd-eeee-ffffffffffff}", estado.Entries[0].Id);
            Assert.Equal(3, estado.Entries.Count);
            Assert.True(estado.IsCurrent(estado.Entries[0]));
        }

        [Fact]
        public void Load_FalhaNoOsloader_LancaBcdExceptionComASaida()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, "saída ignorada", 1, "Acesso negado.");

            var ex = Assert.Throws<BcdException>(() => new BcdService(runner).Load());

            Assert.Contains("bcdedit.exe " + Osloader, ex.Message);
            Assert.Contains("código de saída 1", ex.Message);
            Assert.Contains("Acesso negado.", ex.Message);
        }

        [Fact]
        public void Load_FalhaNoCurrent_LancaBcdException()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-ptbr-2.txt"))
                .Responde("bcdedit.exe", Atual, string.Empty, 1, "erro");

            Assert.Throws<BcdException>(() => new BcdService(runner).Load());
        }

        [Fact]
        public void Load_BcdeditInexistente_VirouBcdException()
        {
            var runner = new FakeProcessRunner().Quebra("bcdedit.exe", Osloader);

            var ex = Assert.Throws<BcdException>(() => new BcdService(runner).Load());

            Assert.Contains("falha simulada", ex.Message);
        }

        // --------------------------------------------------------- RestartInto

        [Fact]
        public void RestartInto_ProximoBoot_UsaBootsequenceEDepoisReinicia()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", "/bootsequence " + IdB, "A operação foi concluída com êxito.")
                .Responde("shutdown.exe", "/r /t 0", string.Empty);

            new BcdService(runner).RestartInto(EntradaBcd(IdB), permanent: false);

            Assert.Equal(
                new[] { "bcdedit.exe /bootsequence " + IdB, "shutdown.exe /r /t 0" },
                runner.Chamadas.ToArray());
        }

        [Fact]
        public void RestartInto_Permanente_UsaDefaultEDepoisReinicia()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", "/default " + IdB, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty);

            new BcdService(runner).RestartInto(EntradaBcd(IdB), permanent: true);

            Assert.Equal(
                new[] { "bcdedit.exe /default " + IdB, "shutdown.exe /r /t 0" },
                runner.Chamadas.ToArray());
        }

        [Fact]
        public void RestartInto_Firmware_UsaFwbootmgrBootsequence()
        {
            string argumentos = "/set \"{fwbootmgr}\" bootsequence " + IdFirmwareOutro;
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", argumentos, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty);

            new BcdService(runner).RestartInto(EntradaFirmware(IdFirmwareOutro), permanent: false);

            Assert.Equal(
                new[] { "bcdedit.exe " + argumentos, "shutdown.exe /r /t 0" },
                runner.Chamadas.ToArray());
        }

        [Fact]
        public void RestartInto_FirmwarePermanente_ERecusadoSemExecutarNada()
        {
            var runner = new FakeProcessRunner();

            Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaFirmware(IdFirmwareOutro), permanent: true));

            Assert.Empty(runner.Chamadas);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RestartInto_BcdeditComErro_NaoReinicia(bool permanente)
        {
            string argumentos = (permanente ? "/default " : "/bootsequence ") + IdB;
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", argumentos, "O elemento não foi encontrado.", 1, "Acesso negado.")
                .Responde("shutdown.exe", "/r /t 0", string.Empty);

            var ex = Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaBcd(IdB), permanente));

            Assert.Equal(new[] { "bcdedit.exe " + argumentos }, runner.Chamadas.ToArray());
            Assert.DoesNotContain("shutdown.exe", string.Join("|", runner.Chamadas));
            Assert.Contains("Acesso negado.", ex.Message);
            Assert.Contains("O elemento não foi encontrado.", ex.Message);
        }

        [Fact]
        public void RestartInto_FalhaNoShutdown_LancaBcdException()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", "/bootsequence " + IdB, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty, 5, "Acesso negado.");

            var ex = Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaBcd(IdB), permanent: false));

            Assert.Contains("shutdown.exe", ex.Message);
        }

        [Fact]
        public void RestartInto_FalhaNoShutdown_DesfazOProximoBoot()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", "/bootsequence " + IdB, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty, 5, "Acesso negado.")
                .Responde("bcdedit.exe", "/deletevalue {bootmgr} bootsequence", string.Empty);

            var ex = Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaBcd(IdB), permanent: false));

            Assert.Contains("bcdedit.exe /deletevalue {bootmgr} bootsequence", runner.Chamadas);
            Assert.Contains("foi desfeito", ex.Message);
        }

        [Fact]
        public void RestartInto_FalhaNoShutdown_FirmwareDesfazNoFwbootmgr()
        {
            string definir = "/set \"{fwbootmgr}\" bootsequence " + IdFirmwareOutro;
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", definir, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty, 5, "erro");

            var ex = Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaFirmware(IdFirmwareOutro), permanent: false));

            Assert.Contains("bcdedit.exe /deletevalue {fwbootmgr} bootsequence", runner.Chamadas);
            // O comando de desfazer não estava configurado (falhou): o aviso precisa dizer isso.
            Assert.Contains("não pôde ser desfeito", ex.Message);
        }

        [Fact]
        public void RestartInto_FalhaNoShutdown_Permanente_AvisaQueOPadraoMudou()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", "/default " + IdB, string.Empty)
                .Responde("shutdown.exe", "/r /t 0", string.Empty, 5, "erro");

            var ex = Assert.Throws<BcdException>(
                () => new BcdService(runner).RestartInto(EntradaBcd(IdB), permanent: true));

            Assert.Contains("padrão já foi alterado", ex.Message);
            Assert.DoesNotContain(runner.Chamadas, c => c.Contains("/deletevalue"));
        }

        [Fact]
        public void Load_BcdSemEntradas_NaoQuebra()
        {
            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-empty.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("osloader-empty.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Empty(estado.Entries);
            Assert.Null(estado.CurrentId);
            Assert.Empty(estado.Others);
        }

        [Fact]
        public void Load_FirmwareSoComOWindowsAtual_MantemUmaEntrada()
        {
            // Mantém só os dois primeiros blocos de firmware-ptbr.txt: {fwbootmgr} e a EFI atual (Vol1).
            string[] blocos = Fixture.Read("firmware-ptbr.txt").Split(new[] { "\n\n" }, System.StringSplitOptions.None);
            string firmwareSoComAtual = blocos[0] + "\n\n" + blocos[1];

            var runner = new FakeProcessRunner()
                .Responde("bcdedit.exe", Osloader, Fixture.Read("osloader-enus-1.txt"))
                .Responde("bcdedit.exe", Atual, Fixture.Read("current-enus.txt"))
                .Responde("bcdedit.exe", Firmware, firmwareSoComAtual)
                .Responde("bcdedit.exe", BootMgr, Fixture.Read("bootmgr-enus.txt"));

            BcdState estado = new BcdService(runner).Load();

            Assert.Equal(IdA, Assert.Single(estado.Entries).Id);
        }

        [Theory]
        [InlineData("{current}")]
        [InlineData("")]
        [InlineData("{11111111-2222-3333-4444-555555555555} & calc")]
        public void RestartInto_IdInvalido_NaoExecutaNada(string id)
        {
            var runner = new FakeProcessRunner();

            Assert.Throws<BcdException>(() => new BcdService(runner).RestartInto(EntradaBcd(id), false));

            Assert.Empty(runner.Chamadas);
        }

        [Fact]
        public void RestartInto_EntradaNula_LancaArgumentNull()
        {
            Assert.Throws<System.ArgumentNullException>(
                () => new BcdService(new FakeProcessRunner()).RestartInto(null, false));
        }

        [Fact]
        public void Construtor_RunnerNulo_LancaArgumentNull()
        {
            Assert.Throws<System.ArgumentNullException>(() => new BcdService(null));
        }
    }
}
