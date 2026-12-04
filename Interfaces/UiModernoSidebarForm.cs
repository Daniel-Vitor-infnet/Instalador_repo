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
        private static readonly Color BgWindow = Color.FromArgb(17, 19, 24);
        private static readonly Color BgSidebar = Color.FromArgb(12, 14, 19);
        private static readonly Color BgCard = Color.FromArgb(24, 28, 36);
        private static readonly Color BgCardSubtle = Color.FromArgb(20, 23, 31);
        private static readonly Color BorderCard = Color.FromArgb(38, 44, 59);

        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentIndigo = Color.FromArgb(79, 70, 229);
        private static readonly Color AccentEmerald = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentTeal = Color.FromArgb(13, 148, 136);
        private static readonly Color AccentViolet = Color.FromArgb(139, 92, 246);
        private static readonly Color AccentAmber = Color.FromArgb(217, 119, 6);
        private static readonly Color AccentCrimson = Color.FromArgb(220, 38, 38);

        private sealed class LinhaAnalisada
        {
            public string Texto;
            public string Nivel;   // Error | Warning | Info | Debug | Message | Outro
            public string Mod;     // Nome do mod extraido do colchete
            public bool EhBootMod;
            public bool EhRede;
        }

        private static readonly Regex RegexLinhaBep = new Regex(
            @"^(?:\[\d{2}/\d{2}/\d{4}\s+\d{2}:\d{2}:\d{2}\]\s+)?\[(Fatal|Error|Warning|Info|Debug|Message)\s*:\s*([^\]]+)\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private Panel pnlSide, pnlPages, pgInicio, pgModos, pgConsole, pgAdmin, pgAnalisador, pnlStatusBar;
        private SidebarNavItem navInicio, navModos, navConsole, navAdmin, navAnalisador;
        private ModernButton btnAcesso, btnPasta, btnInst;
        private ModernButton btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private ModernButton btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet;
        private ModernButton btnEnviarLogJogo, btnEnviarLogApp, btnEnviarEstado, btnToggleLogs;
        private ModernButton btnSync, btnWl, btnPubTxt, btnPromover;
        private Label lblCaminho, lblStatusMod, lblStatusVer, lblStatusBak, lblStatusAdm, lblAviso, lblBadgeCanal;
        private Label lblGrafCur, lblGrafDica, lblModoCur, lblModoDica, lblUploadStatus, lblEstadoLogs;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog, txtMiniLog;

        // Faixa e overlay de operação em andamento (trava total)
        private Panel pnlBannerOcupado, pnlOverlayOcupado;
        private Label lblBannerOcupado, lblOverlayTitulo, lblOverlayDetalhe, lblOverlayAviso, lblOverlayUltimoLog;
        private AnimatedSpinnerControl spinnerOverlay;
        private ModernProgressBar progOverlay;

        // Editor visual do estado.txt (ADM)
        private ComboBox cmbEstCanal, cmbEstGrafico, cmbEstServidor;
        private CheckBox chkEstModpackAtivo, chkEstBaseVazia;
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

        private readonly Queue<EntradaLog> _ultimasLinhas = new Queue<EntradaLog>();
        private int _paginaAtual;
        private bool _sync;
        private bool _preenchendoFiltros;

        public UiModernoSidebarForm(ModManagerController controller) : base(controller)
        {
            Montar();
            SelecionarPagina(0);
        }

        private void Montar()
        {
            Text = "R.E.P.O. Mod Manager v" + AppConfig.VersaoApp + " — NoobSupremo";
            ClientSize = new Size(860, 624);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = BgWindow;
            Font = new Font("Segoe UI", 9.25F);

            // --- SIDEBAR ESQUERDA ---
            pnlSide = new Panel { Dock = DockStyle.Left, Width = 208, BackColor = BgSidebar };
            var sideBorder = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = BorderCard };

            var lblBrand = new Label { Text = "R.E.P.O.", ForeColor = TextPrimary, Font = new Font("Segoe UI", 16F, FontStyle.Bold), Location = new Point(20, 16), AutoSize = true };
            var lblVerPill = new Label
            {
                Text = "v" + AppConfig.VersaoApp,
                BackColor = Color.FromArgb(26, 36, 56),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(116, 22),
                Size = new Size(46, 18)
            };
            var lblSub = new Label { Text = "Gerenciador NoobSupremo", ForeColor = TextMuted, Font = new Font("Segoe UI", 8F), Location = new Point(21, 46), AutoSize = true };

            var lblSecMenu = new Label { Text = "MENU", ForeColor = Color.FromArgb(71, 85, 105), Font = new Font("Segoe UI", 7.25F, FontStyle.Bold), Location = new Point(22, 78), AutoSize = true };

            navInicio = CriarNav("Início", 98, AccentBlue, () => SelecionarPagina(0));
            navModos = CriarNav("Versão e Gráficos", 140, AccentViolet, () => SelecionarPagina(1));
            navConsole = CriarNav("Registros e Logs", 182, AccentTeal, () => SelecionarPagina(2));
            navAdmin = CriarNav("Administração", 224, AccentAmber, () => SelecionarPagina(3));
            navAnalisador = CriarNav("Analisador de Logs", 266, Color.FromArgb(56, 189, 248), () => SelecionarPagina(4));

            var lblSecSys = new Label { Text = "SISTEMA", ForeColor = Color.FromArgb(71, 85, 105), Font = new Font("Segoe UI", 7.25F, FontStyle.Bold), Location = new Point(22, 456), AutoSize = true };

            btnInst = CriarBotao("Atualizar Launcher", new Point(16, 476), new Size(174, 34), Color.FromArgb(26, 31, 43), BorderCard);
            btnInst.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);

            btnPasta = CriarBotao("Pasta do Jogo", new Point(16, 518), new Size(174, 34), Color.FromArgb(22, 26, 36), BorderCard);
            btnPasta.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);

            btnAcesso = CriarBotao("Acesso ADM / Beta", new Point(16, 560), new Size(174, 38), Color.FromArgb(30, 26, 48), Color.FromArgb(76, 62, 128));
            btnAcesso.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);

            pnlSide.Controls.AddRange(new Control[]
            {
                sideBorder, lblBrand, lblVerPill, lblSub, lblSecMenu,
                navInicio, navModos, navConsole, navAdmin, navAnalisador,
                lblSecSys, btnInst, btnPasta, btnAcesso
            });

            // --- ÁREA DIREITA ---
            var pnlRight = new Panel { Dock = DockStyle.Fill, BackColor = BgWindow };

            lblAviso = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Color.FromArgb(153, 27, 27),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };

            pnlBannerOcupado = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(180, 83, 9),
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

            // --- RODAPÉ FIXO: ABRIR/FECHAR JOGO + PROGRESSO + MINI-LOG ---
            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 152, BackColor = Color.FromArgb(13, 15, 21) };
            var sepFoot = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderCard };

            btnPlay = CriarBotao("▶   ABRIR R.E.P.O. PELA STEAM", new Point(18, 10), new Size(428, 40), AccentIndigo, Color.Transparent);
            btnPlay.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync(this);

            btnKill = CriarBotao("Fechar R.E.P.O.", new Point(456, 10), new Size(178, 40), Color.FromArgb(52, 20, 24), AccentCrimson);
            btnKill.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnKill.Click += (s, e) => Controller.FecharJogo(this);

            lblCaminho = new Label { Location = new Point(18, 56), Size = new Size(370, 16), ForeColor = TextMuted, Font = new Font("Segoe UI", 7.75F), AutoEllipsis = true };
            lblUploadStatus = new Label { Location = new Point(392, 56), Size = new Size(242, 16), ForeColor = Color.FromArgb(251, 191, 36), Font = new Font("Segoe UI", 7.75F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
            prog = new ProgressBar { Location = new Point(18, 76), Size = new Size(616, 9) };
            txtMiniLog = new RichTextBox
            {
                Location = new Point(18, 90),
                Size = new Size(616, 54),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.None,
                BackColor = Color.FromArgb(10, 12, 17),
                ForeColor = TextSecondary,
                Font = new Font("Consolas", 8F),
                Cursor = Cursors.Hand
            };
            txtMiniLog.Click += (s, e) => SelecionarPagina(2);
            pnlFoot.Controls.AddRange(new Control[] { sepFoot, btnPlay, btnKill, lblCaminho, lblUploadStatus, prog, txtMiniLog });

            pnlPages = new Panel { Dock = DockStyle.Fill, BackColor = BgWindow };

            // ============================================================
            // PÁGINA 0: INÍCIO (LIMPA — SEM BOTÕES DE ABRIR/FECHAR)
            // ============================================================
            pgInicio = new Panel { Dock = DockStyle.Fill };

            var cardStatus = new RoundedPanel { Location = new Point(18, 16), Size = new Size(616, 128), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            pnlStatusBar = new Panel { Location = new Point(1, 14), Size = new Size(4, 100), BackColor = AccentEmerald };
            lblStatusMod = new Label { Location = new Point(18, 14), Size = new Size(454, 22), Font = new Font("Segoe UI", 10.5F, FontStyle.Bold), ForeColor = TextPrimary, AutoEllipsis = true };
            lblBadgeCanal = new Label
            {
                Text = "ESTÁVEL",
                Location = new Point(480, 14),
                Size = new Size(120, 22),
                BackColor = Color.FromArgb(24, 46, 78),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 7.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            lblStatusVer = new Label { Location = new Point(18, 44), Size = new Size(580, 20), ForeColor = TextSecondary, AutoEllipsis = true };
            lblStatusBak = new Label { Location = new Point(18, 68), Size = new Size(580, 18), ForeColor = TextMuted, Font = new Font("Segoe UI", 8.25F), AutoEllipsis = true };
            lblStatusAdm = new Label { Location = new Point(18, 94), Size = new Size(580, 20), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), AutoEllipsis = true };
            cardStatus.Controls.AddRange(new Control[] { pnlStatusBar, lblStatusMod, lblBadgeCanal, lblStatusVer, lblStatusBak, lblStatusAdm });

            var lblSecAcoes = new Label { Text = "GERENCIAR MODPACK", ForeColor = TextMuted, Font = new Font("Segoe UI", 7.5F, FontStyle.Bold), Location = new Point(20, 160), AutoSize = true };

            btnHab = CriarBotao("Habilitar ModPack\nAtiva e atualiza os mods", new Point(18, 182), new Size(302, 74), AccentEmerald, Color.Transparent);
            btnAtu = CriarBotao("Baixar / Atualizar\nVerifica mudanças no GitHub", new Point(332, 182), new Size(302, 74), AccentBlue, Color.Transparent);

            btnDesNoob = CriarBotao("Desabilitar só ModPack\nMantém seus mods pessoais", new Point(18, 268), new Size(302, 70), Color.FromArgb(36, 28, 18), AccentAmber);
            btnDesAll = CriarBotao("Jogo Original (Vanilla)\nDesabilita todos os mods", new Point(332, 268), new Size(302, 70), Color.FromArgb(40, 20, 24), AccentCrimson);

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
            pgModos = new Panel { Dock = DockStyle.Fill };

            var cardGraf = new RoundedPanel { Location = new Point(18, 16), Size = new Size(616, 192), FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 12 };
            var lblGrafTit = new Label { Text = "PERFIL GRÁFICO", ForeColor = TextMuted, Font = new Font("Segoe UI", 7.5F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblGrafCur = new Label { Location = new Point(18, 32), Size = new Size(580, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnGfDes = CriarBotao("Desempenho\nMais FPS, visual leve", new Point(18, 62), new Size(186, 84), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentTeal);
            btnGfOri = CriarBotao("Original\nPadrão do jogo", new Point(215, 62), new Size(186, 84), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentBlue);
            btnGfQua = CriarBotao("Qualidade\nVisual aprimorado", new Point(412, 62), new Size(186, 84), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentViolet);
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);

            lblGrafDica = new Label { Location = new Point(18, 156), Size = new Size(580, 24), ForeColor = TextMuted, Font = new Font("Segoe UI", 8F) };
            cardGraf.Controls.AddRange(new Control[] { lblGrafTit, lblGrafCur, btnGfDes, btnGfOri, btnGfQua, lblGrafDica });

            var cardModo = new RoundedPanel { Location = new Point(18, 222), Size = new Size(616, 196), FillColor = BgCard, BorderColor = Color.FromArgb(62, 50, 96), CornerRadius = 12 };
            var lblModoTit = new Label { Text = "VERSÃO DO MODPACK (BETA / ADM)", ForeColor = Color.FromArgb(167, 139, 250), Font = new Font("Segoe UI", 7.5F, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            lblModoCur = new Label { Location = new Point(18, 32), Size = new Size(580, 20), ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.75F, FontStyle.Bold) };

            btnMdEst = CriarBotao("Versão Estável\nOficial • reaproveita backup em dia", new Point(18, 62), new Size(284, 86), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentBlue);
            btnMdBet = CriarBotao("Versão Beta\nTestes • atualiza só o que mudou", new Point(314, 62), new Size(284, 86), BgCardSubtle, BorderCard, showBadge: true, selectedAccent: AccentViolet);
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);

            lblModoDica = new Label { Location = new Point(18, 158), Size = new Size(580, 24), ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cardModo.Controls.AddRange(new Control[] { lblModoTit, lblModoCur, btnMdEst, btnMdBet, lblModoDica });

            pgModos.Controls.AddRange(new Control[] { cardGraf, cardModo });

            // ============================================================
            // PÁGINA 2: REGISTROS E LOGS (3 BOTÕES DE ENVIO + TOGGLE LOGS)
            // ============================================================
            pgConsole = new Panel { Dock = DockStyle.Fill };

            btnEnviarLogJogo = CriarBotao("Enviar Log do Jogo\nFunciona c/ jogo aberto", new Point(18, 14), new Size(198, 52), AccentTeal, Color.Transparent);
            btnEnviarLogApp = CriarBotao("Enviar Log do App\nHistórico do instalador", new Point(227, 14), new Size(198, 52), Color.FromArgb(30, 44, 72), AccentBlue);
            btnEnviarEstado = CriarBotao("Enviar estado.txt\nDiagnóstico da pasta", new Point(436, 14), new Size(198, 52), Color.FromArgb(40, 28, 66), AccentViolet);

            btnEnviarLogJogo.Click += async (s, e) => await Controller.EnviarLogJogoAsync(this);
            btnEnviarLogApp.Click += async (s, e) => await Controller.EnviarLogInstaladorAsync(this);
            btnEnviarEstado.Click += async (s, e) => await Controller.EnviarEstadoAsync(this);

            btnToggleLogs = CriarBotao("Ativar todos logs", new Point(18, 74), new Size(262, 34), Color.FromArgb(24, 34, 52), AccentBlue);
            btnToggleLogs.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnToggleLogs.Click += (s, e) =>
            {
                Controller.AlternarLogsExtras();
                AtualizarBotaoToggleLogs();
            };

            lblEstadoLogs = new Label
            {
                Text = "Logs extras: verificando...",
                Location = new Point(290, 83),
                Size = new Size(344, 18),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 8.25F),
                AutoEllipsis = true
            };

            var cardLog = new RoundedPanel { Location = new Point(18, 116), Size = new Size(616, 314), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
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
            // PÁGINA 3: ADMINISTRAÇÃO (EDITOR estado.txt + CONTROLES HOST)
            // ============================================================
            pgAdmin = new Panel { Dock = DockStyle.Fill };

            // Card 1: Configurações visuais de estado.txt
            var cardEst = new RoundedPanel { Location = new Point(18, 14), Size = new Size(616, 174), FillColor = BgCard, BorderColor = Color.FromArgb(46, 72, 114), CornerRadius = 12 };
            var lblEstT = new Label { Text = "CONFIGURAÇÃO DO ESTADO (BepInEx\\NoobSupremo\\estado.txt)", Location = new Point(16, 12), AutoSize = true, ForeColor = Color.FromArgb(147, 197, 253), Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };

            btnEstRecarregar = CriarBotao("Recarregar", new Point(432, 8), new Size(84, 24), BgCardSubtle, BorderCard);
            btnEstRecarregar.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnEstRecarregar.Click += (s, e) => CarregarCamposEstadoTxt(Controller.ObterSnapshot());

            btnEstAbrirTxt = CriarBotao("Abrir .txt", new Point(522, 8), new Size(78, 24), BgCardSubtle, BorderCard);
            btnEstAbrirTxt.Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            btnEstAbrirTxt.Click += (s, e) => Controller.AbrirEstadoTxtAdmin(this);

            var lCan = new Label { Text = "Canal", Location = new Point(16, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstCanal = CriarComboDark(new Point(16, 60), 184, new[] { "Estavel", "Beta" });

            var lGra = new Label { Text = "Gráfico", Location = new Point(216, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstGrafico = CriarComboDark(new Point(216, 60), 184, new[] { "Original", "Desempenho", "Qualidade" });

            var lSrv = new Label { Text = "Modo Servidor", Location = new Point(416, 42), AutoSize = true, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8F) };
            cmbEstServidor = CriarComboDark(new Point(416, 60), 184, new[] { "Privado", "Publico" });

            chkEstModpackAtivo = new CheckBox { Text = "ModpackAtivo = True", Location = new Point(18, 102), AutoSize = true, ForeColor = TextPrimary, Font = new Font("Segoe UI", 8.5F) };
            chkEstBaseVazia = new CheckBox { Text = "BaseVazia = True", Location = new Point(196, 102), AutoSize = true, ForeColor = TextPrimary, Font = new Font("Segoe UI", 8.5F) };

            btnEstSalvar = CriarBotao("Salvar estado.txt", new Point(416, 98), new Size(184, 34), AccentBlue, Color.Transparent);
            btnEstSalvar.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnEstSalvar.Click += (s, e) =>
            {
                Controller.SalvarEstadoManualAdmin(
                    this,
                    cmbEstCanal.SelectedItem?.ToString() ?? "Estavel",
                    cmbEstGrafico.SelectedItem?.ToString() ?? "Original",
                    cmbEstServidor.SelectedItem?.ToString() ?? "Privado",
                    chkEstModpackAtivo.Checked,
                    chkEstBaseVazia.Checked);
            };

            var lblEstNota = new Label { Text = "Alterar manualmente o estado.txt corrige rapidamente marcações inconsistentes sem precisar apagar pastas.", Location = new Point(16, 142), Size = new Size(584, 20), ForeColor = TextMuted, Font = new Font("Segoe UI", 7.75F) };
            cardEst.Controls.AddRange(new Control[] { lblEstT, btnEstRecarregar, btnEstAbrirTxt, lCan, cmbEstCanal, lGra, cmbEstGrafico, lSrv, cmbEstServidor, chkEstModpackAtivo, chkEstBaseVazia, btnEstSalvar, lblEstNota });

            // Card 2: Ferramentas de Host
            var cardAdm = new RoundedPanel { Location = new Point(18, 198), Size = new Size(616, 232), FillColor = BgCard, BorderColor = Color.FromArgb(92, 70, 34), CornerRadius = 12 };
            var lblAdmT = new Label { Text = "FERRAMENTAS DO HOST (ADM)", Location = new Point(16, 12), AutoSize = true, ForeColor = Color.FromArgb(251, 191, 36), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) };

            chkLau = new CheckBox { Text = "Ignorar trava do launcher", Location = new Point(16, 38), AutoSize = true, ForeColor = TextPrimary };
            chkMod = new CheckBox { Text = "Ignorar aviso/update dos mods", Location = new Point(240, 38), AutoSize = true, ForeColor = TextPrimary };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };

            btnSync = CriarBotao("Carimbar Sync\nnet_sync.dat", new Point(16, 74), new Size(186, 58), Color.FromArgb(40, 28, 66), AccentViolet);
            btnWl = CriarBotao("ModsPermitidos\nWhitelist Host", new Point(214, 74), new Size(186, 58), BgCardSubtle, BorderCard);
            btnPubTxt = CriarBotao("Publico.txt\nLista Público", new Point(412, 74), new Size(186, 58), Color.FromArgb(16, 46, 48), AccentTeal);
            btnPromover = CriarBotao("Promover Beta → Estável (Git Commit & Push)\nAplica diff do GitHub Beta no repositório Estável local", new Point(16, 148), new Size(582, 58), AccentEmerald, Color.Transparent);

            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            cardAdm.Controls.AddRange(new Control[] { lblAdmT, chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });

            pgAdmin.Controls.AddRange(new Control[] { cardEst, cardAdm });

            // ============================================================
            // PÁGINA 4: ANALISADOR DE LOGS (EXCLUSIVO ADM)
            // ============================================================
            pgAnalisador = new Panel { Dock = DockStyle.Fill };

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
            btnLogCarregarUrl = CriarBotao("Carregar Link", new Point(396, 10), new Size(106, 28), AccentBlue, Color.Transparent);
            btnLogCarregarUrl.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarUrl.Click += async (s, e) => await CarregarLogPorUrlAsync();

            btnLogCarregarLocal = CriarBotao("Log Local", new Point(508, 10), new Size(96, 28), AccentTeal, Color.Transparent);
            btnLogCarregarLocal.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLogCarregarLocal.Click += async (s, e) => await CarregarLogLocalAnalisadorAsync();

            cmbLogNivel = CriarComboDark(new Point(12, 48), 146, new[] { "Todos os níveis", "Somente Erros", "Somente Avisos", "Erros + Avisos", "Mods / Boot", "CheckLib / Rede" });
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

            var cardViewer = new RoundedPanel { Location = new Point(18, 126), Size = new Size(616, 304), FillColor = Color.FromArgb(11, 13, 18), BorderColor = BorderCard, CornerRadius = 10, Padding = new Padding(8) };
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

            pnlOverlayOcupado = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgWindow,
                Visible = false
            };

            var cardBusy = new RoundedPanel
            {
                Location = new Point(76, 56),
                Size = new Size(500, 326),
                FillColor = BgCard,
                BorderColor = AccentAmber,
                BorderThickness = 2,
                CornerRadius = 14
            };

            spinnerOverlay = new AnimatedSpinnerControl
            {
                Location = new Point(221, 22),
                Size = new Size(58, 58),
                RingAccentColor = AccentBlue,
                RingBackgroundColor = Color.FromArgb(38, 46, 64)
            };

            lblOverlayTitulo = new Label
            {
                Location = new Point(20, 92),
                Size = new Size(460, 28),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Processando operação..."
            };

            lblOverlayDetalhe = new Label
            {
                Location = new Point(20, 124),
                Size = new Size(460, 36),
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 9.25F),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Aguarde concluir antes de fazer qualquer outra ação."
            };

            progOverlay = new ModernProgressBar
            {
                Location = new Point(36, 170),
                Size = new Size(428, 28)
            };

            var badgeAviso = new RoundedPanel
            {
                Location = new Point(36, 212),
                Size = new Size(428, 42),
                FillColor = Color.FromArgb(68, 22, 22),
                BorderColor = AccentCrimson,
                CornerRadius = 8
            };
            lblOverlayAviso = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(254, 202, 202),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "⚠ NÃO FECHE O INSTALADOR NEM CLIQUE EM OUTRO BOTÃO"
            };
            badgeAviso.Controls.Add(lblOverlayAviso);

            lblOverlayUltimoLog = new Label
            {
                Location = new Point(24, 266),
                Size = new Size(452, 44),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Consolas", 8F),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = ""
            };

            cardBusy.Controls.AddRange(new Control[]
            {
                spinnerOverlay, lblOverlayTitulo, lblOverlayDetalhe,
                progOverlay, badgeAviso, lblOverlayUltimoLog
            });
            pnlOverlayOcupado.Controls.Add(cardBusy);

            pnlPages.Controls.AddRange(new Control[] { pgInicio, pgModos, pgConsole, pgAdmin, pgAnalisador, pnlOverlayOcupado });
            pnlRight.Controls.AddRange(new Control[] { pnlPages, lblAviso, pnlBannerOcupado, pnlFoot });
            Controls.Add(pnlRight);
            Controls.Add(pnlSide);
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
            if (Controller != null && Controller.EstaOcupado && pnlOverlayOcupado != null && pnlOverlayOcupado.Visible)
                return;

            _paginaAtual = idx;
            pgInicio.Visible = idx == 0;
            pgModos.Visible = idx == 1;
            pgConsole.Visible = idx == 2;
            pgAdmin.Visible = idx == 3;
            pgAnalisador.Visible = idx == 4;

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
                btnToggleLogs.Text = "Ativar todos logs";
                btnToggleLogs.FillColor = Color.FromArgb(24, 34, 52);
                btnToggleLogs.BorderColor = AccentBlue;
                btnToggleLogs.Invalidate();

                lblEstadoLogs.Text = "LogsConfig.txt não encontrado em BepInEx\\config.";
                lblEstadoLogs.ForeColor = TextMuted;
                return;
            }

            var state = Controller.InspecionarLogsExtras();
            bool ativos = state.IsFullLogsEnabled;

            btnToggleLogs.Text = ativos
                ? "Desativar logs extras (Modo Rapido)"
                : "Ativar todos logs (Diagnostico)";
            btnToggleLogs.FillColor = ativos ? Color.FromArgb(62, 42, 16) : Color.FromArgb(24, 34, 52);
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
                lblEstadoLogs.Text = $"Logs completos ATIVADOS ({state.ToggleCurrentlyOnCount}/{state.ToggleRulesMatchedOnDisk} ativos).";
                lblEstadoLogs.ForeColor = Color.FromArgb(251, 191, 36);
            }
            else
            {
                lblEstadoLogs.Text = $"Logs extras DESATIVADOS ({state.ToggleCurrentlyOnCount}/{state.ToggleRulesMatchedOnDisk} ativos • modo rápido).";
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
            if (cmbEstCanal == null) return;
            cmbEstCanal.SelectedIndex = s.CanalBeta ? 1 : 0;
            cmbEstGrafico.SelectedIndex = s.ModoGraficoAtual == ModoGrafico.Desempenho ? 1
                : (s.ModoGraficoAtual == ModoGrafico.Qualidade ? 2 : 0);
            cmbEstServidor.SelectedIndex = s.ModoPublicoAtivo ? 1 : 0;
            chkEstModpackAtivo.Checked = s.EstadoModpackAtivo;
            chkEstBaseVazia.Checked = s.EstadoBaseVazia;
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                bool travar = s.BloquearInterface;
                string tituloOp = string.IsNullOrWhiteSpace(s.TituloOperacao) ? "Processando operação..." : s.TituloOperacao;

                UseWaitCursor = travar;
                Text = travar
                    ? $"⏳ [AGUARDE] {tituloOp} — R.E.P.O. Mod Manager v{s.VersaoApp}"
                    : "R.E.P.O. Mod Manager v" + s.VersaoApp + " — NoobSupremo";

                pnlBannerOcupado.Visible = travar;
                if (travar)
                    lblBannerOcupado.Text = $"⏳  {tituloOp.ToUpperInvariant()} — AGUARDE CONCLUIR (NÃO FECHE O INSTALADOR)";

                if (travar)
                {
                    lblOverlayTitulo.Text = tituloOp;
                    lblOverlayDetalhe.Text = string.IsNullOrWhiteSpace(s.DetalheOperacao)
                        ? "Aguarde a conclusão. Os botões voltam assim que terminar."
                        : s.DetalheOperacao;

                    if (!pnlOverlayOcupado.Visible)
                    {
                        pnlOverlayOcupado.Visible = true;
                        pnlOverlayOcupado.BringToFront();
                    }
                    spinnerOverlay.Active = true;
                }
                else
                {
                    spinnerOverlay.Active = false;
                    pnlOverlayOcupado.Visible = false;
                }

                // Trava sidebar e rodapé APENAS enquanto há operação ativa
                pnlSide.Enabled = !travar;
                btnPlay.Enabled = !travar;
                btnKill.Enabled = !travar;

                navAdmin.Visible = s.ModoAdmin;
                navAnalisador.Visible = s.ModoAdmin;
                if (!s.ModoAdmin && (_paginaAtual == 3 || _paginaAtual == 4))
                    SelecionarPagina(0);

                lblAviso.Visible = s.MostrarAvisoMods;
                lblAviso.Text = s.TextoAvisoMods;
                lblCaminho.Text = s.TextoCaminhoJogo;
                lblUploadStatus.Text = s.EnviandoLog ? s.StatusEnvioLog : (s.Ocupado ? "Processando operação..." : "");

                // Botões do rodapé da sidebar (nunca ficam cinzas)
                btnAcesso.Text = s.AcessoAtual == TipoAcesso.Admin ? "Sair do ADM"
                    : (s.AcessoAtual == TipoAcesso.Beta ? "Sair do Beta" : "Acesso ADM / Beta");
                btnAcesso.FillColor = s.AcessoAtual == TipoAcesso.Admin ? Color.FromArgb(62, 42, 16)
                    : (s.AcessoAtual == TipoAcesso.Beta ? Color.FromArgb(46, 28, 72) : Color.FromArgb(30, 26, 48));
                btnAcesso.BorderColor = s.AcessoAtual == TipoAcesso.Admin ? AccentAmber
                    : (s.AcessoAtual == TipoAcesso.Beta ? AccentViolet : Color.FromArgb(76, 62, 128));
                btnAcesso.Invalidate();

                btnInst.Text = s.InstaladorDesatualizado ? "Atualizar Launcher!" : "Atualizar Launcher";
                btnInst.FillColor = s.InstaladorDesatualizado ? AccentCrimson : Color.FromArgb(26, 31, 43);
                btnInst.BorderColor = s.InstaladorDesatualizado ? Color.FromArgb(248, 113, 113) : BorderCard;
                btnInst.Invalidate();

                // Botões fixos de Abrir / Fechar jogo (sempre coloridos e clicáveis)
                btnPlay.Text = s.JogoAberto ? "●   R.E.P.O. JÁ ESTÁ ABERTO"
                    : (s.JogoAbrindo ? "⏳   ABRINDO R.E.P.O...." : "▶   ABRIR R.E.P.O. PELA STEAM");
                btnPlay.FillColor = s.JogoAberto ? Color.FromArgb(20, 83, 45) : AccentIndigo;
                btnPlay.Invalidate();

                btnKill.Text = s.JogoAberto ? "Fechar R.E.P.O. (Aberto)" : "Fechar R.E.P.O.";
                btnKill.FillColor = s.JogoAberto ? AccentCrimson : Color.FromArgb(52, 20, 24);
                btnKill.Invalidate();

                // Card de Status + Badge de modo
                lblStatusMod.Text = s.TextoStatusMod;
                lblStatusVer.Text = s.TextoStatusVersao;
                lblStatusBak.Text = s.TextoStatusBackup;
                lblStatusAdm.Visible = s.ModoAdmin;
                lblStatusAdm.Text = s.TextoStatusServidor;
                lblStatusAdm.ForeColor = s.ModoPublicoAtivo ? Color.FromArgb(45, 212, 191) : Color.FromArgb(147, 197, 253);

                if (s.ModoPublicoAtivo && s.CanalBeta)
                {
                    lblBadgeCanal.Text = "BETA • PÚBLICO";
                    lblBadgeCanal.BackColor = Color.FromArgb(24, 58, 66);
                    lblBadgeCanal.ForeColor = Color.FromArgb(94, 234, 212);
                    pnlStatusBar.BackColor = AccentTeal;
                }
                else if (s.ModoPublicoAtivo)
                {
                    lblBadgeCanal.Text = "PÚBLICO";
                    lblBadgeCanal.BackColor = Color.FromArgb(19, 62, 60);
                    lblBadgeCanal.ForeColor = Color.FromArgb(94, 234, 212);
                    pnlStatusBar.BackColor = AccentTeal;
                }
                else if (s.CanalBeta)
                {
                    lblBadgeCanal.Text = "BETA";
                    lblBadgeCanal.BackColor = Color.FromArgb(52, 30, 88);
                    lblBadgeCanal.ForeColor = Color.FromArgb(216, 180, 254);
                    pnlStatusBar.BackColor = AccentViolet;
                }
                else
                {
                    lblBadgeCanal.Text = "ESTÁVEL";
                    lblBadgeCanal.BackColor = Color.FromArgb(24, 46, 78);
                    lblBadgeCanal.ForeColor = Color.FromArgb(147, 197, 253);
                    pnlStatusBar.BackColor = s.MostrarAvisoMods ? AccentAmber : (s.PluginsOk ? AccentEmerald : AccentCrimson);
                }

                // Ações principais
                btnHab.Text = s.TextoBtnHabilitar; btnHab.Invalidate();
                btnAtu.Text = s.TextoBtnAtualizar; btnAtu.Invalidate();

                btnDesNoob.Text = s.TextoBtnDesabilitarNoob;
                btnDesNoob.IsSelected = s.ModoPublicoAtivo;
                btnDesNoob.ShowActiveBadge = s.ModoPublicoAtivo;
                btnDesNoob.SelectedAccentColor = AccentTeal;
                btnDesNoob.FillColor = s.ModoPublicoAtivo ? Color.FromArgb(16, 56, 56) : Color.FromArgb(36, 28, 18);
                btnDesNoob.BorderColor = s.ModoPublicoAtivo ? Color.FromArgb(45, 212, 191) : AccentAmber;
                btnDesNoob.Invalidate();

                // Página: Versão e Gráficos
                lblGrafCur.Text = s.TextoGraficoAtual;
                lblGrafDica.Text = s.TextoGraficoDica;
                ConfigurarSelecaoCard(btnGfDes, s.ModoGraficoAtual == ModoGrafico.Desempenho, Color.FromArgb(16, 56, 58));
                ConfigurarSelecaoCard(btnGfOri, s.ModoGraficoAtual == ModoGrafico.Original, Color.FromArgb(22, 42, 74));
                ConfigurarSelecaoCard(btnGfQua, s.ModoGraficoAtual == ModoGrafico.Qualidade, Color.FromArgb(48, 26, 78));

                lblModoCur.Text = s.ModoBetaOuAdmin ? s.TextoModoJogoAtual : "Acesso restrito (faça login Beta ou ADM)";
                lblModoDica.Text = s.ModoBetaOuAdmin ? s.TextoModoJogoDica : "Ao trocar de versão, o instalador valida a versão mais recente e reaproveita o backup local.";
                ConfigurarSelecaoCard(btnMdEst, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Estavel, Color.FromArgb(22, 44, 78));
                ConfigurarSelecaoCard(btnMdBet, s.ModoBetaOuAdmin && s.ModoJogoAtual == ModoJogo.Beta, Color.FromArgb(50, 26, 82));

                // Página: Administração
                chkLau.Checked = s.IgnorarUpdateLauncher;
                chkMod.Checked = s.IgnorarUpdateMods;
                if (s.ModoAdmin) CarregarCamposEstadoTxt(s);

                // Página: Registros e Logs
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
                MessageBox.Show(this, "Cole o link do log (mclo.gs, paste.rs ou dpaste.com) no campo ao lado.", "Link vazio", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            lblLogResumo.Text = "Baixando e analisando log remoto...";
            var res = await LogUploadService.BaixarLogDeUrlAsync(url);
            if (!res.Sucesso)
            {
                lblLogResumo.Text = "Erro: " + res.Erro;
                MessageBox.Show(this, res.Erro, "Não foi possível abrir o log", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show(this, res.Erro, "Log local não encontrado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show(this, "Nenhuma linha carregada no filtro atual para copiar.", "Nada para copiar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                var sb = new StringBuilder();
                foreach (var l in _linhasFiltradas)
                    sb.AppendLine(l.Texto);
                Clipboard.SetText(sb.ToString());
                MessageBox.Show(this, $"{_linhasFiltradas.Count} linha(s) filtrada(s) copiada(s) para o Ctrl+V!", "Copiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Falha ao copiar: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string MontarRtfColorido(List<LinhaAnalisada> linhas)
        {
            // Tabela de cores RTF: 1=BrancoSuave, 2=VermelhoErro, 3=AmbarAviso, 4=CianoMessage, 5=CinzaDebug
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
