using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SwapWindows
{
    internal sealed class MainForm : Form
    {
        private const string Titulo = "SwapWindows";

        private readonly IBcdService servico;
        private readonly BcdState estado;
        private readonly CheckBox chkPermanente;
        private readonly Label lblStatus;
        private readonly List<Button> botoes = new List<Button>();
        private readonly Timer temporizadorReinicio = new Timer { Interval = 20000 };
        private string nomeEscolhido;

        public MainForm(IBcdService servico, BcdState estado, Config config)
        {
            this.servico = servico;
            this.estado = estado;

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
            Padding = new Padding(20);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception)
            {
                // sem ícone, a janela continua funcionando
            }

            var painel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty
            };

            painel.Controls.Add(new Label
            {
                Text = "Reiniciar e iniciar em:",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10)
            });

            IReadOnlyList<string> nomes = EntryNaming.ResolveNames(estado.Entries, config);
            for (int i = 0; i < estado.Entries.Count; i++)
            {
                BootEntry entrada = estado.Entries[i];
                bool atual = estado.IsCurrent(entrada);

                var botao = new Button
                {
                    Text = atual ? nomes[i] + " (atual)" : nomes[i],
                    Enabled = !atual,
                    Width = 360,
                    Height = 56,
                    Margin = new Padding(0, 0, 0, 8),
                    Font = new Font("Segoe UI", 11F),
                    UseVisualStyleBackColor = true,
                    Tag = Tuple.Create(entrada, nomes[i])
                };
                botao.Click += AoClicarEmEntrada;
                botoes.Add(botao);
                painel.Controls.Add(botao);
            }

            chkPermanente = new CheckBox
            {
                Text = "Definir como padrão (permanente)",
                AutoSize = true,
                Margin = new Padding(0, 8, 0, 0)
            };
            painel.Controls.Add(chkPermanente);

            if (estado.Others.Count == 0)
            {
                painel.Controls.Add(new Label
                {
                    Text = "Nenhum outro Windows foi encontrado neste PC.\n\n"
                        + "Se o outro Windows tem o bootloader em outra partição EFI, ele não aparece no BCD "
                        + "deste Windows. Veja no README como unificar as entradas com "
                        + "\"bcdboot X:\\Windows\" (X: é a letra do outro Windows).",
                    AutoSize = true,
                    MaximumSize = new Size(360, 0),
                    Margin = new Padding(0, 12, 0, 0)
                });
            }

            lblStatus = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(360, 0),
                Margin = new Padding(0, 12, 0, 0),
                Visible = false
            };
            painel.Controls.Add(lblStatus);

            Controls.Add(painel);

            // Se o PC não reiniciar (p.ex. um aplicativo bloqueou o desligamento), libera a janela de novo.
            temporizadorReinicio.Tick += AoExpirarEsperaDoReinicio;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            temporizadorReinicio.Dispose();
            base.OnFormClosed(e);
        }

        private void AoExpirarEsperaDoReinicio(object sender, EventArgs e)
        {
            temporizadorReinicio.Stop();
            DefinirOcupado(false);
            lblStatus.Text = "O PC não reiniciou (a reinicialização pode ter sido cancelada). "
                + "A escolha \"" + nomeEscolhido + "\" continua definida no BCD.";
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

        private void DefinirOcupado(bool ocupado)
        {
            UseWaitCursor = ocupado;
            chkPermanente.Enabled = !ocupado;
            foreach (Button botao in botoes)
            {
                var tag = (Tuple<BootEntry, string>)botao.Tag;
                // O botão do Windows atual nunca é habilitado.
                botao.Enabled = !ocupado && !estado.IsCurrent(tag.Item1);
            }
        }
    }
}
