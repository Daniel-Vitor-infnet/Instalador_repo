using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiMacAquaForm : BaseModManagerForm
    {
        private Panel barraTema, pgVisao, pgModos, pgLog, pgAdm;
        private Button seg0, seg1, seg2, seg3, btnAcesso, btnPasta, btnInst;
        private Button btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private Label lblStatus, lblVer, lblBak, lblAdm, lblCaminho, lblAviso, lblGfDica, lblMdDica;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog;
        private int _segAtual;
        private bool _sync;

        public UiMacAquaForm(ModManagerController controller) : base(controller)
        {
            Montar();
            SelecionarSegmento(0);
        }

        private void Montar()
        {
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(242, 242, 247);
            Font = new Font("Segoe UI", 9F);

            Paint += (s, e) =>
            {
                using (var p = new Pen(Color.FromArgb(200, 200, 210), 1))
                    e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            };

            // Toolbar unificada estilo macOS com semáforo funcional à esquerda e seletor segmentado no centro
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(232, 232, 238) };
            HabilitarArrasteJanela(toolbar);

            var dotClose = CriarSemaforo(Color.FromArgb(255, 95, 86), new Point(14, 19), () => Close());
            var dotMin = CriarSemaforo(Color.FromArgb(255, 189, 46), new Point(34, 19), () => WindowState = FormWindowState.Minimized);
            var dotDeco = CriarSemaforo(Color.FromArgb(39, 201, 63), new Point(54, 19), () => { });

            var segBox = new RoundedPanel { Location = new Point(136, 11), Size = new Size(340, 30), FillColor = Color.FromArgb(216, 216, 224), BorderColor = Color.Transparent, CornerRadius = 8 };
            seg0 = SegBtn("Visão Geral", 3, 82, () => SelecionarSegmento(0));
            seg1 = SegBtn("Modos", 87, 82, () => SelecionarSegmento(1));
            seg2 = SegBtn("Registro", 171, 82, () => SelecionarSegmento(2));
            seg3 = SegBtn("ADM", 255, 82, () => SelecionarSegmento(3));
            segBox.Controls.AddRange(new Control[] { seg0, seg1, seg2, seg3 });

            btnAcesso = MacBtn("ADM / Beta", new Point(526, 12), new Size(100, 28), Color.White, Color.FromArgb(0, 122, 255));
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);
            toolbar.Controls.AddRange(new Control[] { dotClose, dotMin, dotDeco, segBox, btnAcesso });

            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(224, 226, 234), Color.FromArgb(0, 90, 200));
            barraTema.Dock = DockStyle.Top;

            lblAviso = new Label { Dock = DockStyle.Top, Height = 24, BackColor = Color.FromArgb(255, 59, 48), ForeColor = Color.White, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            var foot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.FromArgb(236, 236, 242) };
            lblCaminho = new Label { Location = new Point(16, 9), Size = new Size(360, 16), ForeColor = Color.FromArgb(110, 110, 122), Font = new Font("Segoe UI", 8F), AutoEllipsis = true };
            prog = new ProgressBar { Location = new Point(390, 10), Size = new Size(150, 14) };
            btnPasta = MacBtn("Pasta...", new Point(550, 5), new Size(74, 24), Color.White, Color.FromArgb(50, 50, 60));
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            foot.Controls.AddRange(new Control[] { lblCaminho, prog, btnPasta });

            var container = new Panel { Dock = DockStyle.Fill, BackColor = BackColor };

            // --- VISÃO GERAL ---
            pgVisao = new Panel { Dock = DockStyle.Fill };
            var cardS = new RoundedPanel { Location = new Point(22, 16), Size = new Size(596, 112), FillColor = Color.White, BorderColor = Color.FromArgb(225, 225, 232), CornerRadius = 14 };
            lblStatus = new Label { Location = new Point(18, 14), Size = new Size(440, 22), Font = new Font("Segoe UI", 10.5F, FontStyle.Bold) };
            lblVer = new Label { Location = new Point(18, 40), Size = new Size(440, 18), ForeColor = Color.FromArgb(90, 90, 102) };
            lblBak = new Label { Location = new Point(18, 62), Size = new Size(440, 18), ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.25F) };
            lblAdm = new Label { Location = new Point(18, 84), Size = new Size(440, 18), Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };
            btnInst = MacBtn("v" + AppConfig.VersaoApp, new Point(474, 16), new Size(106, 28), Color.FromArgb(242, 242, 247), Color.FromArgb(0, 122, 255));
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            cardS.Controls.AddRange(new Control[] { lblStatus, lblVer, lblBak, lblAdm, btnInst });

            btnHab = MacBtn("Habilitar ModPack", new Point(22, 144), new Size(290, 48), Color.FromArgb(52, 199, 89), Color.White);
            btnAtu = MacBtn("Baixar / Atualizar", new Point(328, 144), new Size(290, 48), Color.FromArgb(0, 122, 255), Color.White);
            btnDesNoob = MacBtn("Desabilitar só ModPack", new Point(22, 202), new Size(290, 44), Color.White, Color.FromArgb(214, 116, 0));
            btnDesAll = MacBtn("Desabilitar TODOS os Mods", new Point(328, 202), new Size(290, 44), Color.White, Color.FromArgb(220, 48, 42));
            btnPlay = MacBtn("Abrir R.E.P.O. pela Steam", new Point(22, 266), new Size(424, 46), Color.FromArgb(28, 28, 30), Color.White);
            btnKill = MacBtn("Fechar Jogo", new Point(458, 266), new Size(160, 46), Color.FromArgb(255, 232, 232), Color.FromArgb(215, 42, 36));
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnKill.Click += (s, e) => Controller.FecharJogo();
            pgVisao.Controls.AddRange(new Control[] { cardS, btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill });

            // --- MODOS ---
            pgModos = new Panel { Dock = DockStyle.Fill };
            var cG = new RoundedPanel { Location = new Point(22, 16), Size = new Size(596, 138), FillColor = Color.White, BorderColor = Color.FromArgb(225, 225, 232), CornerRadius = 14 };
            var lGt = new Label { Text = "Modo Gráfico", Font = new Font("Segoe UI", 10F, FontStyle.Bold), Location = new Point(18, 12), AutoSize = true };
            btnGfDes = MacBtn("Desempenho", new Point(18, 44), new Size(180, 48), Color.FromArgb(242, 242, 247), Color.Black);
            btnGfOri = MacBtn("Original", new Point(208, 44), new Size(180, 48), Color.FromArgb(242, 242, 247), Color.Black);
            btnGfQua = MacBtn("Qualidade", new Point(398, 44), new Size(180, 48), Color.FromArgb(242, 242, 247), Color.Black);
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            lblGfDica = new Label { Location = new Point(18, 104), Size = new Size(560, 20), ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.25F) };
            cG.Controls.AddRange(new Control[] { lGt, btnGfDes, btnGfOri, btnGfQua, lblGfDica });

            var cM = new RoundedPanel { Location = new Point(22, 168), Size = new Size(596, 142), FillColor = Color.White, BorderColor = Color.FromArgb(225, 225, 232), CornerRadius = 14 };
            var lMt = new Label { Text = "Modo de Jogo", Font = new Font("Segoe UI", 10F, FontStyle.Bold), Location = new Point(18, 12), AutoSize = true };
            btnMdEst = MacBtn("Estável", new Point(18, 44), new Size(180, 50), Color.FromArgb(242, 242, 247), Color.Black);
            btnMdBet = MacBtn("Beta", new Point(208, 44), new Size(180, 50), Color.FromArgb(242, 242, 247), Color.Black);
            btnMdPub = MacBtn("Público", new Point(398, 44), new Size(180, 50), Color.FromArgb(242, 242, 247), Color.Black);
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            lblMdDica = new Label { Location = new Point(18, 106), Size = new Size(560, 22), ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.25F) };
            cM.Controls.AddRange(new Control[] { lMt, btnMdEst, btnMdBet, btnMdPub, lblMdDica });
            pgModos.Controls.AddRange(new Control[] { cG, cM });

            // --- LOG ---
            pgLog = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16) };
            txtLog = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = Color.FromArgb(30, 30, 34), Font = new Font("Consolas", 8.75F) };
            pgLog.Controls.Add(txtLog);

            // --- ADM ---
            pgAdm = new Panel { Dock = DockStyle.Fill };
            var cA = new RoundedPanel { Location = new Point(22, 16), Size = new Size(596, 250), FillColor = Color.White, BorderColor = Color.FromArgb(225, 225, 232), CornerRadius = 14 };
            chkLau = new CheckBox { Text = "Ignorar trava do launcher", Location = new Point(20, 20), AutoSize = true };
            chkMod = new CheckBox { Text = "Ignorar aviso/update dos mods", Location = new Point(240, 20), AutoSize = true };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            btnSync = MacBtn("Carimbar net_sync.dat", new Point(20, 62), new Size(176, 48), Color.FromArgb(242, 238, 252), Color.FromArgb(88, 52, 164));
            btnWl = MacBtn("ModsPermitidos.cfg", new Point(208, 62), new Size(176, 48), Color.FromArgb(242, 242, 247), Color.FromArgb(50, 56, 68));
            btnPubTxt = MacBtn("Publico.txt", new Point(396, 62), new Size(176, 48), Color.FromArgb(226, 246, 244), Color.FromArgb(16, 118, 112));
            btnPromover = MacBtn("Promover Beta -> Estável (Git)", new Point(20, 128), new Size(552, 46), Color.FromArgb(52, 199, 89), Color.White);
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            cA.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });
            pgAdm.Controls.Add(cA);

            container.Controls.AddRange(new Control[] { pgVisao, pgModos, pgLog, pgAdm });
            Controls.AddRange(new Control[] { container, lblAviso, barraTema, toolbar, foot });
        }

        private Panel CriarSemaforo(Color cor, Point loc, Action click)
        {
            var p = new Panel { Location = loc, Size = new Size(13, 13), Cursor = Cursors.Hand, BackColor = Color.Transparent };
            p.Paint += (s, e) => { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(cor)) e.Graphics.FillEllipse(b, 0, 0, 12, 12); };
            p.Click += (s, e) => click();
            return p;
        }

        private Button SegBtn(string txt, int x, int w, Action click)
        {
            var b = new Button { Text = txt, Location = new Point(x, 3), Size = new Size(w, 24), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.25F, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => click();
            return b;
        }

        private Button MacBtn(string txt, Point p, Size sz, Color back, Color fore)
        {
            var b = new Button { Text = txt, Location = p, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = new Font("Segoe UI", 8.75F, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(215, 215, 224);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void SelecionarSegmento(int idx)
        {
            _segAtual = idx;
            pgVisao.Visible = idx == 0; pgModos.Visible = idx == 1; pgLog.Visible = idx == 2; pgAdm.Visible = idx == 3;
            Button[] bs = { seg0, seg1, seg2, seg3 };
            for (int i = 0; i < bs.Length; i++)
            {
                bs[i].BackColor = i == idx ? Color.White : Color.Transparent;
                bs[i].ForeColor = i == idx ? Color.Black : Color.FromArgb(90, 90, 102);
            }
        }

        private void SetChoice(Button b, bool active, bool enabled, Color cor)
        {
            b.Enabled = enabled;
            b.BackColor = active ? cor : Color.FromArgb(242, 242, 247);
            b.ForeColor = active ? Color.White : Color.FromArgb(40, 40, 48);
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                seg3.Visible = s.ModoAdmin;
                if (!s.ModoAdmin && _segAtual == 3) SelecionarSegmento(0);

                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = s.TextoAvisoMods;
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblStatus.Text = s.TextoStatusMod; lblStatus.ForeColor = s.CorStatusMod;
                lblVer.Text = s.TextoStatusVersao;
                lblBak.Text = s.TextoStatusBackup;
                lblAdm.Visible = s.ModoAdmin; lblAdm.Text = s.TextoStatusServidor; lblAdm.ForeColor = s.CorStatusServidor;

                btnAcesso.Text = s.TextoBtnAcesso; btnAcesso.Enabled = !s.Ocupado;
                btnPasta.Enabled = s.LiberarModBotoes;
                btnInst.Text = s.InstaladorDesatualizado ? "Atualizar App!" : "v" + s.VersaoApp;
                btnInst.BackColor = s.InstaladorDesatualizado ? Color.FromArgb(255, 59, 48) : Color.FromArgb(242, 242, 247);
                btnInst.ForeColor = s.InstaladorDesatualizado ? Color.White : Color.FromArgb(0, 122, 255);
                btnInst.Enabled = !s.Ocupado;

                btnHab.Enabled = s.LiberarModBotoes; btnAtu.Enabled = s.LiberarModBotoes;
                btnDesNoob.Text = s.ModoAdmin ? "Ativar Modo Público" : "Desabilitar só ModPack";
                btnDesNoob.Enabled = s.LiberarModBotoes; btnDesAll.Enabled = s.LiberarModBotoes;
                btnPlay.Text = s.TextoBtnAbrirJogo; btnPlay.Enabled = s.PodeAbrirJogo;
                btnKill.Enabled = s.PodeFecharJogo;

                lblGfDica.Text = s.TextoGraficoDica;
                SetChoice(btnGfDes, s.ModoGraficoAtual == ModoGrafico.Desempenho, (s.PodeTrocarGrafico && s.DispDesempenho) || (s.ModoGraficoAtual == ModoGrafico.Desempenho && !s.Ocupado), Color.FromArgb(0, 160, 165));
                SetChoice(btnGfOri, s.ModoGraficoAtual == ModoGrafico.Original, s.PodeTrocarGrafico || (s.ModoGraficoAtual == ModoGrafico.Original && !s.Ocupado), Color.FromArgb(90, 100, 118));
                SetChoice(btnGfQua, s.ModoGraficoAtual == ModoGrafico.Qualidade, (s.PodeTrocarGrafico && s.DispQualidade) || (s.ModoGraficoAtual == ModoGrafico.Qualidade && !s.Ocupado), Color.FromArgb(148, 70, 182));

                lblMdDica.Text = s.ModoBetaOuAdmin ? s.TextoModoJogoDica : "Disponível após login Beta ou ADM.";
                btnMdPub.Visible = s.ModoAdmin;
                SetChoice(btnMdEst, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Estavel && !s.Ocupado)), Color.FromArgb(0, 122, 255));
                SetChoice(btnMdBet, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta, s.ModoBetaOuAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Beta && !s.Ocupado)), Color.FromArgb(142, 68, 173));
                SetChoice(btnMdPub, s.ModoAdmin && s.ModoJogoAtual == ModoJogo.Publico, s.ModoAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Publico && !s.Ocupado)), Color.FromArgb(20, 138, 130));

                chkLau.Checked = s.IgnorarUpdateLauncher; chkLau.Enabled = !s.Ocupado && s.ModoAdmin;
                chkMod.Checked = s.IgnorarUpdateMods; chkMod.Enabled = !s.Ocupado && s.ModoAdmin;
                btnSync.Enabled = s.LiberarModBotoes && s.ModoAdmin;
                btnWl.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPubTxt.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPromover.Enabled = !s.Ocupado && s.ModoAdmin;
            }
            finally { _sync = false; }
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Color.FromArgb(30, 30, 34));
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int v, ProgressBarStyle st) { prog.Style = st; if (st == ProgressBarStyle.Continuous) prog.Value = v; }
    }
}
