using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiModernoSidebarForm : BaseModManagerForm
    {
        private static readonly Color BgWindow = Color.FromArgb(10, 12, 16);
        private static readonly Color BgTopBar = Color.FromArgb(14, 17, 23);
        private static readonly Color BgSidebar = Color.FromArgb(9, 11, 15);
        private static readonly Color BgCard = Color.FromArgb(18, 22, 30);
        private static readonly Color BgCardSubtle = Color.FromArgb(13, 16, 22);
        private static readonly Color BorderCard = Color.FromArgb(40, 48, 62);

        private static readonly Color TextPrimary = Color.FromArgb(242, 244, 248);
        private static readonly Color TextSecondary = Color.FromArgb(158, 168, 184);
        private static readonly Color TextMuted = Color.FromArgb(104, 114, 130);

        // Identidade R.E.P.O. (vermelho coeso + grafite frio; ambar/amarelo apenas em badges semanticas)
        private static readonly Color AccentOrange = Color.FromArgb(220, 38, 38);
        private static readonly Color AccentAmberBright = Color.FromArgb(248, 113, 113);
        private static readonly Color AccentOrangeDeep = Color.FromArgb(153, 27, 27);
        private static readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentEmerald = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentTeal = Color.FromArgb(20, 184, 166);
        private static readonly Color AccentYellow = Color.FromArgb(234, 179, 8);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentCrimson = Color.FromArgb(225, 29, 72);

        // Fundos escuros padronizados
        private static readonly Color FillDarkEmerald = Color.FromArgb(15, 40, 26);
        private static readonly Color FillDarkBlue = Color.FromArgb(16, 33, 50);
        private static readonly Color FillDarkTeal = Color.FromArgb(14, 42, 42);
        private static readonly Color FillDarkAmber = Color.FromArgb(36, 28, 16);
        private static readonly Color FillDarkOrange = Color.FromArgb(42, 16, 20);
        private static readonly Color FillDarkCrimson = Color.FromArgb(42, 18, 24);

        private sealed class LinhaAnalisada
        {
            public string Texto;
            public string Nivel;
            public string Mod;
            public bool EhBootMod;
            public bool EhRede;
        }

        private static readonly Regex RegexLinhaBep = new Regex(
            @"^(?:\[\d{2}/\d{2}/\d{4}\s+\d{2}:\d{2}:\d{2}\]\s+)?\[(Fatal|Error|Warning|Info|Debug|Message)\s*:\s*([^\]]+)\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private Panel pnlWinBar;
        private Label lblWinTitulo;
        private ModernButton btnWinMin, btnWinClose;
        private RoundedPanel cardLog, cardViewer;
        private RepoSemibotControl avatarSemibot;

        private Panel pnlTopBar, pnlSide, pnlPages, pgInicio, pgModos, pgConsole, pgAdmin, pgAnalisador, pnlStatusBar;
        private SidebarNavItem navInicio, navModos, navConsole, navAdmin, navAnalisador;
        private ModernButton btnAcesso, btnPasta, btnInst, btnPrint;
        private ModernButton btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private ModernButton btnGfBat, btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet;
        private ModernButton btnEnviarLogJogo, btnEnviarLogApp, btnEnviarEstado, btnToggleLogs;
        private ModernButton btnSync, btnSyncConfigs, btnWl, btnPubTxt, btnPromover, btnAuditar, btnMigrar;
        private Label lblCaminho, lblStatusMod, lblStatusVer, lblStatusBak, lblStatusAdm, lblAviso;
        private RoundedBadge lblBadgeCanal;
        private Label lblSideAcesso, lblSideCanal, lblSideGrafico;
        private Label lblGrafCur, lblGrafDica, lblModoCur, lblModoDica, lblUploadStatus, lblEstadoLogs, lblAjudaHover;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog, txtMiniLog;

        // Faixa e overlay de operação em andamento
        private Panel pnlBannerOcupado, pnlOverlayOcupado, pnlAvisoInstalador, pnlAvisoMods;
        private RoundedPanel cardBusy, badgeAviso;
        private Label lblBannerOcupado, lblAvisoInstalador, lblOverlayIcone, lblOverlayTitulo, lblOverlayDetalhe, lblOverlayAviso, lblOverlayUltimoLog;
        private ModernButton btnOverlayConfirmar, btnOverlaySecundario;
        private TextBox txtOverlaySenha;
        private TaskCompletionSource<bool> _tcsConfirmacao;
        private TaskCompletionSource<string> _tcsSenha;
        private bool _modalInternoAtivo;
        private AnimatedSpinnerControl spinnerOverlay;
        private ModernProgressBar progOverlay;

        // Editor visual do estado.txt (ADM)
        private ComboBox cmbEstVersao, cmbEstGrafico, cmbEstInstalacao, cmbEstLobby;
        private CheckBox chkEstLogsDiag;
        private ModernButton btnEstSalvar, btnEstRecarregar, btnEstAbrirTxt;

        // Analisador de Logs (ADM)
        private TextBox txtLogUrl, txtLogBusca;
        private ComboBox cmbLogNivel, cmbLogMod;
        private ModernButton btnLogCarregarUrl, btnLogCarregarLocal, btnLogCopiarFiltrado;
        private Label lblLogResumo;
        private RichTextBox rtbAnalisador;
        private List<LinhaAnalisada> _linhasAnalisadas = new List<LinhaAnalisada>();
        private List<LinhaAnalisada> _linhasFiltradas = new List<LinhaAnalisada>();
        private string _origemAnalise = "";

        private readonly Dictionary<Control, Func<EstadoSnapshot, string>> _dicasHover = new Dictionary<Control, Func<EstadoSnapshot, string>>();
        private readonly Queue<EntradaLog> _ultimasLinhas = new Queue<EntradaLog>();
        private int _paginaAtual;
        private bool _paginaInicializada;
        private bool _sync;
        private bool _preenchendoFiltros;

        public UiModernoSidebarForm(ModManagerController controller) : base(controller)
        {
            Montar();
            Controller.SolicitarAvisoInterno = (titulo, msg, sucesso) => MostrarAvisoSimplesInterno(titulo, msg, sucesso);
            Controller.SolicitarConfirmacaoInternaAsync = (titulo, msg, txtSim, txtNao, alerta) => MostrarConfirmacaoInternaAsync(titulo, msg, txtSim, txtNao, alerta);
            Controller.SolicitarSenhaInternaAsync = (titulo, msg) => MostrarSenhaInternaAsync(titulo, msg);
            SelecionarPagina(0);
        }

        protected override void AoTentarFecharOcupado()
        {
            base.AoTentarFecharOcupado();
            if (pnlBannerOcupado != null && pnlBannerOcupado.Visible)
            {
                Color orig = pnlBannerOcupado.BackColor;
                pnlBannerOcupado.BackColor = AccentCrimson;
                var t = new Timer { Interval = 320 };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    t.Dispose();
                    if (!IsDisposed && pnlBannerOcupado != null)
                        pnlBannerOcupado.BackColor = orig;
                };
                t.Start();
            }
        }

        private void Montar()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "R.E.P.O. Mod Manager v" + AppConfig.VersaoApp + " — NoobSupremo";
            ClientSize = new Size(860, 728);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            BackColor = BgWindow;
            Font = new Font("Segoe UI", 9.25F);
            Padding = new Padding(1);

            Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCard, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };

            // --- BARRA DE TÍTULO ESCURA INTEGRADA ---
            pnlWinBar = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = Color.FromArgb(10, 11, 16) };
            var accentWinBar = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = AccentOrange };
            var sepWinBar = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(30, 33, 46) };

            var picIcone = new PictureBox
            {
                Location = new Point(10, 8),
                Size = new Size(16, 16),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            if (Icon != null)
            {
                try { picIcone.Image = Icon.ToBitmap(); } catch { }
            }

            lblWinTitulo = new Label
            {
                Text = "R.E.P.O. Mod Manager v" + AppConfig.VersaoApp + " — NoobSupremo",
                Location = new Point(32, 6),
                Size = new Size(720, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            btnWinMin = CriarBotao("—", new Point(774, 4), new Size(38, 24), Color.FromArgb(18, 22, 30), Color.FromArgb(52, 60, 76));
            btnWinMin.CornerRadius = 5;
            btnWinMin.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnWinMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

            btnWinClose = CriarBotao("✕", new Point(816, 4), new Size(38, 24), FillDarkCrimson, Color.FromArgb(148, 34, 58));
            btnWinClose.CornerRadius = 5;
            btnWinClose.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnWinClose.Click += (s, e) => Close();

            pnlWinBar.Controls.AddRange(new Control[] { accentWinBar, sepWinBar, picIcone, lblWinTitulo, btnWinMin, btnWinClose });
            HabilitarArrasteJanela(pnlWinBar);
            HabilitarArrasteJanela(lblWinTitulo);
            HabilitarArrasteJanela(picIcone);

            // --- BARRA SUPERIOR COM SEMIBOT + CONTROLES ---
            pnlTopBar = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 94, BackColor = BgTopBar };
            var borderTopBar = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderCard };

            // Semibot centralizado sobre a coluna da sidebar (208px)
            avatarSemibot = new RepoSemibotControl
            {
                Location = new Point(64, 10),
                Size = new Size(80, 74)
            };

            // Titulo + Pill de versao centralizados sobre a area de conteudo direita (X=226..842)
            var lblBrand = new Label
            {
                Text = "R.E.P.O. // MOD MANAGER",
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 14.5F, FontStyle.Bold),
                Location = new Point(324, 10),
                Size = new Size(260, 32),
                TextAlign = ContentAlignment.MiddleRight
            };

            var cardVer = new RoundedPanel
            {
                Location = new Point(594, 10),
                Size = new Size(150, 32),
                FillColor = FillDarkOrange,
                BorderColor = AccentOrange,
                BorderThickness = 1,
                CornerRadius = 6,
                ShowCornerBrackets = true,
                BracketColor = AccentAmberBright
            };
            var lblVerPill = new Label
            {
                Text = "VERSÃO v" + AppConfig.VersaoApp,
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ForeColor = AccentAmberBright,
                Font = new Font("Consolas", 10.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            cardVer.Controls.Add(lblVerPill);

            // 3 botoes alinhados exatamente com os cards de 616px abaixo (226 + 198 + 11 + 198 + 11 + 198 = 842)
            btnPrint = CriarBotao("Tirar Print (Ctrl+V)", new Point(226, 48), new Size(198, 36), BgCardSubtle, BorderCard);
            btnPrint.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnPrint.Click += (s, e) => ExecutarCapturaPrint(btnPrint);

            btnAcesso = CriarBotao("Acesso ADM / Beta", new Point(435, 48), new Size(198, 36), BgCardSubtle, BorderCard);
            btnAcesso.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);

            btnInst = CriarBotao("Atualizar Launcher", new Point(644, 48), new Size(198, 36), BgCardSubtle, AccentOrange);
            btnInst.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);

            pnlTopBar.Controls.AddRange(new Control[]
            {
                borderTopBar, avatarSemibot, lblBrand, cardVer, btnPrint, btnAcesso, btnInst
            });
            HabilitarArrasteJanela(pnlTopBar);
            HabilitarArrasteJanela(lblBrand);

            // --- SIDEBAR ESQUERDA ---
            pnlSide = new DoubleBufferedPanel { Dock = DockStyle.Left, Width = 208, BackColor = BgSidebar };
            var sideBorder = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = BorderCard };

            var lblSecMenu = new Label
            {
                Text = "// NAVEGAÇÃO",
                ForeColor = TextMuted,
                Font = new Font("Consolas", 8F, FontStyle.Bold),
                Location = new Point(20, 16),
                AutoSize = true
            };

            navInicio = CriarNav("Início", 38, AccentOrange, () => SelecionarPagina(0));
            navModos = CriarNav("Versão e Gráficos", 80, AccentOrange, () => SelecionarPagina(1));
            navConsole = CriarNav("Registros e Logs", 122, AccentOrange, () => SelecionarPagina(2));
            navAdmin = CriarNav("Administração", 164, AccentAmberBright, () => SelecionarPagina(3));
            navAnalisador = CriarNav("Analisador de Logs", 206, AccentAmberBright, () => SelecionarPagina(4));

            var pnlSideFoot = new Panel { Dock = DockStyle.Bottom, Height = 196, BackColor = BgSidebar };
            var sepSideFoot = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            var cardSideInfo = new RoundedPanel
            {
                Location = new Point(14, 14),
                Size = new Size(179, 102),
                FillColor = BgCardSubtle,
                BorderColor = BorderCard,
                CornerRadius = 10
            };
            var lblSideTit = new Label
            {
                Text = "// STATUS ATUAL",
                Location = new Point(12, 10),
                AutoSize = true,
                ForeColor = AccentAmberBright,
                Font = new Font("Consolas", 8F, FontStyle.Bold)
            };
            lblSideAcesso = new Label
            {
                Text = "Acesso: Jogador",
                Location = new Point(12, 28),
                Size = new Size(155, 20),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                AutoEllipsis = true
            };
            lblSideCanal = new Label
            {
                Text = "Versão: Estável",
                Location = new Point(12, 50),
                Size = new Size(155, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true
            };
            lblSideGrafico = new Label
            {
                Text = "Gráfico: Original",
                Location = new Point(12, 72),
                Size = new Size(155, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true
            };
            cardSideInfo.Controls.AddRange(new Control[] { lblSideTit, lblSideAcesso, lblSideCanal, lblSideGrafico });

            btnPasta = CriarBotao("Pasta do Jogo", new Point(14, 126), new Size(179, 38), BgCard, BorderCard);
            btnPasta.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);

            var lblSideBuild = new Label
            {
#if STORE_BUILD
                Text = "Microsoft Store • NoobSupremo",
#else
                Text = "Standalone • NoobSupremo",
#endif
                Location = new Point(14, 170),
                Size = new Size(179, 16),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 7.25F),
                TextAlign = ContentAlignment.MiddleCenter
            };

            pnlSideFoot.Controls.AddRange(new Control[] { sepSideFoot, cardSideInfo, btnPasta, lblSideBuild });

            pnlSide.Controls.AddRange(new Control[]
            {
                sideBorder, pnlSideFoot, lblSecMenu,
                navInicio, navModos, navConsole, navAdmin, navAnalisador
            });

            // --- ÁREA DIREITA ---
            var pnlRight = new Panel { Dock = DockStyle.Fill, BackColor = BgWindow };

            pnlAvisoInstalador = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Color.FromArgb(204, 20, 46),
                Visible = false,
                Cursor = Cursors.Hand
            };
            var sepAvisoInst = new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = Color.FromArgb(255, 130, 145) };
            lblAvisoInstalador = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                Text = "⚠  INSTALADOR DESATUALIZADO! CLIQUE AQUI PARA ATUALIZAR AGORA"
            };
            lblAvisoInstalador.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            pnlAvisoInstalador.Controls.AddRange(new Control[] { lblAvisoInstalador, sepAvisoInst });

            pnlAvisoMods = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = AccentOrangeDeep,
                Visible = false,
                Cursor = Cursors.Hand
            };
            var sepAvisoMods = new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = AccentAmberBright };
            lblAviso = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.25F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            lblAviso.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            pnlAvisoMods.Controls.AddRange(new Control[] { lblAviso, sepAvisoMods });

            pnlBannerOcupado = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = AccentOrangeDeep,
                Visible = false
            };
            lblBannerOcupado = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "⏳ OPERAÇÃO EM ANDAMENTO — NÃO FECHE O INSTALADOR"
            };
            pnlBannerOcupado.Controls.Add(lblBannerOcupado);

            // --- RODAPÉ FIXO: AJUDA AO PASSAR MOUSE + ABRIR/FECHAR + PROGRESSO + MINI-LOG ---
            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 164, BackColor = Color.FromArgb(13, 15, 21) };
            var sepFoot = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            lblAjudaHover = new Label
            {
                Location = new Point(18, 6),
                Size = new Size(616, 18),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                AutoEllipsis = true,
                Text = "Passe o mouse sobre qualquer botão para ver o que ele faz."
            };

            btnPlay = CriarBotao("▶   ABRIR R.E.P.O. PELA STEAM", new Point(18, 28), new Size(428, 40), FillDarkEmerald, AccentEmerald);
            btnPlay.BorderThickness = 1;
            btnPlay.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync(this);

            btnKill = CriarBotao("Fechar R.E.P.O.", new Point(456, 28), new Size(178, 40), FillDarkCrimson, AccentCrimson);
            btnKill.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnKill.Click += (s, e) => Controller.FecharJogo(this);

            lblCaminho = new Label { Location = new Point(18, 74), Size = new Size(370, 16), ForeColor = TextMuted, Font = new Font("Segoe UI", 7.75F), AutoEllipsis = true };
            lblUploadStatus = new Label { Location = new Point(392, 74), Size = new Size(242, 16), ForeColor = AccentAmberBright, Font = new Font("Segoe UI", 7.75F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
            prog = new ProgressBar { Location = new Point(18, 94), Size = new Size(616, 9) };
            txtMiniLog = new RichTextBox
            {
                Location = new Point(18, 108),
                Size = new Size(616, 48),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.None,
                BackColor = Color.FromArgb(10, 12, 17),
                ForeColor = TextSecondary,
                Font = new Font("Consolas", 8F),
                Cursor = Cursors.Hand
            };
            txtMiniLog.Click += (s, e) => SelecionarPagina(2);
            pnlFoot.Controls.AddRange(new Control[] { sepFoot, lblAjudaHover, btnPlay, btnKill, lblCaminho, lblUploadStatus, prog, txtMiniLog });

            pnlPages = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = BgWindow };

            // ============================================================
            // PÁGINA 0: INÍCIO
            // ============================================================
            pgInicio = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardStatus = new RoundedPanel { Location = new Point(18, 16), Size = new Size(616, 128), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10, ShowCornerBrackets = true, BracketColor = AccentOrange, ShowScanlines = true };
            pnlStatusBar = new Panel { Location = new Point(1, 14), Size = new Size(4, 100), BackColor = AccentEmerald };
            lblStatusMod = new Label { Location = new Point(18, 14), Size = new Size(454, 22), Font = new Font("Segoe UI", 10.5F, FontStyle.Bold), ForeColor = TextPrimary, AutoEllipsis = true };
            lblBadgeCanal = new RoundedBadge
            {
                Text = "ESTÁVEL",
                Location = new Point(480, 14),
                Size = new Size(120, 22),
                FillColor = Color.FromArgb(24, 46, 78),
                BorderColor = AccentBlue,
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 7.75F, FontStyle.Bold),
                CornerRadius = 10
            };
            lblStatusVer = new Label { Location = new Point(18, 44), Size = new Size(580, 20), ForeColor = TextSecondary, AutoEllipsis = true };
            lblStatusBak = new Label { Location = new Point(18, 68), Size = new Size(580, 18), ForeColor = TextMuted, Font = new Font("Segoe UI", 8.25F), AutoEllipsis = true };
            lblStatusAdm = new Label { Location = new Point(18, 94), Size = new Size(580, 20), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), AutoEllipsis = true };
            cardStatus.Controls.AddRange(new Control[] { pnlStatusBar, lblStatusMod, lblBadgeCanal, lblStatusVer, lblStatusBak, lblStatusAdm });

            var lblSecAcoes = new Label { Text = "// GERENCIAR MODPACK", ForeColor = TextMuted, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(20, 160), AutoSize = true };

            // Todos os 4 botões principais no estilo escuro + borda colorida
            btnHab = CriarBotao("Habilitar ModPack\nAtiva e atualiza os mods", new Point(18, 182), new Size(302, 74), FillDarkEmerald, AccentEmerald);
            btnAtu = CriarBotao("Baixar / Atualizar\nVerifica mudanças no GitHub", new Point(332, 182), new Size(302, 74), FillDarkBlue, AccentBlue);
            btnDesNoob = CriarBotao("Desabilitar só ModPack\nMantém seus mods pessoais", new Point(18, 268), new Size(302, 70), FillDarkAmber, AccentAmber);
            btnDesAll = CriarBotao("Jogo Original (Vanilla)\nDesabilita todos os mods", new Point(332, 268), new Size(302, 70), FillDarkCrimson, AccentCrimson);

            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);

            var cardDicaInicio = new RoundedPanel { Location = new Point(18, 354), Size = new Size(616, 68), FillColor = BgCardSubtle, BorderColor = BorderCard, CornerRadius = 10 };
            var lblDicaI = new Label
            {
                Text = "Dica rápida: clique em 'Baixar / Atualizar' antes de jogar para manter seu modpack em dia.\nOs botões de abrir e fechar o R.E.P.O. ficam sempre disponíveis no rodapé abaixo.",
                Location = new Point(16, 14),
                Size = new Size(584, 42),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.5F)
            };
            cardDicaInicio.Controls.Add(lblDicaI);

            pgInicio.Controls.AddRange(new Control[] { cardStatus, lblSecAcoes, btnHab, btnAtu, btnDesNoob, btnDesAll, cardDicaInicio });

            // ============================================================
            // PÁGINA 1: VERSÃO E GRÁFICOS
            // ============================================================
            pgModos = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardGraf = new RoundedPanel { Location = new Point(18, 16), Size = new Size(616, 192), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblGrafTit = new Label { Text = "// PERFIL GRÁFICO", ForeColor = TextMuted, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblGrafCur = new Label { Location = new Point(18, 32), Size = new Size(580, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnGfBat = CriarBotao("Batata\nNotebook / sem placa de vídeo", new Point(17, 60), new Size(138, 90), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentAmber);
            btnGfDes = CriarBotao("Desempenho\nMais FPS, visual leve", new Point(165, 60), new Size(138, 90), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentTeal);
            btnGfOri = CriarBotao("Original\nPadrão do jogo", new Point(313, 60), new Size(138, 90), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentOrange);
            btnGfQua = CriarBotao("Qualidade\nVisual aprimorado", new Point(461, 60), new Size(138, 90), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentYellow);

            btnGfBat.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Batata);
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);

            lblGrafDica = new Label { Location = new Point(18, 156), Size = new Size(580, 24), ForeColor = TextMuted, Font = new Font("Segoe UI", 8F) };
            cardGraf.Controls.AddRange(new Control[] { lblGrafTit, lblGrafCur, btnGfBat, btnGfDes, btnGfOri, btnGfQua, lblGrafDica });

            var cardModo = new RoundedPanel { Location = new Point(18, 222), Size = new Size(616, 196), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblModoTit = new Label { Text = "// VERSÃO DO MODPACK (BETA / ADM)", ForeColor = AccentAmberBright, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblModoCur = new Label { Location = new Point(18, 32), Size = new Size(580, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnMdEst = CriarBotao("Versão Estável\nOficial • reaproveita backup em dia", new Point(18, 62), new Size(284, 86), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentBlue);
            btnMdBet = CriarBotao("Versão Beta\nTestes • atualiza só o que mudou", new Point(314, 62), new Size(284, 86), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentYellow);
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);

            lblModoDica = new Label { Location = new Point(18, 158), Size = new Size(580, 24), ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cardModo.Controls.AddRange(new Control[] { lblModoTit, lblModoCur, btnMdEst, btnMdBet, lblModoDica });

            pgModos.Controls.AddRange(new Control[] { cardGraf, cardModo });

            // ============================================================
            // PÁGINA 2: REGISTROS E LOGS
            // ============================================================
            pgConsole = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            btnEnviarLogJogo = CriarBotao("Enviar Log do Jogo\nNoobLog (funciona c/ jogo aberto)", new Point(18, 14), new Size(198, 52), FillDarkTeal, AccentTeal);
            btnEnviarLogApp = CriarBotao("Enviar Log do App\nHistórico do instalador", new Point(227, 14), new Size(198, 52), BgCardSubtle, BorderCard);
            btnEnviarEstado = CriarBotao("Enviar estado.txt\nDiagnóstico da pasta", new Point(436, 14), new Size(198, 52), BgCardSubtle, BorderCard);

            btnEnviarLogJogo.Click += async (s, e) => await Controller.EnviarLogJogoAsync(this);
            btnEnviarLogApp.Click += async (s, e) => await Controller.EnviarLogInstaladorAsync(this);
            btnEnviarEstado.Click += async (s, e) => await Controller.EnviarEstadoAsync(this);

            btnToggleLogs = CriarBotao("Ativar Logs de Diagnóstico", new Point(18, 74), new Size(262, 34), FillDarkBlue, AccentBlue);
            btnToggleLogs.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnToggleLogs.Click += (s, e) =>
            {
                Controller.AlternarLogsExtras();
                AtualizarBotaoToggleLogs();
            };

            lblEstadoLogs = new Label
            {
                Text = "Logs de diagnóstico: verificando...",
                Location = new Point(290, 83),
                Size = new Size(344, 18),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.25F),
                AutoEllipsis = true
            };

            cardLog = new RoundedPanel { Location = new Point(18, 116), Size = new Size(616, 314), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
            txtLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(11, 13, 18),
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 8.75F)
            };
            cardLog.Controls.Add(txtLog);
            pgConsole.Controls.AddRange(new Control[] { btnEnviarLogJogo, btnEnviarLogApp, btnEnviarEstado, btnToggleLogs, lblEstadoLogs, cardLog });

            // ============================================================
            // PÁGINA 3: ADMINISTRAÇÃO (EDITOR estado.txt + FERRAMENTAS HOST)
            // ============================================================
            pgAdmin = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardEst = new RoundedPanel { Location = new Point(18, 10), Size = new Size(616, 170), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblEstT = new Label { Text = "CONFIGURAÇÃO DO ESTADO (BepInEx\\NoobSupremo\\estado.txt)", Location = new Point(16, 12), AutoSize = true, ForeColor = Color.FromArgb(147, 197, 253), Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };

            btnEstRecarregar = CriarBotao("Recarregar", new Point(432, 8), new Size(84, 24), BgCardSubtle, BorderCard);
            btnEstRecarregar.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnEstRecarregar.Click += (s, e) => CarregarCamposEstadoTxt(Controller.ObterSnapshot());

            btnEstAbrirTxt = CriarBotao("Abrir .txt", new Point(522, 8), new Size(78, 24), BgCardSubtle, BorderCard);
            btnEstAbrirTxt.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnEstAbrirTxt.Click += (s, e) => Controller.AbrirEstadoTxtAdmin(this);

            var lVer = new Label { Text = "Versão ModPack", Location = new Point(16, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstVersao = CriarComboDark(new Point(16, 60), 138, new[] { "Estavel", "Beta" });

            var lGra = new Label { Text = "Perfil Gráfico", Location = new Point(164, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstGrafico = CriarComboDark(new Point(164, 60), 140, new[] { "Original", "Batata", "Desempenho", "Qualidade" });

            var lInst = new Label { Text = "Estado Instalação", Location = new Point(314, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstInstalacao = CriarComboDark(new Point(314, 60), 140, new[] { "Modpack", "SomenteMenu", "Pessoais", "Vanilla" });

            var lLob = new Label { Text = "Lobby ADM", Location = new Point(464, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstLobby = CriarComboDark(new Point(464, 60), 136, new[] { "Completo", "Publico" });

            chkEstLogsDiag = new CheckBox { Text = "LogsDiagnostico = True (Logs completos)", Location = new Point(18, 102), AutoSize = true, ForeColor = TextPrimary, Font = new Font("Segoe UI", 8.25F) };

            btnEstSalvar = CriarBotao("Salvar estado.txt", new Point(416, 94), new Size(184, 38), FillDarkBlue, AccentBlue);
            btnEstSalvar.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnEstSalvar.Click += (s, e) =>
            {
                Controller.SalvarEstadoManualAdmin(
                    this,
                    cmbEstVersao.SelectedItem?.ToString() ?? "Estavel",
                    cmbEstGrafico.SelectedItem?.ToString() ?? "Original",
                    cmbEstLobby.SelectedItem?.ToString() ?? "Completo",
                    cmbEstInstalacao.SelectedItem?.ToString() ?? "Modpack",
                    chkEstLogsDiag.Checked);
            };

            var lblEstNota = new Label { Text = "Alterar manualmente o estado.txt corrige rapidamente marcações inconsistentes sem precisar apagar pastas.", Location = new Point(16, 142), Size = new Size(584, 20), ForeColor = TextMuted, Font = new Font("Segoe UI", 7.75F) };
            cardEst.Controls.AddRange(new Control[]
            {
                lblEstT, btnEstRecarregar, btnEstAbrirTxt,
                lVer, cmbEstVersao, lGra, cmbEstGrafico, lInst, cmbEstInstalacao, lLob, cmbEstLobby,
                chkEstLogsDiag, btnEstSalvar, lblEstNota
            });

            var cardAdm = new RoundedPanel { Location = new Point(18, 188), Size = new Size(616, 228), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblAdmT = new Label { Text = "FERRAMENTAS DO HOST (ADM)", Location = new Point(16, 12), AutoSize = true, ForeColor = AccentAmberBright, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };

            chkLau = new CheckBox { Text = "Ignorar trava do launcher", Location = new Point(16, 38), AutoSize = true, ForeColor = TextPrimary };
            chkMod = new CheckBox { Text = "Ignorar aviso/update dos mods", Location = new Point(240, 38), AutoSize = true, ForeColor = TextPrimary };
            chkLau.CheckedChanged += (s, e) =>
            {
                if (_sync) return;
#if STORE_BUILD
                _sync = true;
                chkLau.Checked = false;
                _sync = false;
                MostrarAvisoSimplesInterno("Apenas versão original exe", "Esta opção está disponível apenas na versão original (.exe).", false);
#else
                Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked);
#endif
            };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };

            btnSync = CriarBotao("Carimbar Sync\nnet_sync.dat", new Point(16, 74), new Size(139, 58), FillDarkOrange, AccentOrange);
            btnSyncConfigs = CriarBotao("Travas de Config\nLocal Beta (DLL / CFG)", new Point(164, 74), new Size(139, 58), FillDarkBlue, AccentBlue);
            btnWl = CriarBotao("ModsPermitidos\nWhitelist Host", new Point(312, 74), new Size(139, 58), BgCardSubtle, BorderCard);
            btnPubTxt = CriarBotao("Modo Público\nGerenciar Publico.txt", new Point(460, 74), new Size(139, 58), FillDarkTeal, AccentTeal);
            btnPromover = CriarBotao("Promover Beta → Estável\nGit Commit & Push + Fiscal", new Point(16, 148), new Size(287, 58), FillDarkEmerald, AccentEmerald);
            btnMigrar = CriarBotao("Migrar Canal\nDiff Estável ⇄ Beta", new Point(312, 148), new Size(139, 58), FillDarkAmber, AccentAmber);
            btnAuditar = CriarBotao("Auditar Pack\nFiscal de Erros", new Point(460, 148), new Size(139, 58), BgCardSubtle, BorderCard);

            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnSyncConfigs.Click += (s, e) => Controller.AbrirEditorTravasConfigAdmin(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost(this);
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico(this);
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            btnMigrar.Click += async (s, e) => await Controller.AbrirMigracaoCanalAdminAsync(this);
            btnAuditar.Click += async (s, e) => await Controller.AuditarPackAdminAsync(this);
            cardAdm.Controls.AddRange(new Control[] { lblAdmT, chkLau, chkMod, btnSync, btnSyncConfigs, btnWl, btnPubTxt, btnPromover, btnMigrar, btnAuditar });

            pgAdmin.Controls.AddRange(new Control[] { cardEst, cardAdm });

            // ============================================================
            // PÁGINA 4: ANALISADOR DE LOGS (EXCLUSIVO ADM)
            // ============================================================
            pgAnalisador = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardUrl = new RoundedPanel { Location = new Point(18, 12), Size = new Size(616, 86), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10 };
            txtLogUrl = new TextBox
            {
                Location = new Point(12, 12),
                Size = new Size(376, 24),
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.75F),
                Text = ""
            };
            btnLogCarregarUrl = CriarBotao("Carregar Link", new Point(396, 10), new Size(106, 28), FillDarkBlue, AccentBlue);
            btnLogCarregarUrl.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarUrl.Click += async (s, e) => await CarregarLogPorUrlAsync();

            btnLogCarregarLocal = CriarBotao("Log Local", new Point(508, 10), new Size(96, 28), FillDarkTeal, AccentTeal);
            btnLogCarregarLocal.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarLocal.Click += async (s, e) => await CarregarLogLocalAnalisadorAsync();

            cmbLogNivel = CriarComboDark(new Point(12, 48), 146, new[] { "Todos os níveis", "Somente Erros", "Somente Avisos", "Erros + Avisos", "Mods / Boot", "NoobCheck / Rede" });
            cmbLogNivel.SelectedIndexChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            cmbLogMod = CriarComboDark(new Point(166, 48), 174, new[] { "Todos os mods" });
            cmbLogMod.SelectedIndexChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            txtLogBusca = new TextBox
            {
                Location = new Point(348, 49),
                Size = new Size(168, 23),
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.5F)
            };
            txtLogBusca.TextChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            btnLogCopiarFiltrado = CriarBotao("Copiar Filtro", new Point(522, 46), new Size(82, 28), BgCardSubtle, BorderCard);
            btnLogCopiarFiltrado.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnLogCopiarFiltrado.Click += (s, e) => CopiarLogFiltrado();

            cardUrl.Controls.AddRange(new Control[] { txtLogUrl, btnLogCarregarUrl, btnLogCarregarLocal, cmbLogNivel, cmbLogMod, txtLogBusca, btnLogCopiarFiltrado });

            lblLogResumo = new Label
            {
                Text = "Cole um link do mclo.gs, paste.rs ou dpaste.com acima e clique em 'Carregar Link' (ou clique em 'Log Local').",
                Location = new Point(20, 104),
                Size = new Size(612, 18),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                AutoEllipsis = true
            };

            cardViewer = new RoundedPanel { Location = new Point(18, 126), Size = new Size(616, 304), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
            rtbAnalisador = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                WordWrap = false,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(11, 13, 18),
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 8.5F)
            };
            cardViewer.Controls.Add(rtbAnalisador);
            pgAnalisador.Controls.AddRange(new Control[] { cardUrl, lblLogResumo, cardViewer });

            // ============================================================
            // OVERLAY DE OPERAÇÃO EM ANDAMENTO / CONCLUSÃO
            // ============================================================
            pnlOverlayOcupado = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = BgWindow,
                Visible = false
            };

            cardBusy = new RoundedPanel
            {
                Location = new Point(71, 46),
                Size = new Size(510, 336),
                FillColor = BgCard,
                BorderColor = AccentAmberBright,
                BorderThickness = 2,
                CornerRadius = 10,
                ShowCornerBrackets = true,
                BracketColor = AccentOrange,
                ShowScanlines = true
            };

            spinnerOverlay = new AnimatedSpinnerControl
            {
                Location = new Point(226, 18),
                Size = new Size(58, 58),
                RingAccentColor = AccentAmberBright,
                RingBackgroundColor = Color.FromArgb(44, 20, 26)
            };

            lblOverlayIcone = new Label
            {
                Location = new Point(223, 14),
                Size = new Size(64, 64),
                Font = new Font("Segoe UI", 30F, FontStyle.Bold),
                ForeColor = AccentEmerald,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "✓",
                Visible = false
            };

            lblOverlayTitulo = new Label
            {
                Location = new Point(20, 82),
                Size = new Size(470, 28),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Processando operação..."
            };

            lblOverlayDetalhe = new Label
            {
                Location = new Point(24, 114),
                Size = new Size(462, 66),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 9.25F),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true,
                Text = "Aguarde concluir antes de fazer qualquer outra ação."
            };

            progOverlay = new ModernProgressBar
            {
                Location = new Point(36, 188),
                Size = new Size(438, 28)
            };

            badgeAviso = new RoundedPanel
            {
                Location = new Point(36, 226),
                Size = new Size(438, 38),
                FillColor = FillDarkOrange,
                BorderColor = AccentOrange,
                CornerRadius = 8
            };
            lblOverlayAviso = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(254, 202, 202),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "⚠ NÃO FECHE O INSTALADOR NEM CLIQUE EM OUTRO BOTÃO"
            };
            badgeAviso.Controls.Add(lblOverlayAviso);

            lblOverlayUltimoLog = new Label
            {
                Location = new Point(24, 272),
                Size = new Size(462, 48),
                ForeColor = Color.FromArgb(252, 165, 165),
                Font = new Font("Consolas", 8F),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true,
                Text = ""
            };

            txtOverlaySenha = new TextBox
            {
                Location = new Point(56, 192),
                Size = new Size(398, 28),
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10F),
                UseSystemPasswordChar = true,
                Visible = false
            };
            txtOverlaySenha.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && _tcsSenha != null) { e.SuppressKeyPress = true; ResolverSenhaInterna(confirmou: true); }
                else if (e.KeyCode == Keys.Escape && _tcsSenha != null) { e.SuppressKeyPress = true; ResolverSenhaInterna(confirmou: false); }
            };

            btnOverlayConfirmar = CriarBotao("✓  ENTENDI / CONTINUAR", new Point(36, 250), new Size(438, 46), FillDarkEmerald, AccentEmerald);
            btnOverlayConfirmar.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnOverlayConfirmar.Visible = false;
            btnOverlayConfirmar.Click += (s, e) =>
            {
                if (_tcsSenha != null) { ResolverSenhaInterna(confirmou: true); return; }
                if (_tcsConfirmacao != null) { ResolverConfirmacaoInterna(true); return; }
                Controller.ConfirmarConclusaoOperacao();
            };

            btnOverlaySecundario = CriarBotao("Cancelar", new Point(304, 250), new Size(170, 46), FillDarkCrimson, AccentCrimson);
            btnOverlaySecundario.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnOverlaySecundario.Visible = false;
            btnOverlaySecundario.Click += (s, e) =>
            {
                if (_tcsSenha != null) { ResolverSenhaInterna(confirmou: false); return; }
                if (_tcsConfirmacao != null) { ResolverConfirmacaoInterna(false); return; }
            };

            cardBusy.Controls.AddRange(new Control[]
            {
                spinnerOverlay, lblOverlayIcone, lblOverlayTitulo, lblOverlayDetalhe,
                progOverlay, badgeAviso, lblOverlayUltimoLog, txtOverlaySenha, btnOverlayConfirmar, btnOverlaySecundario
            });
            pnlOverlayOcupado.Controls.Add(cardBusy);

            pnlOverlayOcupado.SizeChanged += (s, e) => CentralizarCardBusy();
            pnlPages.SizeChanged += (s, e) => AjustarPaineisInferiores();

            pnlPages.Controls.AddRange(new Control[] { pgInicio, pgModos, pgConsole, pgAdmin, pgAnalisador, pnlOverlayOcupado });
            pnlRight.Controls.AddRange(new Control[] { pnlPages, pnlAvisoMods, pnlAvisoInstalador, pnlBannerOcupado, pnlFoot });
            Controls.Add(pnlRight);
            Controls.Add(pnlSide);
            Controls.Add(pnlTopBar);
            Controls.Add(pnlWinBar);

            ConfigurarAjudaContextual();
            AplicarEscalaProporcionalTela(860f, 728f);
        }

        private void ConfigurarAjudaContextual()
        {
            RegistrarAjuda(avatarSemibot, s => s.ModoAdmin
                ? "Semibot do R.E.P.O. (Modo ADM ativo) — clique nele para piscar!"
                : "Semibot do R.E.P.O. — clique nele para piscar!");

            RegistrarAjuda(btnPrint, s => "Tira um print limpo da janela do gerenciador e copia direto para o Ctrl+V.");
            RegistrarAjuda(btnAcesso, s => s.AcessoAtual == TipoAcesso.Nenhum
                ? "Entra no modo Beta Tester ou Administrador (Host) usando senha."
                : "Encerra a sessão atual de Beta/ADM e volta ao acesso padrão de jogador.");
            RegistrarAjuda(btnInst, s => s.InstaladorDesatualizado
                ? "Nova versão disponível! Atualiza o RepoModManager para liberar todas as funções."
                : "Verifica se existe uma nova versão do RepoModManager disponível.");
            RegistrarAjuda(btnPasta, s => "Seleciona manualmente a pasta onde fica o arquivo REPO.exe.");

            RegistrarAjuda(btnHab, s => s.ModoAdmin
                ? (s.ModoPublicoAtivo
                    ? "Sai do Modo Público, devolve mods de _Mods_Privados (plugins e patchers) e sincroniza."
                    : "Ativa o ModPack completo (incluindo privados) e abre revisão se alguma config mudou no Git.")
                : "Ativa o ModPack reaproveitando o backup local e baixando apenas arquivos alterados.");

            RegistrarAjuda(btnAtu, s => s.ModoAdmin
                ? "Verifica mudanças no GitHub e abre a revisão individual/por chave para cada config alterada."
                : "Verifica novidades no GitHub e atualiza só o que mudou, mantendo suas configs pessoais.");

            RegistrarAjuda(btnDesNoob, s => s.ModoAdmin
                ? (s.ModoPublicoAtivo
                    ? "Reaplica o Publico.txt atual em plugins e patchers sem sair do Modo Público."
                    : "Ativa o Modo Público: move tudo fora do Publico.txt (plugins e patchers) para _Mods_Privados.")
                : "Guarda o ModPack em backup e restaura seus mods pessoais (ou mantém só a base limpa de menu).");

            RegistrarAjuda(btnDesAll, s => "Remove todos os mods da raiz (jogo 100% original/Vanilla), guardando backup local para voltar rápido.");
            RegistrarAjuda(btnPlay, s => "Inicia o R.E.P.O. diretamente pela Steam com a configuração atual.");
            RegistrarAjuda(btnKill, s => "Fecha o processo REPO.exe e utilitários travados com segurança.");

            RegistrarAjuda(btnGfBat, s => "Batata: para notebooks/sem placa de vídeo. Ativa Desempenho + ClearUI + preset leve do NoobPerformeConfig.");
            RegistrarAjuda(btnGfDes, s => "Desempenho: mais FPS com visual limpo (NoobPerforme + REPOOptimizer + REPOPerformance).");
            RegistrarAjuda(btnGfOri, s => "Original: remove mods gráficos de plugins e usa o visual padrão do R.E.P.O.");
            RegistrarAjuda(btnGfQua, s => "Qualidade: ativa BetterView + REPOFidelity (DLSS/qualidade visual aprimorada).");
            RegistrarAjuda(btnMdEst, s => "Versão Estável: troca para o modpack oficial (reaproveita backup local e atualiza só o diff).");
            RegistrarAjuda(btnMdBet, s => "Versão Beta: troca para testes (no ADM abre o conciliador de configs após a troca).");

            RegistrarAjuda(btnEnviarLogJogo, s => "Compacta spam e envia o NoobLog.log atual (funciona mesmo com o jogo aberto), copiando o link.");
            RegistrarAjuda(btnEnviarLogApp, s => "Envia o histórico de ações do instalador e copia o link para o Ctrl+V.");
            RegistrarAjuda(btnEnviarEstado, s => "Envia o diagnóstico da pasta + estado.txt para suporte e copia o link.");
            RegistrarAjuda(btnToggleLogs, s => "Alterna todos os mods entre Modo Rápido (menos disco) e Logs de Diagnóstico completos.");

            RegistrarAjuda(btnSync, s => "Reassina o net_sync.dat com o commit atual do GitHub sem baixar nem sobrescrever arquivos.");
            RegistrarAjuda(btnSyncConfigs, s => "Travas de Config (NoobCheck): carrega os .cfg do Git Beta e marca chaves/arquivos como Neutro, Imutável ou Admin.");
            RegistrarAjuda(btnWl, s => "Abre o ModsPermitidos.cfg (whitelist secreta de DLLs extras liberadas pelo NoobCheck no Host).");
            RegistrarAjuda(btnPubTxt, s => "Abre o gerenciador visual de Modo Público (seções Plugins, Patchers e Recursos do Publico.txt).");
            RegistrarAjuda(btnPromover, s => "Promove o diff do Beta para o repo Estável local e roda o Fiscal Automático antes do git push.");
            RegistrarAjuda(btnMigrar, s => "Migra configs entre Estável e Beta em 2 etapas (diff local + diff GitHub) escolhendo cada chave.");
            RegistrarAjuda(btnAuditar, s => "Fiscal Automático: valida pack_manifest.json, LogsConfig, NoobPerformeConfig, gráficos, large_files e listas ADM.");
            RegistrarAjuda(btnEstSalvar, s => "Salva as marcações escolhidas acima direto em BepInEx\\NoobSupremo\\estado.txt.");

            AtualizarTextoAjudaPadrao();
        }

        private void RegistrarAjuda(Control ctrl, Func<EstadoSnapshot, string> obterTexto)
        {
            if (ctrl == null) return;
            _dicasHover[ctrl] = obterTexto;
            ctrl.MouseEnter += (s, e) =>
            {
                if (lblAjudaHover != null && _dicasHover.TryGetValue(ctrl, out var fn))
                {
                    lblAjudaHover.ForeColor = AccentBlue;
                    lblAjudaHover.Text = "ℹ  " + fn(Controller.ObterSnapshotRapido());
                }
            };
            ctrl.MouseLeave += (s, e) => AtualizarTextoAjudaPadrao();
        }

        private void AtualizarTextoAjudaPadrao()
        {
            if (lblAjudaHover == null) return;
            lblAjudaHover.ForeColor = TextMuted;
            lblAjudaHover.Text = "Passe o mouse sobre qualquer botão para ver o que ele faz.";
        }

        protected override void AoFinalizarEscalaUi(float fator)
        {
            AjustarPaineisInferiores();
            CentralizarCardBusy();
        }

        private void AjustarPaineisInferiores()
        {
            int margem = Math.Max(8, (int)Math.Round(12 * EscalaAtualUi));
            if (cardLog != null && pgConsole != null)
            {
                int w = pgConsole.ClientSize.Width - cardLog.Left * 2;
                int h = pgConsole.ClientSize.Height - cardLog.Top - margem;
                if (w > 120 && h > 80) cardLog.Size = new Size(w, h);
            }
            if (cardViewer != null && pgAnalisador != null)
            {
                int w = pgAnalisador.ClientSize.Width - cardViewer.Left * 2;
                int h = pgAnalisador.ClientSize.Height - cardViewer.Top - margem;
                if (w > 120 && h > 80) cardViewer.Size = new Size(w, h);
            }
        }

        private void CentralizarCardBusy()
        {
            if (cardBusy == null || pnlOverlayOcupado == null) return;
            int pw = pnlOverlayOcupado.ClientSize.Width;
            int ph = pnlOverlayOcupado.ClientSize.Height;
            if (pw <= 0 || ph <= 0) return;

            int x = Math.Max(8, (pw - cardBusy.Width) / 2);
            int y = Math.Max(8, (ph - cardBusy.Height) / 2);
            cardBusy.Location = new Point(x, y);
        }

        private SidebarNavItem CriarNav(string texto, int top, Color accent, Action aoClick)
        {
            var item = new SidebarNavItem
            {
                Text = texto,
                Location = new Point(0, top),
                Size = new Size(206, 38),
                AccentColor = accent
            };
            item.Click += (s, e) => aoClick();
            return item;
        }

        private ComboBox CriarComboDark(Point loc, int width, string[] itens)
        {
            var c = new ComboBox
            {
                Location = loc,
                Size = new Size(width, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 8.5F)
            };
            c.Items.AddRange(itens);
            if (c.Items.Count > 0) c.SelectedIndex = 0;
            return c;
        }

        private ModernButton CriarBotao(
            string texto,
            Point loc,
            Size sz,
            Color fill,
            Color border,
            bool showBadge = false,
            Color? selectedAccent = null)
        {
            return new ModernButton
            {
                Text = texto,
                Location = loc,
                Size = sz,
                FillColor = fill,
                BorderColor = border,
                BorderThickness = border == Color.Transparent ? 0 : 1,
                ShowActiveBadge = showBadge,
                SelectedAccentColor = selectedAccent ?? AccentBlue,
                Tag = fill
            };
        }

        private void SelecionarPagina(int idx)
        {
            if (Controller != null && (Controller.EstaOcupado || Controller.AguardandoConfirmacao) && pnlOverlayOcupado != null && pnlOverlayOcupado.Visible)
                return;

            if (_paginaInicializada && _paginaAtual == idx)
                return;

            _paginaInicializada = true;
            _paginaAtual = idx;

            pnlPages.SuspendLayout();
            try
            {
                pgInicio.Visible = idx == 0;
                pgModos.Visible = idx == 1;
                pgConsole.Visible = idx == 2;
                pgAdmin.Visible = idx == 3;
                pgAnalisador.Visible = idx == 4;
            }
            finally
            {
                pnlPages.ResumeLayout(true);
            }

            navInicio.Active = idx == 0;
            navModos.Active = idx == 1;
            navConsole.Active = idx == 2;
            navAdmin.Active = idx == 3;
            navAnalisador.Active = idx == 4;

            if (idx == 2)
                AtualizarBotaoToggleLogs();
        }

        private void AtualizarBotaoToggleLogs()
        {
            if (btnToggleLogs == null || lblEstadoLogs == null) return;

            if (!Controller.ExisteArquivoLogsConfig())
            {
                btnToggleLogs.Text = "Ativar Logs de Diagnóstico";
                btnToggleLogs.FillColor = FillDarkBlue;
                btnToggleLogs.BorderColor = AccentBlue;
                btnToggleLogs.Invalidate();

                lblEstadoLogs.Text = "LogsConfig.txt não encontrado em BepInEx\\NoobSupremo\\NoobLog.";
                lblEstadoLogs.ForeColor = TextMuted;
                return;
            }

            var snap = Controller.ObterSnapshotRapido();
            var state = Controller.InspecionarLogsExtras();
            bool ativos = snap.EstadoLogsCompletos;

            btnToggleLogs.Text = ativos
                ? "Desativar Logs (Modo Rápido)"
                : "Ativar Logs de Diagnóstico";
            btnToggleLogs.FillColor = ativos ? FillDarkAmber : FillDarkBlue;
            btnToggleLogs.BorderColor = ativos ? AccentAmber : AccentBlue;
            btnToggleLogs.Invalidate();

            if (state.RulesTotal == 0)
            {
                lblEstadoLogs.Text = "Nenhuma regra válida encontrada no LogsConfig.txt.";
                lblEstadoLogs.ForeColor = TextMuted;
            }
            else if (state.ToggleRulesMatchedOnDisk == 0)
            {
                lblEstadoLogs.Text = $"Modo padrão ({state.RulesTotal} regra(s) prontas em LogsConfig.txt).";
                lblEstadoLogs.ForeColor = TextSecondary;
            }
            else if (ativos)
            {
                lblEstadoLogs.Text = $"Logs de diagnóstico ATIVOS ({state.ToggleCurrentlyOnCount}/{state.ToggleRulesMatchedOnDisk} ativos).";
                lblEstadoLogs.ForeColor = AccentAmberBright;
            }
            else
            {
                lblEstadoLogs.Text = $"Modo rápido ATIVO ({state.ToggleCurrentlyOnCount}/{state.ToggleRulesMatchedOnDisk} logs ligados).";
                lblEstadoLogs.ForeColor = TextSecondary;
            }
        }

        private void ConfigurarSelecaoCard(ModernButton btn, bool selecionado, Color fillSelecionado)
        {
            btn.IsSelected = selecionado;
            btn.FillColor = selecionado ? fillSelecionado : BgCardSubtle;
            btn.BorderColor = selecionado ? btn.SelectedAccentColor : BorderCard;
            btn.Invalidate();
        }

        private void CarregarCamposEstadoTxt(EstadoSnapshot s)
        {
            if (cmbEstVersao == null) return;
            cmbEstVersao.SelectedIndex = s.CanalBeta ? 1 : 0;
            cmbEstGrafico.SelectedIndex = s.ModoGraficoAtual == ModoGrafico.Batata ? 1
                : (s.ModoGraficoAtual == ModoGrafico.Desempenho ? 2
                : (s.ModoGraficoAtual == ModoGrafico.Qualidade ? 3 : 0));

            string est = s.EstadoInstalacao ?? (s.EstadoModpackAtivo ? "Modpack" : (s.EstadoBaseVazia ? "SomenteMenu" : "Vanilla"));
            cmbEstInstalacao.SelectedIndex = string.Equals(est, "Modpack", StringComparison.OrdinalIgnoreCase) ? 0
                : (string.Equals(est, "SomenteMenu", StringComparison.OrdinalIgnoreCase) ? 1
                : (string.Equals(est, "Pessoais", StringComparison.OrdinalIgnoreCase) ? 2 : 3));

            cmbEstLobby.SelectedIndex = s.ModoPublicoAtivo ? 1 : 0;
            chkEstLogsDiag.Checked = s.EstadoLogsCompletos;
        }

        private void ExecutarCapturaPrint(ModernButton botaoOrigem)
        {
            if (CapturarPrintJanelaParaClipboard(out string erro))
            {
                System.Media.SystemSounds.Asterisk.Play();
                string textoOriginal = botaoOrigem.Text;
                Color corOriginal = botaoOrigem.FillColor;
                Color bordaOriginal = botaoOrigem.BorderColor;
                botaoOrigem.Text = "✓ Print copiado!";
                botaoOrigem.FillColor = FillDarkEmerald;
                botaoOrigem.BorderColor = AccentEmerald;
                botaoOrigem.Invalidate();

                var t = new Timer { Interval = 1800 };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    t.Dispose();
                    if (!IsDisposed && !botaoOrigem.IsDisposed)
                    {
                        botaoOrigem.Text = textoOriginal;
                        botaoOrigem.FillColor = corOriginal;
                        botaoOrigem.BorderColor = bordaOriginal;
                        botaoOrigem.Invalidate();
                    }
                };
                t.Start();
            }
            else
            {
                MostrarAvisoSimplesInterno("Print", "Não foi possível copiar o print:\n" + erro, false);
            }
        }

        private void MostrarAvisoSimplesInterno(string titulo, string mensagem, bool sucesso)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => MostrarAvisoSimplesInterno(titulo, mensagem, sucesso))); return; }
            Controller.ExibirAvisoNaTela(titulo, mensagem, sucesso);
        }

        private Task<bool> MostrarConfirmacaoInternaAsync(string titulo, string mensagem, string textoSim, string textoNao, bool estiloAlerta)
        {
            var tcs = new TaskCompletionSource<bool>();
            Action abrir = () =>
            {
                _modalInternoAtivo = true;
                _tcsConfirmacao = tcs;
                _tcsSenha = null;

                Color cor = estiloAlerta ? AccentAmber : AccentBlue;
                cardBusy.BorderColor = cor;
                spinnerOverlay.Active = false; spinnerOverlay.Visible = false;
                lblOverlayIcone.Visible = true;
                lblOverlayIcone.Text = estiloAlerta ? "!" : "?";
                lblOverlayIcone.ForeColor = cor;
                progOverlay.Visible = false; badgeAviso.Visible = false; lblOverlayUltimoLog.Visible = false;
                txtOverlaySenha.Visible = false;

                lblOverlayTitulo.Text = titulo;
                lblOverlayDetalhe.Text = mensagem;

                bool temBotaoNao = !string.IsNullOrEmpty(textoNao);
                btnOverlayConfirmar.Visible = true;
                btnOverlayConfirmar.Text = string.IsNullOrEmpty(textoSim) ? "✓  Confirmar" : textoSim;
                btnOverlayConfirmar.FillColor = FillDarkEmerald;
                btnOverlayConfirmar.BorderColor = AccentEmerald;

                if (temBotaoNao)
                {
                    btnOverlayConfirmar.Location = new Point(36, 250);
                    btnOverlayConfirmar.Size = new Size(258, 46);
                    btnOverlaySecundario.Visible = true;
                    btnOverlaySecundario.Text = textoNao;
                    btnOverlaySecundario.Location = new Point(304, 250);
                    btnOverlaySecundario.Size = new Size(170, 46);
                    btnOverlaySecundario.Invalidate();
                }
                else
                {
                    btnOverlayConfirmar.Location = new Point(36, 250);
                    btnOverlayConfirmar.Size = new Size(438, 46);
                    btnOverlaySecundario.Visible = false;
                }
                btnOverlayConfirmar.Invalidate();

                pnlOverlayOcupado.Visible = true;
                pnlOverlayOcupado.BringToFront();
                CentralizarCardBusy();
                cardBusy.Invalidate();
            };

            if (InvokeRequired) BeginInvoke(abrir); else abrir();
            return tcs.Task;
        }

        private Task<string> MostrarSenhaInternaAsync(string titulo, string mensagem)
        {
            var tcs = new TaskCompletionSource<string>();
            Action abrir = () =>
            {
                _modalInternoAtivo = true;
                _tcsSenha = tcs;
                _tcsConfirmacao = null;

                cardBusy.BorderColor = AccentOrange;
                spinnerOverlay.Active = false; spinnerOverlay.Visible = false;
                lblOverlayIcone.Visible = true;
                lblOverlayIcone.Text = "🔒";
                lblOverlayIcone.ForeColor = AccentAmberBright;
                progOverlay.Visible = false; badgeAviso.Visible = false; lblOverlayUltimoLog.Visible = false;

                lblOverlayTitulo.Text = titulo;
                lblOverlayDetalhe.Text = mensagem;

                txtOverlaySenha.Text = "";
                txtOverlaySenha.Visible = true;

                btnOverlayConfirmar.Visible = true;
                btnOverlayConfirmar.Text = "Entrar";
                btnOverlayConfirmar.Location = new Point(36, 250);
                btnOverlayConfirmar.Size = new Size(258, 46);
                btnOverlayConfirmar.FillColor = FillDarkEmerald;
                btnOverlayConfirmar.BorderColor = AccentEmerald;
                btnOverlayConfirmar.Invalidate();

                btnOverlaySecundario.Visible = true;
                btnOverlaySecundario.Text = "Cancelar";
                btnOverlaySecundario.Location = new Point(304, 250);
                btnOverlaySecundario.Size = new Size(170, 46);
                btnOverlaySecundario.Invalidate();

                pnlOverlayOcupado.Visible = true;
                pnlOverlayOcupado.BringToFront();
                CentralizarCardBusy();
                cardBusy.Invalidate();
                txtOverlaySenha.Focus();
            };

            if (InvokeRequired) BeginInvoke(abrir); else abrir();
            return tcs.Task;
        }

        private void ResolverConfirmacaoInterna(bool resultado)
        {
            var tcs = _tcsConfirmacao;
            _tcsConfirmacao = null;
            _modalInternoAtivo = false;
            pnlOverlayOcupado.Visible = false;
            AplicarEstado(Controller.ObterSnapshotRapido());
            tcs?.TrySetResult(resultado);
        }

        private void ResolverSenhaInterna(bool confirmou)
        {
            var tcs = _tcsSenha;
            string digitada = confirmou ? txtOverlaySenha.Text : null;
            txtOverlaySenha.Text = "";
            txtOverlaySenha.Visible = false;
            _tcsSenha = null;
            _modalInternoAtivo = false;
            pnlOverlayOcupado.Visible = false;
            AplicarEstado(Controller.ObterSnapshotRapido());
            tcs?.TrySetResult(digitada);
        }

        private void AtualizarVisualSemibot(EstadoSnapshot s, bool ocupadoReal)
        {
            if (avatarSemibot == null) return;

            avatarSemibot.ShowAdminCrown = s.ModoAdmin;
            avatarSemibot.IsBusy = ocupadoReal;
            avatarSemibot.Mood = ocupadoReal
                ? SemibotMood.Busy
                : (s.AguardandoConfirmacao && s.ConclusaoSucesso
                    ? SemibotMood.Success
                    : (s.InstaladorDesatualizado || s.MostrarAvisoMods || (s.AguardandoConfirmacao && !s.ConclusaoSucesso)
                        ? SemibotMood.Alert
                        : SemibotMood.Normal));

            if (s.ModoPublicoAtivo)
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(45, 212, 191);
                avatarSemibot.BodyBottomColor = Color.FromArgb(15, 118, 110);
                avatarSemibot.RingAccentColor = AccentTeal;
            }
            else if (s.CanalBeta)
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(251, 191, 36);
                avatarSemibot.BodyBottomColor = Color.FromArgb(180, 83, 9);
                avatarSemibot.RingAccentColor = AccentYellow;
            }
            else
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(248, 113, 113);
                avatarSemibot.BodyBottomColor = AccentOrangeDeep;
                avatarSemibot.RingAccentColor = AccentOrange;
            }

            avatarSemibot.Invalidate();
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                bool ocupadoReal = s.Ocupado || s.EnviandoLog;
                bool mostrarConclusao = !ocupadoReal && s.AguardandoConfirmacao;
                bool travar = ocupadoReal || mostrarConclusao || _modalInternoAtivo;
                string tituloOp = string.IsNullOrWhiteSpace(s.TituloOperacao) ? "Processando operação..." : s.TituloOperacao;

                AtualizarTravaFechamento(ocupadoReal);
                AtualizarVisualSemibot(s, ocupadoReal);
                UseWaitCursor = ocupadoReal;

                Text = ocupadoReal
                    ? $"⏳ [AGUARDE] {tituloOp} — R.E.P.O. Mod Manager v{s.VersaoApp}"
                    : (mostrarConclusao
                        ? $"✓ [CONCLUÍDO] {s.ConclusaoTitulo} — R.E.P.O. Mod Manager v{s.VersaoApp}"
                        : $"R.E.P.O. Mod Manager v{s.VersaoApp} — NoobSupremo");

                if (lblWinTitulo != null) lblWinTitulo.Text = Text;
                if (btnWinClose != null)
                {
                    btnWinClose.FillColor = ocupadoReal ? Color.FromArgb(24, 24, 30) : FillDarkCrimson;
                    btnWinClose.BorderColor = ocupadoReal ? BorderCard : Color.FromArgb(148, 34, 58);
                    btnWinClose.ForeColor = ocupadoReal ? TextMuted : TextPrimary;
                    btnWinClose.Invalidate();
                }

                pnlBannerOcupado.Visible = travar;
                if (ocupadoReal)
                {
                    pnlBannerOcupado.BackColor = AccentOrangeDeep;
                    lblBannerOcupado.Text = $"⏳  {tituloOp.ToUpperInvariant()} — AGUARDE CONCLUIR (FECHAMENTO BLOQUEADO)";
                }
                else if (mostrarConclusao)
                {
                    pnlBannerOcupado.BackColor = s.ConclusaoSucesso ? Color.FromArgb(15, 118, 78) : AccentCrimson;
                    lblBannerOcupado.Text = s.ConclusaoSucesso
                        ? "✓  OPERAÇÃO CONCLUÍDA — CONFIRME ABAIXO PARA CONTINUAR"
                        : "✕  OPERAÇÃO FINALIZADA COM AVISO/ERRO — CONFIRME ABAIXO";
                }

                if (_modalInternoAtivo)
                {
                    if (!pnlOverlayOcupado.Visible) { pnlOverlayOcupado.Visible = true; pnlOverlayOcupado.BringToFront(); }
                    CentralizarCardBusy();
                }
                else if (ocupadoReal)
                {
                    cardBusy.BorderColor = AccentAmberBright;
                    spinnerOverlay.Visible = true;
                    spinnerOverlay.Active = true;
                    lblOverlayIcone.Visible = false;
                    progOverlay.Visible = true;
                    badgeAviso.Visible = true;
                    lblOverlayUltimoLog.Visible = true;
                    txtOverlaySenha.Visible = false;
                    btnOverlayConfirmar.Visible = false;
                    btnOverlaySecundario.Visible = false;

                    lblOverlayTitulo.Text = tituloOp;
                    lblOverlayDetalhe.Text = string.IsNullOrWhiteSpace(s.DetalheOperacao)
                        ? "Aguarde a conclusão. Os botões voltam assim que terminar."
                        : s.DetalheOperacao;

                    if (!pnlOverlayOcupado.Visible) { pnlOverlayOcupado.Visible = true; pnlOverlayOcupado.BringToFront(); }
                    CentralizarCardBusy();
                    cardBusy.Invalidate();
                }
                else if (mostrarConclusao)
                {
                    Color corFim = s.ConclusaoSucesso ? AccentEmerald : AccentCrimson;
                    cardBusy.BorderColor = corFim;
                    spinnerOverlay.Active = false;
                    spinnerOverlay.Visible = false;
                    lblOverlayIcone.Visible = true;
                    lblOverlayIcone.Text = s.ConclusaoSucesso ? "✓" : "✕";
                    lblOverlayIcone.ForeColor = corFim;
                    progOverlay.Visible = false;
                    badgeAviso.Visible = false;
                    lblOverlayUltimoLog.Visible = false;
                    txtOverlaySenha.Visible = false;
                    btnOverlayConfirmar.Visible = true;
                    btnOverlayConfirmar.Text = "✓  ENTENDI / CONTINUAR";
                    btnOverlayConfirmar.Location = new Point(36, 250);
                    btnOverlayConfirmar.Size = new Size(438, 46);
                    btnOverlayConfirmar.FillColor = s.ConclusaoSucesso ? FillDarkEmerald : FillDarkCrimson;
                    btnOverlayConfirmar.BorderColor = corFim;
                    btnOverlayConfirmar.Invalidate();
                    btnOverlaySecundario.Visible = false;

                    lblOverlayTitulo.Text = string.IsNullOrWhiteSpace(s.ConclusaoTitulo) ? "Operação Concluída!" : s.ConclusaoTitulo;
                    lblOverlayDetalhe.Text = string.IsNullOrWhiteSpace(s.ConclusaoResumo) ? "Tudo pronto! Clique no botão abaixo para continuar." : s.ConclusaoResumo;

                    if (!pnlOverlayOcupado.Visible) { pnlOverlayOcupado.Visible = true; pnlOverlayOcupado.BringToFront(); }
                    CentralizarCardBusy();
                    cardBusy.Invalidate();
                }
                else
                {
                    spinnerOverlay.Active = false;
                    pnlOverlayOcupado.Visible = false;
                }

                navInicio.Enabled = !travar;
                navModos.Enabled = !travar;
                navConsole.Enabled = !travar;
                navAdmin.Enabled = !travar;
                navAnalisador.Enabled = !travar;
                btnPasta.Enabled = !travar;
                btnAcesso.Enabled = !travar;
                btnInst.Enabled = !travar;
                btnPrint.Enabled = true;
                btnPlay.Enabled = !travar;
                btnKill.Enabled = !travar;

                navAdmin.Visible = s.ModoAdmin;
                navAnalisador.Visible = s.ModoAdmin;
                if (!s.ModoAdmin && (_paginaAtual == 3 || _paginaAtual == 4))
                    SelecionarPagina(0);

                pnlAvisoInstalador.Visible = s.InstaladorDesatualizado && !travar;
                pnlAvisoInstalador.Enabled = !travar;

                pnlAvisoMods.Visible = s.MostrarAvisoMods && !travar;
                pnlAvisoMods.Enabled = !travar;
                lblAviso.Text = "⚠  " + s.TextoAvisoMods;
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblUploadStatus.Text = s.EnviandoLog ? s.StatusEnvioLog : (s.Ocupado ? "Processando operação..." : "");

                btnAcesso.Text = s.AcessoAtual == TipoAcesso.Admin ? "Sair do ADM"
                    : (s.AcessoAtual == TipoAcesso.Beta ? "Sair do Beta" : "Acesso ADM / Beta");
                btnAcesso.FillColor = s.AcessoAtual == TipoAcesso.Admin ? FillDarkAmber
                    : (s.AcessoAtual == TipoAcesso.Beta ? FillDarkOrange : BgCard);
                btnAcesso.BorderColor = s.AcessoAtual == TipoAcesso.Admin ? AccentAmber
                    : (s.AcessoAtual == TipoAcesso.Beta ? AccentAmberBright : AccentOrange);
                btnAcesso.Invalidate();

                lblSideAcesso.Text = s.AcessoAtual == TipoAcesso.Admin ? "Acesso: ADM (Host)"
                    : (s.AcessoAtual == TipoAcesso.Beta ? "Acesso: Beta Tester" : "Acesso: Jogador");
                lblSideAcesso.ForeColor = s.AcessoAtual == TipoAcesso.Admin ? AccentAmber
                    : (s.AcessoAtual == TipoAcesso.Beta ? AccentAmberBright : TextPrimary);

                lblSideCanal.Text = "Versão: " + (s.CanalBeta ? "Beta" : "Estável") + (s.ModoPublicoAtivo ? " • Público" : "");
                lblSideGrafico.Text = "Gráfico: " + GraficoService.RotuloModo(s.ModoGraficoAtual);

                btnInst.Text = s.InstaladorDesatualizado
                    ? "⚠  ATUALIZAR LAUNCHER!"
                    : "Atualizar Launcher";
                btnInst.FillColor = s.InstaladorDesatualizado ? Color.FromArgb(72, 18, 28) : BgCardSubtle;
                btnInst.BorderColor = s.InstaladorDesatualizado ? Color.FromArgb(251, 113, 133) : AccentOrange;
                btnInst.BorderThickness = s.InstaladorDesatualizado ? 2 : 1;
                btnInst.Invalidate();

                btnPlay.Text = s.JogoAberto ? "●   R.E.P.O. JÁ ESTÁ ABERTO"
                    : (s.JogoAbrindo ? "⏳   ABRINDO R.E.P.O...." : "▶   ABRIR R.E.P.O. PELA STEAM");
                btnPlay.FillColor = s.JogoAberto ? Color.FromArgb(12, 32, 20) : FillDarkEmerald;
                btnPlay.BorderColor = s.JogoAberto ? Color.FromArgb(74, 222, 128) : AccentEmerald;
                btnPlay.BorderThickness = 1;
                btnPlay.Invalidate();

                btnKill.Text = s.JogoAberto ? "Fechar R.E.P.O. (Aberto)" : "Fechar R.E.P.O.";
                btnKill.FillColor = s.JogoAberto ? Color.FromArgb(64, 18, 28) : FillDarkCrimson;
                btnKill.BorderColor = s.JogoAberto ? Color.FromArgb(251, 113, 133) : AccentCrimson;
                btnKill.Invalidate();

                lblStatusMod.Text = s.TextoStatusMod;
                lblStatusVer.Text = s.TextoStatusVersao;
                lblStatusBak.Text = s.TextoStatusBackup;
                lblStatusAdm.Visible = s.ModoAdmin;
                lblStatusAdm.Text = s.TextoStatusServidor;
                lblStatusAdm.ForeColor = s.ModoPublicoAtivo ? Color.FromArgb(45, 212, 191) : Color.FromArgb(147, 197, 253);

                if (s.ModoPublicoAtivo && s.CanalBeta)
                {
                    lblBadgeCanal.Text = "BETA • PÚBLICO";
                    lblBadgeCanal.FillColor = Color.FromArgb(24, 58, 66);
                    lblBadgeCanal.BorderColor = AccentTeal;
                    lblBadgeCanal.ForeColor = Color.FromArgb(94, 234, 212);
                    pnlStatusBar.BackColor = AccentTeal;
                }
                else if (s.ModoPublicoAtivo)
                {
                    lblBadgeCanal.Text = "PÚBLICO";
                    lblBadgeCanal.FillColor = Color.FromArgb(19, 62, 60);
                    lblBadgeCanal.BorderColor = AccentTeal;
                    lblBadgeCanal.ForeColor = Color.FromArgb(94, 234, 212);
                    pnlStatusBar.BackColor = AccentTeal;
                }
                else if (s.CanalBeta)
                {
                    lblBadgeCanal.Text = "BETA";
                    lblBadgeCanal.FillColor = Color.FromArgb(58, 34, 12);
                    lblBadgeCanal.BorderColor = AccentYellow;
                    lblBadgeCanal.ForeColor = Color.FromArgb(253, 224, 71);
                    pnlStatusBar.BackColor = AccentYellow;
                }
                else
                {
                    lblBadgeCanal.Text = "ESTÁVEL";
                    lblBadgeCanal.FillColor = Color.FromArgb(24, 46, 78);
                    lblBadgeCanal.BorderColor = AccentBlue;
                    lblBadgeCanal.ForeColor = Color.FromArgb(147, 197, 253);
                    pnlStatusBar.BackColor = s.MostrarAvisoMods ? AccentAmber : (s.PluginsOk ? AccentEmerald : AccentCrimson);
                }
                lblBadgeCanal.Invalidate();

                btnHab.Text = s.TextoBtnHabilitar; btnHab.Invalidate();
                btnAtu.Text = s.TextoBtnAtualizar; btnAtu.Invalidate();

                btnDesNoob.Text = s.TextoBtnDesabilitarNoob;
                btnDesNoob.IsSelected = s.ModoPublicoAtivo;
                btnDesNoob.ShowActiveBadge = s.ModoPublicoAtivo;
                btnDesNoob.SelectedAccentColor = AccentTeal;
                btnDesNoob.FillColor = s.ModoPublicoAtivo ? FillDarkTeal : FillDarkAmber;
                btnDesNoob.BorderColor = s.ModoPublicoAtivo ? Color.FromArgb(45, 212, 191) : AccentAmber;
                btnDesNoob.Invalidate();

                lblGrafCur.Text = s.TextoGraficoAtual;
                lblGrafDica.Text = s.TextoGraficoDica;
                ConfigurarSelecaoCard(btnGfBat, s.ModoGraficoAtual == ModoGrafico.Batata, FillDarkAmber);
                ConfigurarSelecaoCard(btnGfDes, s.ModoGraficoAtual == ModoGrafico.Desempenho, FillDarkTeal);
                ConfigurarSelecaoCard(btnGfOri, s.ModoGraficoAtual == ModoGrafico.Original, FillDarkOrange);
                ConfigurarSelecaoCard(btnGfQua, s.ModoGraficoAtual == ModoGrafico.Qualidade, Color.FromArgb(46, 36, 14));

                lblModoCur.Text = s.ModoBetaOuAdmin ? s.TextoModoJogoAtual : "Acesso restrito (faça login Beta ou ADM)";
                lblModoDica.Text = s.ModoBetaOuAdmin ? s.TextoModoJogoDica : "Ao trocar de versão, o instalador valida a versão mais recente e reaproveita o backup local.";
                btnMdEst.Text = s.EstavelBaixado
                    ? "Versão Estável\nOficial • reaproveita backup em dia"
                    : "Versão Estável\nNão baixado • clona e baixa só o diff";
                btnMdBet.Text = s.BetaBaixado
                    ? "Versão Beta\nTestes • atualiza só o que mudou"
                    : "Versão Beta\nNão baixado • clona e baixa só o diff";
                ConfigurarSelecaoCard(btnMdEst, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel, FillDarkBlue);
                ConfigurarSelecaoCard(btnMdBet, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta, FillDarkAmber);

                chkLau.Checked = s.IgnorarUpdateLauncher;
                chkMod.Checked = s.IgnorarUpdateMods;
                if (s.ModoAdmin) CarregarCamposEstadoTxt(s);

                if (_paginaAtual == 2) AtualizarBotaoToggleLogs();
            }
            finally { _sync = false; }
        }

        // ============================================================
        // MOTOR DO ANALISADOR DE LOGS (ADM)
        // ============================================================
        private async Task CarregarLogPorUrlAsync()
        {
            string url = (txtLogUrl.Text ?? "").Trim();
            if (string.IsNullOrEmpty(url))
            {
                MostrarAvisoSimplesInterno("Link vazio", "Cole o link do log (mclo.gs, paste.rs ou dpaste.com) no campo ao lado.", false);
                return;
            }

            lblLogResumo.Text = "Baixando e analisando log remoto...";
            var res = await LogUploadService.BaixarLogDeUrlAsync(url);
            if (!res.Sucesso)
            {
                lblLogResumo.Text = "Erro: " + res.Erro;
                MostrarAvisoSimplesInterno("Não foi possível abrir o log", res.Erro, false);
                return;
            }

            await ProcessarTextoAnalisadorAsync(res.Conteudo, res.Origem);
        }

        private async Task CarregarLogLocalAnalisadorAsync()
        {
            lblLogResumo.Text = "Lendo log local do R.E.P.O....";
            var res = await LogUploadService.LerLogLocalParaAnaliseAsync(Controller.ObterSnapshot().PastaJogo);
            if (!res.Sucesso)
            {
                lblLogResumo.Text = "Erro: " + res.Erro;
                MostrarAvisoSimplesInterno("Log local não encontrado", res.Erro, false);
                return;
            }

            await ProcessarTextoAnalisadorAsync(res.Conteudo, res.Origem);
        }

        private async Task ProcessarTextoAnalisadorAsync(string conteudo, string origem)
        {
            _origemAnalise = origem;

            var parsed = await Task.Run(() =>
            {
                var lista = new List<LinhaAnalisada>();
                var contagemMods = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                string[] linhas = conteudo.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

                foreach (string raw in linhas)
                {
                    if (raw.Length == 0) continue;

                    string nivel = "Outro";
                    string mod = "";
                    Match m = RegexLinhaBep.Match(raw);
                    if (m.Success)
                    {
                        string lv = m.Groups[1].Value;
                        if (lv.Equals("Fatal", StringComparison.OrdinalIgnoreCase) || lv.Equals("Error", StringComparison.OrdinalIgnoreCase))
                            nivel = "Error";
                        else if (lv.Equals("Warning", StringComparison.OrdinalIgnoreCase))
                            nivel = "Warning";
                        else if (lv.Equals("Debug", StringComparison.OrdinalIgnoreCase))
                            nivel = "Debug";
                        else if (lv.Equals("Message", StringComparison.OrdinalIgnoreCase))
                            nivel = "Message";
                        else
                            nivel = "Info";

                        mod = m.Groups[2].Value.Trim();
                        if (!string.IsNullOrEmpty(mod))
                            contagemMods[mod] = contagemMods.TryGetValue(mod, out int c) ? c + 1 : 1;
                    }
                    else if (raw.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        nivel = "Error";
                    }

                    bool ehBoot = raw.IndexOf("Loading [", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  raw.IndexOf("Preloader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  raw.IndexOf("Chainloader", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool ehRede = mod.Equals("CheckLib", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("NoobCheck", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("NetworkSync", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("Lobby Guard", StringComparison.OrdinalIgnoreCase) ||
                                  raw.IndexOf("Photon", StringComparison.OrdinalIgnoreCase) >= 0;

                    lista.Add(new LinhaAnalisada
                    {
                        Texto = raw,
                        Nivel = nivel,
                        Mod = mod,
                        EhBootMod = ehBoot,
                        EhRede = ehRede
                    });
                }

                return Tuple.Create(lista, contagemMods);
            });

            _linhasAnalisadas = parsed.Item1;

            _preenchendoFiltros = true;
            try
            {
                cmbLogMod.Items.Clear();
                cmbLogMod.Items.Add("Todos os mods");
                foreach (var kv in parsed.Item2.OrderByDescending(k => k.Value))
                    cmbLogMod.Items.Add($"{kv.Key} ({kv.Value})");
                cmbLogMod.SelectedIndex = 0;
                cmbLogNivel.SelectedIndex = 0;
                txtLogBusca.Text = "";
            }
            finally { _preenchendoFiltros = false; }

            AplicarFiltrosAnalisador();
        }

        private void AplicarFiltrosAnalisador()
        {
            if (_linhasAnalisadas.Count == 0)
            {
                rtbAnalisador.Clear();
                return;
            }

            int idxNivel = cmbLogNivel.SelectedIndex;
            string modSel = cmbLogMod.SelectedIndex > 0 ? cmbLogMod.SelectedItem.ToString() : null;
            if (!string.IsNullOrEmpty(modSel))
            {
                int p = modSel.LastIndexOf(" (", StringComparison.Ordinal);
                if (p > 0) modSel = modSel.Substring(0, p);
            }
            string busca = (txtLogBusca.Text ?? "").Trim();

            var filtradas = new List<LinhaAnalisada>();
            int erros = 0, avisos = 0, plugins = 0;

            foreach (var l in _linhasAnalisadas)
            {
                if (l.Nivel == "Error") erros++;
                else if (l.Nivel == "Warning") avisos++;
                if (l.Texto.IndexOf("] Loading [", StringComparison.OrdinalIgnoreCase) >= 0) plugins++;

                if (idxNivel == 1 && l.Nivel != "Error") continue;
                if (idxNivel == 2 && l.Nivel != "Warning") continue;
                if (idxNivel == 3 && l.Nivel != "Error" && l.Nivel != "Warning") continue;
                if (idxNivel == 4 && !l.EhBootMod) continue;
                if (idxNivel == 5 && !l.EhRede) continue;

                if (!string.IsNullOrEmpty(modSel) && !string.Equals(l.Mod, modSel, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (busca.Length > 0 && l.Texto.IndexOf(busca, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                filtradas.Add(l);
            }

            _linhasFiltradas = filtradas;
            lblLogResumo.Text = $"{_origemAnalise}  •  Exibindo {filtradas.Count}/{_linhasAnalisadas.Count} linhas  |  Erros: {erros}  |  Avisos: {avisos}  |  Plugins: {plugins}";

            rtbAnalisador.Rtf = MontarRtfColorido(filtradas);
        }

        private void CopiarLogFiltrado()
        {
            if (_linhasFiltradas.Count == 0)
            {
                MostrarAvisoSimplesInterno("Nada para copiar", "Nenhuma linha carregada no filtro atual para copiar.", false);
                return;
            }

            try
            {
                var sb = new StringBuilder();
                foreach (var l in _linhasFiltradas)
                    sb.AppendLine(l.Texto);
                Clipboard.SetText(sb.ToString());
                MostrarAvisoSimplesInterno("Copiado", $"{_linhasFiltradas.Count} linha(s) filtrada(s) copiada(s) para o Ctrl+V!", true);
            }
            catch (Exception ex)
            {
                MostrarAvisoSimplesInterno("Erro", "Falha ao copiar: " + ex.Message, false);
            }
        }

        private static string MontarRtfColorido(List<LinhaAnalisada> linhas)
        {
            var sb = new StringBuilder(linhas.Count * 96 + 256);
            sb.Append(@"{\rtf1\ansi\deff0{\fonttbl{\f0 Consolas;}}");
            sb.Append(@"{\colortbl;\red226\green232\blue240;\red248\green113\blue113;\red251\green191\blue36;\red56\green189\blue248;\red148\green163\blue184;}");
            sb.Append(@"\f0\fs17 ");

            int max = Math.Min(linhas.Count, 8000);
            for (int i = 0; i < max; i++)
            {
                var l = linhas[i];
                int cor = l.Nivel == "Error" ? 2
                    : (l.Nivel == "Warning" ? 3
                    : (l.Nivel == "Message" ? 4
                    : (l.Nivel == "Debug" ? 5 : 1)));

                sb.Append(@"\cf").Append(cor).Append(' ');
                AppendRtfEscaped(sb, l.Texto);
                sb.Append(@"\par ");
            }

            if (linhas.Count > max)
            {
                sb.Append(@"\cf3 ... exibindo primeiras ").Append(max).Append(" de ").Append(linhas.Count)
                  .Append(@" linhas. Use os filtros ou a busca acima para refinar.\par ");
            }

            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendRtfEscaped(StringBuilder sb, string text)
        {
            foreach (char ch in text)
            {
                if (ch == '\\') sb.Append(@"\\");
                else if (ch == '{') sb.Append(@"\{");
                else if (ch == '}') sb.Append(@"\}");
                else if (ch == '\r') continue;
                else if (ch == '\n') sb.Append(@"\par ");
                else if (ch > 127) sb.Append(@"\u").Append((short)ch).Append('?');
                else sb.Append(ch);
            }
        }

        protected override void AnexarLog(EntradaLog e)
        {
            EscreverLogRichTextBox(txtLog, e, TextPrimary);

            _ultimasLinhas.Enqueue(e);
            while (_ultimasLinhas.Count > 3) _ultimasLinhas.Dequeue();

            txtMiniLog.Clear();
            foreach (var item in _ultimasLinhas)
                EscreverLogRichTextBox(txtMiniLog, item, TextSecondary);

            if (lblOverlayUltimoLog != null)
                lblOverlayUltimoLog.Text = $"[{e.Hora}] [{e.Tipo}] {e.Mensagem}";
        }

        protected override void LimparLogUi()
        {
            txtLog.Clear();
            txtMiniLog.Clear();
            _ultimasLinhas.Clear();
        }

        protected override void AtualizarStatusOperacao(string titulo, string detalhe)
        {
            if (!string.IsNullOrWhiteSpace(titulo))
            {
                if (lblOverlayTitulo != null) lblOverlayTitulo.Text = titulo;
                if (lblBannerOcupado != null) lblBannerOcupado.Text = $"⏳  {titulo.ToUpperInvariant()} — AGUARDE CONCLUIR (FECHAMENTO BLOQUEADO)";
            }
            if (!string.IsNullOrWhiteSpace(detalhe) && lblOverlayDetalhe != null)
                lblOverlayDetalhe.Text = detalhe;
        }

        protected override void AtualizarProgresso(int v, ProgressBarStyle st)
        {
            prog.Style = st;
            if (st == ProgressBarStyle.Continuous) prog.Value = v;

            if (progOverlay != null)
            {
                progOverlay.Marquee = (st == ProgressBarStyle.Marquee);
                progOverlay.Value = v;
            }
        }
    }
}
