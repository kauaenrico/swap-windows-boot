using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace SwapWindows
{
    /// <summary>
    /// <c>config.json</c> opcional ao lado do exe, com apelidos por GUID:
    /// <c>{ "aliases": { "{GUID}": "Windows Trabalho" } }</c>.
    /// Arquivo ausente ou inválido é ignorado em silêncio.
    /// </summary>
    public sealed class Config
    {
        public const string NomeDoArquivo = "config.json";

        private readonly Dictionary<string, string> aliases;

        private Config(Dictionary<string, string> aliases)
        {
            this.aliases = aliases;
        }

        public static Config Empty
        {
            get { return new Config(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)); }
        }

        public static string CaminhoPadrao
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, NomeDoArquivo); }
        }

        /// <summary>Apelido do GUID (aceita com ou sem chaves, qualquer caixa), ou null.</summary>
        public string GetAlias(string id)
        {
            string chave = Normalizar(id);
            string apelido;
            return chave != null && aliases.TryGetValue(chave, out apelido) ? apelido : null;
        }

        public static Config Load(string caminho)
        {
            try
            {
                if (!File.Exists(caminho))
                {
                    return Empty;
                }

                return Parse(File.ReadAllText(caminho));
            }
            catch (Exception)
            {
                return Empty;
            }
        }

        public static Config Parse(string json)
        {
            var resultado = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new Config(resultado);
                }

                var raiz = new JavaScriptSerializer().DeserializeObject(json) as IDictionary<string, object>;
                IDictionary<string, object> mapa = raiz == null ? null : Procurar(raiz, "aliases") as IDictionary<string, object>;
                if (mapa != null)
                {
                    foreach (KeyValuePair<string, object> par in mapa)
                    {
                        string chave = Normalizar(par.Key);
                        var valor = par.Value as string;
                        if (chave != null && !string.IsNullOrWhiteSpace(valor))
                        {
                            resultado[chave] = valor.Trim();
                        }
                    }
                }
            }
            catch (Exception)
            {
                resultado.Clear();
            }

            return new Config(resultado);
        }

        private static object Procurar(IDictionary<string, object> dicionario, string chave)
        {
            foreach (KeyValuePair<string, object> par in dicionario)
            {
                if (string.Equals(par.Key, chave, StringComparison.OrdinalIgnoreCase))
                {
                    return par.Value;
                }
            }

            return null;
        }

        private static string Normalizar(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            string limpo = id.Trim().Trim('{', '}').Trim();
            return limpo.Length == 0 ? null : "{" + limpo.ToLowerInvariant() + "}";
        }
    }
}
