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
    public sealed partial class UiModernoSidebarForm : BaseModManagerForm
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

        private static readonly Color AccentOrange = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentAmberBright = Color.FromArgb(74, 222, 128);
        private static readonly Color AccentOrangeDeep = Color.FromArgb(20, 83, 45);

        private static readonly Color AccentAlertRed = Color.FromArgb(220, 38, 38);
        private static readonly Color AccentAlertBright = Color.FromArgb(248, 113, 113);
        private static readonly Color AccentAlertDeep = Color.FromArgb(153, 27, 27);
        private static readonly Color FillAlertRed = Color.FromArgb(46, 16, 20);
        private static readonly Color FillNavGreen = Color.FromArgb(14, 34, 22);
        private static readonly Color FillNavRed = Color.FromArgb(38, 16, 20);

        private static readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentEmerald = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentTeal = Color.FromArgb(20, 184, 166);
        private static readonly Color AccentYellow = Color.FromArgb(234, 179, 8);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentCrimson = Color.FromArgb(225, 29, 72);
        private static readonly Color AccentPurple = Color.FromArgb(192, 132, 252);

        private static readonly Color FillDarkEmerald = Color.FromArgb(15, 40, 26);
        private static readonly Color FillDarkBlue = Color.FromArgb(16, 33, 50);
        private static readonly Color FillDarkTeal = Color.FromArgb(14, 42, 42);
        private static readonly Color FillDarkAmber = Color.FromArgb(36, 28, 16);
        private static readonly Color FillDarkOrange = Color.FromArgb(15, 42, 26);
        private static readonly Color FillDarkCrimson = Color.FromArgb(42, 18, 24);
        private static readonly Color FillDarkPurple = Color.FromArgb(34, 20, 48);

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

        // #06: Fontes pre-criadas reutilizadas na aba Mods (zero vazamento GDI)
        private Font _fontDetRegular;
        private Font _fontDetBold;
        private Font _fontGridGroup;

        private Panel pnlWinBar, accentWinBar;
        private Label lblWinTitulo, lblVerPill, lblSideTit, lblModoTit;
        private ModernButton btnWinMin, btnWinClose;
        private RoundedPanel cardVer, cardStatus, cardLog;
        private RepoSemibotControl avatarSemibot;

        // Card de versoes Git movido para Inicio (visivel para TODOS: Comum, Beta e ADM)
        private RoundedPanel cardVersoesInicio;
        private Label lblGitTit, lblGitCompat, lblGitLocal, lblGitEstavel, lblGitBeta;
        private ModernButton btnRefreshGit, btnRepararInicio;

        private Panel pnlTopBar, pnlSide, pnlPages, pgInicio, pgMods, pgModos, pgConsole, pnlStatusBar;
        private SidebarNavItem navInicio, navMods, navModos, navConsole;

        // Pagina "Todos os Mods"
        private RoundedPanel cardModsToolbar, cardModsStats, cardGridMods, cardModDetalhe, pnlModIconeWrap, pnlModInfoBox;
        private TextBox txtModsBusca;
        private ComboBox cmbModsFiltro;
        private ModernButton btnModsAtualizar;
        private Label lblModsContagem, lblModsSyncStatus;
        private DataGridView gridMods;
        private PictureBox picModIcone;
        private Label lblModDetNome, lblModDetSub;
        private RoundedBadge badgeModOrigem, badgeModStatus, badgeModPublico;
        private RichTextBox rtbModDetInfo;
        private ModernButton btnModThunderstore, btnModToggleAtivo, btnModTogglePublico;
        private List<ModItemInfo> _todosMods = new List<ModItemInfo>();
        private readonly List<ModItemInfo> _modsPorLinhaGrid = new List<ModItemInfo>();
        private bool _preenchendoMods;
        private bool _catalogoAutoJaRodouNaSessao;
        private bool _atualizandoCatalogoUi;
        private int _iconeReqId;
        private bool _ultimoModoPublicoSnapshot;

        private ModernButton btnAcesso, btnPasta, btnInst, btnPrint;
        private ModernButton btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private ModernButton btnGfBat, btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet;
        private ModernButton btnEnviarLogJogo, btnEnviarLogApp, btnEnviarEstado, btnToggleLogs;
        private Label lblCaminho, lblStatusMod, lblStatusVer, lblStatusBak, lblStatusAdm, lblAviso;
        private RoundedBadge lblBadgeCanal;
        private Label lblSideAcesso, lblSideCanal, lblSideGrafico;
        private Label lblGrafCur, lblGrafDica, lblModoCur, lblModoDica, lblUploadStatus, lblEstadoLogs, lblAjudaHover;
        private ProgressBar prog;
        private RichTextBox txtLog, txtMiniLog;
#if !STORE_BUILD
        private RoundedPanel cardViewer;
        private Panel pgAdmin, pgAnalisador, pnlSubAdmFerramentas, pnlSubAdmEstado;
        private SidebarNavItem navAdmin, navAnalisador;
        private ModernButton btnSubAdmFerramentas, btnSubAdmEstado;
        private ModernButton btnSync, btnSyncConfigs, btnWl, btnPubTxt, btnPromover, btnAuditar, btnMigrar;
        private CheckBox chkLau, chkMod;
        private int _subAbaAdmin;
#endif

        // Faixa e overlay de operacao em andamento
        private Panel pnlBannerOcupado, pnlOverlayOcupado, pnlAvisoInstalador, pnlAvisoMods;
        private RoundedPanel cardBusy, badgeAviso;
        private Label lblBannerOcupado, lblAvisoInstalador, lblOverlayIcone, lblOverlayTitulo, lblOverlayDetalhe, lblOverlayAviso, lblOverlayUltimoLog;
        private ModernButton btnOverlayConfirmar, btnOverlaySecundario, btnOverlayCancelar;
        private TextBox txtOverlaySenha;
        private TaskCompletionSource<bool> _tcsConfirmacao;
        private TaskCompletionSource<string> _tcsSenha;
        private bool _modalInternoAtivo;
        private AnimatedSpinnerControl spinnerOverlay;
        private ModernProgressBar progOverlay;

#if !STORE_BUILD
        private ComboBox cmbEstVersao, cmbEstGrafico, cmbEstInstalacao, cmbEstLobby;
        private CheckBox chkEstLogsDiag;
        private ModernButton btnEstSalvar, btnEstRecarregar, btnEstAbrirTxt;

        private TextBox txtLogUrl, txtLogBusca;
        private ComboBox cmbLogNivel, cmbLogMod;
        private ModernButton btnLogCarregarUrl, btnLogCarregarLocal, btnLogCopiarFiltrado;
        private Label lblLogResumo;
        private RichTextBox rtbAnalisador;
        private List<LinhaAnalisada> _linhasAnalisadas = new List<LinhaAnalisada>();
        private List<LinhaAnalisada> _linhasFiltradas = new List<LinhaAnalisada>();
        private string _origemAnalise = "";
#endif

        private readonly Dictionary<Control, Func<EstadoSnapshot, string>> _dicasHover = new Dictionary<Control, Func<EstadoSnapshot, string>>();
        private readonly Queue<EntradaLog> _ultimasLinhas = new Queue<EntradaLog>();
        private int _paginaAtual;
        private bool _paginaInicializada;
        private bool _sync;
        private bool _janelaAtiva = true;
#if !STORE_BUILD
        private bool _preenchendoFiltros;
#endif

        public UiModernoSidebarForm(ModManagerController controller) : base(controller)
        {
            _fontDetRegular = new Font("Segoe UI", 8.25F, FontStyle.Regular);
            _fontDetBold = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            _fontGridGroup = new Font("Consolas", 8F, FontStyle.Bold);

            Montar();
            Controller.SolicitarAvisoInterno = (titulo, msg, sucesso) => MostrarAvisoSimplesInterno(titulo, msg, sucesso);
            Controller.SolicitarConfirmacaoInternaAsync = (titulo, msg, txtSim, txtNao, alerta) => MostrarConfirmacaoInternaAsync(titulo, msg, txtSim, txtNao, alerta);
            Controller.SolicitarSenhaInternaAsync = (titulo, msg) => MostrarSenhaInternaAsync(titulo, msg);

            Activated += (s, e) => { _janelaAtiva = true; AtualizarPausaSemibot(Controller.ObterSnapshotRapido()); };
            Deactivate += (s, e) => { _janelaAtiva = false; AtualizarPausaSemibot(Controller.ObterSnapshotRapido()); };
            Resize += (s, e) => AtualizarPausaSemibot(Controller.ObterSnapshotRapido());

            SelecionarPagina(0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _fontDetRegular?.Dispose(); } catch { }
                try { _fontDetBold?.Dispose(); } catch { }
                try { _fontGridGroup?.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }

        private void AtualizarPausaSemibot(EstadoSnapshot s)
        {
            if (avatarSemibot == null) return;
            bool pausar = !_janelaAtiva ||
                          WindowState == FormWindowState.Minimized ||
                          (s != null && s.JogoAberto && !s.Ocupado);
            avatarSemibot.ExternalPaused = pausar;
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
            ClientSize = new Size(940, 744);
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
            accentWinBar = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = AccentOrange };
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
                Size = new Size(800, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            btnWinMin = CriarBotao("—", new Point(854, 4), new Size(38, 24), Color.FromArgb(18, 22, 30), Color.FromArgb(52, 60, 76));
            btnWinMin.CornerRadius = 5;
            btnWinMin.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnWinMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

            btnWinClose = CriarBotao("✕", new Point(896, 4), new Size(38, 24), FillDarkCrimson, Color.FromArgb(148, 34, 58));
            btnWinClose.CornerRadius = 5;
            btnWinClose.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnWinClose.Click += (s, e) => Close();

            pnlWinBar.Controls.AddRange(new Control[] { accentWinBar, sepWinBar, picIcone, lblWinTitulo, btnWinMin, btnWinClose });
            HabilitarArrasteJanela(pnlWinBar);
            HabilitarArrasteJanela(lblWinTitulo);
            HabilitarArrasteJanela(picIcone);

            // --- BARRA SUPERIOR COM SEMIBOT + CONTROLES ---
            pnlTopBar = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 88, BackColor = BgTopBar };
            var borderTopBar = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderCard };

            avatarSemibot = new RepoSemibotControl
            {
                Location = new Point(67, 7),
                Size = new Size(80, 74)
            };

            var lblBrand = new Label
            {
                Text = "R.E.P.O. // MOD MANAGER",
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 14.5F, FontStyle.Bold),
                Location = new Point(363, 9),
                Size = new Size(264, 30),
                TextAlign = ContentAlignment.MiddleRight
            };

            cardVer = new RoundedPanel
            {
                Location = new Point(637, 9),
                Size = new Size(152, 30),
                FillColor = FillDarkOrange,
                BorderColor = AccentOrange,
                BorderThickness = 1,
                CornerRadius = 6,
                ShowCornerBrackets = true,
                BracketColor = AccentAmberBright
            };
            lblVerPill = new Label
            {
                Text = "VERSÃO v" + AppConfig.VersaoApp,
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ForeColor = AccentAmberBright,
                Font = new Font("Consolas", 10.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            cardVer.Controls.Add(lblVerPill);

            btnPrint = CriarBotao("Tirar Print (Ctrl+V)", new Point(232, 46), new Size(222, 34), BgCardSubtle, BorderCard);
            btnPrint.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnPrint.Click += (s, e) => ExecutarCapturaPrint(btnPrint);

            btnAcesso = CriarBotao("Acesso ADM / Beta", new Point(465, 46), new Size(222, 34), BgCardSubtle, BorderCard);
            btnAcesso.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);

            btnInst = CriarBotao("Atualizar Launcher", new Point(698, 46), new Size(222, 34), BgCardSubtle, AccentOrange);
            btnInst.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);

            pnlTopBar.Controls.AddRange(new Control[]
            {
                borderTopBar, avatarSemibot, lblBrand, cardVer, btnPrint, btnAcesso, btnInst
            });
            HabilitarArrasteJanela(pnlTopBar);
            HabilitarArrasteJanela(lblBrand);

            // --- SIDEBAR ESQUERDA ---
            pnlSide = new DoubleBufferedPanel { Dock = DockStyle.Left, Width = 214, BackColor = BgSidebar };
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
            navMods = CriarNav("Todos os Mods", 80, AccentOrange, () => SelecionarPagina(1));
            navModos = CriarNav("Versão e Gráficos", 122, AccentOrange, () => SelecionarPagina(2));
            navConsole = CriarNav("Registros e Logs", 164, AccentOrange, () => SelecionarPagina(3));
#if !STORE_BUILD
            navAdmin = CriarNav("Administração", 206, AccentAmberBright, () => SelecionarPagina(4));
            navAnalisador = CriarNav("Analisador de Logs", 248, AccentAmberBright, () => SelecionarPagina(5));
#endif

            var pnlSideFoot = new Panel { Dock = DockStyle.Bottom, Height = 196, BackColor = BgSidebar };
            var sepSideFoot = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            var cardSideInfo = new RoundedPanel
            {
                Location = new Point(14, 14),
                Size = new Size(185, 102),
                FillColor = BgCardSubtle,
                BorderColor = BorderCard,
                CornerRadius = 10
            };
            lblSideTit = new Label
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
                Size = new Size(161, 20),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                AutoEllipsis = true
            };
            lblSideCanal = new Label
            {
                Text = "Versão: Estável",
                Location = new Point(12, 50),
                Size = new Size(161, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true
            };
            lblSideGrafico = new Label
            {
                Text = "Gráfico: Original",
                Location = new Point(12, 72),
                Size = new Size(161, 20),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true
            };
            cardSideInfo.Controls.AddRange(new Control[] { lblSideTit, lblSideAcesso, lblSideCanal, lblSideGrafico });

            btnPasta = CriarBotao("Pasta do Jogo", new Point(14, 126), new Size(185, 38), BgCard, BorderCard);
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
                Size = new Size(185, 16),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 7.25F),
                TextAlign = ContentAlignment.MiddleCenter
            };

            pnlSideFoot.Controls.AddRange(new Control[] { sepSideFoot, cardSideInfo, btnPasta, lblSideBuild });

#if STORE_BUILD
            pnlSide.Controls.AddRange(new Control[]
            {
                sideBorder, pnlSideFoot, lblSecMenu,
                navInicio, navMods, navModos, navConsole
            });
#else
            pnlSide.Controls.AddRange(new Control[]
            {
                sideBorder, pnlSideFoot, lblSecMenu,
                navInicio, navMods, navModos, navConsole, navAdmin, navAnalisador
            });
#endif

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
                BackColor = AccentAlertDeep,
                Visible = false,
                Cursor = Cursors.Hand
            };
            var sepAvisoMods = new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = AccentAlertBright };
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

            // --- RODAPÉ FIXO ---
            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 148, BackColor = Color.FromArgb(13, 15, 21) };
            var sepFoot = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            lblAjudaHover = new Label
            {
                Location = new Point(18, 6),
                Size = new Size(688, 17),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                AutoEllipsis = true,
                Text = "Passe o mouse sobre qualquer botão para ver o que ele faz."
            };

            btnPlay = CriarBotao("▶   ABRIR R.E.P.O. PELA STEAM", new Point(18, 26), new Size(488, 38), FillDarkEmerald, AccentEmerald);
            btnPlay.BorderThickness = 1;
            btnPlay.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync(this);

            btnKill = CriarBotao("Fechar R.E.P.O.", new Point(518, 26), new Size(188, 38), FillDarkCrimson, AccentCrimson);
            btnKill.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnKill.Click += (s, e) => Controller.FecharJogo(this);

            lblCaminho = new Label { Location = new Point(18, 69), Size = new Size(430, 15), ForeColor = TextMuted, Font = new Font("Segoe UI", 7.75F), AutoEllipsis = true };
            lblUploadStatus = new Label { Location = new Point(454, 69), Size = new Size(252, 15), ForeColor = AccentAmberBright, Font = new Font("Segoe UI", 7.75F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
            prog = new ProgressBar { Location = new Point(18, 87), Size = new Size(688, 8) };
            txtMiniLog = new RichTextBox
            {
                Location = new Point(18, 100),
                Size = new Size(688, 42),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.None,
                BackColor = Color.FromArgb(10, 12, 17),
                ForeColor = TextSecondary,
                Font = new Font("Consolas", 8F),
                Cursor = Cursors.Hand
            };
            txtMiniLog.Click += (s, e) => SelecionarPagina(3);
            pnlFoot.Controls.AddRange(new Control[] { sepFoot, lblAjudaHover, btnPlay, btnKill, lblCaminho, lblUploadStatus, prog, txtMiniLog });

            pnlPages = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = BgWindow };

            // ============================================================
            // PÁGINA 0: INÍCIO (COM CARD DE VERSÕES GIT PARA TODOS + REPARAR 1 CLIQUE)
            // ============================================================
            pgInicio = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            cardStatus = new RoundedPanel { Location = new Point(18, 10), Size = new Size(688, 114), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10, ShowCornerBrackets = true, BracketColor = AccentOrange, ShowScanlines = true };
            pnlStatusBar = new Panel { Location = new Point(1, 12), Size = new Size(4, 90), BackColor = AccentEmerald };
            lblStatusMod = new Label { Location = new Point(18, 10), Size = new Size(522, 22), Font = new Font("Segoe UI", 10.5F, FontStyle.Bold), ForeColor = TextPrimary, AutoEllipsis = true };
            lblBadgeCanal = new RoundedBadge
            {
                Text = "ESTÁVEL",
                Location = new Point(548, 10),
                Size = new Size(124, 22),
                FillColor = Color.FromArgb(24, 46, 78),
                BorderColor = AccentBlue,
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 7.75F, FontStyle.Bold),
                CornerRadius = 10
            };
            lblStatusVer = new Label { Location = new Point(18, 36), Size = new Size(652, 20), ForeColor = TextSecondary, AutoEllipsis = true };
            lblStatusBak = new Label { Location = new Point(18, 58), Size = new Size(652, 18), ForeColor = TextMuted, Font = new Font("Segoe UI", 8.25F), AutoEllipsis = true };
            lblStatusAdm = new Label { Location = new Point(18, 80), Size = new Size(652, 20), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), AutoEllipsis = true };
            cardStatus.Controls.AddRange(new Control[] { pnlStatusBar, lblStatusMod, lblBadgeCanal, lblStatusVer, lblStatusBak, lblStatusAdm });

            // Card de Versões Git visível para TODOS (Comum, Beta e ADM) — ideal para Tirar Print
            cardVersoesInicio = new RoundedPanel { Location = new Point(18, 132), Size = new Size(688, 108), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10 };
            lblGitTit = new Label { Text = "// VERSÕES DO MODPACK (PRINT / SUPORTE)", Location = new Point(16, 8), AutoSize = true, ForeColor = AccentAmberBright, Font = new Font("Consolas", 8F, FontStyle.Bold) };
            lblGitCompat = new Label
            {
                Location = new Point(290, 7),
                Size = new Size(298, 18),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 7.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                Text = "Consultando..."
            };
            btnRefreshGit = CriarBotao("↻ Atualizar", new Point(596, 5), new Size(80, 22), BgCardSubtle, BorderCard);
            btnRefreshGit.Font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            btnRefreshGit.Click += async (s, e) =>
            {
                btnRefreshGit.Enabled = false;
                lblGitCompat.Text = "Consultando GitHub...";
                try { await Controller.AtualizarStatusCanaisAsync(); }
                finally { if (!IsDisposed && btnRefreshGit != null) btnRefreshGit.Enabled = !Controller.EstaOcupado; }
            };

            var lblTagLocal = new Label { Text = "VOCÊ:   ", Location = new Point(16, 33), Size = new Size(68, 18), ForeColor = AccentEmerald, Font = new Font("Consolas", 8.25F, FontStyle.Bold) };
            lblGitLocal = new Label { Text = "Detectando...", Location = new Point(88, 33), Size = new Size(584, 18), ForeColor = TextPrimary, Font = new Font("Consolas", 8.25F), AutoEllipsis = true };

            var lblTagEst = new Label { Text = "ESTÁVEL:", Location = new Point(16, 57), Size = new Size(68, 18), ForeColor = AccentBlue, Font = new Font("Consolas", 8.25F, FontStyle.Bold) };
            lblGitEstavel = new Label { Text = "Consultando...", Location = new Point(88, 57), Size = new Size(584, 18), ForeColor = TextPrimary, Font = new Font("Consolas", 8.25F), AutoEllipsis = true };

            var lblTagBet = new Label { Text = "BETA:   ", Location = new Point(16, 81), Size = new Size(68, 18), ForeColor = AccentYellow, Font = new Font("Consolas", 8.25F, FontStyle.Bold) };
            lblGitBeta = new Label { Text = "Consultando...", Location = new Point(88, 81), Size = new Size(584, 18), ForeColor = TextPrimary, Font = new Font("Consolas", 8.25F), AutoEllipsis = true };

            cardVersoesInicio.Controls.AddRange(new Control[]
            {
                lblGitTit, lblGitCompat, btnRefreshGit,
                lblTagLocal, lblGitLocal, lblTagEst, lblGitEstavel, lblTagBet, lblGitBeta
            });

            var lblSecAcoes = new Label { Text = "// GERENCIAR MODPACK", ForeColor = TextMuted, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(20, 249), AutoSize = true };

            btnRepararInicio = CriarBotao("🛠  Reparar / Diagnóstico", new Point(518, 245), new Size(188, 24), BgCardSubtle, BorderCard);
            btnRepararInicio.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnRepararInicio.Click += async (s, e) => await Controller.ExecutarReparoRapidoAsync(this);

            btnHab = CriarBotao("Habilitar ModPack\nAtiva e atualiza os mods", new Point(18, 274), new Size(338, 74), FillDarkEmerald, AccentEmerald);
            btnAtu = CriarBotao("Baixar / Atualizar\nVerifica mudanças no GitHub", new Point(368, 274), new Size(338, 74), FillDarkBlue, AccentBlue);
            btnDesNoob = CriarBotao("Desabilitar só ModPack\nMantém seus mods pessoais", new Point(18, 356), new Size(338, 72), FillDarkAmber, AccentAmber);
            btnDesAll = CriarBotao("Jogo Original (Vanilla)\nDesabilita todos os mods", new Point(368, 356), new Size(338, 72), FillDarkCrimson, AccentCrimson);

            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);

            pgInicio.Controls.AddRange(new Control[]
            {
                cardStatus, cardVersoesInicio, lblSecAcoes, btnRepararInicio,
                btnHab, btnAtu, btnDesNoob, btnDesAll
            });

            // ============================================================
            // PÁGINA 1: TODOS OS MODS (ARQUIVOS CARREGÁVEIS: .dll / .repobundle / .hhh)
            // ============================================================
            pgMods = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            cardModsToolbar = new RoundedPanel
            {
                Location = new Point(18, 12),
                Size = new Size(688, 48),
                FillColor = BgCard,
                BorderColor = BorderCard,
                CornerRadius = 10
            };

            var lblModsBuscaTag = new Label
            {
                Text = "Buscar:",
                Location = new Point(12, 16),
                AutoSize = true,
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                BackColor = Color.Transparent
            };

            txtModsBusca = new TextBox
            {
                Location = new Point(62, 13),
                Size = new Size(276, 23),
                BackColor = Color.FromArgb(12, 15, 21),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.75F)
            };
            txtModsBusca.TextChanged += (s, e) => { if (!_preenchendoMods) AplicarFiltroModsUi(); };

            cmbModsFiltro = CriarComboDarkUniversal(new Point(346, 13), 196, new[]
            {
                "Todos os arquivos",
                "ModPack Oficial",
                "Mods Extras",
                "Somente Ativos",
                "Somente Desativados",
                "Essenciais (Noob)",
                "Somente .dll",
                "Bundles (.repobundle/.hhh)"
            });
            cmbModsFiltro.SelectedIndexChanged += (s, e) => { if (!_preenchendoMods) AplicarFiltroModsUi(); };

            btnModsAtualizar = CriarBotao("↻  Atualizar", new Point(550, 9), new Size(126, 30), FillDarkEmerald, AccentEmerald);
            btnModsAtualizar.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnModsAtualizar.Click += async (s, e) => await ExecutarAtualizacaoCompletaModsAsync(forcar: true);

            cardModsToolbar.Controls.AddRange(new Control[] { lblModsBuscaTag, txtModsBusca, cmbModsFiltro, btnModsAtualizar });

            cardModsStats = new RoundedPanel
            {
                Location = new Point(18, 66),
                Size = new Size(688, 28),
                FillColor = BgCardSubtle,
                BorderColor = BorderCard,
                CornerRadius = 8
            };

            lblModsContagem = new Label
            {
                Location = new Point(12, 6),
                Size = new Size(448, 16),
                ForeColor = TextSecondary,
                Font = new Font("Consolas", 8F, FontStyle.Bold),
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                Text = "Carregando lista de mods..."
            };

            lblModsSyncStatus = new Label
            {
                Location = new Point(464, 6),
                Size = new Size(212, 16),
                ForeColor = AccentAmberBright,
                Font = new Font("Segoe UI", 7.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                Text = ""
            };
            cardModsStats.Controls.AddRange(new Control[] { lblModsContagem, lblModsSyncStatus });

            cardGridMods = new RoundedPanel
            {
                Location = new Point(18, 102),
                Size = new Size(362, 360),
                FillColor = BgCard,
                BorderColor = BorderCard,
                CornerRadius = 10,
                Padding = new Padding(5)
            };

            gridMods = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                BackgroundColor = BgCard,
                GridColor = Color.FromArgb(26, 32, 42),
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 30,
                EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            gridMods.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(14, 18, 26);
            gridMods.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(180, 192, 210);
            gridMods.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            gridMods.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            gridMods.DefaultCellStyle.BackColor = BgCard;
            gridMods.DefaultCellStyle.ForeColor = TextPrimary;
            gridMods.DefaultCellStyle.SelectionBackColor = Color.FromArgb(20, 48, 34);
            gridMods.DefaultCellStyle.SelectionForeColor = Color.White;
            gridMods.DefaultCellStyle.Font = new Font("Segoe UI", 8.5F);
            gridMods.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(16, 20, 28);
            gridMods.RowTemplate.Height = 32;

            var colAtivo = new DataGridViewCheckBoxColumn { Name = "colAtivo", HeaderText = "Ativo", FillWeight = 14 };
            colAtivo.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            var colPub = new DataGridViewTextBoxColumn { Name = "colPublico", HeaderText = "Púb.", FillWeight = 18, ReadOnly = true, Visible = false };
            colPub.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colPub.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            var colNome = new DataGridViewTextBoxColumn { Name = "colNome", HeaderText = "Arquivo / Mod", FillWeight = 50, ReadOnly = true };
            var colVer = new DataGridViewTextBoxColumn { Name = "colVersao", HeaderText = "Versão", FillWeight = 18, ReadOnly = true };
            colVer.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            colVer.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;

            gridMods.Columns.AddRange(new DataGridViewColumn[] { colAtivo, colPub, colNome, colVer });

            gridMods.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridMods.IsCurrentCellDirty && gridMods.CurrentCell != null && gridMods.CurrentCell.ColumnIndex == 0)
                    gridMods.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridMods.CellValueChanged += async (s, e) =>
            {
                if (_preenchendoMods || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                await AoClicarCheckboxGridModsAsync(e.RowIndex);
            };
            gridMods.CellClick += (s, e) =>
            {
                if (_preenchendoMods || e.RowIndex < 0 || e.ColumnIndex != 1) return;
                AoCiclarModoPublicoLinha(e.RowIndex);
            };
            gridMods.SelectionChanged += (s, e) =>
            {
                if (!_preenchendoMods && gridMods.CurrentRow != null)
                    ExibirDetalhesModSelecionado(gridMods.CurrentRow.Index);
            };
            cardGridMods.Controls.Add(gridMods);

            cardModDetalhe = new RoundedPanel
            {
                Location = new Point(390, 102),
                Size = new Size(316, 360),
                FillColor = BgCard,
                BorderColor = BorderCard,
                CornerRadius = 10,
                ShowCornerBrackets = true,
                BracketColor = AccentOrange
            };

            pnlModIconeWrap = new RoundedPanel
            {
                Location = new Point(14, 14),
                Size = new Size(68, 68),
                FillColor = BgCardSubtle,
                BorderColor = BorderCard,
                CornerRadius = 8,
                Padding = new Padding(2)
            };
            picModIcone = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = BgCardSubtle,
                BorderStyle = BorderStyle.None
            };
            pnlModIconeWrap.Controls.Add(picModIcone);

            lblModDetNome = new Label
            {
                Location = new Point(90, 14),
                Size = new Size(214, 22),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 10.25F, FontStyle.Bold),
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                Text = "Selecione um mod"
            };

            lblModDetSub = new Label
            {
                Location = new Point(90, 37),
                Size = new Size(214, 18),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.25F),
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                Text = ""
            };

            badgeModOrigem = new RoundedBadge
            {
                Location = new Point(90, 59),
                Size = new Size(60, 20),
                Text = "OFICIAL",
                FillColor = FillDarkEmerald,
                BorderColor = AccentEmerald,
                ForeColor = AccentAmberBright,
                Font = new Font("Segoe UI", 7F, FontStyle.Bold),
                CornerRadius = 8,
                Visible = false
            };

            badgeModStatus = new RoundedBadge
            {
                Location = new Point(155, 59),
                Size = new Size(80, 20),
                Text = "ATIVO",
                FillColor = FillDarkBlue,
                BorderColor = AccentBlue,
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 7F, FontStyle.Bold),
                CornerRadius = 8,
                Visible = false
            };

            badgeModPublico = new RoundedBadge
            {
                Location = new Point(240, 59),
                Size = new Size(64, 20),
                Text = "PÚB.",
                FillColor = FillDarkTeal,
                BorderColor = AccentTeal,
                ForeColor = Color.FromArgb(94, 234, 212),
                Font = new Font("Segoe UI", 7F, FontStyle.Bold),
                CornerRadius = 8,
                Visible = false
            };

            var sepModDet = new Panel
            {
                Location = new Point(14, 90),
                Size = new Size(288, 1),
                BackColor = BorderCard
            };

            pnlModInfoBox = new RoundedPanel
            {
                Location = new Point(14, 98),
                Size = new Size(288, 174),
                FillColor = Color.FromArgb(11, 13, 18),
                BorderColor = Color.FromArgb(30, 36, 48),
                CornerRadius = 8,
                Padding = new Padding(8, 6, 8, 6)
            };

            rtbModDetInfo = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(11, 13, 18),
                ForeColor = TextPrimary,
                Font = _fontDetRegular
            };
            pnlModInfoBox.Controls.Add(rtbModDetInfo);

            btnModThunderstore = CriarBotao("Abrir no Thunderstore ↗", new Point(14, 280), new Size(288, 32), FillDarkBlue, AccentBlue);
            btnModThunderstore.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModThunderstore.Click += (s, e) => AbrirThunderstoreModAtual();

            btnModToggleAtivo = CriarBotao("Desativar Mod", new Point(14, 318), new Size(140, 32), FillDarkAmber, AccentAmber);
            btnModToggleAtivo.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModToggleAtivo.Click += async (s, e) => await AlternarAtivoModSelecionadoAsync();

            btnModTogglePublico = CriarBotao("Privado", new Point(162, 318), new Size(140, 32), BgCardSubtle, BorderCard);
            btnModTogglePublico.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModTogglePublico.Visible = false;
            btnModTogglePublico.Click += (s, e) => CiclarPublicoModSelecionado();

            cardModDetalhe.Controls.AddRange(new Control[]
            {
                pnlModIconeWrap, lblModDetNome, lblModDetSub,
                badgeModOrigem, badgeModStatus, badgeModPublico,
                sepModDet, pnlModInfoBox, btnModThunderstore, btnModToggleAtivo, btnModTogglePublico
            });

            pgMods.Controls.AddRange(new Control[]
            {
                cardModsToolbar, cardModsStats, cardGridMods, cardModDetalhe
            });

            // ============================================================
            // PÁGINA 2: VERSÃO E GRÁFICOS
            // ============================================================
            pgModos = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardGraf = new RoundedPanel { Location = new Point(18, 16), Size = new Size(688, 206), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblGrafTit = new Label { Text = "// PERFIL GRÁFICO", ForeColor = TextMuted, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblGrafCur = new Label { Location = new Point(18, 34), Size = new Size(652, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnGfBat = CriarBotao("Batata\nNotebook / sem placa", new Point(16, 64), new Size(156, 98), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentAmber);
            btnGfDes = CriarBotao("Desempenho\nMais FPS, visual leve", new Point(182, 64), new Size(156, 98), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentTeal);
            btnGfOri = CriarBotao("Original\nPadrão do jogo", new Point(348, 64), new Size(156, 98), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentOrange);
            btnGfQua = CriarBotao("Qualidade\nVisual aprimorado", new Point(514, 64), new Size(156, 98), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentYellow);

            btnGfBat.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Batata);
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);

            lblGrafDica = new Label { Location = new Point(18, 170), Size = new Size(652, 24), ForeColor = TextMuted, Font = new Font("Segoe UI", 8F) };
            cardGraf.Controls.AddRange(new Control[] { lblGrafTit, lblGrafCur, btnGfBat, btnGfDes, btnGfOri, btnGfQua, lblGrafDica });

            var cardModo = new RoundedPanel { Location = new Point(18, 236), Size = new Size(688, 206), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            lblModoTit = new Label { Text = "// VERSÃO DO MODPACK (BETA / ADM)", ForeColor = AccentAmberBright, Font = new Font("Consolas", 8F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblModoCur = new Label { Location = new Point(18, 34), Size = new Size(652, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnMdEst = CriarBotao("Versão Estável\nOficial • reaproveita backup em dia", new Point(16, 66), new Size(322, 92), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentBlue);
            btnMdBet = CriarBotao("Versão Beta\nTestes • atualiza só o que mudou", new Point(350, 66), new Size(322, 92), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentYellow);
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);

            lblModoDica = new Label { Location = new Point(18, 168), Size = new Size(652, 24), ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cardModo.Controls.AddRange(new Control[] { lblModoTit, lblModoCur, btnMdEst, btnMdBet, lblModoDica });

            pgModos.Controls.AddRange(new Control[] { cardGraf, cardModo });

            // ============================================================
            // PÁGINA 3: REGISTROS E LOGS
            // ============================================================
            pgConsole = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            btnEnviarLogJogo = CriarBotao("Enviar Log do Jogo\nNoobLog (funciona c/ jogo aberto)", new Point(18, 16), new Size(222, 56), FillDarkTeal, AccentTeal);
            btnEnviarLogApp = CriarBotao("Enviar Log do App\nHistórico do instalador", new Point(251, 16), new Size(222, 56), BgCardSubtle, BorderCard);
            btnEnviarEstado = CriarBotao("Enviar estado.txt\nDiagnóstico da pasta", new Point(484, 16), new Size(222, 56), BgCardSubtle, BorderCard);

            btnEnviarLogJogo.Click += async (s, e) => await Controller.EnviarLogJogoAsync(this);
            btnEnviarLogApp.Click += async (s, e) => await Controller.EnviarLogInstaladorAsync(this);
            btnEnviarEstado.Click += async (s, e) => await Controller.EnviarEstadoAsync(this);

            btnToggleLogs = CriarBotao("Ativar Logs de Diagnóstico", new Point(18, 82), new Size(270, 34), FillDarkBlue, AccentBlue);
            btnToggleLogs.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnToggleLogs.Click += (s, e) =>
            {
                Controller.AlternarLogsExtras();
                AtualizarBotaoToggleLogs();
            };

            lblEstadoLogs = new Label
            {
                Text = "Logs de diagnóstico: verificando...",
                Location = new Point(298, 90),
                Size = new Size(408, 18),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.25F),
                AutoEllipsis = true
            };

            cardLog = new RoundedPanel { Location = new Point(18, 126), Size = new Size(688, 336), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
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

#if !STORE_BUILD
            // ============================================================
            // PÁGINA 4: ADMINISTRAÇÃO
            // ============================================================
            pgAdmin = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var barSubAdm = new RoundedPanel
            {
                Location = new Point(18, 12),
                Size = new Size(688, 42),
                FillColor = BgCardSubtle,
                BorderColor = BorderCard,
                CornerRadius = 10
            };
            btnSubAdmFerramentas = CriarBotao("Ferramentas do Host (ADM)", new Point(6, 5), new Size(335, 32), FillDarkOrange, AccentOrange);
            btnSubAdmFerramentas.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnSubAdmFerramentas.Click += (s, e) => SelecionarSubAbaAdmin(0);

            btnSubAdmEstado = CriarBotao("Editor manual de estado.txt", new Point(347, 5), new Size(335, 32), BgCardSubtle, Color.Transparent);
            btnSubAdmEstado.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnSubAdmEstado.Click += (s, e) => SelecionarSubAbaAdmin(1);
            barSubAdm.Controls.AddRange(new Control[] { btnSubAdmFerramentas, btnSubAdmEstado });

            pnlSubAdmFerramentas = new DoubleBufferedPanel { Location = new Point(0, 60), Size = new Size(724, 410), BackColor = BgWindow };

            var cardAdmOpcoes = new RoundedPanel { Location = new Point(18, 4), Size = new Size(688, 46), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10 };
            chkLau = new CheckBox { Text = "Ignorar trava do launcher", Location = new Point(16, 13), AutoSize = true, ForeColor = TextPrimary };
            chkMod = new CheckBox { Text = "Ignorar aviso/update dos mods", Location = new Point(268, 13), AutoSize = true, ForeColor = TextPrimary };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            cardAdmOpcoes.Controls.AddRange(new Control[] { chkLau, chkMod });

            var cardAdmAcoes = new RoundedPanel { Location = new Point(18, 60), Size = new Size(688, 286), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblAdmT = new Label { Text = "// FERRAMENTAS DE GERENCIAMENTO", Location = new Point(16, 12), AutoSize = true, ForeColor = TextMuted, Font = new Font("Consolas", 8F, FontStyle.Bold) };

            btnSync = CriarBotao("Carimbar Sync\nReassina net_sync.dat com o commit atual", new Point(16, 36), new Size(322, 52), FillDarkOrange, AccentOrange);
            btnSyncConfigs = CriarBotao("Travas de Config\nNeutro / Imutável / Admin (Local Beta)", new Point(350, 36), new Size(322, 52), FillDarkBlue, AccentBlue);
            btnWl = CriarBotao("ModsPermitidos.cfg\nWhitelist secreta de mods extras do Host", new Point(16, 96), new Size(322, 52), BgCardSubtle, BorderCard);
            btnPubTxt = CriarBotao("Abrir Publico.txt\nEditar no Bloco de Notas (ou use Todos os Mods)", new Point(350, 96), new Size(322, 52), FillDarkTeal, AccentTeal);
            btnMigrar = CriarBotao("Migrar Canal\nDiff Estável ⇄ Beta em 3 etapas", new Point(16, 156), new Size(322, 52), FillDarkAmber, AccentAmber);
            btnAuditar = CriarBotao("Auditar Pack\nFiscal de integridade de configs e gráficos", new Point(350, 156), new Size(322, 52), BgCardSubtle, BorderCard);
            btnPromover = CriarBotao("Promover Beta → Estável\nAplica diff no Git local, roda Fiscal Pré-Push e faz Commit & Push", new Point(16, 218), new Size(656, 52), FillDarkEmerald, AccentEmerald);

            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnSyncConfigs.Click += (s, e) => Controller.AbrirEditorTravasConfigAdmin(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost(this);
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico(this);
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            btnMigrar.Click += async (s, e) => await Controller.AbrirMigracaoCanalAdminAsync(this);
            btnAuditar.Click += async (s, e) => await Controller.AuditarPackAdminAsync(this);
            cardAdmAcoes.Controls.AddRange(new Control[] { lblAdmT, btnSync, btnSyncConfigs, btnWl, btnPubTxt, btnMigrar, btnAuditar, btnPromover });

            pnlSubAdmFerramentas.Controls.AddRange(new Control[] { cardAdmOpcoes, cardAdmAcoes });

            pnlSubAdmEstado = new DoubleBufferedPanel { Location = new Point(0, 60), Size = new Size(724, 410), BackColor = BgWindow, Visible = false };

            var cardEst = new RoundedPanel { Location = new Point(18, 4), Size = new Size(688, 390), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblEstT = new Label { Text = "// EDITOR MANUAL — BepInEx\\NoobSupremo\\estado.txt", Location = new Point(18, 16), AutoSize = true, ForeColor = Color.FromArgb(147, 197, 253), Font = new Font("Consolas", 8.5F, FontStyle.Bold) };

            btnEstRecarregar = CriarBotao("Recarregar", new Point(476, 10), new Size(96, 28), BgCardSubtle, BorderCard);
            btnEstRecarregar.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnEstRecarregar.Click += (s, e) => CarregarCamposEstadoTxt(Controller.ObterSnapshot());

            btnEstAbrirTxt = CriarBotao("Abrir .txt", new Point(580, 10), new Size(90, 28), BgCardSubtle, BorderCard);
            btnEstAbrirTxt.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnEstAbrirTxt.Click += (s, e) => Controller.AbrirEstadoTxtAdmin(this);

            var lVer = new Label { Text = "Versão do ModPack", Location = new Point(18, 60), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            cmbEstVersao = CriarComboDarkUniversal(new Point(18, 82), 318, new[] { "Estavel", "Beta" });

            var lGra = new Label { Text = "Perfil Gráfico Ativo", Location = new Point(352, 60), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            cmbEstGrafico = CriarComboDarkUniversal(new Point(352, 82), 318, new[] { "Original", "Batata", "Desempenho", "Qualidade" });

            var lInst = new Label { Text = "Estado da Instalação", Location = new Point(18, 130), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            cmbEstInstalacao = CriarComboDarkUniversal(new Point(18, 152), 318, new[] { "Modpack", "SomenteMenu", "Pessoais", "Vanilla" });

            var lLob = new Label { Text = "Modo do Lobby (ADM)", Location = new Point(352, 130), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };
            cmbEstLobby = CriarComboDarkUniversal(new Point(352, 152), 318, new[] { "Completo", "Publico" });

            chkEstLogsDiag = new CheckBox { Text = "LogsDiagnostico = True (Ativar logs completos em todos os mods)", Location = new Point(18, 204), AutoSize = true, ForeColor = TextPrimary, Font = new Font("Segoe UI", 8.75F) };

            btnEstSalvar = CriarBotao("✓   Salvar alterações em estado.txt", new Point(18, 244), new Size(652, 46), FillDarkBlue, AccentBlue);
            btnEstSalvar.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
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

            var lblEstNota = new Label
            {
                Text = "Altera apenas os campos selecionados acima preservando PackVersao, PackHash e reset_1 automaticamente.",
                Location = new Point(18, 308),
                Size = new Size(652, 46),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.25F)
            };
            cardEst.Controls.AddRange(new Control[]
            {
                lblEstT, btnEstRecarregar, btnEstAbrirTxt,
                lVer, cmbEstVersao, lGra, cmbEstGrafico, lInst, cmbEstInstalacao, lLob, cmbEstLobby,
                chkEstLogsDiag, btnEstSalvar, lblEstNota
            });
            pnlSubAdmEstado.Controls.Add(cardEst);

            pgAdmin.Controls.AddRange(new Control[] { barSubAdm, pnlSubAdmFerramentas, pnlSubAdmEstado });

            // ============================================================
            // PÁGINA 5: ANALISADOR DE LOGS (EXCLUSIVO ADM)
            // ============================================================
            pgAnalisador = new DoubleBufferedPanel { Dock = DockStyle.Fill };

            var cardUrl = new RoundedPanel { Location = new Point(18, 12), Size = new Size(688, 88), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 10 };
            txtLogUrl = new TextBox
            {
                Location = new Point(12, 12),
                Size = new Size(436, 24),
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.75F),
                Text = ""
            };
            btnLogCarregarUrl = CriarBotao("Carregar Link", new Point(456, 10), new Size(112, 28), FillDarkBlue, AccentBlue);
            btnLogCarregarUrl.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarUrl.Click += async (s, e) => await CarregarLogPorUrlAsync();

            btnLogCarregarLocal = CriarBotao("Log Local", new Point(574, 10), new Size(102, 28), FillDarkTeal, AccentTeal);
            btnLogCarregarLocal.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarLocal.Click += async (s, e) => await CarregarLogLocalAnalisadorAsync();

            cmbLogNivel = CriarComboDarkUniversal(new Point(12, 50), 156, new[] { "Todos os níveis", "Somente Erros", "Somente Avisos", "Erros + Avisos", "Mods / Boot", "NoobCheck / Rede" });
            cmbLogNivel.SelectedIndexChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            cmbLogMod = CriarComboDarkUniversal(new Point(176, 50), 192, new[] { "Todos os mods" });
            cmbLogMod.SelectedIndexChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            txtLogBusca = new TextBox
            {
                Location = new Point(376, 51),
                Size = new Size(198, 23),
                BackColor = Color.FromArgb(14, 17, 24),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.5F)
            };
            txtLogBusca.TextChanged += (s, e) => { if (!_preenchendoFiltros) AplicarFiltrosAnalisador(); };

            btnLogCopiarFiltrado = CriarBotao("Copiar Filtro", new Point(582, 48), new Size(94, 28), BgCardSubtle, BorderCard);
            btnLogCopiarFiltrado.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnLogCopiarFiltrado.Click += (s, e) => CopiarLogFiltrado();

            cardUrl.Controls.AddRange(new Control[] { txtLogUrl, btnLogCarregarUrl, btnLogCarregarLocal, cmbLogNivel, cmbLogMod, txtLogBusca, btnLogCopiarFiltrado });

            lblLogResumo = new Label
            {
                Text = "Cole um link do mclo.gs, paste.rs ou dpaste.com acima e clique em 'Carregar Link' (ou clique em 'Log Local').",
                Location = new Point(20, 108),
                Size = new Size(684, 18),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                AutoEllipsis = true
            };

            cardViewer = new RoundedPanel { Location = new Point(18, 130), Size = new Size(688, 332), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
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
#endif

            // ============================================================
            // OVERLAY DE OPERAÇÃO EM ANDAMENTO / CONCLUSÃO (+ BOTÃO CANCELAR REAL)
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
                Size = new Size(510, 344),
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
                Location = new Point(226, 16),
                Size = new Size(58, 58),
                RingAccentColor = AccentAmberBright,
                RingBackgroundColor = Color.FromArgb(44, 20, 26)
            };

            lblOverlayIcone = new Label
            {
                Location = new Point(223, 12),
                Size = new Size(64, 64),
                Font = new Font("Segoe UI", 30F, FontStyle.Bold),
                ForeColor = AccentEmerald,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "✓",
                Visible = false
            };

            lblOverlayTitulo = new Label
            {
                Location = new Point(20, 78),
                Size = new Size(470, 28),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Processando operação..."
            };

            lblOverlayDetalhe = new Label
            {
                Location = new Point(24, 108),
                Size = new Size(462, 70),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 9.25F),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true,
                Text = "Aguarde concluir antes de fazer qualquer outra ação."
            };

            progOverlay = new ModernProgressBar
            {
                Location = new Point(36, 184),
                Size = new Size(438, 28)
            };

            badgeAviso = new RoundedPanel
            {
                Location = new Point(36, 220),
                Size = new Size(438, 34),
                FillColor = FillDarkOrange,
                BorderColor = AccentOrange,
                CornerRadius = 8
            };
            lblOverlayAviso = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(254, 202, 202),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "⚠ NÃO FECHE O INSTALADOR DURANTE A OPERAÇÃO"
            };
            badgeAviso.Controls.Add(lblOverlayAviso);

            lblOverlayUltimoLog = new Label
            {
                Location = new Point(24, 260),
                Size = new Size(462, 28),
                ForeColor = Color.FromArgb(252, 165, 165),
                Font = new Font("Consolas", 8F),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true,
                Text = ""
            };

            btnOverlayCancelar = CriarBotao("✕  Cancelar Operação", new Point(155, 294), new Size(200, 34), FillDarkCrimson, AccentCrimson);
            btnOverlayCancelar.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnOverlayCancelar.Visible = false;
            btnOverlayCancelar.Click += (s, e) =>
            {
                btnOverlayCancelar.Enabled = false;
                btnOverlayCancelar.Text = "Cancelando...";
                btnOverlayCancelar.Invalidate();
                Controller.CancelarOperacaoAtual();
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

            btnOverlayConfirmar = CriarBotao("✓  ENTENDI / CONTINUAR", new Point(36, 256), new Size(438, 46), FillDarkEmerald, AccentEmerald);
            btnOverlayConfirmar.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnOverlayConfirmar.Visible = false;
            btnOverlayConfirmar.Click += (s, e) =>
            {
                if (_tcsSenha != null) { ResolverSenhaInterna(confirmou: true); return; }
                if (_tcsConfirmacao != null) { ResolverConfirmacaoInterna(true); return; }
                Controller.ConfirmarConclusaoOperacao();
            };

            btnOverlaySecundario = CriarBotao("Cancelar", new Point(304, 256), new Size(170, 46), FillDarkCrimson, AccentCrimson);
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
                progOverlay, badgeAviso, lblOverlayUltimoLog, btnOverlayCancelar,
                txtOverlaySenha, btnOverlayConfirmar, btnOverlaySecundario
            });
            pnlOverlayOcupado.Controls.Add(cardBusy);

            pnlOverlayOcupado.SizeChanged += (s, e) => CentralizarCardBusy();
            pnlPages.SizeChanged += (s, e) => AjustarPaineisInferiores();

#if STORE_BUILD
            pnlPages.Controls.AddRange(new Control[] { pgInicio, pgMods, pgModos, pgConsole, pnlOverlayOcupado });
#else
            pnlPages.Controls.AddRange(new Control[] { pgInicio, pgMods, pgModos, pgConsole, pgAdmin, pgAnalisador, pnlOverlayOcupado });
#endif
            pnlRight.Controls.AddRange(new Control[] { pnlPages, pnlAvisoMods, pnlAvisoInstalador, pnlBannerOcupado, pnlFoot });
            Controls.Add(pnlRight);
            Controls.Add(pnlSide);
            Controls.Add(pnlTopBar);
            Controls.Add(pnlWinBar);

            ConfigurarAjudaContextual();
            AplicarEscalaProporcionalTela(940f, 744f);
        }

        private void ConfigurarAjudaContextual()
        {
            RegistrarAjuda(avatarSemibot, s => s.ModoAdmin
                ? "Semibot do R.E.P.O. (Modo ADM ativo) — clique nele para piscar!"
                : "Semibot do R.E.P.O. — clique nele para piscar!");

            RegistrarAjuda(btnPrint, s => "Tira um print limpo da janela do gerenciador (com suas versões no Início) e copia para o Ctrl+V.");
            RegistrarAjuda(btnAcesso, s => s.AcessoAtual == TipoAcesso.Nenhum
                ? "Entra no modo Beta Tester ou Administrador (Host) usando senha."
                : "Encerra apenas o login de Beta/ADM neste instalador (não altera os mods instalados).");
            RegistrarAjuda(btnInst, s => s.InstaladorDesatualizado
                ? "Nova versão disponível! Atualiza o RepoModManager para liberar todas as funções."
                : "Verifica se existe uma nova versão do RepoModManager disponível.");
            RegistrarAjuda(btnPasta, s => "Seleciona manualmente a pasta onde fica o arquivo REPO.exe.");
            RegistrarAjuda(btnRepararInicio, s => "Diagnóstico e reparo em 1 clique: corrige gráficos mistos, net_sync.dat, temporários e gavetas quebradas.");
            RegistrarAjuda(btnRefreshGit, s => "Reconsulta as versões mais recentes do Estável e do Beta no GitHub agora.");

            // #15: Dicas ADM alinhadas com o comportamento silencioso real (protegendo chaves Admin automaticamente)
            RegistrarAjuda(btnHab, s => s.ModoAdmin
                ? (s.ModoPublicoAtivo
                    ? "Sai do Modo Público, devolve mods de _Mods_Privados, desativa [SomentePublico] e sincroniza."
                    : "Ativa o ModPack completo e sincroniza automaticamente (protegendo chaves/arquivos Admin).")
                : "Ativa o ModPack reaproveitando o backup local e baixando apenas arquivos alterados.");

            RegistrarAjuda(btnAtu, s => s.ModoAdmin
                ? "Atualiza mods e configs do GitHub (Neutro/Imutável automático; chaves e arquivos Admin sempre preservados)."
                : "Mostra o que mudou no GitHub e atualiza em paralelo só os arquivos alterados, mantendo suas configs pessoais.");

            RegistrarAjuda(btnDesNoob, s => s.ModoAdmin
                ? (s.ModoPublicoAtivo
                    ? "Reaplica Publico.txt ([Plugins], [Patchers] e [SomentePublico]) sem sair do Modo Público."
                    : "Ativa o Modo Público: oculta privados em _Mods_Privados e ativa itens marcados como [SomentePublico].")
                : "Guarda o ModPack em backup e restaura seus mods pessoais (ou mantém só a base limpa de menu).");

            RegistrarAjuda(btnDesAll, s => "Remove todos os mods da raiz (jogo 100% original/Vanilla), guardando backup local para voltar rápido.");
            RegistrarAjuda(btnPlay, s => "Inicia o R.E.P.O. diretamente pela Steam com a configuração atual.");
            RegistrarAjuda(btnKill, s => "Fecha o processo REPO.exe e utilitários travados com segurança.");

            RegistrarAjuda(btnGfBat, s => "Batata: para notebooks/sem placa de vídeo. Ativa Desempenho + ClearUI + preset leve do NoobPerformeConfig.");
            RegistrarAjuda(btnGfDes, s => "Desempenho: mais FPS com visual limpo (NoobPerforme + REPOOptimizer + REPOPerformance).");
            RegistrarAjuda(btnGfOri, s => "Original: remove mods gráficos de plugins e usa o visual padrão do R.E.P.O.");
            RegistrarAjuda(btnGfQua, s => "Qualidade: ativa BetterView + REPOFidelity (DLSS/qualidade visual aprimorada).");
            RegistrarAjuda(btnMdEst, s => "Versão Estável: troca para o modpack oficial (reaproveita backup local e atualiza só o diff).");
            RegistrarAjuda(btnMdBet, s => "Versão Beta: troca para testes (copia apenas chaves Neutras para não vazar travas entre canais).");

            RegistrarAjuda(btnEnviarLogJogo, s => "Compacta spam e envia o NoobLog.log atual (funciona mesmo com o jogo aberto), copiando o link.");
            RegistrarAjuda(btnEnviarLogApp, s => "Envia o histórico de ações do instalador e copia o link para o Ctrl+V.");
            RegistrarAjuda(btnEnviarEstado, s => "Envia o diagnóstico da pasta + estado.txt para suporte e copia o link.");
            RegistrarAjuda(btnToggleLogs, s => "Alterna todos os mods entre Modo Rápido (menos disco) e Logs de Diagnóstico completos.");

            RegistrarAjuda(btnModsAtualizar, s => "Força varredura completa dos arquivos carregáveis (.dll, .repobundle, .hhh) e atualiza dados no Thunderstore.");
            RegistrarAjuda(btnModThunderstore, s => "Abre a página oficial deste mod no Thunderstore no seu navegador.");
            RegistrarAjuda(btnModToggleAtivo, s => "Ativa ou desativa apenas este arquivo (sem mexer em bundles ou outros arquivos da pasta).");
            RegistrarAjuda(btnModTogglePublico, s => "Alterna entre Privado, Público (ativo em ambos) e Somente Público (só ativa no Modo Público).");

#if !STORE_BUILD
            RegistrarAjuda(btnSync, s => "Reassina o net_sync.dat com o commit atual do GitHub sem baixar nem sobrescrever arquivos.");
            RegistrarAjuda(btnSyncConfigs, s => "Travas de Config (NoobCheck): carrega os .cfg locais do Beta e marca chaves/arquivos como Neutro, Imutável ou Admin.");
            RegistrarAjuda(btnWl, s => "Abre o ModsPermitidos.cfg (whitelist secreta de DLLs extras liberadas pelo NoobCheck no Host).");
            RegistrarAjuda(btnPubTxt, s => "Abre o Publico.txt no Bloco de Notas (você também pode clicar na coluna Púb. na aba Todos os Mods).");
            RegistrarAjuda(btnPromover, s => "Promove o diff do Beta para o repo Estável local e roda o Fiscal Automático antes do git push.");
            RegistrarAjuda(btnMigrar, s => "Migra configs entre Estável e Beta em 3 etapas.");
            RegistrarAjuda(btnAuditar, s => "Fiscal Automático: valida pack_manifest.json, LogsConfig, NoobPerformeConfig, gráficos, large_files e listas ADM.");
            RegistrarAjuda(btnEstSalvar, s => "Salva as marcações escolhidas acima em estado.txt preservando PackVersao e PackHash.");
#endif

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
            if (cardGridMods != null && cardModDetalhe != null && pgMods != null)
            {
                int h = pgMods.ClientSize.Height - cardGridMods.Top - margem;
                if (h > 140)
                {
                    cardGridMods.Height = h;
                    cardModDetalhe.Height = h;
                    int padBot = Math.Max(8, (int)Math.Round(12 * EscalaAtualUi));
                    int gapY = Math.Max(5, (int)Math.Round(6 * EscalaAtualUi));
                    int btnBotY = cardModDetalhe.Height - btnModToggleAtivo.Height - padBot;
                    int btnTsY = btnBotY - btnModThunderstore.Height - gapY;
                    btnModToggleAtivo.Top = btnBotY;
                    btnModTogglePublico.Top = btnBotY;
                    btnModThunderstore.Top = btnTsY;
                    int infoH = btnTsY - pnlModInfoBox.Top - gapY;
                    if (infoH > 60) pnlModInfoBox.Height = infoH;
                    AjustarLarguraBotoesDetalheMod();
                }
            }
#if !STORE_BUILD
            if (cardViewer != null && pgAnalisador != null)
            {
                int w = pgAnalisador.ClientSize.Width - cardViewer.Left * 2;
                int h = pgAnalisador.ClientSize.Height - cardViewer.Top - margem;
                if (w > 120 && h > 80) cardViewer.Size = new Size(w, h);
            }
#endif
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
                Size = new Size(212, 38),
                AccentColor = accent
            };
            item.Click += (s, e) => aoClick();
            return item;
        }

        private ComboBox CriarComboDarkUniversal(Point loc, int width, string[] itens)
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
                pgMods.Visible = idx == 1;
                pgModos.Visible = idx == 2;
                pgConsole.Visible = idx == 3;
#if !STORE_BUILD
                pgAdmin.Visible = idx == 4;
                pgAnalisador.Visible = idx == 5;
#endif
            }
            finally
            {
                pnlPages.ResumeLayout(true);
            }

            navInicio.Active = idx == 0;
            navMods.Active = idx == 1;
            navModos.Active = idx == 2;
            navConsole.Active = idx == 3;
#if !STORE_BUILD
            navAdmin.Active = idx == 4;
            navAnalisador.Active = idx == 5;
#endif

            if (idx == 1)
            {
                RecarregarListaModsUi();
                if (!_catalogoAutoJaRodouNaSessao && !_atualizandoCatalogoUi)
                    _ = ExecutarAtualizacaoCompletaModsAsync(forcar: false);
            }
            else if (idx == 3)
            {
                AtualizarBotaoToggleLogs();
            }
#if !STORE_BUILD
            else if (idx == 4 && _subAbaAdmin == 1)
            {
                CarregarCamposEstadoTxt(Controller.ObterSnapshotRapido());
            }
#endif
        }

#if !STORE_BUILD
        private void SelecionarSubAbaAdmin(int subIdx)
        {
            _subAbaAdmin = subIdx == 1 ? 1 : 0;
            if (pnlSubAdmFerramentas != null) pnlSubAdmFerramentas.Visible = _subAbaAdmin == 0;
            if (pnlSubAdmEstado != null) pnlSubAdmEstado.Visible = _subAbaAdmin == 1;

            if (btnSubAdmFerramentas != null)
            {
                btnSubAdmFerramentas.FillColor = _subAbaAdmin == 0 ? FillDarkOrange : BgCardSubtle;
                btnSubAdmFerramentas.BorderColor = _subAbaAdmin == 0 ? AccentOrange : Color.Transparent;
                btnSubAdmFerramentas.ForeColor = _subAbaAdmin == 0 ? TextPrimary : TextSecondary;
                btnSubAdmFerramentas.Invalidate();
            }
            if (btnSubAdmEstado != null)
            {
                btnSubAdmEstado.FillColor = _subAbaAdmin == 1 ? FillDarkBlue : BgCardSubtle;
                btnSubAdmEstado.BorderColor = _subAbaAdmin == 1 ? AccentBlue : Color.Transparent;
                btnSubAdmEstado.ForeColor = _subAbaAdmin == 1 ? TextPrimary : TextSecondary;
                btnSubAdmEstado.Invalidate();
            }

            if (_subAbaAdmin == 1)
                CarregarCamposEstadoTxt(Controller.ObterSnapshotRapido());
        }
#endif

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

#if !STORE_BUILD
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
#endif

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
                btnOverlayCancelar.Visible = false;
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
                    btnOverlayConfirmar.Location = new Point(36, 256);
                    btnOverlayConfirmar.Size = new Size(258, 46);
                    btnOverlaySecundario.Visible = true;
                    btnOverlaySecundario.Text = textoNao;
                    btnOverlaySecundario.Location = new Point(304, 256);
                    btnOverlaySecundario.Size = new Size(170, 46);
                    btnOverlaySecundario.Invalidate();
                }
                else
                {
                    btnOverlayConfirmar.Location = new Point(36, 256);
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
                btnOverlayCancelar.Visible = false;

                lblOverlayTitulo.Text = titulo;
                lblOverlayDetalhe.Text = mensagem;

                txtOverlaySenha.Text = "";
                txtOverlaySenha.Visible = true;

                btnOverlayConfirmar.Visible = true;
                btnOverlayConfirmar.Text = "Entrar";
                btnOverlayConfirmar.Location = new Point(36, 256);
                btnOverlayConfirmar.Size = new Size(258, 46);
                btnOverlayConfirmar.FillColor = FillDarkEmerald;
                btnOverlayConfirmar.BorderColor = AccentEmerald;
                btnOverlayConfirmar.Invalidate();

                btnOverlaySecundario.Visible = true;
                btnOverlaySecundario.Text = "Cancelar";
                btnOverlaySecundario.Location = new Point(304, 256);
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

        private void AplicarTemaDinamico(bool alertaDesatualizado)
        {
            Color corPrimaria = alertaDesatualizado ? AccentAlertRed : AccentOrange;
            Color corClara = alertaDesatualizado ? AccentAlertBright : AccentAmberBright;
            Color corFundo = alertaDesatualizado ? FillAlertRed : FillDarkOrange;
            Color corNavFill = alertaDesatualizado ? FillNavRed : FillNavGreen;

            if (accentWinBar != null) accentWinBar.BackColor = corPrimaria;

            if (cardVer != null)
            {
                cardVer.FillColor = corFundo;
                cardVer.BorderColor = corPrimaria;
                cardVer.BracketColor = corClara;
                cardVer.Invalidate();
            }
            if (lblVerPill != null) lblVerPill.ForeColor = corClara;

            if (cardStatus != null)
            {
                cardStatus.BracketColor = corPrimaria;
                cardStatus.BorderColor = alertaDesatualizado ? AccentAlertRed : BorderCard;
                cardStatus.Invalidate();
            }
            if (cardModDetalhe != null)
            {
                cardModDetalhe.BracketColor = corPrimaria;
                cardModDetalhe.Invalidate();
            }
            if (btnModsAtualizar != null)
            {
                btnModsAtualizar.FillColor = corFundo;
                btnModsAtualizar.BorderColor = corPrimaria;
                btnModsAtualizar.Invalidate();
            }

            if (lblSideTit != null) lblSideTit.ForeColor = corClara;
            if (lblModoTit != null) lblModoTit.ForeColor = corClara;
            if (lblGitTit != null) lblGitTit.ForeColor = corClara;
            if (btnGfOri != null) btnGfOri.SelectedAccentColor = corPrimaria;

            SidebarNavItem[] navs =
            {
                navInicio, navMods, navModos, navConsole
#if !STORE_BUILD
                , navAdmin, navAnalisador
#endif
            };
            foreach (var n in navs)
            {
                if (n == null) continue;
                n.AccentColor = corPrimaria;
                n.ActiveFillColor = corNavFill;
                n.Invalidate();
            }

            if (progOverlay != null)
            {
                progOverlay.FillColor = alertaDesatualizado ? AccentAlertRed : Color.FromArgb(22, 163, 74);
                progOverlay.FillAccentColor = corClara;
                progOverlay.Invalidate();
            }
            if (spinnerOverlay != null)
            {
                spinnerOverlay.RingAccentColor = corClara;
                spinnerOverlay.RingBackgroundColor = alertaDesatualizado ? Color.FromArgb(46, 18, 22) : Color.FromArgb(16, 42, 26);
                spinnerOverlay.Invalidate();
            }
            if (badgeAviso != null)
            {
                badgeAviso.FillColor = corFundo;
                badgeAviso.BorderColor = corPrimaria;
                badgeAviso.Invalidate();
            }
            if (lblOverlayAviso != null)
                lblOverlayAviso.ForeColor = alertaDesatualizado ? Color.FromArgb(254, 202, 202) : Color.FromArgb(187, 247, 208);
        }

        private void AtualizarVisualSemibot(EstadoSnapshot s, bool ocupadoReal)
        {
            if (avatarSemibot == null) return;

            bool desatualizado = s.InstaladorDesatualizado || s.MostrarAvisoMods;

            avatarSemibot.ShowAdminCrown = s.ModoAdmin;
            avatarSemibot.IsBusy = ocupadoReal;
            avatarSemibot.Mood = ocupadoReal
                ? SemibotMood.Busy
                : (s.AguardandoConfirmacao && s.ConclusaoSucesso
                    ? SemibotMood.Success
                    : (desatualizado || (s.AguardandoConfirmacao && !s.ConclusaoSucesso)
                        ? SemibotMood.Alert
                        : SemibotMood.Normal));

            if (desatualizado)
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(248, 113, 113);
                avatarSemibot.BodyBottomColor = Color.FromArgb(153, 27, 27);
                avatarSemibot.RingAccentColor = AccentAlertRed;
            }
            else if (s.ModoPublicoAtivo)
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(45, 212, 191);
                avatarSemibot.BodyBottomColor = Color.FromArgb(15, 118, 110);
                avatarSemibot.RingAccentColor = AccentTeal;
            }
            else
            {
                avatarSemibot.BodyTopColor = Color.FromArgb(74, 222, 128);
                avatarSemibot.BodyBottomColor = Color.FromArgb(21, 128, 61);
                avatarSemibot.RingAccentColor = AccentEmerald;
            }

            AtualizarPausaSemibot(s);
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

                bool alertaDesatualizado = s.InstaladorDesatualizado || s.MostrarAvisoMods;
                AtualizarTravaFechamento(ocupadoReal);
                AplicarTemaDinamico(alertaDesatualizado);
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

                    btnOverlayCancelar.Visible = s.PodeCancelarOperacao;
                    if (s.PodeCancelarOperacao && !btnOverlayCancelar.Text.StartsWith("Cancelando", StringComparison.OrdinalIgnoreCase))
                    {
                        btnOverlayCancelar.Enabled = true;
                        btnOverlayCancelar.Text = "✕  Cancelar Operação";
                        btnOverlayCancelar.Invalidate();
                    }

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
                    btnOverlayCancelar.Visible = false;
                    btnOverlayCancelar.Text = "✕  Cancelar Operação";
                    txtOverlaySenha.Visible = false;
                    btnOverlayConfirmar.Visible = true;
                    btnOverlayConfirmar.Text = "✓  ENTENDI / CONTINUAR";
                    btnOverlayConfirmar.Location = new Point(36, 256);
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
                    btnOverlayCancelar.Visible = false;
                    btnOverlayCancelar.Text = "✕  Cancelar Operação";
                    pnlOverlayOcupado.Visible = false;
                }

                navInicio.Enabled = !travar;
                navMods.Enabled = !travar;
                navModos.Enabled = !travar;
                navConsole.Enabled = !travar;
#if !STORE_BUILD
                navAdmin.Enabled = !travar;
                navAnalisador.Enabled = !travar;
#endif
                btnPasta.Enabled = !travar;
                btnAcesso.Enabled = !travar;
                btnInst.Enabled = !travar;
                btnPrint.Enabled = true;
                btnPlay.Enabled = !travar;
                btnKill.Enabled = !travar;
                btnRepararInicio.Enabled = !travar;
                btnRefreshGit.Enabled = !travar;

#if !STORE_BUILD
                navAdmin.Visible = s.ModoAdmin;
                navAnalisador.Visible = s.ModoAdmin;
                if (!s.ModoAdmin && (_paginaAtual == 4 || _paginaAtual == 5))
                    SelecionarPagina(0);
#endif

                pnlAvisoInstalador.Visible = s.InstaladorDesatualizado && !travar;
                pnlAvisoInstalador.Enabled = !travar;

                pnlAvisoMods.Visible = s.MostrarAvisoMods && !travar;
                pnlAvisoMods.Enabled = !travar;
                lblAviso.Text = "⚠  " + s.TextoAvisoMods;
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblUploadStatus.Text = s.EnviandoLog ? s.StatusEnvioLog : (s.Ocupado ? "Processando operação..." : "");

                // Atualiza Card de Versões no Início (para TODOS os perfis)
                if (lblGitLocal != null)
                    lblGitLocal.Text = s.TextoVersaoLocal ?? "";
                if (lblGitEstavel != null)
                {
                    lblGitEstavel.Text = s.TextoGitEstavel ?? "Consultando...";
                    lblGitEstavel.ForeColor = s.EstavelMaisRecenteQueBeta ? AccentEmerald : TextPrimary;
                }
                if (lblGitBeta != null)
                {
                    lblGitBeta.Text = s.TextoGitBeta ?? "Consultando...";
                    lblGitBeta.ForeColor = s.BetaMaisRecenteQueEstavel ? AccentYellow : TextPrimary;
                }
                if (lblGitCompat != null)
                {
                    lblGitCompat.Text = s.TextoCompatCanais ?? "";
                    lblGitCompat.ForeColor = s.BetaIgualEstavel
                        ? AccentEmerald
                        : (string.IsNullOrEmpty(s.TextoCompatCanais) || s.TextoCompatCanais.StartsWith("Consultando", StringComparison.OrdinalIgnoreCase)
                            ? TextSecondary
                            : AccentAmber);
                }

                btnAcesso.Text = s.AcessoAtual == TipoAcesso.Admin ? "Deslogar (ADM)"
                    : (s.AcessoAtual == TipoAcesso.Beta ? "Deslogar (Beta)" : "Acesso ADM / Beta");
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
                btnInst.BorderColor = alertaDesatualizado ? AccentAlertBright : AccentOrange;
                btnInst.BorderThickness = s.InstaladorDesatualizado ? 2 : 1;
                btnInst.Invalidate();

                btnAtu.FillColor = s.MostrarAvisoMods ? FillAlertRed : FillDarkBlue;
                btnAtu.BorderColor = s.MostrarAvisoMods ? AccentAlertBright : AccentBlue;
                btnAtu.BorderThickness = s.MostrarAvisoMods ? 2 : 1;
                btnAtu.Invalidate();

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
                    lblBadgeCanal.FillColor = alertaDesatualizado ? FillAlertRed : FillDarkEmerald;
                    lblBadgeCanal.BorderColor = alertaDesatualizado ? AccentAlertRed : AccentEmerald;
                    lblBadgeCanal.ForeColor = alertaDesatualizado ? AccentAlertBright : AccentAmberBright;
                    pnlStatusBar.BackColor = alertaDesatualizado ? AccentAlertRed : (s.PluginsOk ? AccentEmerald : AccentCrimson);
                }
                if (alertaDesatualizado)
                    pnlStatusBar.BackColor = AccentAlertRed;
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

#if !STORE_BUILD
                chkLau.Checked = s.IgnorarUpdateLauncher;
                chkMod.Checked = s.IgnorarUpdateMods;
#endif

                bool modoPublicoMudou = s.ModoPublicoAtivo != _ultimoModoPublicoSnapshot;
                _ultimoModoPublicoSnapshot = s.ModoPublicoAtivo;

                if (_paginaAtual == 3)
                {
                    AtualizarBotaoToggleLogs();
                }
                else if (_paginaAtual == 1)
                {
                    if (gridMods != null && gridMods.Columns["colPublico"] != null)
                        gridMods.Columns["colPublico"].Visible = s.ModoAdmin;
                    if (btnModsAtualizar != null && !_atualizandoCatalogoUi)
                        btnModsAtualizar.Enabled = !travar;
                    if (modoPublicoMudou && !ocupadoReal)
                        RecarregarListaModsUi();
                    AjustarLarguraBotoesDetalheMod();
                }
            }
            finally { _sync = false; }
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
