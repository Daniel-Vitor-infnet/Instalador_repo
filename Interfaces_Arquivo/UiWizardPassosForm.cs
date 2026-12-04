using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiWizardPassosForm : BaseModManagerForm
    {
        private Panel barraTema, pnlLogWrap, pnlAdmCard;
        private Label lblCaminho, lblStatus, lblVersao, lblAviso;
        private Button btnAcesso, btnPasta, btnInst, btnHab, btnAtu, btnDesNoob, btnDesAll;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub, btnPlay, btnKill, btnToggleLog;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog;
        private bool _logAberto, _sync;

        public UiWizardPassosForm(ModManagerController controller) : base(controller)
        {
            Montar();
        }

        private void Montar()
        {
            Text = "R.E.P.O. — Assistente em Passos";
            ClientSize = new Size(600, 620);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(240, 242, 246);
            Font = new Font("Segoe UI", 9F);

            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(34, 40, 54), Color.Gold);
            barraTema.Dock = DockStyle.Top;

            lblAviso = new Label { Dock = DockStyle.Top, Height = 24, BackColor = Color.FromArgb(204, 48, 38), ForeColor = Color.White, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = BackColor };

            // PASSO 01 — Pasta & Status
            var c1 = CriarPassoCard("01", "PASTA E STATUS", Color.FromArgb(46, 110, 198), 14, 96);
            lblStatus = new Label { Location = new Point(62, 30), Size = new Size(370, 20), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), AutoEllipsis = true };
            lblVersao = new Label { Location = new Point(62, 52), Size = new Size(370, 18), ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8.25F), AutoEllipsis = true };
            lblCaminho = new Label { Location = new Point(62, 72), Size = new Size(370, 16), ForeColor = Color.Gray, Font = new Font("Segoe UI", 7.75F), AutoEllipsis = true };
            btnPasta = Btn("Alterar Pasta", new Point(442, 14), new Size(106, 26), Color.FromArgb(62, 72, 92));
            btnAcesso = Btn("ADM / Beta", new Point(442, 46), new Size(106, 26), Color.FromArgb(98, 62, 152));
            btnInst = Btn("v" + AppConfig.VersaoApp, new Point(442, 74), new Size(106, 18), Color.FromArgb(88, 98, 118));
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            c1.Controls.AddRange(new Control[] { lblStatus, lblVersao, lblCaminho, btnPasta, btnAcesso, btnInst });

            // PASSO 02 — Gerenciar Mods
            var c2 = CriarPassoCard("02", "INSTALAR, ATUALIZAR OU DESATIVAR", Color.FromArgb(32, 146, 84), 120, 108);
            btnHab = Btn("Habilitar ModPack", new Point(62, 32), new Size(236, 32), Color.FromArgb(32, 146, 84));
            btnAtu = Btn("Baixar / Atualizar", new Point(308, 32), new Size(236, 32), Color.FromArgb(37, 110, 196));
            btnDesNoob = Btn("Desabilitar só ModPack", new Point(62, 70), new Size(236, 28), Color.FromArgb(196, 118, 28));
            btnDesAll = Btn("Jogo Original (Sem Mods)", new Point(308, 70), new Size(236, 28), Color.FromArgb(186, 56, 54));
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);
            c2.Controls.AddRange(new Control[] { btnHab, btnAtu, btnDesNoob, btnDesAll });

            // PASSO 03 — Gráfico & Modo de Jogo
            var c3 = CriarPassoCard("03", "ESCOLHER GRÁFICO E MODO DE JOGO", Color.FromArgb(132, 68, 178), 238, 116);
            btnGfDes = Btn("Desempenho", new Point(62, 34), new Size(156, 32), Color.FromArgb(14, 148, 150));
            btnGfOri = Btn("Original", new Point(226, 34), new Size(156, 32), Color.FromArgb(84, 100, 124));
            btnGfQua = Btn("Qualidade", new Point(390, 34), new Size(156, 32), Color.FromArgb(142, 68, 173));
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);

            btnMdEst = Btn("Estável", new Point(62, 74), new Size(156, 32), Color.FromArgb(34, 126, 168));
            btnMdBet = Btn("Beta", new Point(226, 74), new Size(156, 32), Color.FromArgb(124, 68, 186));
            btnMdPub = Btn("Público (ADM)", new Point(390, 74), new Size(156, 32), Color.FromArgb(20, 125, 118));
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            c3.Controls.AddRange(new Control[] { btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub });

            // PASSO 04 — Abrir o Jogo
            var c4 = CriarPassoCard("04", "ABRIR O R.E.P.O.", Color.FromArgb(40, 46, 60), 364, 88);
            btnPlay = Btn("▶  Abrir R.E.P.O. pela Steam", new Point(62, 34), new Size(276, 40), Color.FromArgb(34, 139, 76), new Font("Segoe UI", 9.5F, FontStyle.Bold));
            btnKill = Btn("Fechar Jogo", new Point(346, 34), new Size(106, 40), Color.FromArgb(172, 46, 46));
            btnToggleLog = Btn("Log ▾", new Point(460, 34), new Size(86, 40), Color.FromArgb(72, 82, 102));
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnKill.Click += (s, e) => Controller.FecharJogo();
            btnToggleLog.Click += (s, e) => { _logAberto = !_logAberto; pnlLogWrap.Visible = _logAberto; btnToggleLog.Text = _logAberto ? "Log ▴" : "Log ▾"; };
            c4.Controls.AddRange(new Control[] { btnPlay, btnKill, btnToggleLog });

            // Card Extra ADM
            pnlAdmCard = CriarPassoCard("ADM", "PAINEL ADMINISTRADOR", Color.FromArgb(196, 134, 24), 462, 114);
            pnlAdmCard.Visible = false;
            chkLau = new CheckBox { Text = "Ignorar launcher", Location = new Point(62, 30), AutoSize = true, Font = new Font("Segoe UI", 8.25F) };
            chkMod = new CheckBox { Text = "Ignorar mods", Location = new Point(196, 30), AutoSize = true, Font = new Font("Segoe UI", 8.25F) };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            btnSync = Btn("Carimbar Sync", new Point(62, 54), new Size(116, 26), Color.FromArgb(108, 72, 168));
            btnWl = Btn("ModsPermitidos", new Point(184, 54), new Size(122, 26), Color.FromArgb(84, 96, 114));
            btnPubTxt = Btn("Publico.txt", new Point(312, 54), new Size(96, 26), Color.FromArgb(20, 125, 118));
            btnPromover = Btn("Promover Beta -> Estável", new Point(414, 54), new Size(134, 26), Color.FromArgb(24, 134, 92));
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            pnlAdmCard.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });

            scroll.Controls.AddRange(new Control[] { c1, c2, c3, c4, pnlAdmCard });

            pnlLogWrap = new Panel { Dock = DockStyle.Bottom, Height = 128, Padding = new Padding(16, 4, 16, 8), BackColor = BackColor, Visible = false };
            txtLog = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.FromArgb(24, 27, 32), ForeColor = Color.Gainsboro, Font = new Font("Consolas", 8.5F) };
            pnlLogWrap.Controls.Add(txtLog);

            var pnlProg = new Panel { Dock = DockStyle.Bottom, Height = 20, Padding = new Padding(16, 2, 16, 6), BackColor = BackColor };
            prog = new ProgressBar { Dock = DockStyle.Fill };
            pnlProg.Controls.Add(prog);

            Controls.AddRange(new Control[] { scroll, pnlLogWrap, pnlProg, lblAviso, barraTema });
        }

        private Panel CriarPassoCard(string numero, string titulo, Color faixa, int top, int height)
        {
            var card = new Panel { Location = new Point(16, top), Size = new Size(560, height), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            var strip = new Panel { Dock = DockStyle.Left, Width = 48, BackColor = faixa };
            var lblN = new Label { Text = numero, Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font("Segoe UI", 11.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            strip.Controls.Add(lblN);
            var lblT = new Label { Text = titulo, Location = new Point(62, 8), AutoSize = true, ForeColor = faixa, Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };
            card.Controls.Add(strip);
            card.Controls.Add(lblT);
            return card;
        }

        private Button Btn(string txt, Point p, Size sz, Color cor, Font f = null)
        {
            var b = new Button { Text = txt, Location = p, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = cor, ForeColor = Color.White, Font = f ?? new Font("Segoe UI", 8.25F, FontStyle.Bold), Cursor = Cursors.Hand, Tag = cor };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void SetBtn(Button b, bool on, bool active = false)
        {
            b.Enabled = on;
            b.FlatAppearance.BorderSize = active ? 3 : 0;
            b.FlatAppearance.BorderColor = Color.Gold;
            if (b.Tag is Color c) b.BackColor = on ? c : Color.FromArgb(168, 173, 182);
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = s.TextoAvisoMods;
                lblStatus.Text = s.TextoStatusMod; lblStatus.ForeColor = s.CorStatusMod;
                lblVersao.Text = s.TextoStatusVersao;
                lblCaminho.Text = s.TextoCaminhoJogo;

                btnAcesso.Text = s.TextoBtnAcesso; SetBtn(btnAcesso, !s.Ocupado);
                SetBtn(btnPasta, s.LiberarModBotoes);
                btnInst.Text = s.InstaladorDesatualizado ? "ATUALIZAR!" : "v" + s.VersaoApp;
                btnInst.Tag = s.InstaladorDesatualizado ? Color.FromArgb(204, 48, 38) : Color.FromArgb(88, 98, 118);
                SetBtn(btnInst, !s.Ocupado);

                SetBtn(btnHab, s.LiberarModBotoes);
                SetBtn(btnAtu, s.LiberarModBotoes);
                btnDesNoob.Text = s.ModoAdmin ? "Ativar Modo Público" : "Desabilitar só ModPack";
                SetBtn(btnDesNoob, s.LiberarModBotoes);
                SetBtn(btnDesAll, s.LiberarModBotoes);

                SetBtn(btnGfDes, (s.PodeTrocarGrafico && s.DispDesempenho) || (s.ModoGraficoAtual == ModoGrafico.Desempenho && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Desempenho);
                SetBtn(btnGfOri, s.PodeTrocarGrafico || (s.ModoGraficoAtual == ModoGrafico.Original && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Original);
                SetBtn(btnGfQua, (s.PodeTrocarGrafico && s.DispQualidade) || (s.ModoGraficoAtual == ModoGrafico.Qualidade && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Qualidade);

                btnMdEst.Visible = s.ModoBetaOuAdmin;
                btnMdBet.Visible = s.ModoBetaOuAdmin;
                btnMdPub.Visible = s.ModoAdmin;
                SetBtn(btnMdEst, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Estavel && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel);
                SetBtn(btnMdBet, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Beta && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta);
                SetBtn(btnMdPub, s.ModoAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Publico && !s.Ocupado)), s.ModoAdmin && s.ModoJogoAtual == ModoJogo.Publico);

                btnPlay.Text = "▶  " + s.TextoBtnAbrirJogo; SetBtn(btnPlay, s.PodeAbrirJogo);
                SetBtn(btnKill, s.PodeFecharJogo);

                pnlAdmCard.Visible = s.ModoAdmin;
                chkLau.Checked = s.IgnorarUpdateLauncher; chkLau.Enabled = !s.Ocupado && s.ModoAdmin;
                chkMod.Checked = s.IgnorarUpdateMods; chkMod.Enabled = !s.Ocupado && s.ModoAdmin;
                SetBtn(btnSync, s.LiberarModBotoes && s.ModoAdmin);
                SetBtn(btnWl, !s.Ocupado && s.ModoAdmin);
                SetBtn(btnPubTxt, !s.Ocupado && s.ModoAdmin);
                SetBtn(btnPromover, !s.Ocupado && s.ModoAdmin);
            }
            finally { _sync = false; }
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Color.Gainsboro);
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int v, ProgressBarStyle st) { prog.Style = st; if (st == ProgressBarStyle.Continuous) prog.Value = v; }
    }
}
