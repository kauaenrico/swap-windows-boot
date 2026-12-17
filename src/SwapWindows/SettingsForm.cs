using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SwapWindows
{
    /// <summary>
    /// Configurações: apelidos dos Windows (gravados no config.json ao lado do exe),
    /// redescoberta das entradas do BCD e restauração dos nomes originais.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly IBcdService servico;
        private readonly Config config;

        // Texto digitado por GUID: sobrevive a uma redescoberta enquanto o diálogo está aberto.
        private readonly Dictionary<string, string> digitados = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBox> caixas = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        private readonly TableLayoutPanel linhas;
        private readonly Label lblResultado;

        public SettingsForm(IBcdService servico, BcdState estado, Config config)
        {
            this.servico = servico;
            this.config = config;
            Estado = estado;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10F);
            Text = "Configurações";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);

            var raiz = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows,
                Margin = Padding.Empty
            };
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            raiz.Controls.Add(new Label
            {
                Text = "Nomes dos botões",
                Font = new Font(Font, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, 2)
            });
            raiz.Controls.Add(new Label
            {
                Text = "Digite um apelido para cada Windows. Deixe em branco para usar o nome do BCD.",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                MaximumSize = new Size(520, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 0, 10)
            });

            linhas = new TableLayoutPanel
            {
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, 8)
            };
            linhas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linhas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            raiz.Controls.Add(linhas);

            lblResultado = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                MaximumSize = new Size(520, 0),
                Margin = new Padding(0, 0, 0, 8),
                Visible = false
            };
            raiz.Controls.Add(lblResultado);

            raiz.Controls.Add(new Label
            {
                Text = "Arquivo de configuração: " + Config.CaminhoPadrao,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                MaximumSize = new Size(520, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 0, 12)
            });

            raiz.Controls.Add(CriarBotoes());
            Controls.Add(raiz);

            Popular();
        }

        /// <summary>Entradas conhecidas (atualizadas se o usuário clicou em "Redescobrir Windows").</summary>
        public BcdState Estado { get; private set; }

        private Control CriarBotoes()
        {
            var tabela = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
            tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tabela.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var esquerda = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            };
            esquerda.Controls.Add(CriarBotao("Redescobrir Windows", AoClicarEmRedescobrir));
            esquerda.Controls.Add(CriarBotao("Restaurar nomes originais", AoClicarEmRestaurar));

            var direita = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty
            };
            Button salvar = CriarBotao("Salvar", AoClicarEmSalvar);
            Button cancelar = CriarBotao("Cancelar", null);
            cancelar.DialogResult = DialogResult.Cancel;
            cancelar.Margin = Padding.Empty; // a borda direita fica alinhada com a margem de 16 px
            direita.Controls.Add(salvar);
            direita.Controls.Add(cancelar);

            AcceptButton = salvar;
            CancelButton = cancelar;

            tabela.Controls.Add(esquerda, 0, 0);
            tabela.Controls.Add(direita, 1, 0);
            return tabela;
        }

        private static Button CriarBotao(string texto, EventHandler aoClicar)
        {
            var botao = new Button
            {
                Text = texto,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(0, 0, 8, 0),
                UseVisualStyleBackColor = true
            };
            if (aoClicar != null)
            {
                botao.Click += aoClicar;
            }

            return botao;
        }

        private void Capturar()
        {
            foreach (KeyValuePair<string, TextBox> par in caixas)
            {
                digitados[par.Key] = par.Value.Text;
            }
        }

        private void Popular()
        {
            linhas.SuspendLayout();

            foreach (Control antigo in linhas.Controls.Cast<Control>().ToList())
            {
                linhas.Controls.Remove(antigo);
                antigo.Dispose();
            }

            caixas.Clear();
            linhas.RowStyles.Clear();
            linhas.RowCount = Math.Max(1, Estado.Entries.Count);

            if (Estado.Entries.Count == 0)
            {
                linhas.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                linhas.Controls.Add(
                    new Label { Text = "Nenhuma entrada de Windows encontrada.", AutoSize = true, Margin = new Padding(0, 4, 0, 4) },
                    0,
                    0);
            }

            for (int i = 0; i < Estado.Entries.Count; i++)
            {
                BootEntry entrada = Estado.Entries[i];
                string texto;
                if (!digitados.TryGetValue(entrada.Id, out texto))
                {
                    texto = config.GetAlias(entrada.Id) ?? string.Empty;
                }

                var caixa = new TextBox
                {
                    Text = texto,
                    Width = 240,
                    Margin = new Padding(0, 3, 0, 3)
                };
                caixas[entrada.Id] = caixa;

                linhas.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                linhas.Controls.Add(
                    new Label
                    {
                        Text = Descrever(entrada),
                        AutoSize = true,
                        Anchor = AnchorStyles.Left,
                        MaximumSize = new Size(260, 0),
                        Margin = new Padding(0, 3, 12, 3)
                    },
                    0,
                    i);
                linhas.Controls.Add(caixa, 1, i);
            }

            foreach (Control novo in linhas.Controls)
            {
                DpiHelper.ScaleIfShown(this, novo);
            }

            linhas.ResumeLayout(true);
        }

        private string Descrever(BootEntry entrada)
        {
            string texto = entrada.Nome + " [" + EntryNaming.ShortId(entrada.Id) + "]";
            if (entrada.Source == BootEntrySource.Firmware)
            {
                texto += EntryNaming.SufixoFirmware;
            }

            if (Estado.IsCurrent(entrada))
            {
                texto += " (atual)";
            }

            return texto;
        }

        private void AoClicarEmRedescobrir(object sender, EventArgs e)
        {
            BcdState novo;
            UseWaitCursor = true;
            try
            {
                novo = servico.Load();
            }
            catch (BcdException ex)
            {
                MessageBox.Show(this, ex.Message, "SwapWindows - erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                UseWaitCursor = false;
            }

            Capturar();
            Estado = novo;
            Popular();

            int total = novo.Entries.Count;
            lblResultado.Text = "Redescoberta concluída: " + total + (total == 1 ? " entrada encontrada." : " entradas encontradas.");
            lblResultado.Visible = true;
        }

        private void AoClicarEmRestaurar(object sender, EventArgs e)
        {
            digitados.Clear();
            foreach (TextBox caixa in caixas.Values)
            {
                caixa.Text = string.Empty;
            }
        }

        private void AoClicarEmSalvar(object sender, EventArgs e)
        {
            Capturar();

            // Trabalha numa cópia: se a gravação falhar, o Config em uso (e portanto os botões) não muda.
            Config copia = Config.Parse(config.ToJson());
            foreach (BootEntry entrada in Estado.Entries)
            {
                string texto;
                digitados.TryGetValue(entrada.Id, out texto);
                copia.SetAlias(entrada.Id, texto);
            }

            try
            {
                copia.Save(Config.CaminhoPadrao);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "Não foi possível gravar " + Config.CaminhoPadrao + ":\n\n" + ex.Message
                    + "\n\nNada foi alterado. Escolha uma pasta com permissão de gravação para o exe, ou cancele.",
                    "SwapWindows - erro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            config.CopyFrom(copia);
            DialogResult = DialogResult.OK;
        }
    }
}
