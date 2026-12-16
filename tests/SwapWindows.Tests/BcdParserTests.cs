using System.Linq;
using Xunit;

namespace SwapWindows.Tests
{
    public class BcdParserTests
    {
        private const string IdA = "{11111111-2222-3333-4444-555555555555}";
        private const string IdB = "{66666666-7777-8888-9999-aaaaaaaaaaaa}";
        private const string IdC = "{bbbbbbbb-cccc-dddd-eeee-ffffffffffff}";

        [Fact]
        public void EnUs_UmaEntrada()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-enus-1.txt"));

            BootEntry e = Assert.Single(entradas);
            Assert.Equal(IdA, e.Id);
            Assert.Equal("Windows 11", e.Nome);
            Assert.Equal("partition=C:", e.Device);
            Assert.Equal(@"\Windows\system32\winload.efi", e.Path);
            Assert.False(e.IsWinPE);
            Assert.Equal(BootEntrySource.Bcd, e.Source);
        }

        [Fact]
        public void EnUs_DuasEntradas()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-enus-2.txt"));

            Assert.Equal(new[] { IdA, IdB }, entradas.Select(e => e.Id).ToArray());
            Assert.Equal(new[] { "Windows 11", "Windows 10 Pro" }, entradas.Select(e => e.Nome).ToArray());
        }

        [Fact]
        public void PtBr_DuasEntradas_ReconheceRotulosTraduzidos()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-ptbr-2.txt"));

            Assert.Equal(new[] { IdA, IdB }, entradas.Select(e => e.Id).ToArray());
            Assert.Equal(new[] { "Windows 11 Trabalho", "Windows 10 Pessoal" }, entradas.Select(e => e.Nome).ToArray());
        }

        [Fact]
        public void PtBr_TresEntradas_PreservaAcentosEOrdem()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-ptbr-3.txt"));

            Assert.Equal(3, entradas.Count);
            Assert.Equal(new[] { IdA, IdB, IdC }, entradas.Select(e => e.Id).ToArray());
            Assert.Equal("Windows 10 Pós-Graduação", entradas[1].Nome);
            Assert.Equal("Windows 11 Educação & Ação", entradas[2].Nome);
        }

        [Fact]
        public void SemDescricao_UsaOGuidComoNome()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-no-description.txt"));

            Assert.Equal(2, entradas.Count);
            Assert.Equal(IdA, entradas[0].Id);
            Assert.Equal(IdA, entradas[0].Nome);
            Assert.Equal("Windows 10 Pessoal", entradas[1].Nome);
        }

        [Fact]
        public void BlocosSemGuidValido_SaoIgnorados()
        {
            // {current} é alias (não é GUID) e o terceiro bloco não tem identificador.
            var entradas = BcdParser.Parse(Fixture.Read("osloader-no-guid.txt"));

            BootEntry e = Assert.Single(entradas);
            Assert.Equal(IdB, e.Id);
            Assert.Equal("Windows 10 Pessoal", e.Nome);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   \n \t \n")]
        public void SaidaVazia_DevolveListaVazia(string saida)
        {
            Assert.Empty(BcdParser.Parse(saida));
        }

        [Fact]
        public void SaidaNula_DevolveListaVazia()
        {
            Assert.Empty(BcdParser.Parse(null));
        }

        [Fact]
        public void ArquivoVazio_DevolveListaVazia()
        {
            Assert.Empty(BcdParser.Parse(Fixture.Read("osloader-empty.txt")));
        }

        [Fact]
        public void AmbienteDeRecuperacao_EhMarcadoComoWinPE()
        {
            var entradas = BcdParser.Parse(Fixture.Read("osloader-winre.txt"));

            Assert.Equal(2, entradas.Count);
            Assert.False(entradas[0].IsWinPE);
            Assert.Equal(IdC, entradas[1].Id);
            Assert.True(entradas[1].IsWinPE);
            Assert.Equal("Windows Recovery Environment", entradas[1].Nome);
        }

        [Fact]
        public void FinsDeLinhaCrLf_FuncionamIgualALf()
        {
            string lf = Fixture.Read("osloader-ptbr-2.txt");
            string crlf = lf.Replace("\n", "\r\n");

            Assert.Equal(
                BcdParser.Parse(lf).Select(e => e.Id + "|" + e.Nome).ToArray(),
                BcdParser.Parse(crlf).Select(e => e.Id + "|" + e.Nome).ToArray());
        }

        [Fact]
        public void GuidRepetido_AparecaApenasUmaVez()
        {
            string saida = Fixture.Read("osloader-enus-1.txt") + "\n" + Fixture.Read("osloader-enus-1.txt");

            Assert.Single(BcdParser.Parse(saida));
        }

        [Fact]
        public void GuidEmMaiusculas_EhAceito()
        {
            const string saida =
                "Windows Boot Loader\n-------------------\n"
                + "identifier              {AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE}\n"
                + "description             Windows X\n";

            BootEntry e = Assert.Single(BcdParser.Parse(saida));
            Assert.Equal("{AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE}", e.Id);
        }

        [Fact]
        public void RotuloCorrompidoPorCodepageErrada_AindaEhReconhecido()
        {
            // "descrição" lido como Latin-1 em vez de CP850 vira "descri‡Æo"; a regex tolera.
            const string saida =
                "Carregador\n----------\n"
                + "identificador           {11111111-2222-3333-4444-555555555555}\n"
                + "descri‡Æo               Windows 11\n";

            BootEntry e = Assert.Single(BcdParser.Parse(saida));
            Assert.Equal("Windows 11", e.Nome);
        }

        [Fact]
        public void SaidaDoFirmware_ListaApenasBlocosComGuid()
        {
            var entradas = BcdParser.Parse(Fixture.Read("firmware-enus.txt"));

            // {fwbootmgr} não é GUID: o bloco do Firmware Boot Manager é ignorado.
            Assert.Equal(4, entradas.Count);
            Assert.Equal(
                new[] { "Windows Boot Manager", "Windows Boot Manager", "UEFI: USB Flash Drive", "Windows Boot Manager" },
                entradas.Select(e => e.Nome).ToArray());
            Assert.Equal(@"partition=\Device\HarddiskVolume5", entradas[1].Device);
            Assert.Equal(@"\EFI\Microsoft\Boot\bootmgfw.efi", entradas[1].Path);
        }

        [Fact]
        public void SaidaDoFirmware_PtBr()
        {
            var entradas = BcdParser.Parse(Fixture.Read("firmware-ptbr.txt"));

            Assert.Equal(2, entradas.Count);
            Assert.All(entradas, e => Assert.Equal("Windows Boot Manager", e.Nome));
        }

        [Fact]
        public void BootMgr_TemDeviceMesmoComTituloLocalizado()
        {
            BootEntry e = Assert.Single(BcdParser.Parse(Fixture.Read("bootmgr-enus.txt")));

            Assert.Equal("{9dea862c-5cdd-4e70-acc1-f32b344d4795}", e.Id);
            Assert.Equal(@"partition=\Device\HarddiskVolume1", e.Device);
        }

        [Fact]
        public void LinhasDeContinuacao_NaoViramEntradas()
        {
            // displayorder em várias linhas (só com GUIDs) não pode confundir o parser.
            var entradas = BcdParser.Parse(Fixture.Read("firmware-enus.txt"));

            Assert.DoesNotContain(entradas, e => e.Id == "{fwbootmgr}");
        }

        [Theory]
        [InlineData("{11111111-2222-3333-4444-555555555555}", true)]
        [InlineData("{AAAAAAAA-bbbb-CCCC-dddd-EEEEEEEEEEEE}", true)]
        [InlineData("11111111-2222-3333-4444-555555555555", false)]
        [InlineData("{current}", false)]
        [InlineData("{11111111-2222-3333-4444-55555555555}", false)]
        [InlineData("{11111111-2222-3333-4444-555555555555} ", false)]
        [InlineData("{11111111-2222-3333-4444-555555555555}\n", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsValidGuid(string valor, bool esperado)
        {
            Assert.Equal(esperado, BcdParser.IsValidGuid(valor));
        }

        [Fact]
        public void Sanity_FixturesTemAcentosEmUtf8()
        {
            string pt = Fixture.Read("osloader-ptbr-2.txt");
            Assert.Contains("descrição", pt);
            Assert.Contains("Inicialização", pt);
        }
    }
}
