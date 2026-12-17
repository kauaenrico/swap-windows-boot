using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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

        /// <summary>Define (ou, com texto vazio, remove) o apelido de um GUID. Só grava em disco com <see cref="Save"/>.</summary>
        public void SetAlias(string id, string alias)
        {
            string chave = Normalizar(id);
            if (chave == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(alias))
            {
                aliases.Remove(chave);
            }
            else
            {
                aliases[chave] = alias.Trim();
            }
        }

        /// <summary>Substitui os apelidos deste Config pelos de <paramref name="outra"/>.</summary>
        public void CopyFrom(Config outra)
        {
            aliases.Clear();
            foreach (KeyValuePair<string, string> par in outra.aliases)
            {
                aliases[par.Key] = par.Value;
            }
        }

        /// <summary>JSON no mesmo formato lido por <see cref="Parse"/>.</summary>
        public string ToJson()
        {
            var serializador = new JavaScriptSerializer();
            var sb = new StringBuilder();
            sb.Append("{").Append(Environment.NewLine).Append("  \"aliases\": {");

            int i = 0;
            foreach (KeyValuePair<string, string> par in aliases)
            {
                sb.Append(i++ == 0 ? Environment.NewLine : "," + Environment.NewLine);
                sb.Append("    ").Append(serializador.Serialize(par.Key)).Append(": ").Append(serializador.Serialize(par.Value));
            }

            if (i > 0)
            {
                sb.Append(Environment.NewLine).Append("  ");
            }

            sb.Append("}").Append(Environment.NewLine).Append("}").Append(Environment.NewLine);
            return sb.ToString();
        }

        /// <summary>
        /// Grava o config.json (UTF-8). Sem apelidos e sem arquivo existente, não cria nada.
        /// Lança a exceção de E/S se não for possível gravar (pasta sem permissão, disco somente leitura...).
        /// </summary>
        public void Save(string caminho)
        {
            if (aliases.Count == 0 && !File.Exists(caminho))
            {
                return;
            }

            File.WriteAllText(caminho, ToJson(), new UTF8Encoding(false));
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
