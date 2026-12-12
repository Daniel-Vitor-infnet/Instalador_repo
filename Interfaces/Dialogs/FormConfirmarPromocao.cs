#if !STORE_BUILD
using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace RepoModManager
{
    internal sealed class FormConfirmarPromocao : Form
    {
        private readonly TextBox _txtMsg;
        private readonly CheckBox _chkPush;

        public string TituloFinal => _txtMsg.Text;
        public bool FazerGitCommitPush => _chkPush.Checked;
        public bool AlterarPasta { get; private set; }

        public FormConfirmarPromocao(PlanoPromocaoBeta plano, string tituloSugerido)
        {
            DialogThemeHelper.AplicarTemaForm(
                this,
                "Confirmar Promoção: Beta (GitHub) → Estável (Git)",
                new Size(660, 510));

            var topo = DialogThemeHelper.CriarCabecalho(
                660, 60,
                $"Promover Beta ({plano.CommitBeta.CommitCurto}) → Repositório Estável",
                "Revise o diff antes de aplicar no disco e rodar o Fiscal Pré-Push.",
                DialogThemeHelper.AccentGreen);

            var cardDest = new RoundedPanel
            {
                Location = new Point(16, 70),
                Size = new Size(628, 48),
                FillColor = DialogThemeHelper.BgCard,
                BorderColor = DialogThemeHelper.BorderCard,
                CornerRadius = 8
            };
            cardDest.Controls.Add(new Label
            {
                Text = "Destino local: " + plano.PastaRepoEstavel,
                Location = new Point(12, 14),
                Size = new Size(478, 20),
                ForeColor = DialogThemeHelper.AccentBlue,
                Font = new Font("Consolas", 8.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                AutoEllipsis = true
            });
            var btnTrocar = DialogThemeHelper.CriarBotao(
                "Alterar Pasta",
                new Point(500, 9),
                new Size(116, 30),
                DialogThemeHelper.FillNeutral,
                DialogThemeHelper.BorderCard);
            btnTrocar.Click += (s, e) =>
            {
                AlterarPasta = true;
                DialogResult = DialogResult.Cancel;
                Close();
            };
            cardDest.Controls.Add(btnTrocar);

            var lblResumo = new Label
            {
                Text = $"Resumo: +{plano.Adicionados.Count} add  |  ~{plano.ModificadosMod.Count} mod  |  ~{plano.ModificadosConfig.Count} cfg  |  -{plano.Removidos.Count} del  |  {plano.Inalterados} inalterado(s)",
                Location = new Point(16, 126),
                Size = new Size(628, 20),
                ForeColor = DialogThemeHelper.AccentGreen,
                Font = new Font("Consolas", 8.5F, FontStyle.Bold)
            };

            var txtLista = new RichTextBox
            {
                Location = new Point(16, 150),
                Size = new Size(628, 208),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = DialogThemeHelper.BgInput,
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Consolas", 8.5F)
            };
            PreencherListaColorida(txtLista, plano);

            var lblMsg = new Label
            {
                Text = "Mensagem do commit:",
                Location = new Point(16, 368),
                AutoSize = true,
                ForeColor = DialogThemeHelper.TextSecondary,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };

            _txtMsg = new TextBox
            {
                Location = new Point(16, 388),
                Size = new Size(628, 24),
                BackColor = DialogThemeHelper.BgInput,
                ForeColor = DialogThemeHelper.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Text = tituloSugerido ?? ""
            };

            _chkPush = new CheckBox
            {
                Text = "Fazer git add + commit + push automaticamente após aprovação do Fiscal Pré-Push",
                Location = new Point(16, 420),
                AutoSize = true,
                Checked = true,
                ForeColor = DialogThemeHelper.TextPrimary,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold)
            };
            _chkPush.CheckedChanged += (s, e) => _txtMsg.Enabled = _chkPush.Checked;

            var btnOk = DialogThemeHelper.CriarBotao(
                "✓  Aplicar e Sincronizar",
                new Point(358, 456),
                new Size(178, 38),
                DialogThemeHelper.FillDarkGreen,
                DialogThemeHelper.AccentGreen,
                8.75F);
            btnOk.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            var btnCancel = DialogThemeHelper.CriarBotao(
                "Cancelar",
                new Point(544, 456),
                new Size(100, 38),
                DialogThemeHelper.FillDarkCrimson,
                DialogThemeHelper.AccentCrimson,
                8.75F);
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[]
            {
                topo, cardDest, lblResumo, txtLista, lblMsg, _txtMsg, _chkPush, btnOk, btnCancel
            });
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        private static void PreencherListaColorida(RichTextBox rtb, PlanoPromocaoBeta plano)
        {
            void Append(string tag, string path, Color cor)
            {
                rtb.SelectionStart = rtb.TextLength;
                rtb.SelectionLength = 0;
                rtb.SelectionColor = cor;
                rtb.AppendText(tag + " ");
                rtb.SelectionColor = Color.FromArgb(226, 232, 240);
                rtb.AppendText(path + Environment.NewLine);
            }

            foreach (string f in plano.Adicionados) Append("[+ ADD]", f, DialogThemeHelper.AccentGreen);
            foreach (string f in plano.ModificadosMod) Append("[~ MOD]", f, DialogThemeHelper.AccentBlue);
            foreach (string f in plano.ModificadosConfig) Append("[~ CFG]", f, DialogThemeHelper.AccentAmber);
            foreach (string f in plano.Removidos) Append("[- DEL]", f, DialogThemeHelper.AccentRed);
        }
    }
}
#endif
