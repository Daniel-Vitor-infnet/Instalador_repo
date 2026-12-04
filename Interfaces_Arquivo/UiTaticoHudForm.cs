using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiTaticoHudForm : BaseModManagerForm
    {
        private static readonly Color Neon = Color.FromArgb(62, 238, 162);
        private static readonly Color Ambar = Color.FromArgb(255, 196, 62);
        private static readonly Color Fundo = Color.FromArgb(10, 14, 17);

        private Panel barraTema;
        private ChamferPanel pnlAdm;
        private LedIndicator ledPack, ledGraf, ledModo, ledJogo;
        private Label lblPack, lblGraf, lblModo, lblJogo, lblCaminho, lblVer, lblAviso;
        private Button btnAcesso, btnPasta, btnInst, btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog;
        private bool _sync;

        public UiTaticoHudForm(ModManagerController controller) : base(controller)
        {
            Montar();
        }

        private void Montar()
        {
            Text = "R.E.P.O. // TACTICAL HUD TERMINAL";
            ClientSize = new Size(740, 580);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Fundo;
            Font = new Font("Consolas", 8.75F);

            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(18, 26, 30), Ambar);
            barraTema.Dock = DockStyle.Top;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.FromArgb(14, 20, 24) };
            var lT = new Label { Text = "> R.E.P.O. // MOD_SYS v" + AppConfig.VersaoApp, ForeColor = Neon, Font = new Font("Consolas", 11F, FontStyle.Bold), Location = new Point(14, 12), AutoSize = true };
            btnInst = HudBtn("[UPD_EXE]", new Point(440, 9), new Size(88, 26), Color.FromArgb(26, 38, 44), Neon);
            btnPasta = HudBtn("[DIR]", new Point(534, 9), new Size(64, 26), Color.FromArgb(26, 38, 44), Neon);
            btnAcesso = HudBtn("[AUTH]", new Point(604, 9), new Size(120, 26), Color.FromArgb(40, 32, 18), Ambar);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);
            pnlTop.Controls.AddRange(new Control[] { lT, btnInst, btnPasta, btnAcesso });

            lblAviso = new Label { Dock = DockStyle.Top, Height = 22, BackColor = Color.FromArgb(145, 24, 24), ForeColor = Color.White, Font = new Font("Consolas", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Fundo };

            // Painel LEDs de Telemetria
            var pnlLed = new ChamferPanel { Location = new Point(14, 10), Size = new Size(712, 82), FillColor = Color.FromArgb(15, 22, 26), BorderColor = Neon };
            ledPack = new LedIndicator { Location = new Point(16, 16) }; lblPack = new Label { Location = new Point(34, 14), Size = new Size(320, 18), ForeColor = Color.White, AutoEllipsis = true };
            ledJogo = new LedIndicator { Location = new Point(366, 16) }; lblJogo = new Label { Location = new Point(384, 14), Size = new Size(310, 18), ForeColor = Color.White, AutoEllipsis = true };
            ledGraf = new LedIndicator { Location = new Point(16, 38) }; lblGraf = new Label { Location = new Point(34, 36), Size = new Size(320, 18), ForeColor = Ambar, AutoEllipsis = true };
            ledModo = new LedIndicator { Location = new Point(366, 38) }; lblModo = new Label { Location = new Point(384, 36), Size = new Size(310, 18), ForeColor = Color.Plum, AutoEllipsis = true };
            lblCaminho = new Label { Location = new Point(16, 60), Size = new Size(430, 16), ForeColor = Color.Gray, Font = new Font("Consolas", 7.75F), AutoEllipsis = true };
            lblVer = new Label { Location = new Point(450, 60), Size = new Size(248, 16), ForeColor = Neon, Font = new Font("Consolas", 7.75F), TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
            pnlLed.Controls.AddRange(new Control[] { ledPack, lblPack, ledJogo, lblJogo, ledGraf, lblGraf, ledModo, lblModo, lblCaminho, lblVer });

            // Comandos de Pacote + Execução
            btnHab = HudBtn("[1] HABILITAR MODPACK", new Point(14, 102), new Size(230, 40), Color.FromArgb(16, 54, 38), Neon);
            btnAtu = HudBtn("[2] BAIXAR / ATUALIZAR", new Point(255, 102), new Size(230, 40), Color.FromArgb(18, 44, 68), Color.Cyan);
            btnPlay = HudBtn("[▶] LAUNCH R.E.P.O.", new Point(496, 102), new Size(230, 40), Color.FromArgb(24, 72, 42), Color.Lime);
            btnDesNoob = HudBtn("[3] MODO PÚBLICO / PESSOAL", new Point(14, 150), new Size(230, 36), Color.FromArgb(52, 38, 16), Ambar);
            btnDesAll = HudBtn("[4] PURGE ALL (VANILLA)", new Point(255, 150), new Size(230, 36), Color.FromArgb(62, 22, 22), Color.Salmon);
            btnKill = HudBtn("[X] TERMINATE R.E.P.O.", new Point(496, 150), new Size(230, 36), Color.FromArgb(72, 20, 20), Color.OrangeRed);
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);
            btnKill.Click += (s, e) => Controller.FecharJogo();

            // Modos lado a lado (Gráfico | Modo de Jogo)
            var pnlGraf = new ChamferPanel { Location = new Point(14, 196), Size = new Size(348, 72), FillColor = Color.FromArgb(15, 22, 26), BorderColor = Ambar };
            var lGt = new Label { Text = "GFX_PROFILE", ForeColor = Ambar, Location = new Point(12, 8), AutoSize = true };
            btnGfDes = HudBtn("PERF", new Point(12, 30), new Size(102, 30), Color.FromArgb(24, 34, 40), Color.White);
            btnGfOri = HudBtn("ORIG", new Point(122, 30), new Size(102, 30), Color.FromArgb(24, 34, 40), Color.White);
            btnGfQua = HudBtn("QUAL", new Point(232, 30), new Size(102, 30), Color.FromArgb(24, 34, 40), Color.White);
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            pnlGraf.Controls.AddRange(new Control[] { lGt, btnGfDes, btnGfOri, btnGfQua });

            var pnlModo = new ChamferPanel { Location = new Point(378, 196), Size = new Size(348, 72), FillColor = Color.FromArgb(18, 18, 28), BorderColor = Color.MediumPurple };
            var lMt = new Label { Text = "GAME_MODE (BETA/ADM)", ForeColor = Color.Plum, Location = new Point(12, 8), AutoSize = true };
            btnMdEst = HudBtn("ESTÁVEL", new Point(12, 30), new Size(102, 30), Color.FromArgb(26, 30, 44), Color.White);
            btnMdBet = HudBtn("BETA", new Point(122, 30), new Size(102, 30), Color.FromArgb(26, 30, 44), Color.White);
            btnMdPub = HudBtn("PÚBLICO", new Point(232, 30), new Size(102, 30), Color.FromArgb(26, 30, 44), Color.White);
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            pnlModo.Controls.AddRange(new Control[] { lMt, btnMdEst, btnMdBet, btnMdPub });

            // Painel ADM Tático
            pnlAdm = new ChamferPanel { Location = new Point(14, 278), Size = new Size(712, 72), FillColor = Color.FromArgb(22, 20, 14), BorderColor = Ambar, Visible = false };
            chkLau = new CheckBox { Text = "BYPASS_EXE_LOCK", ForeColor = Ambar, Location = new Point(14, 8), AutoSize = true };
            chkMod = new CheckBox { Text = "BYPASS_MOD_UPD", ForeColor = Ambar, Location = new Point(176, 8), AutoSize = true };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            btnSync = HudBtn("SIGN_SYNC", new Point(14, 34), new Size(136, 28), Color.FromArgb(44, 30, 68), Color.White);
            btnWl = HudBtn("WHITELIST.CFG", new Point(158, 34), new Size(146, 28), Color.FromArgb(36, 42, 52), Color.White);
            btnPubTxt = HudBtn("PUBLICO.TXT", new Point(312, 34), new Size(136, 28), Color.FromArgb(16, 56, 54), Neon);
            btnPromover = HudBtn("GIT_PROMOTE BETA->STABLE", new Point(456, 34), new Size(242, 28), Color.FromArgb(18, 64, 42), Color.Lime);
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            pnlAdm.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });

            prog = new ProgressBar { Location = new Point(14, 358), Size = new Size(712, 12) };
            txtLog = new RichTextBox { Location = new Point(14, 378), Size = new Size(712, 118), ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(6, 10, 12), ForeColor = Neon, Font = new Font("Consolas", 8.5F) };

            body.Controls.AddRange(new Control[] { pnlLed, btnHab, btnAtu, btnPlay, btnDesNoob, btnDesAll, btnKill, pnlGraf, pnlModo, pnlAdm, prog, txtLog });
            Controls.AddRange(new Control[] { body, lblAviso, pnlTop, barraTema });
        }

        private Button HudBtn(string txt, Point p, Size sz, Color back, Color fore)
        {
            var b = new Button { Text = txt, Location = p, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = new Font("Consolas", 8.5F, FontStyle.Bold), Cursor = Cursors.Hand, Tag = back };
            b.FlatAppearance.BorderColor = fore;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void SetHud(Button b, bool on, bool active = false)
        {
            b.Enabled = on;
            b.FlatAppearance.BorderSize = active ? 2 : 1;
            b.FlatAppearance.BorderColor = active ? Color.Yellow : (on ? b.ForeColor : Color.DimGray);
            if (b.Tag is Color c) b.BackColor = on ? c : Color.FromArgb(24, 28, 32);
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = "!! " + s.TextoAvisoMods;

                ledPack.LedColor = s.MostrarAvisoMods ? Color.Red : (s.PluginsOk ? Neon : Color.OrangeRed);
                ledJogo.LedColor = s.JogoAberto ? Color.Lime : (s.JogoAbrindo ? Ambar : Color.DimGray);
                ledGraf.LedColor = s.ModoGraficoAtual == ModoGrafico.Misto ? Color.Red : Ambar;
                ledModo.LedColor = s.ModoJogoAtual == ModoJogo.Beta ? Color.MediumOrchid : (s.ModoJogoAtual == ModoJogo.Publico ? Color.Cyan : Neon);

                lblPack.Text = s.TextoStatusMod;
                lblJogo.Text = s.JogoAberto ? "PROC: REPO.exe ONLINE" : (s.JogoAbrindo ? "PROC: STARTING..." : "PROC: OFFLINE");
                lblGraf.Text = s.TextoGraficoAtual;
                lblModo.Text = s.TextoModoJogoAtual;
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblVer.Text = s.TextoStatusVersao;

                btnAcesso.Text = "[" + s.TextoBtnAcesso.ToUpperInvariant() + "]"; SetHud(btnAcesso, !s.Ocupado);
                SetHud(btnPasta, s.LiberarModBotoes);
                btnInst.Text = s.InstaladorDesatualizado ? "[!UPD_EXE!]" : "[UPD_EXE]"; SetHud(btnInst, !s.Ocupado, s.InstaladorDesatualizado);

                SetHud(btnHab, s.LiberarModBotoes);
                SetHud(btnAtu, s.LiberarModBotoes);
                SetHud(btnDesNoob, s.LiberarModBotoes);
                SetHud(btnDesAll, s.LiberarModBotoes);
                SetHud(btnPlay, s.PodeAbrirJogo);
                SetHud(btnKill, s.PodeFecharJogo);

                SetHud(btnGfDes, (s.PodeTrocarGrafico && s.DispDesempenho) || (s.ModoGraficoAtual == ModoGrafico.Desempenho && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Desempenho);
                SetHud(btnGfOri, s.PodeTrocarGrafico || (s.ModoGraficoAtual == ModoGrafico.Original && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Original);
                SetHud(btnGfQua, (s.PodeTrocarGrafico && s.DispQualidade) || (s.ModoGraficoAtual == ModoGrafico.Qualidade && !s.Ocupado), s.ModoGraficoAtual == ModoGrafico.Qualidade);

                btnMdPub.Visible = s.ModoAdmin;
                SetHud(btnMdEst, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Estavel && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel);
                SetHud(btnMdBet, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Beta && !s.Ocupado)), s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta);
                SetHud(btnMdPub, s.ModoAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Publico && !s.Ocupado)), s.ModoAdmin && s.ModoJogoAtual == ModoJogo.Publico);

                pnlAdm.Visible = s.ModoAdmin;
                prog.Top = s.ModoAdmin ? 358 : 280;
                txtLog.Top = prog.Top + 20;
                txtLog.Height = (s.ModoAdmin ? 120 : 198);

                chkLau.Checked = s.IgnorarUpdateLauncher; chkLau.Enabled = !s.Ocupado && s.ModoAdmin;
                chkMod.Checked = s.IgnorarUpdateMods; chkMod.Enabled = !s.Ocupado && s.ModoAdmin;
                SetHud(btnSync, s.LiberarModBotoes && s.ModoAdmin);
                SetHud(btnWl, !s.Ocupado && s.ModoAdmin);
                SetHud(btnPubTxt, !s.Ocupado && s.ModoAdmin);
                SetHud(btnPromover, !s.Ocupado && s.ModoAdmin);
            }
            finally { _sync = false; }
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Neon);
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int v, ProgressBarStyle st) { prog.Style = st; if (st == ProgressBarStyle.Continuous) prog.Value = v; }
    }
}
