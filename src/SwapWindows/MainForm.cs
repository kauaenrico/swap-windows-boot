using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SwapWindows
{
    internal sealed class MainForm : Form
    {
        private const string Titulo = "SwapWindows";
        private const int LarguraConteudo = 360;

        private readonly IBcdService servico;
        private readonly Config config;
        private readonly TableLayoutPanel raiz;
        private readonly ToolTip dica = new ToolTip();
        private readonly Timer temporizadorReinicio = new Timer { Interval = 20000 };
        private readonly List<Button> botoes = new List<Button>();

        private BcdState estado;
        private Button btnConfiguracoes;
        private CheckBox chkPermanente;
        private Label lblStatus;
        private string nomeEscolhido;

        public MainForm(IBcdService servico, BcdState estado, Config config)
        {
            this.servico = servico;
            this.estado = estado;
            this.config = config;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10F);
            Text = Titulo;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception)
            {
                // sem ícone, a janela continua funcionando
            }

            // O Padding do formulário só vale para controles com Dock; por isso o painel raiz usa Dock.Fill.
            raiz = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows,
                Margin = Padding.Empty
            };
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(raiz);

            // Se o PC não reiniciar (p.ex. um aplicativo bloqueou o desligamento), libera a janela de novo.
            temporizadorReinicio.Tick += AoExpirarEsperaDoReinicio;

            Reconstruir();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            temporizadorReinicio.Dispose();
            dica.Dispose();
            base.OnFormClosed(e);
        }

        /// <summary>(Re)monta todo o conteúdo a partir de <see cref="estado"/> e <see cref="config"/>.</summary>
        private void Reconstruir()
        {
            SuspendLayout();
            raiz.SuspendLayout();

            temporizadorReinicio.Stop();
            bool permanenteAntes = chkPermanente != null && chkPermanente.Checked;

            foreach (Control antigo in raiz.Controls.Cast<Control>().ToList())
            {
                raiz.Controls.Remove(antigo);
                antigo.Dispose();
            }

            botoes.Clear();

            raiz.Controls.Add(CriarCabecalho());

            IReadOnlyList<string> nomes = EntryNaming.ResolveNames(estado.Entries, config);
            for (int i = 0; i < estado.Entries.Count; i++)
            {
                BootEntry entrada = estado.Entries[i];
                bool atual = estado.IsCurrent(entrada);

                var botao = new Button
                {
                    Text = atual ? nomes[i] + " (atual)" : nomes[i],
                    Enabled = !atual,
                    Dock = DockStyle.Fill,
                    Size = new Size(LarguraConteudo, 56),
                    MinimumSize = new Size(LarguraConteudo, 56),
                    Margin = new Padding(0, 0, 0, 8),
                    Font = new Font("Segoe UI", 11F),
                    UseVisualStyleBackColor = true,
                    Tag = Tuple.Create(entrada, nomes[i])
                };
                botao.Click += AoClicarEmEntrada;
                botoes.Add(botao);
                raiz.Controls.Add(botao);
            }

            chkPermanente = new CheckBox
            {
                Text = "Definir como padrão (permanente)",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 0, 0),
                Checked = permanenteAntes
            };
            raiz.Controls.Add(chkPermanente);

            if (estado.Others.Count == 0)
            {
                raiz.Controls.Add(new Label
                {
                    Text = "Nenhum outro Windows foi encontrado neste PC.\n\n"
                        + "Se o outro Windows tem o bootloader em outra partição EFI, ele não aparece no BCD "
                        + "deste Windows. Veja no README como unificar as entradas com "
                        + "\"bcdboot X:\\Windows\" (X: é a letra do outro Windows). "
                        + "Depois, use a engrenagem para redescobrir os Windows.",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    MaximumSize = new Size(LarguraConteudo, 0),
                    Margin = new Padding(0, 12, 0, 0)
                });
            }

            lblStatus = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                MaximumSize = new Size(LarguraConteudo, 0),
                Margin = new Padding(0, 12, 0, 0),
                Visible = false
            };
            raiz.Controls.Add(lblStatus);

            foreach (Control novo in raiz.Controls)
            {
                DpiHelper.ScaleIfShown(this, novo);
            }

            raiz.ResumeLayout(true);
            ResumeLayout(true);
        }

        private Control CriarCabecalho()
        {
            var cabecalho = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10)
            };
            cabecalho.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            cabecalho.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var rotulo = new Label
            {
                Text = "Reiniciar e iniciar em:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            };

            btnConfiguracoes = new Button
            {
                Text = "\u2699",
                Font = new Font("Segoe UI Symbol", 12F),
                Size = new Size(30, 28),
                MinimumSize = new Size(30, 28),
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = true,
                AccessibleName = "Configurações"
            };
            btnConfiguracoes.FlatAppearance.BorderSize = 0;
            btnConfiguracoes.Click += AoClicarEmConfiguracoes;
            dica.SetToolTip(btnConfiguracoes, "Configurações: renomear e redescobrir os Windows");

            cabecalho.Controls.Add(rotulo, 0, 0);
            cabecalho.Controls.Add(btnConfiguracoes, 1, 0);
            return cabecalho;
        }

        private void AoClicarEmConfiguracoes(object sender, EventArgs e)
        {
            bool mudou;
            using (var dialogo = new SettingsForm(servico, estado, config))
            {
                dialogo.ShowDialog(this);
                // O diálogo pode ter redescoberto os Windows e/ou gravado novos apelidos.
                mudou = dialogo.DialogResult == DialogResult.OK || !ReferenceEquals(dialogo.Estado, estado);
                estado = dialogo.Estado;
            }

            if (mudou)
            {
                // Adiado: Reconstruir descarta (Dispose) o botão da engrenagem, que ainda está tratando este clique.
                BeginInvoke(new Action(Reconstruir));
            }
        }

        private void AoClicarEmEntrada(object sender, EventArgs e)
        {
            var tag = (Tuple<BootEntry, string>)((Button)sender).Tag;
            BootEntry entrada = tag.Item1;
            string nome = tag.Item2;
            bool permanente = chkPermanente.Checked;

            if (permanente && entrada.Source == BootEntrySource.Firmware)
            {
                MessageBox.Show(
                    this,
                    "Entradas \"via firmware\" só podem ser usadas no próximo boot.\n\n"
                    + "Desmarque \"Definir como padrão (permanente)\" para continuar.",
                    Titulo,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            string pergunta = "Reiniciar agora e iniciar em: " + nome + "?\n\nSalve seus arquivos antes de continuar.";
            if (permanente)
            {
                pergunta += "\n\nAtenção: este Windows passará a ser o padrão do boot (permanente).";
            }

            DialogResult resposta = MessageBox.Show(
                this,
                pergunta,
                Titulo,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (resposta != DialogResult.Yes)
            {
                return;
            }

            DefinirOcupado(true);
            try
            {
                servico.RestartInto(entrada, permanente);
                nomeEscolhido = nome;
                lblStatus.Text = "Reiniciando...";
                lblStatus.Visible = true;
                temporizadorReinicio.Start();
            }
            catch (BcdException ex)
            {
                DefinirOcupado(false);
                MessageBox.Show(this, ex.Message, Titulo + " - erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AoExpirarEsperaDoReinicio(object sender, EventArgs e)
        {
            temporizadorReinicio.Stop();
            DefinirOcupado(false);
            lblStatus.Text = "O PC não reiniciou (a reinicialização pode ter sido cancelada). "
                + "A escolha \"" + nomeEscolhido + "\" continua definida no BCD.";
        }

        private void DefinirOcupado(bool ocupado)
        {
            UseWaitCursor = ocupado;
            chkPermanente.Enabled = !ocupado;
            btnConfiguracoes.Enabled = !ocupado;
            foreach (Button botao in botoes)
            {
                var tag = (Tuple<BootEntry, string>)botao.Tag;
                // O botão do Windows atual nunca é habilitado.
                botao.Enabled = !ocupado && !estado.IsCurrent(tag.Item1);
            }
        }
    }
}
