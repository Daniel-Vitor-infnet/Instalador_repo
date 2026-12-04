using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiGamerCompactoForm : BaseModManagerForm
    {
        private const int AlturaFechada = 408;
        private const int AlturaComLog = 560;

        private Panel barraTema, pnlLogDrawer, pnlAdmBar;
        private Label lblTitulo, lblStatus, lblVersao, lblCaminho, lblAviso;
        private Button btnPlay, btnKill, btnHab, btnAtu, btnDesNoob, btnDesAll, btnPasta, btnAcesso, btnInst, btnToggleLog;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog;
        private bool _logAberto, _sync;

        public UiGamerCompactoForm(ModManagerController controller) : base(controller)
        {
            Montar();
        }

        private void Montar()
        {
            Text = "R.E.P.O. — Dashboard Gamer";
            ClientSize = new Size(820, AlturaFechada);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(16, 18, 24);
            Font = new Font("Segoe UI", 9F);

            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(26, 30, 42), Color.Gold);
            barraTema.Dock = DockStyle.Top;

            // Topo compacto horizontal
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(22, 25, 34) };
            lblTitulo = new Label { Text = "R.E.P.O. MOD LAUNCHER  •  v" + AppConfig.VersaoApp, ForeColor = Color.White, Font = new Font("Segoe UI", 11F, FontStyle.Bold), Location = new Point(16, 8), AutoSize = true };
            lblCaminho = new Label { ForeColor = Color.FromArgb(150, 160, 175), Font = new Font("Segoe UI", 8F), Location = new Point(16, 30), Size = new Size(470, 16), AutoEllipsis = true };
            btnInst = Btn("Update App", new Point(500, 11), new Size(96, 28), Color.FromArgb(52, 62, 84));
            btnPasta = Btn("Pasta", new Point(604, 11), new Size(68, 28), Color.FromArgb(44, 50, 66));
            btnAcesso = Btn("ADM / Beta", new Point(680, 11), new Size(122, 28), Color.FromArgb(84, 56, 134));
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);
            pnlTop.Controls.AddRange(new Control[] { lblTitulo, lblCaminho, btnInst, btnPasta, btnAcesso });

            lblAviso = new Label { Dock = DockStyle.Top, Height = 22, BackColor = Color.FromArgb(204, 48, 38), ForeColor = Color.White, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            // Corpo principal em 2 colunas horizontais
            var pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(16, 18, 24) };

            // Coluna Esquerda (Hero: Jogar + Ações Principais)
            var cardLeft = new RoundedPanel { Location = new Point(14, 12), Size = new Size(340, 260), FillColor = Color.FromArgb(24, 28, 38), BorderColor = Color.FromArgb(48, 56, 76) };
            lblStatus = new Label { Location = new Point(14, 12), Size = new Size(312, 22), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), ForeColor = Color.White, AutoEllipsis = true };
            lblVersao = new Label { Location = new Point(14, 36), Size = new Size(312, 18), ForeColor = Color.LightGray, Font = new Font("Segoe UI", 8.25F), AutoEllipsis = true };

            btnPlay = Btn("▶  JOGAR R.E.P.O.", new Point(14, 64), new Size(216, 58), Color.FromArgb(32, 168, 92), new Font("Segoe UI", 11F, FontStyle.Bold));
            btnKill = Btn("FECHAR", new Point(238, 64), new Size(88, 58), Color.FromArgb(178, 46, 46));
            btnHab = Btn("Habilitar ModPack", new Point(14, 134), new Size(152, 50), Color.FromArgb(36, 128, 76));
            btnAtu = Btn("Baixar / Atualizar", new Point(174, 134), new Size(152, 50), Color.FromArgb(38, 110, 198));
            btnDesNoob = Btn("Só Mods Pessoais", new Point(14, 194), new Size(152, 48), Color.FromArgb(196, 118, 28));
            btnDesAll = Btn("Jogo Original", new Point(174, 194), new Size(152, 48), Color.FromArgb(164, 52, 52));
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnKill.Click += (s, e) => Controller.FecharJogo();
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);
            cardLeft.Controls.AddRange(new Control[] { lblStatus, lblVersao, btnPlay, btnKill, btnHab, btnAtu, btnDesNoob, btnDesAll });

            // Coluna Direita (Tiles Gráfico + Modo de Jogo)
            var cardGraf = new RoundedPanel { Location = new Point(368, 12), Size = new Size(436, 122), FillColor = Color.FromArgb(24, 28, 38), BorderColor = Color.FromArgb(48, 56, 76) };
            var lGt = new Label { Text = "PERFIL GRÁFICO", ForeColor = Color.Gold, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(14, 10), AutoSize = true };
            btnGfDes = Btn("DESEMPENHO\n+ FPS", new Point(14, 34), new Size(130, 72), Color.FromArgb(14, 148, 150));
            btnGfOri = Btn("ORIGINAL\nPadrão", new Point(153, 34), new Size(130, 72), Color.FromArgb(76, 90, 112));
            btnGfQua = Btn("QUALIDADE\nVisual+", new Point(292, 34), new Size(130, 72), Color.FromArgb(142, 68, 173));
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            cardGraf.Controls.AddRange(new Control[] { lGt, btnGfDes, btnGfOri, btnGfQua });

            var cardModo = new RoundedPanel { Location = new Point(368, 146), Size = new Size(436, 126), FillColor = Color.FromArgb(28, 25, 42), BorderColor = Color.FromArgb(84, 68, 126) };
            var lMt = new Label { Text = "MODO DE JOGO (BETA / ADM)", ForeColor = Color.FromArgb(215, 190, 255), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(14, 10), AutoSize = true };
            btnMdEst = Btn("ESTÁVEL\nOficial", new Point(14, 36), new Size(130, 74), Color.FromArgb(34, 126, 168));
            btnMdBet = Btn("BETA\nTestes", new Point(153, 36), new Size(130, 74), Color.FromArgb(124, 68, 186));
            btnMdPub = Btn("PÚBLICO\nPublico.txt", new Point(292, 36), new Size(130, 74), Color.FromArgb(20, 125, 118));
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            cardModo.Controls.AddRange(new Control[] { lMt, btnMdEst, btnMdBet, btnMdPub });

            // Faixa ADM rápida
            pnlAdmBar = new Panel { Location = new Point(14, 280), Size = new Size(790, 36), BackColor = Color.FromArgb(30, 34, 46), Visible = false };
            chkLau = new CheckBox { Text = "Ign. Launcher", ForeColor = Color.White, Location = new Point(8, 8), AutoSize = true, Font = new Font("Segoe UI", 8F) };
            chkMod = new CheckBox { Text = "Ign. Mods", ForeColor = Color.White, Location = new Point(108, 8), AutoSize = true, Font = new Font("Segoe UI", 8F) };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            btnSync = Btn("Carimbar Sync", new Point(196, 5), new Size(116, 26), Color.FromArgb(108, 72, 168));
            btnWl = Btn("ModsPermitidos", new Point(318, 5), new Size(124, 26), Color.FromArgb(74, 86, 104));
            btnPubTxt = Btn("Publico.txt", new Point(448, 5), new Size(96, 26), Color.FromArgb(20, 125, 118));
            btnPromover = Btn("Promover Beta -> Estável", new Point(550, 5), new Size(232, 26), Color.FromArgb(24, 134, 92));
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            pnlAdmBar.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });

            // Barra de progresso + botão expandir log
            prog = new ProgressBar { Location = new Point(14, 324), Size = new Size(650, 18) };
            btnToggleLog = Btn("▼ Console", new Point(676, 320), new Size(128, 26), Color.FromArgb(42, 48, 64));
            btnToggleLog.Click += (s, e) =>
            {
                _logAberto = !_logAberto;
                pnlLogDrawer.Visible = _logAberto;
                btnToggleLog.Text = _logAberto ? "▲ Ocultar Log" : "▼ Console";
                ClientSize = new Size(820, _logAberto ? AlturaComLog : AlturaFechada);
            };

            pnlLogDrawer = new Panel { Dock = DockStyle.Bottom, Height = 152, Padding = new Padding(14, 4, 14, 12), BackColor = Color.FromArgb(16, 18, 24), Visible = false };
            txtLog = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(12, 14, 18), ForeColor = Color.Gainsboro, Font = new Font("Consolas", 8.75F) };
            pnlLogDrawer.Controls.Add(txtLog);

            pnlBody.Controls.AddRange(new Control[] { cardLeft, cardGraf, cardModo, pnlAdmBar, prog, btnToggleLog });
            Controls.AddRange(new Control[] { pnlBody, pnlLogDrawer, lblAviso, pnlTop, barraTema });
        }

        private Button Btn(string txt, Point p, Size sz, Color c, Font f = null)
        {
            var b = new Button { Text = txt, Location = p, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = c, ForeColor = Color.White, Font = f ?? new Font("Segoe UI", 8.25F, FontStyle.Bold), Cursor = Cursors.Hand, Tag = c };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void SetBtn(Button b, bool on, bool active = false)
        {
            b.Enabled = on;
            b.FlatAppearance.BorderSize = active ? 3 : 0;
            b.FlatAppearance.BorderColor = Color.Gold;
            if (b.Tag is Color c) b.BackColor = on ? c : Color.FromArgb(52, 56, 66);
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = s.TextoAvisoMods;
                lblStatus.Text = s.TextoStatusMod;
                lblVersao.Text = s.TextoStatusVersao;

                btnAcesso.Text = s.TextoBtnAcesso; SetBtn(btnAcesso, !s.Ocupado);
                SetBtn(btnPasta, s.LiberarModBotoes);
                btnInst.Tag = s.InstaladorDesatualizado ? Color.FromArgb(204, 48, 38) : Color.FromArgb(52, 62, 84);
                btnInst.Text = s.InstaladorDesatualizado ? "ATUALIZAR!" : "Update App";
                SetBtn(btnInst, !s.Ocupado);

                btnPlay.Text = s.JogoAberto ? "JOGO ABERTO" : (s.JogoAbrindo ? "ABRINDO..." : "▶  JOGAR R.E.P.O.");
                SetBtn(btnPlay, s.PodeAbrirJogo);
                SetBtn(btnKill, s.PodeFecharJogo);
                SetBtn(btnHab, s.LiberarModBotoes);
                SetBtn(btnAtu, s.LiberarModBotoes);
                btnDesNoob.Text = s.ModoAdmin ? "Modo Público" : "Só Pessoais";
                SetBtn(btnDesNoob, s.LiberarModBotoes);
                SetBtn(btnDesAll, s.LiberarModBotoes);

                SetBtn(btnGfDes, (s.PodeTrocarGrafico && s.DispDesempenho) || (s.ModoGraficoAtual == ModoGrafico.Desempenho && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Desempenho);
                SetBtn(btnGfOri, s.PodeTrocarGrafico || (s.ModoGraficoAtual == ModoGrafico.Original && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Original);
                SetBtn(btnGfQua, (s.PodeTrocarGrafico && s.DispQualidade) || (s.ModoGraficoAtual == ModoGrafico.Qualidade && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Qualidade);

                btnMdPub.Visible = s.ModoAdmin;
                SetBtn(btnMdEst, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Estavel && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel);
                SetBtn(btnMdBet, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Beta && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta);
                SetBtn(btnMdPub, s.ModoAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Publico && !s.Ocupado)), s.ModoAdmin && s.ModoJogoAtual == ModoJogo.Publico);

                pnlAdmBar.Visible = s.ModoAdmin;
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
