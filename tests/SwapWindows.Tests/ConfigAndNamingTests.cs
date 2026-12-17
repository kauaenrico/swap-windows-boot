using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace SwapWindows.Tests
{
    public class ConfigTests
    {
        private const string IdA = "{11111111-2222-3333-4444-555555555555}";

        [Fact]
        public void Parse_LeApelidosPorGuid()
        {
            Config c = Config.Parse("{ \"aliases\": { \"" + IdA + "\": \"Windows Trabalho\" } }");

            Assert.Equal("Windows Trabalho", c.GetAlias(IdA));
            Assert.Null(c.GetAlias("{66666666-7777-8888-9999-aaaaaaaaaaaa}"));
        }

        [Theory]
        [InlineData("11111111-2222-3333-4444-555555555555")]
        [InlineData("{11111111-2222-3333-4444-555555555555}")]
        [InlineData("{AAAAAAAA-0000-0000-0000-000000000001}")]
        public void Parse_ChaveComOuSemChavesEmQualquerCaixa(string chave)
        {
            Config c = Config.Parse("{\"aliases\":{\"" + chave + "\":\"Meu Windows\"}}");

            Assert.Equal("Meu Windows", c.GetAlias(chave.ToUpperInvariant()));
            Assert.Equal("Meu Windows", c.GetAlias(chave.ToLowerInvariant()));
        }

        [Fact]
        public void Parse_AcentosNoApelido()
        {
            Config c = Config.Parse("{\"aliases\":{\"" + IdA + "\":\"Windows Educação\"}}");

            Assert.Equal("Windows Educação", c.GetAlias(IdA));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("isto não é json")]
        [InlineData("{ \"aliases\": ")]
        [InlineData("[]")]
        [InlineData("null")]
        [InlineData("{ \"aliases\": [] }")]
        [InlineData("{ \"aliases\": \"texto\" }")]
        [InlineData("{ \"outra\": 1 }")]
        public void Parse_ConteudoInvalidoOuSemAliases_EhIgnoradoSemExcecao(string json)
        {
            Config c = Config.Parse(json);

            Assert.Null(c.GetAlias(IdA));
        }

        [Fact]
        public void Parse_ValoresQueNaoSaoTextoOuVazios_SaoIgnorados()
        {
            Config c = Config.Parse("{\"aliases\":{\"" + IdA + "\":123,\"{66666666-7777-8888-9999-aaaaaaaaaaaa}\":\"  \"}}");

            Assert.Null(c.GetAlias(IdA));
            Assert.Null(c.GetAlias("{66666666-7777-8888-9999-aaaaaaaaaaaa}"));
        }

        [Fact]
        public void GetAlias_IdNuloOuVazio_DevolveNulo()
        {
            Config c = Config.Parse("{\"aliases\":{\"" + IdA + "\":\"X\"}}");

            Assert.Null(c.GetAlias(null));
            Assert.Null(c.GetAlias(""));
            Assert.Null(c.GetAlias("{}"));
        }

        [Fact]
        public void Load_ArquivoInexistente_EhIgnorado()
        {
            Config c = Config.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "config.json"));

            Assert.Null(c.GetAlias(IdA));
        }

        [Fact]
        public void Load_LeArquivoDoDisco()
        {
            string arquivo = Path.Combine(Path.GetTempPath(), "swapwindows-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(arquivo, "{\"aliases\":{\"" + IdA + "\":\"Do disco\"}}");

                Assert.Equal("Do disco", Config.Load(arquivo).GetAlias(IdA));
            }
            finally
            {
                File.Delete(arquivo);
            }
        }

        [Fact]
        public void Load_ArquivoInvalidoNoDisco_EhIgnorado()
        {
            string arquivo = Path.Combine(Path.GetTempPath(), "swapwindows-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(arquivo, "{ quebrado");

                Assert.Null(Config.Load(arquivo).GetAlias(IdA));
            }
            finally
            {
                File.Delete(arquivo);
            }
        }

        [Fact]
        public void Empty_NaoTemApelidos()
        {
            Assert.Null(Config.Empty.GetAlias(IdA));
        }

        [Fact]
        public void SetAlias_DefineEViraJsonLegivelPeloParse()
        {
            Config c = Config.Empty;
            c.SetAlias(IdA, "  Windows Trabalho  ");
            c.SetAlias("66666666-7777-8888-9999-AAAAAAAAAAAA", "Windows Pessoal");

            Config lido = Config.Parse(c.ToJson());

            Assert.Equal("Windows Trabalho", lido.GetAlias(IdA));
            Assert.Equal("Windows Pessoal", lido.GetAlias("{66666666-7777-8888-9999-aaaaaaaaaaaa}"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void SetAlias_VazioRemoveOApelido(string vazio)
        {
            Config c = Config.Empty;
            c.SetAlias(IdA, "Algum nome");

            c.SetAlias(IdA, vazio);

            Assert.Null(c.GetAlias(IdA));
            Assert.Null(Config.Parse(c.ToJson()).GetAlias(IdA));
        }

        [Fact]
        public void CopyFrom_SubstituiOsApelidos()
        {
            Config destino = Config.Empty;
            destino.SetAlias(IdA, "Antigo");
            Config origem = Config.Empty;
            origem.SetAlias("{66666666-7777-8888-9999-aaaaaaaaaaaa}", "Novo");

            destino.CopyFrom(origem);

            Assert.Null(destino.GetAlias(IdA));
            Assert.Equal("Novo", destino.GetAlias("{66666666-7777-8888-9999-aaaaaaaaaaaa}"));
        }

        [Fact]
        public void SetAlias_IdInvalido_NaoFazNada()
        {
            Config c = Config.Empty;

            c.SetAlias(null, "x");
            c.SetAlias("", "x");

            Assert.DoesNotContain("x", c.ToJson().Replace("aliases", string.Empty));
        }

        [Fact]
        public void ToJson_SemApelidos_EhJsonValidoEVazio()
        {
            Config lido = Config.Parse(Config.Empty.ToJson());

            Assert.Null(lido.GetAlias(IdA));
        }

        [Fact]
        public void Save_EmDisco_PreservaAcentosEAspas()
        {
            string arquivo = Path.Combine(Path.GetTempPath(), "swapwindows-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Config c = Config.Empty;
                c.SetAlias(IdA, "Windows \"Educação\" & Cia <1>");
                c.Save(arquivo);

                Assert.Equal("Windows \"Educação\" & Cia <1>", Config.Load(arquivo).GetAlias(IdA));
            }
            finally
            {
                File.Delete(arquivo);
            }
        }

        [Fact]
        public void Save_SemApelidosESemArquivo_NaoCriaNada()
        {
            string arquivo = Path.Combine(Path.GetTempPath(), "swapwindows-" + Guid.NewGuid().ToString("N") + ".json");

            Config.Empty.Save(arquivo);

            Assert.False(File.Exists(arquivo));
        }

        [Fact]
        public void Save_RemoverTodosOsApelidos_ReescreveOArquivoExistente()
        {
            string arquivo = Path.Combine(Path.GetTempPath(), "swapwindows-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Config c = Config.Empty;
                c.SetAlias(IdA, "Nome");
                c.Save(arquivo);

                c.SetAlias(IdA, string.Empty);
                c.Save(arquivo);

                Assert.Null(Config.Load(arquivo).GetAlias(IdA));
            }
            finally
            {
                File.Delete(arquivo);
            }
        }
    }

    public class EntryNamingTests
    {
        private const string IdA = "{11111111-2222-3333-4444-555555555555}";
        private const string IdB = "{66666666-7777-8888-9999-aaaaaaaaaaaa}";

        [Fact]
        public void ApelidoTemPrioridadeSobreADescricao()
        {
            var entradas = new List<BootEntry> { new BootEntry(IdA, "Windows 11"), new BootEntry(IdB, "Windows 10") };
            Config config = Config.Parse("{\"aliases\":{\"" + IdA + "\":\"Windows Trabalho\"}}");

            IReadOnlyList<string> nomes = EntryNaming.ResolveNames(entradas, config);

            Assert.Equal(new[] { "Windows Trabalho", "Windows 10" }, nomes.ToArray());
        }

        [Fact]
        public void SemConfig_UsaADescricao()
        {
            var entradas = new List<BootEntry> { new BootEntry(IdA, "Windows 11") };

            Assert.Equal(new[] { "Windows 11" }, EntryNaming.ResolveNames(entradas, null).ToArray());
        }

        [Fact]
        public void EntradaDeFirmware_GanhaSufixo()
        {
            var entradas = new List<BootEntry>
            {
                new BootEntry(IdA, "Windows 11"),
                new BootEntry(IdB, "Windows Boot Manager", source: BootEntrySource.Firmware)
            };

            IReadOnlyList<string> nomes = EntryNaming.ResolveNames(entradas, Config.Empty);

            Assert.Equal(new[] { "Windows 11", "Windows Boot Manager (via firmware)" }, nomes.ToArray());
        }

        [Fact]
        public void EntradaDeFirmware_ComApelido_MantemOSufixo()
        {
            var entradas = new List<BootEntry> { new BootEntry(IdB, "Windows Boot Manager", source: BootEntrySource.Firmware) };
            Config config = Config.Parse("{\"aliases\":{\"" + IdB + "\":\"Windows Pessoal\"}}");

            Assert.Equal(new[] { "Windows Pessoal (via firmware)" }, EntryNaming.ResolveNames(entradas, config).ToArray());
        }

        [Fact]
        public void NomesRepetidos_SaoDesambiguadosComOGuid()
        {
            var entradas = new List<BootEntry> { new BootEntry(IdA, "Windows 11"), new BootEntry(IdB, "windows 11") };

            IReadOnlyList<string> nomes = EntryNaming.ResolveNames(entradas, Config.Empty);

            Assert.Equal(new[] { "Windows 11 [11111111]", "windows 11 [66666666]" }, nomes.ToArray());
        }
    }

    public class ShortIdTests
    {
        [Theory]
        [InlineData("{11111111-2222-3333-4444-555555555555}", "11111111")]
        [InlineData("11111111-2222", "11111111")]
        [InlineData("{abc}", "abc")]
        [InlineData(null, "")]
        public void ShortId(string id, string esperado)
        {
            Assert.Equal(esperado, EntryNaming.ShortId(id));
        }
    }

    public class OemDecoderTests
    {
        [Fact]
        public void Cp850_DecodificaAcentosCorretamente()
        {
            // "descrição" em CP850: ç = 0x87, ã = 0xC6.
            byte[] bytes = { 0x64, 0x65, 0x73, 0x63, 0x72, 0x69, 0x87, 0xC6, 0x6F };

            Assert.Equal("descrição", OemDecoder.Decode(bytes, 850));
        }

        [Fact]
        public void CodepageErrada_CorrompeOsAcentos_PorIssoUsamosAOem()
        {
            byte[] bytes = { 0x64, 0x65, 0x73, 0x63, 0x72, 0x69, 0x87, 0xC6, 0x6F };

            Assert.NotEqual("descrição", OemDecoder.Decode(bytes, 1252));
        }

        [Fact]
        public void BytesNulosOuVazios_DevolvemTextoVazio()
        {
            Assert.Equal(string.Empty, OemDecoder.Decode(null, 850));
            Assert.Equal(string.Empty, OemDecoder.Decode(new byte[0], 850));
        }

        [Fact]
        public void CodepageInvalida_NaoLancaExcecao()
        {
            Assert.Equal("abc", OemDecoder.Decode(new byte[] { 0x61, 0x62, 0x63 }, -1));
        }
    }
}
