using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public class MainForm : Form
    {
        private const int IntervaloVerificacaoMs = 5 * 60 * 1000; // 5 minutos
        private const int IntervaloMonitorJogoMs = 1000;          // 1 segundo
        private const int SegundosCarenciaAberturaJogo = 25;      // Carência enquanto a Steam inicia o REPO.exe
        private const int LarguraClientePadrao = 584;
        private const int AlturaLogPadrao = 144;
        private const int AlturaLogMinima = 72;

        private static readonly Color CorBotaoDesabilitado = Color.FromArgb(168, 173, 182);
        private static readonly Color CorBotaoInstaladorNormal = Color.FromArgb(58, 74, 100);
        private static readonly Color CorBotaoInstaladorDesatualizado = Color.FromArgb(204, 48, 38);
        private static readonly Color CorBotaoAcessoFechado = Color.FromArgb(44, 50, 62);
        private static readonly Color CorBotaoAcessoAdmin = Color.FromArgb(178, 112, 24);
        private static readonly Color CorBotaoAcessoBeta = Color.FromArgb(118, 68, 178);
        private static readonly Color CorBotaoFecharJogo = Color.FromArgb(172, 46, 46);
        private static readonly Color CorGraficoFundo = Color.FromArgb(30, 34, 42);
        private static readonly Color CorGraficoDesempenho = Color.FromArgb(14, 148, 150);
        private static readonly Color CorGraficoOriginal = Color.FromArgb(84, 100, 124);
        private static readonly Color CorGraficoQualidade = Color.FromArgb(142, 68, 173);
        private static readonly Color CorGraficoErro = Color.FromArgb(196, 50, 44);
        private static readonly Color CorCanalFundo = Color.FromArgb(36, 32, 50);
        private static readonly Color CorCanalEstavel = Color.FromArgb(34, 126, 168);
        private static readonly Color CorCanalBeta = Color.FromArgb(124, 68, 186);

        private sealed class PainelRolavel : Panel
        {
            public PainelRolavel()
            {
                DoubleBuffered = true;
            }

            protected override Point ScrollToControl(Control activeControl)
            {
                // Mantém a posição atual de rolagem sem dar saltos automáticos ao focar controles
                return DisplayRectangle.Location;
            }
        }

        private sealed class FiltroRodaMouse : IMessageFilter
        {
            private const int WM_MOUSEWHEEL = 0x020A;
            private readonly MainForm _form;

            public FiltroRodaMouse(MainForm form)
            {
                _form = form;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL || _form.IsDisposed || !_form.Visible)
                    return false;
                if (_form.painelConteudo == null || !_form.painelConteudo.AutoScroll)
                    return false;

                Point ptTela = Cursor.Position;
                if (!_form.painelConteudo.RectangleToScreen(_form.painelConteudo.ClientRectangle).Contains(ptTela))
                    return false;

                // Se o cursor estiver sobre o log, deixa o próprio RichTextBox rolar o texto
                if (_form.txtLog != null && _form.txtLog.Visible &&
                    _form.txtLog.RectangleToScreen(_form.txtLog.ClientRectangle).Contains(ptTela))
                    return false;

                Control alvo = Control.FromHandle(m.HWnd);
                if (alvo == null || alvo.FindForm() != _form)
                    return false;

                int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                int passo = delta > 0 ? -48 : 48;
                int atual = -_form.painelConteudo.AutoScrollPosition.Y;
                int maxScroll = Math.Max(0, _form.painelConteudo.AutoScrollMinSize.Height - _form.painelConteudo.ClientSize.Height);
                int novoY = Math.Max(0, Math.Min(maxScroll, atual + passo));
                if (novoY != atual)
                    _form.painelConteudo.AutoScrollPosition = new Point(0, novoY);

                return true;
            }
        }

        private sealed class FonteModpack
        {
            public bool Sucesso { get; set; }
            public bool EhBeta { get; set; }
            public string RepoGitHub { get; set; }
            public InfoCommitRemoto Commit { get; set; }
            public Dictionary<string, string> Arquivos { get; set; }
            public bool ArvoreTruncada { get; set; }
            public string Erro { get; set; }
        }

        // Controles da interface principal
        private Panel painelTopo;
        private PainelRolavel painelConteudo;
        private FiltroRodaMouse _filtroRodaMouse;
        private Panel painelStatus;
        private Label lblCaminhoJogo;
        private Label lblStatusMod;
        private Label lblStatusVersao;
        private Label lblStatusBackup;
        private Label lblStatusServidor;
        private Label lblAvisoMods;
        private Label lblVersaoCentro;
        private Label lblLogTitulo;
        private Button btnAcesso;
        private Button btnAtualizarInstalador;
        private Button btnAlterarPasta;
        private Button btnHabilitar;
        private Button btnAtualizar;
        private Button btnDesabilitarNoob;
        private Button btnDesabilitarTodos;
        private Button btnAbrirJogo;
        private Button btnFecharJogo;
        private ProgressBar barraProgresso;
        private RichTextBox txtLog;

        // Painel do Modo Gráfico (Desempenho / Original / Qualidade) — visível para todos
        private Panel painelGrafico;
        private Label lblGraficoTitulo;
        private Label lblGraficoAtual;
        private Label lblGraficoDica;
        private Button btnGraficoDesempenho;
        private Button btnGraficoOriginal;
        private Button btnGraficoQualidade;
        private string _assinaturaGrafico;

        // Controles do painel de Canal (Estável / Beta — visível apenas para Beta e ADM)
        private Panel painelBeta;
        private Label lblBetaTitulo;
        private Label lblBetaAtual;
        private Label lblBetaDica;
        private Button btnCanalEstavel;
        private Button btnCanalBeta;
        private string _assinaturaCanal;

        // Controles exclusivos do painel ADM
        private Panel painelAdmin;
        private CheckBox chkIgnorarUpdateLauncher;
        private CheckBox chkIgnorarUpdateMods;
        private Button btnAdminCarimbarSync;
        private Button btnAdminWhitelist;
        private Button btnAdminListaPublico;
        private Button btnAdminPromoverBetaEstavel;

        // Timers
        private Timer _timerVerificacaoPeriodica;
        private Timer _timerMonitorJogo;

        // Estado atual
        private readonly string[] _argsInicio;
        private string _pastaJogo;
        private FonteModpack _fonteCanalAtivo;
        private InfoCommitRemoto _ultimoCommitInstalador;
        private InfoInstaladorRemoto _instaladorRemoto;
        private string _repoInstaladorRemoto = AppConfig.GitHubRepo;
        private string _shaExeLocal;
        private bool _instaladorDesatualizado;
        private TipoAcesso _acessoAtual = TipoAcesso.Nenhum;
        private bool _ignorarUpdateLauncher;
        private bool _ignorarUpdateMods;
        private bool _ocupado;
        private bool _verificandoPeriodicamente;
        private bool _jogoAberto;
        private DateTime _abrindoJogoAteUtc = DateTime.MinValue;
        private int _divergenciasDiscoAtuais = -1;

        private bool ModoAdmin => _acessoAtual == TipoAcesso.Admin;
        private bool ModoBetaOuAdmin => _acessoAtual == TipoAcesso.Admin || _acessoAtual == TipoAcesso.Beta;

        public MainForm(string[] args)
        {
            _argsInicio = args ?? new string[0];
            MontarInterface();
            _filtroRodaMouse = new FiltroRodaMouse(this);
            Application.AddMessageFilter(_filtroRodaMouse);
            ConfigurarTimers();
            Shown += async (s, e) => await InicializarAsync();
        }

        private void ConfigurarTimers()
        {
            _timerVerificacaoPeriodica = new Timer { Interval = IntervaloVerificacaoMs };
            _timerVerificacaoPeriodica.Tick += async (s, e) => await VerificacaoPeriodicaAsync();

            _timerMonitorJogo = new Timer { Interval = IntervaloMonitorJogoMs };
            _timerMonitorJogo.Tick += (s, e) => AtualizarEstadoJogoAberto();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_filtroRodaMouse != null)
            {
                Application.RemoveMessageFilter(_filtroRodaMouse);
                _filtroRodaMouse = null;
            }
            if (_timerVerificacaoPeriodica != null)
            {
                _timerVerificacaoPeriodica.Stop();
                _timerVerificacaoPeriodica.Dispose();
            }
            if (_timerMonitorJogo != null)
            {
                _timerMonitorJogo.Stop();
                _timerMonitorJogo.Dispose();
            }
            base.OnFormClosed(e);
        }

        private void MontarInterface()
        {
            Text = "Gerenciador de Mods - R.E.P.O. (NoobSupremo)";
            ClientSize = new Size(584, 650);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Segoe UI", 9.5F);

            try
            {
                Icon iconeExe = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (iconeExe != null) Icon = iconeExe;
            }
            catch { }

            // Cabeçalho fixo no topo
            painelTopo = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                Size = new Size(LarguraClientePadrao, 76),
                BackColor = Color.FromArgb(30, 34, 42)
            };

            var lblTitulo = new Label
            {
                Text = "Mods R.E.P.O. - NoobSupremo",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 10)
            };

            // Botão discreto de ADM / Beta no canto superior direito
            btnAcesso = CriarBotaoAcao(
                "ADM / Beta",
                new Point(474, 9),
                new Size(94, 22),
                CorBotaoAcessoFechado,
                new Font("Segoe UI", 7.5F, FontStyle.Bold)
            );
            btnAcesso.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAcesso.Click += async (s, e) => await AlternarAcessoAsync();

            lblCaminhoJogo = new Label
            {
                Text = "Procurando a pasta do jogo...",
                ForeColor = Color.FromArgb(190, 198, 210),
                Font = new Font("Segoe UI", 8.5F),
                AutoEllipsis = true,
                Size = new Size(440, 20),
                Location = new Point(17, 42),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            btnAlterarPasta = CriarBotaoAcao(
                "Alterar Pasta",
                new Point(468, 37),
                new Size(100, 26),
                Color.FromArgb(52, 58, 70),
                new Font("Segoe UI", 8.5F)
            );
            btnAlterarPasta.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAlterarPasta.Click += async (s, e) => await SelecionarPastaManualAsync();

            painelTopo.Controls.Add(lblTitulo);
            painelTopo.Controls.Add(btnAcesso);
            painelTopo.Controls.Add(lblCaminhoJogo);
            painelTopo.Controls.Add(btnAlterarPasta);

            // Área principal abaixo do cabeçalho (ativa barra de rolagem vertical automaticamente se exceder a tela)
            painelConteudo = new PainelRolavel
            {
                Dock = DockStyle.Fill,
                BackColor = BackColor,
                AutoScroll = false
            };
            painelConteudo.VerticalScroll.SmallChange = 24;
            painelConteudo.VerticalScroll.LargeChange = 96;

            // Cartão de Status dos Mods
            painelStatus = new Panel
            {
                Location = new Point(16, 10),
                Size = new Size(552, 86),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            lblStatusMod = new Label
            {
                Text = "Estado Atual: Verificando...",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 8)
            };

            lblStatusVersao = new Label
            {
                Text = "Modpack: Consultando GitHub...",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(70, 75, 85),
                AutoSize = true,
                Location = new Point(12, 34)
            };

            lblStatusBackup = new Label
            {
                Text = "Mods Pessoais: Verificando...",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(100, 105, 115),
                AutoSize = true,
                Location = new Point(12, 58)
            };

            // Linha de status Público / Privado (exibida apenas no Modo ADM)
            lblStatusServidor = new Label
            {
                Text = "Servidor (ADM): Verificando...",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 125, 118),
                AutoSize = true,
                Location = new Point(12, 81),
                Visible = false
            };

            painelStatus.Controls.Add(lblStatusMod);
            painelStatus.Controls.Add(lblStatusVersao);
            painelStatus.Controls.Add(lblStatusBackup);
            painelStatus.Controls.Add(lblStatusServidor);

            // Faixa vermelha central de aviso quando os mods estão desatualizados (não bloqueia nada)
            lblAvisoMods = new Label
            {
                Text = "MODS DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar.",
                Location = new Point(16, 178),
                Size = new Size(552, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(204, 48, 38),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Visible = false
            };

            // Versão centralizada
            lblVersaoCentro = new Label
            {
                Text = "— Versão v" + AppConfig.VersaoApp + " —",
                Location = new Point(16, 182),
                Size = new Size(552, 20),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(65, 75, 92)
            };

            // Botão centralizado para atualizar o instalador
            int larguraBtnInst = 290;
            btnAtualizarInstalador = CriarBotaoAcao(
                "Atualizar Instalador",
                new Point((LarguraClientePadrao - larguraBtnInst) / 2, 208),
                new Size(larguraBtnInst, 34),
                CorBotaoInstaladorNormal,
                new Font("Segoe UI", 9F, FontStyle.Bold)
            );
            btnAtualizarInstalador.Click += async (s, e) => await ExecutarComTravaAsync(AtualizarInstaladorAsync);

            // Linha 1 de Botões
            btnHabilitar = CriarBotaoAcao(
                "Habilitar ModPack\nAtiva e atualiza os mods",
                new Point(16, 252),
                new Size(270, 52),
                Color.FromArgb(34, 139, 76)
            );
            btnHabilitar.Click += async (s, e) => await ExecutarComTravaAsync(HabilitarModsAsync);

            btnAtualizar = CriarBotaoAcao(
                "Baixar / Atualizar (mods)\nVerifica mudanças no pacote",
                new Point(298, 252),
                new Size(270, 52),
                Color.FromArgb(37, 110, 196)
            );
            btnAtualizar.Click += async (s, e) => await ExecutarComTravaAsync(VerificarEAtualizarAsync);

            // Linha 2 de Botões
            btnDesabilitarNoob = CriarBotaoAcao(
                "Desabilitar só ModPack\nDeixa seus mods pessoais ativos",
                new Point(16, 314),
                new Size(270, 52),
                Color.FromArgb(204, 122, 25)
            );
            btnDesabilitarNoob.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarApenasNoobSupremoAsync);

            btnDesabilitarTodos = CriarBotaoAcao(
                "Desabilitar TODOS os Mods\nRemove tudo (jogo 100% original)",
                new Point(298, 314),
                new Size(270, 52),
                Color.FromArgb(196, 68, 58)
            );
            btnDesabilitarTodos.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarTodosModsAsync);

            // Painel do Modo Gráfico: 3 botões grandes e um selo sempre mostrando o modo atual
            painelGrafico = new Panel
            {
                Location = new Point(16, 376),
                Size = new Size(552, 116),
                BackColor = CorGraficoFundo,
                BorderStyle = BorderStyle.FixedSingle
            };

            lblGraficoTitulo = new Label
            {
                Text = "MODO GRÁFICO DO JOGO",
                ForeColor = Color.FromArgb(255, 206, 94),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(10, 8)
            };

            lblGraficoAtual = new Label
            {
                Text = "MODO ATUAL: ...",
                ForeColor = Color.White,
                BackColor = CorGraficoOriginal,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(250, 22),
                Location = new Point(290, 6)
            };

            btnGraficoDesempenho = CriarBotaoAcao(
                "DESEMPENHO\nMais FPS, visual leve",
                new Point(10, 34),
                new Size(172, 52),
                CorGraficoDesempenho,
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnGraficoDesempenho.Click += async (s, e) => await ExecutarComTravaAsync(() => AplicarModoGraficoAsync(ModoGrafico.Desempenho));

            btnGraficoOriginal = CriarBotaoAcao(
                "ORIGINAL\nVisual padrão do jogo",
                new Point(190, 34),
                new Size(172, 52),
                CorGraficoOriginal,
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnGraficoOriginal.Click += async (s, e) => await ExecutarComTravaAsync(() => AplicarModoGraficoAsync(ModoGrafico.Original));

            btnGraficoQualidade = CriarBotaoAcao(
                "QUALIDADE\nVisual mais bonito",
                new Point(370, 34),
                new Size(172, 52),
                CorGraficoQualidade,
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnGraficoQualidade.Click += async (s, e) => await ExecutarComTravaAsync(() => AplicarModoGraficoAsync(ModoGrafico.Qualidade));

            lblGraficoDica = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(190, 198, 210),
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true,
                Size = new Size(532, 18),
                Location = new Point(10, 92)
            };

            painelGrafico.Controls.Add(lblGraficoTitulo);
            painelGrafico.Controls.Add(lblGraficoAtual);
            painelGrafico.Controls.Add(btnGraficoDesempenho);
            painelGrafico.Controls.Add(btnGraficoOriginal);
            painelGrafico.Controls.Add(btnGraficoQualidade);
            painelGrafico.Controls.Add(lblGraficoDica);

            // Barra de progresso
            barraProgresso = new ProgressBar
            {
                Location = new Point(16, 378),
                Size = new Size(552, 18),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            // Título do Log
            lblLogTitulo = new Label
            {
                Text = "Registro de ações:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 65, 75),
                AutoSize = true,
                Location = new Point(16, 404)
            };

            // Caixa de Log
            txtLog = new RichTextBox
            {
                Location = new Point(16, 424),
                Size = new Size(552, 144),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(24, 27, 32),
                ForeColor = Color.FromArgb(225, 230, 238),
                Font = new Font("Consolas", 9F),
                DetectUrls = false
            };

            // Botões Abrir / Fechar Jogo
            btnAbrirJogo = CriarBotaoAcao(
                "Abrir R.E.P.O. pela Steam",
                new Point(16, 578),
                new Size(364, 34),
                Color.FromArgb(46, 52, 64),
                new Font("Segoe UI", 9.5F, FontStyle.Bold)
            );
            btnAbrirJogo.Click += async (s, e) => await AbrirJogoSteamAsync();

            btnFecharJogo = CriarBotaoAcao(
                "Fechar R.E.P.O.",
                new Point(390, 578),
                new Size(178, 34),
                CorBotaoFecharJogo,
                new Font("Segoe UI", 9F, FontStyle.Bold)
            );
            btnFecharJogo.Click += (s, e) => FecharJogo();

            // Painel do Canal do ModPack (Estável / Beta — exibido apenas para quem fez login como Beta ou ADM)
            painelBeta = new Panel
            {
                Location = new Point(16, 502),
                Size = new Size(552, 116),
                BackColor = CorCanalFundo,
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            lblBetaTitulo = new Label
            {
                Text = "CANAL DO MODPACK",
                ForeColor = Color.FromArgb(212, 184, 255),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(10, 8)
            };

            lblBetaAtual = new Label
            {
                Text = "CANAL ATUAL: ...",
                ForeColor = Color.White,
                BackColor = CorCanalEstavel,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(250, 22),
                Location = new Point(290, 6)
            };

            btnCanalEstavel = CriarBotaoAcao(
                "ESTÁVEL\nVersão oficial do grupo",
                new Point(10, 34),
                new Size(262, 52),
                CorCanalEstavel,
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnCanalEstavel.Click += async (s, e) => await ExecutarComTravaAsync(() => SelecionarCanalAsync(paraBeta: false));

            btnCanalBeta = CriarBotaoAcao(
                "BETA\nVersão de testes",
                new Point(280, 34),
                new Size(262, 52),
                CorCanalBeta,
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnCanalBeta.Click += async (s, e) => await ExecutarComTravaAsync(() => SelecionarCanalAsync(paraBeta: true));

            lblBetaDica = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(190, 198, 210),
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true,
                Size = new Size(532, 18),
                Location = new Point(10, 92)
            };

            painelBeta.Controls.Add(lblBetaTitulo);
            painelBeta.Controls.Add(lblBetaAtual);
            painelBeta.Controls.Add(btnCanalEstavel);
            painelBeta.Controls.Add(btnCanalBeta);
            painelBeta.Controls.Add(lblBetaDica);

            // Painel Exclusivo ADM (oculto por padrão)
            painelAdmin = new Panel
            {
                Location = new Point(16, 716),
                Size = new Size(552, 154),
                BackColor = Color.FromArgb(34, 38, 48),
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            var lblAdminTitulo = new Label
            {
                Text = "PAINEL ADMINISTRADOR (HOST)",
                ForeColor = Color.FromArgb(255, 206, 94),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 8)
            };

            // Ambas as caixinhas iniciam DESMARCADAS por padrão
            chkIgnorarUpdateLauncher = new CheckBox
            {
                Text = "Ignorar update do launcher",
                ForeColor = Color.FromArgb(220, 226, 236),
                Font = new Font("Segoe UI", 8.5F),
                AutoSize = true,
                Location = new Point(12, 29),
                Checked = false
            };
            chkIgnorarUpdateLauncher.CheckedChanged += (s, e) =>
            {
                _ignorarUpdateLauncher = chkIgnorarUpdateLauncher.Checked;
                if (ModoAdmin)
                {
                    Log("ADM", _ignorarUpdateLauncher
                        ? "Trava de atualização do launcher ignorada (somente aviso)."
                        : "Trava de atualização do launcher reativada.", Color.Gold);
                    DefinirControlesAtivos(!_ocupado);
                }
            };

            chkIgnorarUpdateMods = new CheckBox
            {
                Text = "Ignorar update dos mods",
                ForeColor = Color.FromArgb(220, 226, 236),
                Font = new Font("Segoe UI", 8.5F),
                AutoSize = true,
                Location = new Point(230, 29),
                Checked = false
            };
            chkIgnorarUpdateMods.CheckedChanged += (s, e) =>
            {
                _ignorarUpdateMods = chkIgnorarUpdateMods.Checked;
                if (ModoAdmin)
                {
                    Log("ADM", _ignorarUpdateMods
                        ? "Atualização automática e aviso de update de mods ignorados no Modo ADM."
                        : "Atualização e aviso de update de mods reativados.", Color.Gold);
                    AtualizarPainelStatus();
                }
            };

            btnAdminCarimbarSync = CriarBotaoAcao(
                "Carimbar net_sync.dat\nAssina sem baixar nada",
                new Point(10, 54),
                new Size(172, 46),
                Color.FromArgb(108, 72, 168),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminCarimbarSync.Click += async (s, e) => await ExecutarComTravaAsync(CarimbarNetSyncAdminAsync);

            btnAdminWhitelist = CriarBotaoAcao(
                "Abrir ModsPermitidos.cfg\nWhitelist de mods extras",
                new Point(190, 54),
                new Size(172, 46),
                Color.FromArgb(84, 96, 114),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminWhitelist.Click += (s, e) => AbrirEditarWhitelistHost();

            btnAdminListaPublico = CriarBotaoAcao(
                "Abrir Publico.txt\nMods confirmados p/ Público",
                new Point(370, 54),
                new Size(172, 46),
                Color.FromArgb(20, 125, 118),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminListaPublico.Click += (s, e) => AbrirEditarListaPublico();

            btnAdminPromoverBetaEstavel = CriarBotaoAcao(
                "Promover Beta -> Estável (Git)  |  Baixa do GitHub Beta, aplica diff e faz commit/push",
                new Point(10, 108),
                new Size(532, 36),
                Color.FromArgb(24, 134, 92),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminPromoverBetaEstavel.Click += async (s, e) => await ExecutarComTravaAsync(PromoverBetaParaEstavelGitAsync);

            painelAdmin.Controls.Add(lblAdminTitulo);
            painelAdmin.Controls.Add(chkIgnorarUpdateLauncher);
            painelAdmin.Controls.Add(chkIgnorarUpdateMods);
            painelAdmin.Controls.Add(btnAdminCarimbarSync);
            painelAdmin.Controls.Add(btnAdminWhitelist);
            painelAdmin.Controls.Add(btnAdminListaPublico);
            painelAdmin.Controls.Add(btnAdminPromoverBetaEstavel);

            painelConteudo.Controls.Add(painelStatus);
            painelConteudo.Controls.Add(lblAvisoMods);
            painelConteudo.Controls.Add(lblVersaoCentro);
            painelConteudo.Controls.Add(btnAtualizarInstalador);
            painelConteudo.Controls.Add(btnHabilitar);
            painelConteudo.Controls.Add(btnAtualizar);
            painelConteudo.Controls.Add(btnDesabilitarNoob);
            painelConteudo.Controls.Add(btnDesabilitarTodos);
            painelConteudo.Controls.Add(painelGrafico);
            painelConteudo.Controls.Add(painelBeta);
            painelConteudo.Controls.Add(barraProgresso);
            painelConteudo.Controls.Add(lblLogTitulo);
            painelConteudo.Controls.Add(txtLog);
            painelConteudo.Controls.Add(btnAbrirJogo);
            painelConteudo.Controls.Add(btnFecharJogo);
            painelConteudo.Controls.Add(painelAdmin);

            // Ordem de Dock no WinForms: Fill primeiro, Top depois (assim painelTopo ocupa o topo e painelConteudo preenche o restante)
            Controls.Add(painelConteudo);
            Controls.Add(painelTopo);

            AtualizarPainelGrafico();
            AtualizarPainelCanal();
            AtualizarLayoutJanela();
        }

        private void AtualizarLayoutJanela(bool centralizarNaTela = false)
        {
            if (IsDisposed || Disposing) return;

            SuspendLayout();
            painelConteudo.SuspendLayout();
            try
            {
                bool mostrarAvisoMods = ModsEstaoDesatualizados() && !(ModoAdmin && _ignorarUpdateMods);
                if (mostrarAvisoMods)
                {
                    bool ehBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
                    if (ehBeta)
                    {
                        lblAvisoMods.Text = ModoBetaOuAdmin
                            ? "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar o Beta."
                            : "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para voltar ao Estável.";
                    }
                    else
                    {
                        lblAvisoMods.Text = "MODS DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar.";
                    }
                }

                lblStatusServidor.Visible = ModoAdmin;
                int alturaStatus = ModoAdmin ? 106 : 84;
                painelStatus.Height = alturaStatus;
                lblAvisoMods.Visible = mostrarAvisoMods;
                painelBeta.Visible = ModoBetaOuAdmin;
                painelAdmin.Visible = ModoAdmin;

                // Calcula a altura lógica antes de posicionar para decidir se precisa de barra de rolagem vertical
                int topoLogCalculado = 10 + alturaStatus + 6
                    + (mostrarAvisoMods ? lblAvisoMods.Height + 6 : 0)
                    + lblVersaoCentro.Height + 6
                    + btnAtualizarInstalador.Height + 10
                    + btnHabilitar.Height + 10
                    + btnDesabilitarNoob.Height + 12
                    + painelGrafico.Height + 10
                    + (ModoBetaOuAdmin ? painelBeta.Height + 10 : 0)
                    + barraProgresso.Height + 8
                    + 20;

                int alturaAbaixoLog = 10 + btnAbrirJogo.Height + 10
                    + (ModoAdmin ? painelAdmin.Height + 10 : 0);

                Rectangle areaUtil = ObterAreaUtilTelaAtual();
                int bordaVertical = IsHandleCreated ? Math.Max(0, Height - ClientSize.Height) : 39;
                int maxClientHeight = Math.Max(420, areaUtil.Height - bordaVertical - 20);
                int maxConteudoHeight = Math.Max(240, maxClientHeight - painelTopo.Height);

                int espacoDisponivelLog = maxConteudoHeight - topoLogCalculado - alturaAbaixoLog;
                bool precisaScroll = espacoDisponivelLog < AlturaLogMinima;

                // Se cabe sem scroll, ajusta só o log entre AlturaLogMinima e AlturaLogPadrao;
                // se ultrapassa a tela, trava a janela em maxClientHeight e ativa barra de rolagem mantendo o log confortável.
                int alturaLogAlvo = precisaScroll
                    ? AlturaLogPadrao
                    : Math.Max(AlturaLogMinima, Math.Min(AlturaLogPadrao, espacoDisponivelLog));

                if (txtLog.Height != alturaLogAlvo)
                    txtLog.Height = alturaLogAlvo;

                // Se estava com scroll e deixou de precisar, zera antes de posicionar
                if (!precisaScroll && painelConteudo.AutoScroll)
                {
                    painelConteudo.AutoScrollPosition = Point.Empty;
                    painelConteudo.AutoScroll = false;
                    painelConteudo.AutoScrollMinSize = Size.Empty;
                }

                // Quando o scroll já está ativo, compensa AutoScrollPosition.Y para reposicionar sem piscar nem perder o scroll
                int offsetY = (precisaScroll && painelConteudo.AutoScroll) ? painelConteudo.AutoScrollPosition.Y : 0;

                int y = 10;
                painelStatus.Top = y + offsetY;
                y += alturaStatus + 6;

                if (mostrarAvisoMods)
                {
                    lblAvisoMods.Top = y + offsetY;
                    y += lblAvisoMods.Height + 6;
                }

                lblVersaoCentro.Top = y + offsetY;
                y += lblVersaoCentro.Height + 6;

                btnAtualizarInstalador.Top = y + offsetY;
                y += btnAtualizarInstalador.Height + 10;

                btnHabilitar.Top = y + offsetY;
                btnAtualizar.Top = y + offsetY;
                y += btnHabilitar.Height + 10;

                btnDesabilitarNoob.Top = y + offsetY;
                btnDesabilitarTodos.Top = y + offsetY;
                y += btnDesabilitarNoob.Height + 12;

                painelGrafico.Top = y + offsetY;
                y += painelGrafico.Height + 10;

                if (ModoBetaOuAdmin)
                {
                    painelBeta.Top = y + offsetY;
                    y += painelBeta.Height + 10;
                }

                barraProgresso.Top = y + offsetY;
                y += barraProgresso.Height + 8;

                lblLogTitulo.Top = y + offsetY;
                y += 20;

                txtLog.Top = y + offsetY;
                y += txtLog.Height + 10;

                btnAbrirJogo.Top = y + offsetY;
                btnFecharJogo.Top = y + offsetY;
                y += btnAbrirJogo.Height + 10;

                if (ModoAdmin)
                {
                    painelAdmin.Top = y + offsetY;
                    y += painelAdmin.Height + 10;
                }

                int alturaConteudoTotal = y;
                int alturaJanelaAlvo = precisaScroll
                    ? maxClientHeight
                    : Math.Min(maxClientHeight, painelTopo.Height + alturaConteudoTotal);
                int larguraJanelaAlvo = precisaScroll
                    ? LarguraClientePadrao + SystemInformation.VerticalScrollBarWidth
                    : LarguraClientePadrao;

                if (ClientSize.Width != larguraJanelaAlvo || ClientSize.Height != alturaJanelaAlvo)
                    ClientSize = new Size(larguraJanelaAlvo, alturaJanelaAlvo);

                if (precisaScroll)
                {
                    painelConteudo.HorizontalScroll.Enabled = false;
                    painelConteudo.HorizontalScroll.Visible = false;
                    if (painelConteudo.AutoScrollMinSize.Height != alturaConteudoTotal || painelConteudo.AutoScrollMinSize.Width != 0)
                        painelConteudo.AutoScrollMinSize = new Size(0, alturaConteudoTotal);
                    if (!painelConteudo.AutoScroll)
                        painelConteudo.AutoScroll = true;
                }
            }
            finally
            {
                painelConteudo.ResumeLayout(true);
                ResumeLayout(true);
            }

            if (IsHandleCreated)
                AjustarPosicaoDentroDaTela(centralizarNaTela);
        }

        private Rectangle ObterAreaUtilTelaAtual()
        {
            try
            {
                Screen tela = IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen;
                if (tela != null && tela.WorkingArea.Width > 0 && tela.WorkingArea.Height > 0)
                    return tela.WorkingArea;
            }
            catch { }

            return Screen.PrimaryScreen.WorkingArea;
        }

        private void AjustarPosicaoDentroDaTela(bool centralizar)
        {
            if (IsDisposed || Disposing || WindowState == FormWindowState.Minimized)
                return;

            Rectangle areaUtil = ObterAreaUtilTelaAtual();
            const int margem = 8;

            int novoLeft = Left;
            int novoTop = Top;

            if (centralizar)
            {
                novoLeft = areaUtil.Left + Math.Max(0, (areaUtil.Width - Width) / 2);
                novoTop = areaUtil.Top + Math.Max(0, (areaUtil.Height - Height) / 2);
            }
            else
            {
                if (novoLeft + Width > areaUtil.Right - margem)
                    novoLeft = areaUtil.Right - Width - margem;
                if (novoLeft < areaUtil.Left + margem)
                    novoLeft = areaUtil.Left + margem;

                if (novoTop + Height > areaUtil.Bottom - margem)
                    novoTop = areaUtil.Bottom - Height - margem;
                if (novoTop < areaUtil.Top + margem)
                    novoTop = areaUtil.Top + margem;
            }

            if (novoLeft != Left || novoTop != Top)
                Location = new Point(novoLeft, novoTop);
        }

        private Button CriarBotaoAcao(string texto, Point local, Size tamanho, Color corFundo, Font fonte = null)
        {
            var btn = new Button
            {
                Text = texto,
                Location = local,
                Size = tamanho,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = corFundo,
                ForeColor = Color.White,
                Font = fonte ?? new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Tag = corFundo
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        // ============================================================
        // ACESSO UNIFICADO ADM / BETA (LOGIN PERSISTENTE E LOGOUT)
        // ============================================================
        private void AplicarVisualAcesso(TipoAcesso acesso)
        {
            _acessoAtual = acesso;

            if (acesso == TipoAcesso.Admin)
            {
                btnAcesso.Text = "Sair ADM";
                btnAcesso.Tag = CorBotaoAcessoAdmin;
                btnAcesso.BackColor = CorBotaoAcessoAdmin;
                btnHabilitar.Text = "Habilitar ModPack (ADM)\nAtiva todos (até privados) e atualiza";
                btnAtualizar.Text = "Baixar / Atualizar (ADM)\nPreserva configs e mods extras";
                btnDesabilitarNoob.Text = "Desabilitar só ModPack (Público)\nMantém só mods de Publico.txt";
            }
            else if (acesso == TipoAcesso.Beta)
            {
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                chkIgnorarUpdateLauncher.Checked = false;
                chkIgnorarUpdateMods.Checked = false;

                btnAcesso.Text = "Sair Beta";
                btnAcesso.Tag = CorBotaoAcessoBeta;
                btnAcesso.BackColor = CorBotaoAcessoBeta;
                btnHabilitar.Text = "Habilitar ModPack\nAtiva e atualiza os mods";
                btnAtualizar.Text = "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
                btnDesabilitarNoob.Text = "Desabilitar só ModPack\nDeixa seus mods pessoais ativos";
            }
            else
            {
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                chkIgnorarUpdateLauncher.Checked = false;
                chkIgnorarUpdateMods.Checked = false;

                btnAcesso.Text = "ADM / Beta";
                btnAcesso.Tag = CorBotaoAcessoFechado;
                btnAcesso.BackColor = CorBotaoAcessoFechado;
                btnHabilitar.Text = "Habilitar ModPack\nAtiva e atualiza os mods";
                btnAtualizar.Text = "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
                btnDesabilitarNoob.Text = "Desabilitar só ModPack\nDeixa seus mods pessoais ativos";
            }

            _assinaturaCanal = null;
            AtualizarPainelStatus();
            AtualizarLayoutJanela();
            DefinirControlesAtivos(!_ocupado);
        }

        private async Task AlternarAcessoAsync()
        {
            if (_ocupado) return;

            if (_acessoAtual != TipoAcesso.Nenhum)
            {
                string perfil = ModoAdmin ? "Administrador (ADM)" : "Beta Tester";
                bool betaAtivo = GameStorageService.CanalAtualEhBeta(_pastaJogo);
                string avisoExtra = betaAtivo
                    ? "\n\nObservação: o canal BETA continuará ativo na pasta do jogo até você clicar em 'Baixar / Atualizar' (ou fazer login novamente e trocar para Estável)."
                    : "";

                var resp = MessageBox.Show(
                    $"Deseja sair do modo {perfil}?{avisoExtra}",
                    "Sair do acesso",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (resp != DialogResult.Yes)
                    return;

                AppConfig.RemoverTodasSessoes();
                AplicarVisualAcesso(TipoAcesso.Nenhum);
                Log("INFO", $"Sessão de {perfil} encerrada (deslogado).", Color.Silver);
                return;
            }

            string digitada = SolicitarSenhaAcesso();
            if (digitada == null) return;

            if (AppConfig.ValidarSenhaAdmin(digitada))
            {
                AppConfig.SalvarSessaoAdmin();
                AplicarVisualAcesso(TipoAcesso.Admin);
                Log("ADM", "Modo Administrador (ADM + Beta) DESBLOQUEADO e salvo neste PC.", Color.Gold);
                await ExecutarComTravaAsync(async () =>
                {
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await TentarAutoCarimbarAdminAsync();
                    AtualizarPainelStatus();
                });
                return;
            }

            if (AppConfig.ValidarSenhaBeta(digitada))
            {
                AppConfig.SalvarSessaoBeta();
                AplicarVisualAcesso(TipoAcesso.Beta);
                Log("BETA", "Modo Beta Tester DESBLOQUEADO e salvo neste PC.", Color.Plum);
                await ExecutarComTravaAsync(async () =>
                {
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    AtualizarPainelStatus();
                });
                return;
            }

            Log("AVISO", "Senha incorreta.", Color.Salmon);
            MessageBox.Show("Senha incorreta para acesso ADM ou Beta.", "Acesso negado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private string SolicitarSenhaAcesso()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Acesso ADM / Beta";
                dlg.ClientSize = new Size(310, 128);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.FromArgb(245, 246, 248);
                dlg.Font = new Font("Segoe UI", 9.5F);

                var lbl = new Label
                {
                    Text = "Digite a senha de ADM ou Beta:",
                    AutoSize = true,
                    Location = new Point(14, 14)
                };

                var txt = new TextBox
                {
                    Location = new Point(14, 38),
                    Size = new Size(282, 24),
                    UseSystemPasswordChar = true
                };

                var btnOk = new Button
                {
                    Text = "Entrar",
                    DialogResult = DialogResult.OK,
                    Location = new Point(136, 78),
                    Size = new Size(76, 28)
                };

                var btnCancelar = new Button
                {
                    Text = "Cancelar",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(220, 78),
                    Size = new Size(76, 28)
                };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancelar);
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancelar;
                dlg.Shown += (s, e) => txt.Focus();

                return dlg.ShowDialog(this) == DialogResult.OK ? txt.Text : null;
            }
        }

        // ============================================================
        // RESOLUÇÃO DA FONTE DO MODPACK (GITHUB ESTÁVEL OU BETA)
        // ============================================================
        private async Task<FonteModpack> ObterFonteModpackAsync(bool paraBeta, bool silencioso = false)
        {
            string repoAlvo = paraBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;
            string branchAlvo = paraBeta ? AppConfig.GitHubBranchBeta : AppConfig.GitHubBranch;

            if (!silencioso)
                Log("INFO", paraBeta ? "Consultando repositório BETA no GitHub..." : "Consultando repositório Estável no GitHub...", Color.LightSkyBlue);

            var commit = await GitHubService.ConsultarUltimoCommitAsync(repoAlvo, branchAlvo);
            if (!commit.Sucesso)
            {
                return new FonteModpack
                {
                    Sucesso = false,
                    EhBeta = paraBeta,
                    RepoGitHub = repoAlvo,
                    Erro = commit.Erro
                };
            }

            var arvore = await GitHubService.ConsultarArvoreGitHubAsync(
                commit.TreeSha,
                repoAlvo,
                permitirFallbackZip: !silencioso,
                aoAvisoFallback: msg =>
                {
                    if (!silencioso)
                        Log("AVISO", msg, Color.Gold);
                },
                aoProgressoZip: (pct, ind) =>
                {
                    if (!silencioso)
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous);
                });
            if (!arvore.Sucesso || arvore.ArquivosMod.Count == 0)
            {
                return new FonteModpack
                {
                    Sucesso = false,
                    EhBeta = paraBeta,
                    RepoGitHub = repoAlvo,
                    Commit = commit,
                    Erro = arvore.AtingiuLimiteApi
                        ? "Limite temporário de consultas da API do GitHub e falha no modo direto."
                        : "Não foi possível ler a lista de arquivos do repositório no GitHub."
                };
            }

            return new FonteModpack
            {
                Sucesso = true,
                EhBeta = paraBeta,
                RepoGitHub = repoAlvo,
                Commit = commit,
                Arquivos = arvore.ArquivosMod,
                ArvoreTruncada = arvore.Truncada
            };
        }

        // ============================================================
        // ATUALIZAÇÃO NO MODO ADM (USADA POR BAIXAR/ATUALIZAR, HABILITAR E BETA)
        // ============================================================
        private async Task AtualizarModoAdminAsync(
            bool paraBeta,
            bool origemHabilitar,
            FonteModpack fontePreCarregada = null,
            bool trocouDeCanalAgora = false)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            string rotuloCanal = paraBeta ? "BETA" : "ESTÁVEL";
            Log("ADM", $"--- SINCRONIZAR MODPACK {rotuloCanal} (MODO ADM - PRIORIDADE DE CONFIGS) ---", Color.Gold);

            FonteModpack fonte = fontePreCarregada ?? await ObterFonteModpackAsync(paraBeta);
            if (!fonte.Sucesso || fonte.Arquivos == null || fonte.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível consultar os arquivos do canal " + rotuloCanal + ": " + (fonte.Erro ?? "erro desconhecido."), Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonte;

            if (BloquearSeInstaladorDesatualizado()) return;

            bool restaurouDaGaveta = false;
            bool jaEstavaMarcadoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);

            // Se o modpack estiver guardado na gaveta OFF, traz de volta ANTES de criar BepInEx\Admin
            // (evita criar uma pasta BepInEx\Admin solta na raiz vazia que seria confundida com mods pessoais)
            if (!jaEstavaMarcadoNaRaiz &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                restaurouDaGaveta = true;
            }

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));

            var git = fonte.Commit;
            var arquivosOrigem = fonte.Arquivos;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            var paraAplicar = new List<string>();
            var paraRemover = new List<string>();
            int configsExistentesIntactas = 0;
            int inalterados = 0;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            Log("INFO", "Verificando diferenças (configs existentes e mods extras serão 100% preservados)...", Color.LightSkyBlue);

            await Task.Run(() =>
            {
                foreach (var par in arquivosOrigem)
                {
                    string rel = par.Key;
                    string shaOrigem = par.Value;

                    // Regra ADM para BepInEx\config:
                    // Se já existe no PC do admin, NUNCA altera nem sobrescreve. Se for nova, adiciona.
                    if (SyncConfigService.EhItemPastaConfig(rel))
                    {
                        string caminhoCfg = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, rel);
                        if (File.Exists(caminhoCfg))
                        {
                            configsExistentesIntactas++;
                            continue;
                        }

                        paraAplicar.Add(rel);
                        continue;
                    }

                    // Para plugins, assets, patchers e arquivos raiz:
                    // Se o plugin estiver temporariamente em Check Public\Privado, compara e atualiza lá mesmo.
                    string caminhoDisco = SyncConfigService.ResolverCaminhoAdminNoDisco(_pastaJogo, rel, out _);

                    if (!File.Exists(caminhoDisco))
                    {
                        paraAplicar.Add(rel);
                        continue;
                    }

                    string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
                    if (string.Equals(shaDisco, shaOrigem, StringComparison.OrdinalIgnoreCase))
                    {
                        inalterados++;
                    }
                    else
                    {
                        paraAplicar.Add(rel);
                    }
                }

                // Remove apenas itens NÃO-config que faziam parte do manifesto anterior e saíram do repositório
                foreach (var par in manifestoLocal)
                {
                    if (!arquivosOrigem.ContainsKey(par.Key) && !SyncConfigService.EhItemPastaConfig(par.Key))
                        paraRemover.Add(par.Key);
                }
            });

            Log("INFO", $"Resultado ADM ({rotuloCanal}): {paraAplicar.Count} para aplicar/atualizar, {paraRemover.Count} removido(s), {inalterados} inalterado(s), {configsExistentesIntactas} config(s) local(is) protegida(s).", Color.LightSkyBlue);
            if (paraAplicar.Count > 0 && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, arquivosOrigem))
                Log("AVISO", $"Foram detectados {paraAplicar.Count} arquivo(s) no disco com versão diferente da oficial ({rotuloCanal}). Restaurando para a versão correta do canal...", Color.Gold);

            bool nadaParaAlterar = paraAplicar.Count == 0 && paraRemover.Count == 0;

            if (nadaParaAlterar && jaEstavaMarcadoNaRaiz && !restaurouDaGaveta && !trocouDeCanalAgora)
            {
                ResumoSyncAssinado resumoJaOk = null;
                await Task.Run(() =>
                {
                    GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                    SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                    SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosOrigem);
                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    resumoJaOk = SyncConfigService.GerarArquivoSyncAssinado(
                        _pastaJogo,
                        git.CommitSha,
                        git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                        arquivosOrigem);
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string msgOk = origemHabilitar
                    ? $"Os mods do canal {rotuloCanal} já estão habilitados e em dia no Modo ADM!"
                    : $"Os mods do canal {rotuloCanal} já estão na versão mais recente no Modo ADM!";

                Log("OK", msgOk + " Nenhuma alteração necessária.", Color.LightGreen);
                if (resumoJaOk != null && resumoJaOk.Gerado)
                    Log("OK", $"net_sync.dat verificado | Hash={resumoJaOk.PackHash} | DLLs oficiais={resumoJaOk.QuantidadeDlls}.", Color.LightGreen);

                AtualizarPainelStatus();

                MessageBox.Show(
                    msgOk + "\n\nSuas configurações locais e mods extras continuam preservados.",
                    origemHabilitar ? "ModPack já habilitado" : "Mods já atualizados",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return;
            }

            int configsNovas = 0;

            if (paraAplicar.Count > 0)
            {
                if (paraAplicar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    for (int i = 0; i < paraAplicar.Count; i++)
                    {
                        string rel = paraAplicar[i];
                        byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);
                        bool novaCfg = false;
                        await Task.Run(() => SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, bytes, out novaCfg));

                        if (novaCfg)
                        {
                            configsNovas++;
                            Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                        }

                        int pct = (int)Math.Round(((i + 1) * 100.0) / paraAplicar.Count);
                        DefinirProgresso(pct, ProgressBarStyle.Continuous);
                    }
                }
                else
                {
                    string zipTemp = Path.Combine(Path.GetTempPath(), "repo_adm_sync_" + Guid.NewGuid().ToString("N") + ".zip");

                    try
                    {
                        DefinirProgresso(0, ProgressBarStyle.Continuous);
                        Log("INFO", $"Obtendo pacote compactado ({fonte.RepoGitHub}) para aplicar diferenças no Modo ADM...", Color.LightSkyBlue);
                        await GitHubService.ObterOuBaixarZipCommitAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind) =>
                            DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                        DefinirProgresso(0, ProgressBarStyle.Marquee);
                        var conjuntoBaixar = new HashSet<string>(paraAplicar, StringComparer.OrdinalIgnoreCase);

                        await Task.Run(() =>
                        {
                            using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                            {
                                foreach (ZipArchiveEntry entry in archive.Entries)
                                {
                                    if (string.IsNullOrEmpty(entry.Name)) continue;

                                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                    if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel))
                                        continue;

                                    using (var ms = new MemoryStream())
                                    using (var stream = entry.Open())
                                    {
                                        stream.CopyTo(ms);
                                        SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, ms.ToArray(), out bool novaCfg);
                                        if (novaCfg)
                                        {
                                            configsNovas++;
                                            LogSeguro("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                                        }
                                    }
                                }
                            }
                        });
                    }
                    finally
                    {
                        if (File.Exists(zipTemp))
                        {
                            try { GameStorageService.ExcluirArquivoSeguro(zipTemp); } catch { }
                        }
                    }
                }
            }

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoletoAdmin(_pastaJogo, relRemovido, (tag, msg) => LogSeguro(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                GameStorageService.LimparPastasVazias(SyncConfigService.CaminhoPastaCheckPublicPrivado(_pastaJogo));
                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosOrigem);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosOrigem);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", $"Sincronização ADM ({rotuloCanal}) concluída! Configs existentes e mods extras mantidos intactos.", Color.LightGreen);
            if (configsNovas > 0)
                Log("INFO", $"{configsNovas} config(s) nova(s) adicionada(s).", Color.LightGreen);
            if (resumo != null && resumo.Gerado)
                Log("OK", $"net_sync.dat assinado | Hash={resumo.PackHash} | DLLs oficiais={resumo.QuantidadeDlls}.", Color.LightGreen);

            await RecalcularDivergenciasDiscoAsync();
            AtualizarPainelStatus();
        }

        // ============================================================
        // AÇÕES DO CANAL DO MODPACK (SELETOR ESTÁVEL <-> BETA)
        // ============================================================
        private async Task SelecionarCanalAsync(bool paraBeta)
        {
            if (!ModoBetaOuAdmin) return;

            if (!string.IsNullOrEmpty(_pastaJogo))
            {
                bool jaEstaNoBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
                if (jaEstaNoBeta == paraBeta)
                {
                    string nomeCanal = paraBeta ? "BETA" : "ESTÁVEL";
                    Log("CANAL", "O canal " + nomeCanal + " já está ativo. Para verificar atualizações, clique em 'Baixar / Atualizar'.", Color.Silver);
                    return;
                }
            }

            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            if (paraBeta)
                await AtivarCanalBetaAsync();
            else
                await ReverterParaEstavelAsync(chamadoPeloBotaoEstavel: false);

            _assinaturaCanal = null;
            _assinaturaGrafico = null;
            AtualizarPainelCanal(forcar: true);
            AtualizarPainelGrafico(forcar: true);
        }

        private async Task AtivarCanalBetaAsync()
        {
            if (!ModoBetaOuAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("BETA", "--- TROCAR CANAL: ESTÁVEL -> BETA (TESTE) ---", Color.Plum);

            // Consulta a origem Beta ANTES de mexer nas pastas do Estável para evitar perda se estiver sem internet
            var fonteBeta = await ObterFonteModpackAsync(paraBeta: true);
            if (!fonteBeta.Sucesso || fonteBeta.Arquivos == null || fonteBeta.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível acessar o canal Beta agora: " + (fonteBeta.Erro ?? "erro desconhecido."), Color.Salmon);
                Log("INFO", "Sua instalação Estável não foi alterada.", Color.Silver);
                return;
            }

            _fonteCanalAtivo = fonteBeta;

            string pastaBackupEstavel = Path.Combine(_pastaJogo, AppConfig.PastaBackupEstavel);
            string pastaBackupBeta = Path.Combine(_pastaJogo, AppConfig.PastaBackupBeta);
            bool tinhaBackupBeta = false;
            bool guardouEstavel = false;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            await Task.Run(() =>
            {
                // 1. Guarda a versão Estável completa em sua gaveta dedicada (zero perda!)
                guardouEstavel = GameStorageService.GuardarCanalCompletoNaGaveta(_pastaJogo, pastaBackupEstavel, ModoAdmin);

                // 2. Se já existe uma gaveta Beta de testes anteriores, restaura ela de volta
                if (GameStorageService.TemBackupBeta(_pastaJogo))
                {
                    GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, pastaBackupBeta, msg => LogSeguro("INFO", msg, Color.Gold));
                    if (ModoAdmin && guardouEstavel)
                        GameStorageService.CopiarListasAdminSeAusentes(pastaBackupEstavel, _pastaJogo);
                    tinhaBackupBeta = true;
                }
                else if (ModoAdmin && guardouEstavel)
                {
                    // Primeira vez do ADM no Beta: semeia a pasta Beta a partir do setup Estável (mantendo configs, extras e Admin)
                    GameStorageService.SemearBetaDoBackupEstavelAdmin(_pastaJogo);
                }
                else
                {
                    // Usuário Beta comum na primeira ativação: protege mods pessoais e limpa qualquer resto da raiz
                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold));
                    if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                        GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
            });

            if (guardouEstavel)
                Log("BACKUP", "Versão Estável guardada com segurança em '" + AppConfig.PastaBackupEstavel + "'.", Color.Gold);

            if (tinhaBackupBeta)
                Log("BETA", "Ambiente Beta anterior restaurado do backup local. Verificando atualizações...", Color.Plum);
            else if (ModoAdmin && guardouEstavel)
                Log("BETA", "Base Beta criada preservando suas configs, mods extras e pasta Admin.", Color.Plum);

            if (ModoAdmin)
            {
                await AtualizarModoAdminAsync(paraBeta: true, origemHabilitar: false, fontePreCarregada: fonteBeta, trocouDeCanalAgora: true);
            }
            else
            {
                await ExecutarAtualizacaoInteligenteAsync(fonteBeta, forcarReinstalacaoLimpa: false);
            }
        }

        private async Task ReverterParaEstavelAsync(bool chamadoPeloBotaoEstavel = false)
        {
            if (!chamadoPeloBotaoEstavel && !ModoBetaOuAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("BETA", chamadoPeloBotaoEstavel
                ? "--- TROCA AUTOMÁTICA: BETA → VERSÃO ESTÁVEL ---"
                : "--- REVERTER PARA VERSÃO ESTÁVEL ---", Color.Cyan);

            if (!GameStorageService.CanalAtualEhBeta(_pastaJogo))
            {
                Log("INFO", "O jogo já está na versão Estável. Nenhuma reversão necessária.", Color.Silver);
                AtualizarPainelStatus();
                MessageBox.Show(
                    "Você já está usando a versão Estável!\n\nNenhuma reversão foi necessária.",
                    "Estado atual já é esse",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return;
            }

            string pastaBackupBeta = Path.Combine(_pastaJogo, AppConfig.PastaBackupBeta);
            string pastaBackupEstavel = Path.Combine(_pastaJogo, AppConfig.PastaBackupEstavel);
            bool temBackupEstavel = GameStorageService.TemBackupEstavel(_pastaJogo);

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            bool guardouBeta = false;

            await Task.Run(() =>
            {
                // Guarda o ambiente Beta atual para poder voltar rapidamente depois sem baixar do zero
                guardouBeta = GameStorageService.GuardarCanalCompletoNaGaveta(_pastaJogo, pastaBackupBeta, ModoAdmin);

                if (temBackupEstavel)
                {
                    GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, pastaBackupEstavel, msg => LogSeguro("INFO", msg, Color.Gold));
                    GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, false);
                    if (ModoAdmin)
                        SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                }
            });

            if (guardouBeta)
                Log("BACKUP", "Ambiente Beta salvo em '" + AppConfig.PastaBackupBeta + "' para retorno rápido.", Color.Silver);

            if (temBackupEstavel)
            {
                Log("OK", "Versão Estável restaurada do backup local sem precisar baixar tudo novamente!", Color.LightGreen);

                if (ModoAdmin && _ignorarUpdateMods)
                {
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, null));
                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                    Log("ADM", "Reversão concluída! Verificação de atualizações ignorada no Modo ADM.", Color.Gold);
                    AtualizarPainelStatus();
                    return;
                }

                var fonteEstavel = await ObterFonteModpackAsync(paraBeta: false);
                if (!fonteEstavel.Sucesso)
                {
                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                    Log("AVISO", "Versão Estável restaurada, mas não foi possível verificar atualizações no GitHub agora: " + fonteEstavel.Erro, Color.Gold);
                    AtualizarPainelStatus();
                    return;
                }

                _fonteCanalAtivo = fonteEstavel;

                if (ModoAdmin)
                {
                    await AtualizarModoAdminAsync(paraBeta: false, origemHabilitar: false, fontePreCarregada: fonteEstavel, trocouDeCanalAgora: true);
                }
                else
                {
                    var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
                    int divergencias = await Task.Run(() =>
                        SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, fonteEstavel.Arquivos, manifestoLocal, modoAdmin: false));
                    _divergenciasDiscoAtuais = divergencias;
                    bool estavelEmDia = SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonteEstavel.Arquivos) &&
                                        divergencias == 0;

                    if (estavelEmDia)
                    {
                        await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, fonteEstavel.Commit));
                        DefinirProgresso(100, ProgressBarStyle.Continuous);
                        Log("OK", "Versão Estável restaurada e já está 100% em dia com o GitHub!", Color.LightGreen);
                        AtualizarPainelStatus();
                    }
                    else
                    {
                        Log("INFO", "A versão Estável possui atualizações ou diferenças no disco. Sincronizando automaticamente...", Color.Gold);
                        await ExecutarAtualizacaoInteligenteAsync(fonteEstavel, forcarReinstalacaoLimpa: false);
                    }
                }
            }
            else
            {
                Log("INFO", "Nenhum backup anterior da versão Estável encontrado. Baixando versão Estável do GitHub...", Color.Gold);
                var fonteEstavel = await ObterFonteModpackAsync(paraBeta: false);
                if (!fonteEstavel.Sucesso)
                {
                    Log("ERRO", "Não foi possível baixar a versão Estável agora: " + fonteEstavel.Erro, Color.Salmon);
                    AtualizarPainelStatus();
                    return;
                }

                _fonteCanalAtivo = fonteEstavel;

                if (ModoAdmin)
                    await AtualizarModoAdminAsync(paraBeta: false, origemHabilitar: false, fontePreCarregada: fonteEstavel, trocouDeCanalAgora: true);
                else
                    await ExecutarAtualizacaoInteligenteAsync(fonteEstavel, forcarReinstalacaoLimpa: false);
            }
        }

        // ============================================================
        // AÇÕES DO PAINEL ADMINISTRADOR (HOST)
        // ============================================================
        private async Task CarimbarNetSyncAdminAsync()
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: false)) return;

            bool ehBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            string rotuloCanal = ehBeta ? "BETA" : "ESTÁVEL";

            Log("ADM", $"--- CARIMBAR net_sync.dat ({rotuloCanal} - SEM BAIXAR OU ALTERAR MODS) ---", Color.Gold);
            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));

            var fonte = await ObterFonteModpackAsync(ehBeta);
            if (!fonte.Sucesso || fonte.Arquivos == null || fonte.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível obter a lista de arquivos para gerar o net_sync.dat: " + fonte.Erro, Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonte;

            if (BloquearSeInstaladorDesatualizado()) return;

            var git = fonte.Commit;
            var arquivosOrigem = fonte.Arquivos;
            ResumoSyncAssinado resumo = null;

            await Task.Run(() =>
            {
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosOrigem);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosOrigem);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("OK", $"net_sync.dat carimbado com sucesso ({rotuloCanal})! Nenhum mod ou .cfg foi alterado.", Color.LightGreen);
                Log("INFO", $"Hash={resumo.PackHash} | Ts={resumo.PackTimestampUtc} | DLLs oficiais={resumo.QuantidadeDlls}.", Color.Silver);
                Log("INFO", "Arquivo: " + resumo.CaminhoArquivo, Color.Silver);
            }
            else
            {
                Log("ERRO", "Não foi possível gerar o net_sync.dat.", Color.Salmon);
            }

            AtualizarPainelStatus();
        }

        private async Task<bool> TentarAutoCarimbarAdminAsync(bool consultarOrigemAntes = false)
        {
            if (!ModoAdmin || string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
                return false;

            bool ehBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);

            if (consultarOrigemAntes || _fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.EhBeta != ehBeta)
            {
                var fonteNova = await ObterFonteModpackAsync(ehBeta, silencioso: true);
                if (fonteNova.Sucesso)
                    _fonteCanalAtivo = fonteNova;
            }

            if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso ||
                _fonteCanalAtivo.Arquivos == null || _fonteCanalAtivo.Arquivos.Count == 0)
                return false;

            var git = _fonteCanalAtivo.Commit;
            var arquivosOrigem = _fonteCanalAtivo.Arquivos;

            if (SyncConfigService.NetSyncJaEstaNoCommit(_pastaJogo, git.CommitSha) &&
                SyncConfigService.ModpackEstaEmDiaComArvore(SyncConfigService.LerManifestoLocal(_pastaJogo), arquivosOrigem))
                return false;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                if (!SyncConfigService.ArquivosOficiaisBatemComDiscoAdmin(_pastaJogo, arquivosOrigem))
                    return;

                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosOrigem);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosOrigem);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("ADM", $"net_sync.dat atualizado automaticamente ({git.CommitCurto} | Hash={resumo.PackHash}).", Color.LightGreen);
                return true;
            }

            return false;
        }

        private void AbrirEditarWhitelistHost()
        {
            if (!ModoAdmin) return;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botão 'Alterar Pasta').", Color.Salmon);
                return;
            }

            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                string caminho = SyncConfigService.CaminhoWhitelistHost(_pastaJogo);
                Log("ADM", "Abrindo whitelist secreta do Host: " + caminho, Color.Gold);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir o " + AppConfig.ArquivoWhitelistHost + ": " + ex.Message, Color.Salmon);
            }
        }

        private void AbrirEditarListaPublico()
        {
            if (!ModoAdmin) return;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botão 'Alterar Pasta').", Color.Salmon);
                return;
            }

            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                string caminho = SyncConfigService.CaminhoArquivoListaPublico(_pastaJogo);
                Log("ADM", "Abrindo lista de mods confirmados para o Público: " + caminho, Color.Gold);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir o " + AppConfig.ArquivoListaPublico + ": " + ex.Message, Color.Salmon);
            }
        }

        private string SelecionarPastaRepoEstavelLocal(string caminhoInicial)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Selecione a pasta local do repositório Git ESTÁVEL (repo_mods_git)";
                if (!string.IsNullOrEmpty(caminhoInicial) && Directory.Exists(caminhoInicial))
                    dlg.SelectedPath = caminhoInicial;

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                    return dlg.SelectedPath.Trim();
            }

            return null;
        }

        private async Task PromoverBetaParaEstavelGitAsync()
        {
            if (!ModoAdmin) return;

            Log("ADM", "--- PROMOVER CANAL BETA (GITHUB) -> REPO ESTÁVEL LOCAL (GIT) ---", Color.Gold);

            // 1. Localiza e valida a pasta do repositório Git Estável local
            string pastaRepoEstavel = RepoPromotionService.ObterPastaRepoEstavelSalvaOuPadrao();
            string erroValidacao;
            string remoteUrl;

            while (!RepoPromotionService.ValidarPastaRepoEstavel(pastaRepoEstavel, out erroValidacao, out remoteUrl))
            {
                Log("AVISO", erroValidacao, Color.Gold);
                var resp = MessageBox.Show(
                    erroValidacao + "\n\nDeseja selecionar manualmente a pasta do repositório Estável (repo_mods_git)?",
                    "Repositório Estável não localizado",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                );
                if (resp != DialogResult.Yes)
                    return;

                string escolhida = SelecionarPastaRepoEstavelLocal(pastaRepoEstavel);
                if (string.IsNullOrEmpty(escolhida))
                    return;

                pastaRepoEstavel = escolhida;
            }

            RepoPromotionService.SalvarPastaRepoEstavel(pastaRepoEstavel);
            Log("INFO", "Repositório Estável validado: " + pastaRepoEstavel + " (" + remoteUrl + ")", Color.LightSkyBlue);

            // 2. Sincroniza o repo Estável local com origin/main se estiver limpo (evita conflitos no push)
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            var pullRes = await Task.Run(() => RepoPromotionService.TentarPullSeLimpo(pastaRepoEstavel, (tag, msg) => LogSeguro(tag, msg, Color.LightSkyBlue)));
            if (!pullRes.Sucesso)
            {
                string detalhePull = string.IsNullOrWhiteSpace(pullRes.StdErr) ? pullRes.StdOut : pullRes.StdErr;
                Log("ERRO", "Falha no git pull do repositório Estável: " + detalhePull.Trim(), Color.Salmon);
                MessageBox.Show(
                    "Não foi possível sincronizar o repositório Estável antes da promoção:\n\n" + detalhePull.Trim(),
                    "Erro no Git Pull",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }

            // 3. Baixa a árvore mais recente diretamente do GitHub BETA
            var fonteBeta = await ObterFonteModpackAsync(paraBeta: true);
            if (!fonteBeta.Sucesso || fonteBeta.Arquivos == null || fonteBeta.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível consultar o repositório BETA no GitHub: " + (fonteBeta.Erro ?? "erro desconhecido."), Color.Salmon);
                return;
            }

            // 4. Calcula o diff inteligente via Git Blob SHA-1 (protege .git, RepoModManager.exe, .gitignore etc.)
            Log("INFO", $"Comparando {fonteBeta.Arquivos.Count} arquivo(s) do Beta ({fonteBeta.Commit.CommitCurto}) contra o Estável local...", Color.LightSkyBlue);
            PlanoPromocaoBeta plano = await Task.Run(() =>
                RepoPromotionService.CalcularPlanoPromocao(pastaRepoEstavel, fonteBeta.Commit, fonteBeta.Arquivos));

            Log("INFO",
                $"Diff Beta -> Estável: +{plano.Adicionados.Count} adicionado(s), ~{plano.ModificadosMod.Count} mod(s)/arquivo(s), " +
                $"~{plano.ModificadosConfig.Count} config(s), -{plano.Removidos.Count} removido(s), " +
                $"={plano.Inalterados} inalterado(s) ({plano.ProtegidosIgnorados} arquivo(s) do repo protegidos).",
                Color.LightSkyBlue);

            string statusGitAtual = await Task.Run(() => RepoPromotionService.ObterStatusCurtoGit(pastaRepoEstavel));

            if (plano.TotalMudancas == 0)
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                if (string.IsNullOrWhiteSpace(statusGitAtual))
                {
                    Log("OK", "O repositório Estável local já está 100% igual ao canal BETA online!", Color.LightGreen);
                    MessageBox.Show(
                        $"O repositório Estável ({pastaRepoEstavel}) já está 100% idêntico ao canal BETA online ({fonteBeta.Commit.CommitCurto})!\n\nNenhuma alteração necessária.",
                        "Já sincronizado",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                    return;
                }

                var respPendente = MessageBox.Show(
                    "Os arquivos do modpack já são idênticos ao Beta online, mas existem alterações locais pendentes no Git em:\n" +
                    pastaRepoEstavel + "\n\nDeseja fazer commit + push dessas alterações agora?",
                    "Alterações locais pendentes no Git",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (respPendente != DialogResult.Yes)
                    return;
            }

            // 5. Exibe janela de prévia detalhada + opção de commit/push automático
            string tituloSugerido = RepoPromotionService.GerarMensagemCommitSugerida(plano, out string corpoDetalhado);
            bool fazerGitCommitPush;
            string tituloFinal;
            bool alterarPasta;

            if (!MostrarDialogoConfirmacaoPromocao(
                plano,
                tituloSugerido,
                out tituloFinal,
                out fazerGitCommitPush,
                out alterarPasta))
            {
                if (alterarPasta)
                {
                    string novaPasta = SelecionarPastaRepoEstavelLocal(pastaRepoEstavel);
                    if (!string.IsNullOrEmpty(novaPasta))
                    {
                        RepoPromotionService.SalvarPastaRepoEstavel(novaPasta);
                        Log("INFO", "Pasta do repositório Estável atualizada para: " + novaPasta + ". Clique novamente para analisar.", Color.Gold);
                    }
                }
                else
                {
                    Log("INFO", "Promoção Beta -> Estável cancelada pelo administrador.", Color.Silver);
                }
                return;
            }

            // 6. Aplica SOMENTE as diferenças no disco do repo Estável (sem sobrescrever .git/.exe/arquivos intactos)
            if (plano.TotalMudancas > 0)
            {
                Log("ADM", $"Aplicando {plano.TotalMudancas} mudança(s) em '{pastaRepoEstavel}'...", Color.Gold);
                await RepoPromotionService.AplicarPlanoNoDiscoAsync(
                    plano,
                    (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                    (tag, msg) => LogSeguro(tag, msg, tag == "DEL" ? Color.Silver : Color.LightSkyBlue)
                );
                Log("OK", $"Arquivos atualizados em '{pastaRepoEstavel}' (+{plano.Adicionados.Count}, ~{plano.ModificadosMod.Count + plano.ModificadosConfig.Count}, -{plano.Removidos.Count}).", Color.LightGreen);
            }

            // 7. Executa git add + commit + push no repositório Estável (se marcado)
            if (fazerGitCommitPush)
            {
                DefinirProgresso(0, ProgressBarStyle.Marquee);
                string msgTitulo = string.IsNullOrWhiteSpace(tituloFinal) ? tituloSugerido : tituloFinal.Trim();
                var resGit = await Task.Run(() =>
                    RepoPromotionService.ExecutarCommitEPush(
                        pastaRepoEstavel,
                        plano,
                        msgTitulo,
                        corpoDetalhado,
                        (tag, msg) => LogSeguro(tag, msg, Color.Cyan)));

                if (!resGit.Sucesso)
                {
                    string erroGit = string.IsNullOrWhiteSpace(resGit.StdErr) ? resGit.StdOut : resGit.StdErr;
                    Log("ERRO", "Os arquivos foram aplicados no disco, mas o Git falhou: " + erroGit.Trim(), Color.Salmon);
                    MessageBox.Show(
                        "Os arquivos foram atualizados na pasta local com sucesso, mas houve um erro ao executar o Git (commit/push):\n\n" + erroGit.Trim(),
                        "Erro no Git Push",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    return;
                }

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Repositório Estável atualizado e enviado com sucesso para o GitHub (" + AppConfig.GitHubRepo + ")!", Color.LightGreen);
                if (!string.IsNullOrWhiteSpace(resGit.StdErr))
                {
                    foreach (string linha in resGit.StdErr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        Log("GIT", linha.Trim(), Color.Silver);
                }

                await SincronizarEstadoRemotoAsync(silencioso: true);

                MessageBox.Show(
                    $"Promoção Beta -> Estável concluída e enviada para o GitHub!\n\n" +
                    $"Adicionados: {plano.Adicionados.Count}\n" +
                    $"Mods/Arquivos atualizados: {plano.ModificadosMod.Count}\n" +
                    $"Configs atualizadas: {plano.ModificadosConfig.Count}\n" +
                    $"Removidos: {plano.Removidos.Count}\n" +
                    $"Inalterados: {plano.Inalterados}",
                    "Promoção concluída",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            else
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Arquivos aplicados localmente em '" + pastaRepoEstavel + "' (commit/push desmarcado pelo ADM).", Color.LightGreen);
                MessageBox.Show(
                    $"Arquivos aplicados localmente em:\n{pastaRepoEstavel}\n\n" +
                    $"Adicionados: {plano.Adicionados.Count}\n" +
                    $"Mods/Arquivos atualizados: {plano.ModificadosMod.Count}\n" +
                    $"Configs atualizadas: {plano.ModificadosConfig.Count}\n" +
                    $"Removidos: {plano.Removidos.Count}\n\n" +
                    "O commit/push não foi executado (opção desmarcada).",
                    "Diff aplicado localmente",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
        }

        private bool MostrarDialogoConfirmacaoPromocao(
            PlanoPromocaoBeta plano,
            string tituloSugerido,
            out string tituloFinal,
            out bool fazerGitCommitPush,
            out bool alterarPasta)
        {
            tituloFinal = tituloSugerido;
            fazerGitCommitPush = true;
            alterarPasta = false;

            using (var dlg = new Form())
            {
                dlg.Text = "Confirmar Promoção: Beta (GitHub) -> Estável (Git)";
                dlg.ClientSize = new Size(620, 470);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.FromArgb(245, 246, 248);
                dlg.Font = new Font("Segoe UI", 9F);

                var lblOrigem = new Label
                {
                    Text = $"Origem (Online): {AppConfig.GitHubRepoBeta} @ {plano.CommitBeta.CommitCurto} ({plano.CommitBeta.DataLocal:dd/MM/yyyy HH:mm})",
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Location = new Point(14, 12)
                };

                var lblDestino = new Label
                {
                    Text = "Destino (Local): " + plano.PastaRepoEstavel,
                    AutoEllipsis = true,
                    Size = new Size(465, 20),
                    ForeColor = Color.FromArgb(65, 72, 84),
                    Location = new Point(14, 34)
                };

                var btnTrocarRepo = new Button
                {
                    Text = "Alterar Pasta",
                    Location = new Point(488, 30),
                    Size = new Size(118, 25)
                };
                bool clicouAlterarPasta = false;
                btnTrocarRepo.Click += (s, e) =>
                {
                    clicouAlterarPasta = true;
                    dlg.DialogResult = DialogResult.Cancel;
                    dlg.Close();
                };

                var lblResumo = new Label
                {
                    Text = $"Resumo: +{plano.Adicionados.Count} adicionado(s)  |  ~{plano.ModificadosMod.Count} mod(s)/arquivo(s)  |  ~{plano.ModificadosConfig.Count} config(s)  |  -{plano.Removidos.Count} removido(s)  |  ={plano.Inalterados} intacto(s)",
                    AutoSize = true,
                    ForeColor = Color.FromArgb(24, 96, 62),
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    Location = new Point(14, 62)
                };

                var txtLista = new RichTextBox
                {
                    Location = new Point(14, 84),
                    Size = new Size(592, 232),
                    ReadOnly = true,
                    BackColor = Color.FromArgb(24, 27, 32),
                    ForeColor = Color.FromArgb(225, 230, 238),
                    Font = new Font("Consolas", 8.5F),
                    BorderStyle = BorderStyle.FixedSingle
                };

                var sb = new StringBuilder();
                foreach (string f in plano.Adicionados) sb.AppendLine("[+ ADD] " + f);
                foreach (string f in plano.ModificadosMod) sb.AppendLine("[~ MOD] " + f);
                foreach (string f in plano.ModificadosConfig) sb.AppendLine("[~ CFG] " + f);
                foreach (string f in plano.Removidos) sb.AppendLine("[- DEL] " + f);
                if (sb.Length == 0)
                    sb.AppendLine("(Apenas alterações locais já existentes em repo_mods_git serão commitadas/enviadas)");
                sb.AppendLine();
                sb.AppendLine($"Protegidos (nunca alterados): .git, RepoModManager.exe, .gitignore, README, etc. ({plano.ProtegidosIgnorados} arquivo(s)).");
                txtLista.Text = sb.ToString();

                var lblMsg = new Label
                {
                    Text = "Mensagem do commit (repo_mods_git):",
                    AutoSize = true,
                    Location = new Point(14, 326)
                };

                var txtMsg = new TextBox
                {
                    Location = new Point(14, 346),
                    Size = new Size(592, 24),
                    Text = tituloSugerido
                };

                var chkGitPush = new CheckBox
                {
                    Text = "Fazer git add + commit + push automaticamente em repo_mods_git após aplicar os arquivos",
                    AutoSize = true,
                    Checked = true,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Location = new Point(14, 380)
                };
                chkGitPush.CheckedChanged += (s, e) => txtMsg.Enabled = chkGitPush.Checked;

                var btnConfirmar = new Button
                {
                    Text = "Aplicar e Sincronizar",
                    DialogResult = DialogResult.OK,
                    BackColor = Color.FromArgb(24, 134, 92),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Location = new Point(358, 418),
                    Size = new Size(156, 34)
                };
                btnConfirmar.FlatAppearance.BorderSize = 0;

                var btnCancelar = new Button
                {
                    Text = "Cancelar",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(522, 418),
                    Size = new Size(84, 34)
                };

                dlg.Controls.Add(lblOrigem);
                dlg.Controls.Add(lblDestino);
                dlg.Controls.Add(btnTrocarRepo);
                dlg.Controls.Add(lblResumo);
                dlg.Controls.Add(txtLista);
                dlg.Controls.Add(lblMsg);
                dlg.Controls.Add(txtMsg);
                dlg.Controls.Add(chkGitPush);
                dlg.Controls.Add(btnConfirmar);
                dlg.Controls.Add(btnCancelar);
                dlg.AcceptButton = btnConfirmar;
                dlg.CancelButton = btnCancelar;

                var resultado = dlg.ShowDialog(this);
                alterarPasta = clicouAlterarPasta;

                if (resultado == DialogResult.OK)
                {
                    tituloFinal = txtMsg.Text;
                    fazerGitCommitPush = chkGitPush.Checked;
                    return true;
                }

                return false;
            }
        }

        // ============================================================
        // FLUXO INICIAL + CHECAGEM DO INSTALADOR + TIMER DE 5 MINUTOS
        // ============================================================
        private async Task InicializarAsync()
        {
            DefinirControlesAtivos(false);
            Log("INFO", "Iniciando Gerenciador v" + AppConfig.VersaoApp + "...", Color.LightSkyBlue);

            // Restaura login persistente de ADM ou Beta (caixinhas ADM sempre iniciam desmarcadas)
            TipoAcesso sessaoSalva = AppConfig.ObterSessaoSalva();
            if (sessaoSalva == TipoAcesso.Admin)
            {
                AplicarVisualAcesso(TipoAcesso.Admin);
                AtualizarLayoutJanela(centralizarNaTela: true);
                Log("ADM", "Sessão de Administrador restaurada automaticamente.", Color.Gold);
            }
            else if (sessaoSalva == TipoAcesso.Beta)
            {
                AplicarVisualAcesso(TipoAcesso.Beta);
                AtualizarLayoutJanela(centralizarNaTela: true);
                Log("BETA", "Sessão de Beta Tester restaurada automaticamente.", Color.Plum);
            }
            else
            {
                AtualizarLayoutJanela(centralizarNaTela: true);
            }

            string exePath = Application.ExecutablePath;
            _ = Task.Run(() => GameStorageService.LimparExecutaveisAntigos(_argsInicio, exePath));
            _shaExeLocal = await Task.Run(() => GameStorageService.CalcularGitBlobSha1(exePath));

            _pastaJogo = await Task.Run(() => GameStorageService.EncontrarPastaRepo());

            await SincronizarEstadoRemotoAsync();

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Instalador (Nova versão!)' para continuar.", Color.Salmon);
                lblCaminhoJogo.Text = string.IsNullOrEmpty(_pastaJogo)
                    ? "Atualize o instalador antes de continuar."
                    : "Pasta: " + _pastaJogo;

                AtualizarPainelStatus();
                DefinirControlesAtivos(true);
                AtualizarEstadoJogoAberto();
                btnAtualizarInstalador.Focus();

                _timerVerificacaoPeriodica.Start();
                _timerMonitorJogo.Start();
                return;
            }

            if (string.IsNullOrEmpty(_pastaJogo))
            {
                lblCaminhoJogo.Text = "Pasta do R.E.P.O. não encontrada automaticamente.";
                Log("AVISO", "Não foi possível localizar o R.E.P.O. automaticamente. Selecione a pasta do jogo.", Color.Gold);
                await SelecionarPastaManualAsync();
            }
            else
            {
                lblCaminhoJogo.Text = "Pasta: " + _pastaJogo;
                Log("OK", "R.E.P.O. localizado em: " + _pastaJogo, Color.LightGreen);
                await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                await TentarAutoCarimbarAdminAsync();
            }

            AtualizarPainelStatus();
            if (ModsEstaoDesatualizados() && !(ModoAdmin && _ignorarUpdateMods))
                Log("AVISO", "Mods desatualizados! Clique em 'Baixar / Atualizar' quando quiser atualizar.", Color.Salmon);

            DefinirControlesAtivos(true);
            AtualizarEstadoJogoAberto();

            _timerVerificacaoPeriodica.Start();
            _timerMonitorJogo.Start();
        }

        private async Task VerificacaoPeriodicaAsync()
        {
            if (_ocupado || _verificandoPeriodicamente || IsDisposed || Disposing)
                return;

            _verificandoPeriodicamente = true;
            try
            {
                bool instaladorEstavaDesatualizado = _instaladorDesatualizado;
                bool modsEstavamDesatualizados = ModsEstaoDesatualizados();

                await SincronizarEstadoRemotoAsync(silencioso: true);
                await TentarAutoCarimbarAdminAsync();

                AtualizarPainelStatus();
                DefinirControlesAtivos(!_ocupado);

                if (_instaladorDesatualizado && !instaladorEstavaDesatualizado)
                {
                    Log("AVISO", "Nova versão do instalador detectada! Botões bloqueados até atualizar o instalador.", Color.Salmon);
                }

                if (ModsEstaoDesatualizados() && !modsEstavamDesatualizados && !(ModoAdmin && _ignorarUpdateMods))
                {
                    Log("AVISO", "Nova atualização de mods disponível!", Color.Salmon);
                }
            }
            catch { }
            finally
            {
                _verificandoPeriodicamente = false;
            }
        }

        private async Task SincronizarEstadoRemotoAsync(bool silencioso = false)
        {
            if (!silencioso)
                Log("INFO", "Consultando GitHub...", Color.LightSkyBlue);

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);

            // 1. Consulta o repositório Estável para checar o auto-update do instalador (e mods caso o canal ativo seja Estável)
            //    Usa modo rápido no startup (sem baixar ZIP completo automaticamente); se a API atingir limite, checa o .exe direto via raw (300 KB).
            var commitEstavel = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch);
            ResultadoArvore arvoreEstavel = null;
            if (commitEstavel.Sucesso)
                arvoreEstavel = await GitHubService.ConsultarArvoreGitHubAsync(commitEstavel.TreeSha, AppConfig.GitHubRepo, permitirFallbackZip: false);

            // 2. O auto-update do instalador usa sempre o repositório normal (repo_mods)
            InfoInstaladorRemoto exeEstavel = (arvoreEstavel != null && arvoreEstavel.Sucesso) ? arvoreEstavel.Instalador : null;
            if (exeEstavel == null && commitEstavel.Sucesso)
                exeEstavel = await GitHubService.ConsultarInstaladorDiretoRawAsync(commitEstavel.CommitSha, AppConfig.GitHubRepo);

            if (exeEstavel != null && !string.IsNullOrEmpty(_shaExeLocal))
            {
                bool diferente = !string.Equals(_shaExeLocal, exeEstavel.Sha, StringComparison.OrdinalIgnoreCase);
                _instaladorDesatualizado = diferente;
                _instaladorRemoto = exeEstavel;
                _ultimoCommitInstalador = commitEstavel;
                _repoInstaladorRemoto = AppConfig.GitHubRepo;
                AtualizarBotaoInstalador(diferente);
            }
            else
            {
                _instaladorDesatualizado = false;
                _instaladorRemoto = null;
                _ultimoCommitInstalador = null;
                _repoInstaladorRemoto = AppConfig.GitHubRepo;
                AtualizarBotaoInstalador(false);
            }

            // 3. Atualiza a fonte de mods correspondente ao canal ativo no jogo (sempre direto do GitHub)
            if (canalBeta)
            {
                var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
                ResultadoArvore arvoreBeta = null;
                if (commitBeta.Sucesso)
                    arvoreBeta = await GitHubService.ConsultarArvoreGitHubAsync(commitBeta.TreeSha, AppConfig.GitHubRepoBeta, permitirFallbackZip: false);

                if (commitBeta.Sucesso && arvoreBeta != null && arvoreBeta.Sucesso)
                {
                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = true,
                        EhBeta = true,
                        RepoGitHub = AppConfig.GitHubRepoBeta,
                        Commit = commitBeta,
                        Arquivos = arvoreBeta.ArquivosMod,
                        ArvoreTruncada = arvoreBeta.Truncada
                    };
                }
                else
                {
                    string erroBeta = !commitBeta.Sucesso
                        ? commitBeta.Erro
                        : (arvoreBeta != null && arvoreBeta.AtingiuLimiteApi
                            ? "API do GitHub no limite temporário — clique em 'Baixar e Atualizar (Beta)' para sincronizar no modo direto."
                            : "Não foi possível ler a lista de arquivos do repositório Beta.");

                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = false,
                        EhBeta = true,
                        RepoGitHub = AppConfig.GitHubRepoBeta,
                        Commit = commitBeta.Sucesso ? commitBeta : null,
                        Erro = erroBeta
                    };
                    if (!silencioso)
                        Log("AVISO", erroBeta, Color.Gold);
                }
            }
            else
            {
                if (commitEstavel.Sucesso && arvoreEstavel != null && arvoreEstavel.Sucesso)
                {
                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = true,
                        EhBeta = false,
                        RepoGitHub = AppConfig.GitHubRepo,
                        Commit = commitEstavel,
                        Arquivos = arvoreEstavel.ArquivosMod,
                        ArvoreTruncada = arvoreEstavel.Truncada
                    };
                }
                else
                {
                    string erroEstavel = !commitEstavel.Sucesso
                        ? commitEstavel.Erro
                        : (arvoreEstavel != null && arvoreEstavel.AtingiuLimiteApi
                            ? "API do GitHub no limite temporário — clique em 'Baixar e Atualizar Mods' para sincronizar no modo direto."
                            : "Não foi possível ler a lista de arquivos do GitHub.");

                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = false,
                        EhBeta = false,
                        RepoGitHub = AppConfig.GitHubRepo,
                        Commit = commitEstavel.Sucesso ? commitEstavel : null,
                        Erro = erroEstavel
                    };
                    if (!silencioso)
                        Log("AVISO", erroEstavel, Color.Gold);
                }
            }

            await RecalcularDivergenciasDiscoAsync();
        }

        private async Task RecalcularDivergenciasDiscoAsync()
        {
            if (string.IsNullOrEmpty(_pastaJogo) ||
                _fonteCanalAtivo == null ||
                !_fonteCanalAtivo.Sucesso ||
                _fonteCanalAtivo.Arquivos == null)
            {
                _divergenciasDiscoAtuais = -1;
                return;
            }

            string pasta = _pastaJogo;
            var arquivos = _fonteCanalAtivo.Arquivos;
            bool adm = ModoAdmin;

            _divergenciasDiscoAtuais = await Task.Run(() =>
            {
                var manifesto = SyncConfigService.LerManifestoLocal(pasta);
                return SyncConfigService.ContarDivergenciasNoDisco(pasta, arquivos, manifesto, adm);
            });
        }

        private void AtualizarBotaoInstalador(bool desatualizado)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => AtualizarBotaoInstalador(desatualizado)));
                return;
            }

            if (desatualizado)
            {
                btnAtualizarInstalador.Text = "Atualizar Instalador (Nova versão!)";
                btnAtualizarInstalador.Tag = CorBotaoInstaladorDesatualizado;
                btnAtualizarInstalador.BackColor = CorBotaoInstaladorDesatualizado;
                btnAtualizarInstalador.ForeColor = Color.White;
                btnAtualizarInstalador.Enabled = !_ocupado;
            }
            else
            {
                btnAtualizarInstalador.Text = "Atualizar Instalador";
                btnAtualizarInstalador.Tag = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.BackColor = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.ForeColor = Color.White;
            }
        }

        private async Task SelecionarPastaManualAsync()
        {
            using (var dialogo = new FolderBrowserDialog())
            {
                dialogo.Description = "Selecione a pasta onde está o arquivo REPO.exe";
                if (!string.IsNullOrEmpty(_pastaJogo) && Directory.Exists(_pastaJogo))
                    dialogo.SelectedPath = _pastaJogo;

                if (dialogo.ShowDialog(this) == DialogResult.OK)
                {
                    string escolhida = dialogo.SelectedPath;
                    if (!File.Exists(Path.Combine(escolhida, "REPO.exe")))
                    {
                        Log("ERRO", "O arquivo REPO.exe não foi encontrado nessa pasta.", Color.Salmon);
                        MessageBox.Show(
                            "O arquivo REPO.exe não está na pasta escolhida.\nSelecione a pasta principal do jogo.",
                            "Pasta inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    _pastaJogo = escolhida;
                    GameStorageService.SalvarCaminhoLocal(_pastaJogo);
                    lblCaminhoJogo.Text = "Pasta: " + _pastaJogo;
                    Log("OK", "Pasta definida manualmente: " + _pastaJogo, Color.LightGreen);
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                    AtualizarPainelStatus();
                }
            }
        }

        // ============================================================
        // AUTO-ATUALIZAÇÃO DO INSTALADOR (RENAME-AND-SWAP SEM CMD/BAT)
        // ============================================================
        private async Task AtualizarInstaladorAsync()
        {
            Log("AÇÃO", "--- VERIFICAR / ATUALIZAR INSTALADOR ---", Color.Cyan);

            await SincronizarEstadoRemotoAsync(silencioso: true);

            if (_instaladorRemoto == null || _ultimoCommitInstalador == null || !_ultimoCommitInstalador.Sucesso)
            {
                Log("AVISO", "Nenhum executável (.exe) encontrado na pasta '" + AppConfig.PastaInstaladorRepo + "' (nem na raiz) do GitHub.", Color.Gold);
                return;
            }

            if (!_instaladorDesatualizado || string.Equals(_shaExeLocal, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase))
            {
                _instaladorDesatualizado = false;
                AtualizarBotaoInstalador(false);
                string msg = "Este instalador já está na versão mais recente (v" + AppConfig.VersaoApp + ").";
                Log("OK", msg, Color.LightGreen);
                AtualizarPainelStatus();
                MessageBox.Show(msg, "Instalador atualizado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string exeAtual = Application.ExecutablePath;
            string pastaExe = Path.GetDirectoryName(exeAtual);
            string destinoFinal = Path.Combine(pastaExe, _instaladorRemoto.FileName);
            string caminhoTemp = Path.Combine(pastaExe, "_update_tmp_" + Guid.NewGuid().ToString("N") + ".exe");
            string caminhoOld = exeAtual + ".old_update";

            bool renomeouAtual = false;

            try
            {
                string urlExe = GitHubService.ObterUrlArquivoRaw(_ultimoCommitInstalador.CommitSha, _instaladorRemoto.Path, _repoInstaladorRemoto);

                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", $"Baixando nova versão do instalador ({_instaladorRemoto.FileName})...", Color.LightSkyBlue);
                await GitHubService.BaixarArquivoAsync(urlExe, caminhoTemp, (pct, ind) =>
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                Log("INFO", "Validando integridade do novo executável...", Color.LightSkyBlue);
                bool valido = await Task.Run(() => GameStorageService.ValidarExecutavelBaixado(caminhoTemp, _instaladorRemoto.Sha));

                if (!valido)
                    throw new Exception("O arquivo baixado não passou na verificação de integridade.");

                if (File.Exists(caminhoOld))
                    GameStorageService.ExcluirArquivoSeguro(caminhoOld);

                File.Move(exeAtual, caminhoOld);
                renomeouAtual = true;

                if (File.Exists(destinoFinal))
                    GameStorageService.ExcluirArquivoSeguro(destinoFinal);

                File.Move(caminhoTemp, destinoFinal);

                Log("OK", "Instalador atualizado para '" + _instaladorRemoto.FileName + "'! Reiniciando...", Color.LightGreen);
                DefinirProgresso(100, ProgressBarStyle.Continuous);

                Process.Start(new ProcessStartInfo
                {
                    FileName = destinoFinal,
                    Arguments = "--limpar-antigo \"" + caminhoOld + "\"",
                    WorkingDirectory = pastaExe,
                    UseShellExecute = true
                });

                Application.Exit();
            }
            catch (UnauthorizedAccessException)
            {
                if (renomeouAtual && File.Exists(caminhoOld) && !File.Exists(exeAtual))
                {
                    try { File.Move(caminhoOld, exeAtual); } catch { }
                }

                Log("ERRO", "Sem permissão para gravar nesta pasta. Mova o instalador para a Área de Trabalho ou Documentos.", Color.Salmon);
            }
            catch (Exception ex)
            {
                if (renomeouAtual && File.Exists(caminhoOld) && !File.Exists(exeAtual))
                {
                    try { File.Move(caminhoOld, exeAtual); } catch { }
                }

                Log("ERRO", "Falha ao atualizar o instalador: " + ex.Message, Color.Salmon);
            }
            finally
            {
                if (File.Exists(caminhoTemp))
                {
                    try { File.Delete(caminhoTemp); } catch { }
                }
            }
        }

        // ============================================================
        // AÇÃO 1: HABILITAR MODPACK (MESMA LÓGICA DO BAIXAR/ATUALIZAR NO MODO ADM)
        // ============================================================
        private async Task HabilitarModsAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            if (canalBeta && !ModoBetaOuAdmin)
            {
                Log("INFO", "Canal BETA ativo sem sessão Beta/ADM. Trocando automaticamente para a versão Estável...", Color.Gold);
                await ReverterParaEstavelAsync(chamadoPeloBotaoEstavel: true);
                return;
            }

            string rotuloCanal = canalBeta ? " [BETA]" : "";
            Log("AÇÃO", "--- HABILITAR MODPACK" + rotuloCanal + " ---", Color.Cyan);

            // No Modo ADM, o Habilitar ativa TODOS os mods (inclusive privados) e segue a mesma lógica do Baixar / Atualizar (ADM)
            if (ModoAdmin)
            {
                bool ativoNaRaizAdm = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
                bool guardadoNaGavetaAdm = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
                bool restaurouDaGaveta = false;
                int privadosReativados = 0;

                if (!ativoNaRaizAdm && guardadoNaGavetaAdm)
                {
                    await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                    restaurouDaGaveta = true;
                    ativoNaRaizAdm = true;
                }

                if (ativoNaRaizAdm || (Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    var resPriv = await Task.Run(() =>
                        SyncConfigService.RestaurarModsPrivadosAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.LightSkyBlue)));
                    privadosReativados = resPriv.ArquivosMovidos;
                    if (privadosReativados > 0)
                        Log("OK", $"{privadosReativados} arquivo(s) privado(s) reativado(s) em BepInEx\\plugins!", Color.LightGreen);
                }

                if (_ignorarUpdateMods)
                {
                    if (ativoNaRaizAdm && !restaurouDaGaveta && privadosReativados == 0)
                    {
                        await Task.Run(() =>
                        {
                            string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                            if (Directory.Exists(gavetaOff))
                                GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                            SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                            SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                        });

                        const string msgJaAtivo = "Todos os mods (incluindo privados) já estão habilitados! (Atualização ignorada no Modo ADM.)";
                        Log("OK", msgJaAtivo, Color.LightGreen);
                        AtualizarPainelStatus();
                        MessageBox.Show(msgJaAtivo, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    if (restaurouDaGaveta || privadosReativados > 0)
                    {
                        await Task.Run(() =>
                        {
                            SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                            SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                        });

                        Log("OK", $"Todos os mods{rotuloCanal} (incluindo privados) habilitados (update ignorado no Modo ADM)!", Color.LightGreen);
                        AtualizarPainelStatus();
                        return;
                    }
                }

                await AtualizarModoAdminAsync(
                    paraBeta: canalBeta,
                    origemHabilitar: true,
                    trocouDeCanalAgora: restaurouDaGaveta || privadosReativados > 0);
                return;
            }

            await SincronizarEstadoRemotoAsync();
            if (BloquearSeInstaladorDesatualizado()) return;

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            bool fonteDisponivel = _fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.Arquivos != null;
            bool precisaBaixar = !ativoNaRaiz && !guardadoNaGaveta;
            int divergenciasDisco = fonteDisponivel && !precisaBaixar
                ? await Task.Run(() => SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, _fonteCanalAtivo.Arquivos, manifestoLocal, modoAdmin: false))
                : -1;
            _divergenciasDiscoAtuais = divergenciasDisco;
            bool modsEmDia = fonteDisponivel &&
                             !precisaBaixar &&
                             SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos) &&
                             divergenciasDisco == 0;

            if (precisaBaixar || (fonteDisponivel && !modsEmDia))
            {
                if (!fonteDisponivel)
                {
                    Log("ERRO", "O modpack ainda não está instalado e não foi possível conectar ao GitHub.", Color.Salmon);
                    return;
                }

                if (precisaBaixar)
                    Log("INFO", "Modpack ainda não instalado neste PC. Fazendo instalação inicial...", Color.LightSkyBlue);
                else if (manifestoLocal.Count == 0)
                    Log("INFO", "Inicializando controle inteligente de atualizações e configs...", Color.LightSkyBlue);
                else if (divergenciasDisco > 0 && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos))
                    Log("AVISO", $"Foram detectados {divergenciasDisco} arquivo(s) no disco diferentes da versão oficial{rotuloCanal}. Corrigindo automaticamente...", Color.Gold);
                else
                    Log("INFO", "Mudanças detectadas nos mods do GitHub! Aplicando de forma inteligente...", Color.Gold);

                await ExecutarAtualizacaoInteligenteAsync(_fonteCanalAtivo, forcarReinstalacaoLimpa: false);
                return;
            }

            if (ativoNaRaiz)
            {
                await Task.Run(() =>
                {
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                    SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                });

                string msg = $"Os mods do NoobSupremo{rotuloCanal} já estão habilitados e na versão mais recente!";
                Log("OK", msg, Color.LightGreen);
                AtualizarPainelStatus();
                MessageBox.Show(msg + "\n\nNenhuma alteração foi necessária.", "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await Task.Run(() =>
            {
                GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold));
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
            });

            Log("OK", $"Mods do NoobSupremo{rotuloCanal} HABILITADOS com sucesso (já estavam atualizados)!", Color.LightGreen);
            AtualizarPainelStatus();
        }

        // ============================================================
        // AÇÃO 2: BAIXAR / ATUALIZAR (ATUALIZA O CANAL SELECIONADO: ESTÁVEL OU BETA)
        // ============================================================
        private async Task VerificarEAtualizarAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);

            // Se estiver sem login Beta/ADM mas a pasta ainda estiver no Beta, volta com segurança para o Estável
            if (canalBeta && !ModoBetaOuAdmin)
            {
                Log("INFO", "Canal BETA ativo sem sessão Beta/ADM. Trocando automaticamente para a versão Estável...", Color.Gold);
                await ReverterParaEstavelAsync(chamadoPeloBotaoEstavel: true);
                return;
            }

            if (ModoAdmin)
            {
                await AtualizarModoAdminAsync(paraBeta: canalBeta, origemHabilitar: false);
                return;
            }

            await VerificarEAtualizarCanalComumAsync(paraBeta: canalBeta);
        }

        private async Task VerificarEAtualizarCanalComumAsync(bool paraBeta)
        {
            string rotuloCanal = paraBeta ? " [BETA]" : "";
            Log("AÇÃO", "--- VERIFICAR / ATUALIZAR MODPACK" + rotuloCanal + " ---", Color.Cyan);

            await SincronizarEstadoRemotoAsync();
            if (BloquearSeInstaladorDesatualizado()) return;

            FonteModpack fonte = (_fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.EhBeta == paraBeta)
                ? _fonteCanalAtivo
                : await ObterFonteModpackAsync(paraBeta);

            if (!fonte.Sucesso || fonte.Arquivos == null)
            {
                Log("ERRO", "Não foi possível consultar os arquivos no GitHub agora: " + (fonte.Erro ?? "erro desconhecido."), Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonte;

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool modpackExiste = ativoNaRaiz || guardadoNaGaveta;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);

            int divergenciasDisco = modpackExiste
                ? await Task.Run(() => SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, fonte.Arquivos, manifestoLocal, modoAdmin: false))
                : -1;

            bool jaEstaNaUltimaVersao = modpackExiste &&
                                        SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonte.Arquivos) &&
                                        divergenciasDisco == 0;

            if (jaEstaNaUltimaVersao)
            {
                if (ativoNaRaiz)
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, fonte.Commit));

                string estado = ativoNaRaiz ? "habilitados" : "desabilitados (guardados)";
                Log("OK", $"Os mods{rotuloCanal} já estão na versão mais recente! Nenhuma mudança nos arquivos de mod.", Color.LightGreen);
                Log("INFO", "Último download registrado: " + logLocal.TextoDownload + " | Estado atual: " + estado + ".", Color.Silver);

                var resposta = MessageBox.Show(
                    $"Os mods do NoobSupremo{rotuloCanal} já estão atualizados!\n\n" +
                    "Baixado no seu PC em: " + logLocal.TextoDownload + "\n" +
                    "Estado atual: " + estado + "\n\n" +
                    "Deseja baixar tudo do zero e RESETAR as configurações para o padrão do grupo?",
                    "Mods já atualizados",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );

                if (resposta != DialogResult.Yes)
                {
                    Log("INFO", "Nenhum download necessário. Tudo mantido como está.", Color.Silver);
                    AtualizarPainelStatus();
                    return;
                }

                Log("INFO", "Reinstalação limpa solicitada pelo usuário (configs voltarão ao padrão; backup salvo)...", Color.Gold);
                await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: true);
                return;
            }

            if (modpackExiste && divergenciasDisco > 0 && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonte.Arquivos))
                Log("AVISO", $"Foram detectados {divergenciasDisco} arquivo(s) no disco com versão diferente da oficial{rotuloCanal}. Corrigindo...", Color.Gold);

            await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: false);
        }

        // ============================================================
        // MOTOR DE ATUALIZAÇÃO (USUÁRIO COMUM / BETA TESTER - BACKUP + MERGE)
        // ============================================================
        private async Task ExecutarAtualizacaoInteligenteAsync(
            FonteModpack fonte,
            bool forcarReinstalacaoLimpa)
        {
            if (fonte != null && fonte.Sucesso)
                _fonteCanalAtivo = fonte;

            var git = fonte.Commit;
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            // Guarda o modo gráfico escolhido: uma reinstalação completa recria BepInEx e devolveria tudo para "Original"
            ModoGrafico modoGraficoAntes = GraficoService.ObterModo(_pastaJogo);

            bool podeFazerIncremental = !forcarReinstalacaoLimpa &&
                                        (ativoNaRaiz || guardadoNaGaveta) &&
                                        manifestoLocal.Count > 0;

            try
            {
                if (podeFazerIncremental &&
                    !string.IsNullOrEmpty(logLocal.CommitSha) &&
                    !string.Equals(logLocal.CommitSha, git.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    var resumo = await GitHubService.ConsultarHistoricoCommitsAsync(logLocal.CommitSha, git.CommitSha, fonte.RepoGitHub);
                    if (resumo.Sucesso && resumo.TotalCommits > 0)
                    {
                        Log("INFO", $"Commits no repositório desde o último update ({resumo.TotalCommits}):", Color.Gold);
                        int exibir = Math.Min(6, resumo.Mensagens.Count);
                        for (int i = 0; i < exibir; i++)
                            Log("GIT", "  • " + resumo.Mensagens[i], Color.Silver);
                        if (resumo.Mensagens.Count > exibir)
                            Log("GIT", $"  ... e mais {resumo.Mensagens.Count - exibir} commit(s).", Color.Silver);
                    }
                }

                if (podeFazerIncremental && fonte.Sucesso && !fonte.ArvoreTruncada)
                {
                    await AplicarAtualizacaoIncrementalAsync(fonte, manifestoLocal);
                }
                else
                {
                    if (podeFazerIncremental && (!fonte.Sucesso || fonte.ArvoreTruncada))
                        Log("AVISO", "Árvore muito grande para diff individual. Baixando pacote completo preservando configs...", Color.Gold);

                    await BaixarEInstalarZipCompletoAsync(fonte, forcarReinstalacaoLimpa);
                }
            }
            catch (Exception ex)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("ERRO", "Falha durante a atualização: " + ex.Message, Color.Salmon);
                Log("INFO", "Seus arquivos anteriores foram preservados.", Color.Silver);
            }
            finally
            {
                if ((modoGraficoAntes == ModoGrafico.Desempenho || modoGraficoAntes == ModoGrafico.Qualidade) &&
                    GraficoService.ObterModo(_pastaJogo) != modoGraficoAntes)
                {
                    ResultadoGrafico reaplicado = await Task.Run(() => GraficoService.Aplicar(_pastaJogo, modoGraficoAntes, null));
                    if (reaplicado.Sucesso)
                        Log("GRÁFICO", "Modo gráfico " + GraficoService.RotuloModo(modoGraficoAntes) + " reaplicado após a atualização.", Color.Orange);
                    else
                        Log("AVISO", "Não foi possível reaplicar o modo gráfico " + GraficoService.RotuloModo(modoGraficoAntes) + ": " + reaplicado.Erro, Color.Gold);
                }

                await RecalcularDivergenciasDiscoAsync();
                AtualizarPainelStatus();
            }
        }

        private async Task AplicarAtualizacaoIncrementalAsync(
            FonteModpack fonte,
            Dictionary<string, string> manifestoLocal)
        {
            var git = fonte.Commit;
            var arquivosRemotos = fonte.Arquivos;

            if (!GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo) &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                Log("INFO", "Modpack restaurado da gaveta para aplicar atualizações...", Color.Silver);
            }

            var paraBaixar = new List<string>();
            var paraRemover = new List<string>();
            int inalterados = 0;

            await Task.Run(() =>
            {
                foreach (var par in arquivosRemotos)
                {
                    string caminhoRel = par.Key;
                    string shaRemoto = par.Value;
                    string caminhoDisco = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, caminhoRel);

                    if (SyncConfigService.EhItemPastaConfig(caminhoRel))
                    {
                        if (manifestoLocal.TryGetValue(caminhoRel, out string shaLocal) &&
                            string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(caminhoDisco))
                        {
                            inalterados++;
                            SyncConfigService.GarantirConfigBaseSeAusenteEIgual(_pastaJogo, caminhoRel, shaRemoto);
                        }
                        else
                        {
                            paraBaixar.Add(caminhoRel);
                        }
                    }
                    else
                    {
                        // Para DLLs, assets, patchers e Doorstop: confere o SHA-1 real no disco
                        // para corrigir inclusive arquivos em versão adiantada, antiga ou alterada
                        if (File.Exists(caminhoDisco) &&
                            string.Equals(GameStorageService.CalcularGitBlobSha1(caminhoDisco), shaRemoto, StringComparison.OrdinalIgnoreCase))
                        {
                            inalterados++;
                        }
                        else
                        {
                            paraBaixar.Add(caminhoRel);
                        }
                    }
                }

                foreach (var par in manifestoLocal)
                {
                    if (!arquivosRemotos.ContainsKey(par.Key))
                        paraRemover.Add(par.Key);
                }
            });

            Log("INFO", $"Diferenças encontradas: {paraBaixar.Count} arquivo(s) para baixar/atualizar, {paraRemover.Count} removido(s), {inalterados} inalterado(s).", Color.LightSkyBlue);

            if (paraBaixar.Count == 0 && paraRemover.Count == 0)
            {
                await Task.Run(() =>
                {
                    GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, fonte.EhBeta);
                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                    SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosRemotos);
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Todos os arquivos de mod já estão idênticos ao GitHub!", Color.LightGreen);
                return;
            }

            string pastaBackupCfg = await Task.Run(() => SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, permitirFallbackGavetaOff: false));
            if (!string.IsNullOrEmpty(pastaBackupCfg))
                Log("BACKUP", "Backup das configs salvo em: " + Path.GetFileName(pastaBackupCfg), Color.Silver);

            int configsMescladas = 0;
            int configsPreservadas = 0;

            if (paraBaixar.Count > 0 && paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);

                    bool preservou = await Task.Run(() => SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, bytes));
                    if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                    {
                        configsMescladas++;
                        if (preservou)
                        {
                            configsPreservadas++;
                            Log("CFG", "Config mesclada (mantidos seus ajustes onde não houve conflito): " + Path.GetFileName(rel), Color.Cyan);
                        }
                        else
                        {
                            Log("CFG", "Config atualizada: " + Path.GetFileName(rel), Color.Silver);
                        }
                    }

                    int pct = (int)Math.Round(((i + 1) * 100.0) / paraBaixar.Count);
                    DefinirProgresso(pct, ProgressBarStyle.Continuous);
                }
            }
            else if (paraBaixar.Count > AppConfig.LimiteArquivosDownloadIndividual)
            {
                string zipTemp = Path.Combine(Path.GetTempPath(), "repo_diff_" + Guid.NewGuid().ToString("N") + ".zip");

                try
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    Log("INFO", "Muitos arquivos mudaram (" + paraBaixar.Count + "). Obtendo pacote compactado para aplicar só as diferenças...", Color.LightSkyBlue);
                    await GitHubService.ObterOuBaixarZipCommitAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind) =>
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    var conjuntoBaixar = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);

                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;

                                string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel))
                                    continue;

                                using (var ms = new MemoryStream())
                                using (var stream = entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    bool preservou = SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, ms.ToArray());
                                    if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                                    {
                                        configsMescladas++;
                                        if (preservou)
                                        {
                                            configsPreservadas++;
                                            LogSeguro("CFG", "Config mesclada (mantidos seus ajustes): " + Path.GetFileName(rel), Color.Cyan);
                                        }
                                    }
                                }
                            }
                        }
                    });
                }
                finally
                {
                    if (File.Exists(zipTemp))
                    {
                        try { GameStorageService.ExcluirArquivoSeguro(zipTemp); } catch { }
                    }
                }
            }

            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoleto(_pastaJogo, relRemovido, (tag, msg) => LogSeguro(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config"));
                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, fonte.EhBeta);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosRemotos);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            string rotuloCanal = fonte.EhBeta ? " [BETA]" : "";
            Log("OK", $"Atualização inteligente{rotuloCanal} concluída com sucesso!", Color.LightGreen);
            if (configsPreservadas > 0)
                Log("INFO", $"{configsPreservadas} arquivo(s) de configuração mantiveram seus ajustes pessoais.", Color.LightGreen);
            else if (configsMescladas > 0)
                Log("INFO", $"{configsMescladas} arquivo(s) de configuração atualizado(s) conforme o GitHub.", Color.Silver);
        }

        private async Task BaixarEInstalarZipCompletoAsync(
            FonteModpack fonte,
            bool forcarReinstalacaoLimpa)
        {
            var git = fonte.Commit;
            var arvoreRemota = fonte.Arquivos;
            string zipTemp = Path.Combine(Path.GetTempPath(), "repo_full_" + Guid.NewGuid().ToString("N") + ".zip");
            string pastaBaseTemp = null;
            int configsPreservadas = 0;

            try
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", $"Obtendo pacote completo do GitHub ({fonte.RepoGitHub})...", Color.LightSkyBlue);
                await GitHubService.ObterOuBaixarZipCommitAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind) =>
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                Log("OK", "Download concluído. Validando integridade...", Color.LightGreen);
                DefinirProgresso(0, ProgressBarStyle.Marquee);

                await Task.Run(() =>
                {
                    GameStorageService.ValidarZipDoModpack(zipTemp);

                    string pastaBackupConfigs = SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, permitirFallbackGavetaOff: true);
                    if (!string.IsNullOrEmpty(pastaBackupConfigs))
                        LogSeguro("BACKUP", "Backup das configs salvo em: " + Path.GetFileName(pastaBackupConfigs), Color.Silver);

                    string pastaBaseCfg = SyncConfigService.CaminhoPastaConfigBase(_pastaJogo);
                    if (!forcarReinstalacaoLimpa && Directory.Exists(pastaBaseCfg))
                    {
                        pastaBaseTemp = Path.Combine(Path.GetTempPath(), "repo_cfgbase_" + Guid.NewGuid().ToString("N"));
                        GameStorageService.CopiarDiretorioRecursivo(pastaBaseCfg, pastaBaseTemp);
                    }

                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold));
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                    if (Directory.Exists(pastaBaseCfg))
                        GameStorageService.ExcluirDiretorioSeguro(pastaBaseCfg);

                    GameStorageService.ExtrairZipDoGitHubESalvarBase(zipTemp, _pastaJogo);

                    if (!forcarReinstalacaoLimpa && !string.IsNullOrEmpty(pastaBackupConfigs))
                    {
                        configsPreservadas = SyncConfigService.AplicarMergePosExtracaoZip(
                            _pastaJogo,
                            pastaBackupConfigs,
                            pastaBaseTemp,
                            (tag, msg) => LogSeguro(tag, msg, Color.Cyan));
                    }

                    if (arvoreRemota != null && arvoreRemota.Count > 0)
                        SyncConfigService.SalvarManifestoLocal(_pastaJogo, arvoreRemota);

                    GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, fonte.EhBeta);
                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    SyncConfigService.GerarArquivoSyncAssinado(
                        _pastaJogo,
                        git.CommitSha,
                        git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                        arvoreRemota ?? SyncConfigService.LerManifestoLocal(_pastaJogo));
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string rotuloCanal = fonte.EhBeta ? " [BETA]" : "";
                Log("OK", $"Modpack do NoobSupremo{rotuloCanal} instalado e HABILITADO com sucesso!", Color.LightGreen);
                if (configsPreservadas > 0)
                    Log("INFO", $"{configsPreservadas} arquivo(s) de configuração mantiveram seus ajustes pessoais.", Color.LightGreen);
                Log("INFO", "Versão aplicada: " + git.DataLocal.ToString("dd/MM/yyyy 'às' HH:mm:ss") + " (" + git.CommitCurto + ").", Color.Silver);
            }
            finally
            {
                if (File.Exists(zipTemp))
                {
                    try { File.Delete(zipTemp); } catch { }
                }
                if (!string.IsNullOrEmpty(pastaBaseTemp) && Directory.Exists(pastaBaseTemp))
                {
                    try { GameStorageService.ExcluirDiretorioSeguro(pastaBaseTemp); } catch { }
                }
            }
        }

        // ============================================================
        // AÇÃO 3: DESABILITAR SÓ MODPACK (NO ADM: DESABILITA TODOS MODS PRIVADOS VIA Publico.txt)
        // ============================================================
        private async Task DesabilitarApenasNoobSupremoAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            if (ModoAdmin)
            {
                await DesabilitarModsPrivadosAdminAsync();
                return;
            }

            Log("AÇÃO", "--- DESABILITAR APENAS MODS DO NOOBSUPREMO ---", Color.Cyan);

            bool nossoAtivo = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
            string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
            bool temBackupPessoal = GameStorageService.PastaTemModsPessoaisReais(pastaBackup);
            bool temGavetaOff = GameStorageService.GavetaTemNossoModpack(gavetaOff);

            if (!nossoAtivo)
            {
                if (temBackupPessoal &&
                    (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) || GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    await Task.Run(() =>
                    {
                        if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo))
                            GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                        GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                        GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    });

                    Log("OK", "Mods pessoais restaurados! Os mods do NoobSupremo continuam desabilitados.", Color.LightGreen);
                }
                else if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                {
                    const string msg = "Os mods do NoobSupremo já estão desabilitados!\n\nAtualmente apenas a base limpa do BepInEx (menu de mods) está ativa.";
                    Log("INFO", "Os mods do NoobSupremo já estão desabilitados (BepInEx ativo apenas com o menu de mods).", Color.Silver);
                    AtualizarPainelStatus();
                    MessageBox.Show(msg, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                else if (GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo))
                {
                    const string msg = "Os mods do NoobSupremo já estão desabilitados!\n\nApenas seus mods pessoais estão ativos no momento.";
                    Log("INFO", "Os mods do NoobSupremo já estão desabilitados e seus mods pessoais já estão ativos.", Color.Silver);
                    AtualizarPainelStatus();
                    MessageBox.Show(msg, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                else if (temGavetaOff)
                {
                    List<string> mantidos = await Task.Run(() => GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo));
                    RegistrarLogBaseBepInEx(mantidos, true);
                }
                else
                {
                    const string msg = "Nenhum mod está instalado neste PC no momento.\n\nUse 'Baixar / Atualizar' para instalar o ModPack.";
                    Log("AVISO", "Nenhum mod instalado neste PC. Use 'Baixar / Atualizar' primeiro.", Color.Gold);
                    AtualizarPainelStatus();
                    MessageBox.Show(msg, "Nenhum mod instalado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                AtualizarPainelStatus();
                return;
            }

            bool restaurouPessoais = false;
            List<string> pluginsBaseMantidos = new List<string>();

            await Task.Run(() =>
            {
                if (Directory.Exists(gavetaOff))
                    GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);

                if (GameStorageService.PastaTemModsPessoaisReais(pastaBackup))
                {
                    GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                    GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    restaurouPessoais = true;
                }
                else
                {
                    pluginsBaseMantidos = GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo);
                }
            });

            if (restaurouPessoais)
                Log("OK", "Mods do NoobSupremo DESABILITADOS! Seus mods pessoais foram restaurados e estão ativos.", Color.LightGreen);
            else
                RegistrarLogBaseBepInEx(pluginsBaseMantidos, false);

            AtualizarPainelStatus();
        }

        private async Task DesabilitarModsPrivadosAdminAsync()
        {
            Log("ADM", "--- DESABILITAR MODS PRIVADOS (MODO PÚBLICO VIA Publico.txt) ---", Color.Gold);

            string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
            bool temNaRaiz = GameStorageService.RaizTemMarcadorNosso(_pastaJogo) ||
                             (Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) &&
                              !GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) &&
                              !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo));
            bool temNaGaveta = GameStorageService.GavetaTemNossoModpack(gavetaOff);

            if (!temNaRaiz && !temNaGaveta)
            {
                const string msg = "Nenhum mod está instalado neste PC no momento.\n\nUse 'Baixar / Atualizar' primeiro.";
                Log("AVISO", "Nenhum mod instalado neste PC. Use 'Baixar / Atualizar' primeiro.", Color.Gold);
                AtualizarPainelStatus();
                MessageBox.Show(msg, "Nenhum mod instalado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!temNaRaiz && temNaGaveta)
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                Log("INFO", "ModPack restaurado da gaveta para aplicar o filtro de mods públicos...", Color.Silver);
            }

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));
            List<string> entradasConfirmadas = await Task.Run(() => SyncConfigService.LerEntradasListaPublico(_pastaJogo));

            if (entradasConfirmadas.Count == 0)
            {
                Log("AVISO", "Publico.txt está vazio. Nenhum mod está confirmado para o Modo Público.", Color.Gold);
                var resp = MessageBox.Show(
                    "O arquivo Publico.txt está vazio (nenhum mod está confirmado como permitido no Modo Público).\n\n" +
                    "Tudo que não estiver listado nele será ocultado como privado.\n\n" +
                    "Deseja abrir o Publico.txt agora para escolher os mods permitidos?",
                    "Lista Publico.txt vazia",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );
                if (resp == DialogResult.Yes)
                    AbrirEditarListaPublico();
                AtualizarPainelStatus();
                return;
            }

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Cyan)));

            if (res.ArquivosMovidos == 0 && res.ArquivosReativados == 0)
            {
                string msg = $"Todos os mods privados já estão desabilitados!\n\nApenas os {res.ArquivosMantidos} arquivo(s) confirmado(s) em Publico.txt estão ativos em BepInEx\\plugins.";
                Log("INFO", "Todos os mods privados já estão desabilitados (Modo Público já ativo).", Color.Silver);
                AtualizarPainelStatus();
                MessageBox.Show(msg, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Log("OK", $"Mods privados DESABILITADOS! {res.ArquivosMovidos} arquivo(s) privado(s) ocultado(s) em Check Public\\Privado, {res.ArquivosMantidos} arquivo(s) confirmado(s) ativo(s) (e {res.ArquivosReativados} reativado(s) pela lista).", Color.LightGreen);
            AtualizarPainelStatus();
        }

        private void RegistrarLogBaseBepInEx(List<string> pluginsMantidos, bool veioDeVanilla)
        {
            string prefixo = veioDeVanilla
                ? "BepInEx ativado em modo limpo (sem os mods do NoobSupremo)."
                : "Mods do NoobSupremo DESABILITADOS! BepInEx mantido rodando sem os mods do pacote.";

            if (pluginsMantidos.Count > 0)
            {
                Log("OK", prefixo, Color.LightGreen);
                Log("INFO", "Mantido apenas para exibir o menu 'Mods': " + string.Join(", ", pluginsMantidos) + ".", Color.Silver);
            }
            else
            {
                Log("OK", prefixo, Color.LightGreen);
                Log("AVISO", "Nenhum plugin de menu (REPOConfig/MenuLib) encontrado; BepInEx rodando vazio.", Color.Gold);
            }
        }

        // ============================================================
        // AÇÃO 4: DESABILITAR TODOS OS MODS (JOGO 100% ORIGINAL/VANILLA)
        // ============================================================
        private async Task DesabilitarTodosModsAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("AÇÃO", "--- DESABILITAR TODOS OS MODS (JOGO ORIGINAL) ---", Color.Cyan);

            if (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo))
            {
                const string msg = "Todos os mods já estão desabilitados!\n\nO R.E.P.O. já está 100% original (vanilla).";
                Log("INFO", "Todos os mods já estão desabilitados. O R.E.P.O. está 100% original!", Color.Silver);
                AtualizarPainelStatus();
                MessageBox.Show(msg, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool eraNosso = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            bool eraBaseVazia = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);

            await Task.Run(() =>
            {
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);

                if (eraNosso || (ModoAdmin && !eraBaseVazia))
                {
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                    GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);
                }
                else if (eraBaseVazia)
                {
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
                    string marcadorBase = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
                    if (File.Exists(marcadorBase))
                        GameStorageService.ExcluirArquivoSeguro(marcadorBase);

                    string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
                    if (Directory.Exists(pastaBackup))
                        GameStorageService.ExcluirDiretorioSeguro(pastaBackup);

                    GameStorageService.MoverItensDeMod(_pastaJogo, pastaBackup);
                }
            });

            if (eraNosso || eraBaseVazia || ModoAdmin)
                Log("OK", "TODOS os mods e o BepInEx foram removidos da raiz! O R.E.P.O. está 100% original (vanilla).", Color.LightGreen);
            else
                Log("OK", "TODOS os mods foram desabilitados (seus mods pessoais foram guardados no backup). Jogo 100% original!", Color.LightGreen);

            AtualizarPainelStatus();
        }

        // ============================================================
        // AUXILIARES DE INTERFACE, STATUS E CONTROLE DO JOGO
        // ============================================================
        private bool PodeIgnorarTravaInstalador()
        {
            return ModoAdmin && _ignorarUpdateLauncher;
        }

        private bool JogoEstaAbrindo()
        {
            return !_jogoAberto && DateTime.UtcNow < _abrindoJogoAteUtc;
        }

        private bool ModsEstaoDesatualizados()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return false;
            if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null) return false;

            bool ativoNosso = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNosso = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool temBepInExAdmin = ModoAdmin &&
                                   Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) &&
                                   !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo);

            if (!ativoNosso && !guardadoNosso && !temBepInExAdmin)
                return false;

            if (_divergenciasDiscoAtuais >= 0)
                return _divergenciasDiscoAtuais > 0;

            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            return !SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos);
        }

        private bool BloquearSeInstaladorDesatualizado()
        {
            if (!_instaladorDesatualizado)
                return false;

            if (PodeIgnorarTravaInstalador())
            {
                Log("AVISO", "Executável desatualizado em relação ao GitHub (prosseguindo no Modo ADM).", Color.Gold);
                return false;
            }

            Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versão!)' primeiro.", Color.Salmon);
            return true;
        }

        private bool ValidarAmbienteAntesDeAlterar(bool exigirJogoFechado = true)
        {
            if (BloquearSeInstaladorDesatualizado())
                return false;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botão 'Alterar Pasta').", Color.Salmon);
                return false;
            }

            if (exigirJogoFechado && Process.GetProcessesByName("REPO").Length > 0)
            {
                Log("ERRO", "O R.E.P.O. está aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                MessageBox.Show(
                    "O jogo R.E.P.O. está aberto no momento.\nFeche o jogo completamente (ou clique em 'Fechar R.E.P.O.') e tente novamente.",
                    "Jogo em execução", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private async Task ExecutarComTravaAsync(Func<Task> acao)
        {
            if (_ocupado) return;
            _ocupado = true;
            DefinirControlesAtivos(false);

            try
            {
                await acao();
            }
            catch (Exception ex)
            {
                Log("ERRO", "Erro inesperado: " + ex.Message, Color.Salmon);
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                    await RecalcularDivergenciasDiscoAsync();
                _ocupado = false;
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                AtualizarPainelStatus();
                DefinirControlesAtivos(true);
                AtualizarEstadoJogoAberto();
            }
        }

        private void AtualizarPainelStatus()
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(AtualizarPainelStatus));
                return;
            }

            if (string.IsNullOrEmpty(_pastaJogo))
            {
                lblStatusMod.Text = "Estado Atual: Pasta do jogo não selecionada";
                lblStatusMod.ForeColor = Color.DarkRed;
                lblStatusVersao.Text = "Modpack: Aguardando pasta do jogo";
                lblStatusBackup.Text = "Mods Pessoais: -";
                lblStatusServidor.Text = "Servidor (ADM): -";
                AtualizarPainelGrafico();
                AtualizarPainelCanal();
                AtualizarLayoutJanela();
                return;
            }

            bool ativoNosso = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool baseVaziaAtiva = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);
            bool guardadoNosso = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            bool temBackupEstavel = GameStorageService.TemBackupEstavel(_pastaJogo);
            string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
            bool temBackupAmigo = GameStorageService.PastaTemModsPessoaisReais(pastaBackup);
            bool raizTemAmigo = !GameStorageService.RaizTemMarcadorNosso(_pastaJogo) &&
                                !baseVaziaAtiva &&
                                !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo) &&
                                GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo);

            if (ModoAdmin)
            {
                btnAtualizar.Text = canalBeta
                    ? "Baixar / Atualizar [BETA - ADM]\nAtualiza o Beta preservando configs"
                    : "Baixar / Atualizar (ADM)\nPreserva configs e mods extras";
            }
            else if (ModoBetaOuAdmin)
            {
                btnAtualizar.Text = canalBeta
                    ? "Baixar / Atualizar [BETA]\nVerifica mudanças no pacote Beta"
                    : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
            }
            else
            {
                btnAtualizar.Text = canalBeta
                    ? "Baixar / Atualizar (Estável)\nVolta p/ versão Estável e atualiza"
                    : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
            }

            if (ativoNosso)
            {
                lblStatusMod.Text = canalBeta
                    ? "Estado Atual: Mods do NoobSupremo HABILITADOS [CANAL BETA]"
                    : "Estado Atual: Mods do NoobSupremo HABILITADOS";
                lblStatusMod.ForeColor = canalBeta
                    ? Color.FromArgb(106, 54, 176)
                    : Color.FromArgb(24, 128, 66);
            }
            else if (baseVaziaAtiva)
            {
                lblStatusMod.Text = "Estado Atual: BepInEx ativo SEM mods (só menu 'Mods')";
                lblStatusMod.ForeColor = Color.FromArgb(196, 110, 15);
            }
            else if (raizTemAmigo)
            {
                lblStatusMod.Text = "Estado Atual: Apenas Mods Pessoais ATIVOS";
                lblStatusMod.ForeColor = Color.FromArgb(37, 110, 196);
            }
            else
            {
                lblStatusMod.Text = canalBeta
                    ? "Estado Atual: TODOS OS MODS DESABILITADOS [Beta guardado]"
                    : "Estado Atual: TODOS OS MODS DESABILITADOS (Jogo Original)";
                lblStatusMod.ForeColor = Color.FromArgb(176, 56, 48);
            }

            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            string nomePack = canalBeta ? "Modpack BETA" : "Modpack NoobSupremo";

            bool emDiaComArvore = (ativoNosso || guardadoNosso) &&
                                  _fonteCanalAtivo != null &&
                                  _fonteCanalAtivo.Sucesso &&
                                  _fonteCanalAtivo.Arquivos != null &&
                                  (_divergenciasDiscoAtuais >= 0
                                      ? _divergenciasDiscoAtuais == 0
                                      : SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos));

            if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
            {
                lblStatusVersao.Text = string.IsNullOrEmpty(logLocal.TextoDownload)
                    ? nomePack + ": Sem conexão com o GitHub (nunca baixado)"
                    : "Último download: " + logLocal.TextoDownload + " (GitHub offline)";
                lblStatusVersao.ForeColor = Color.FromArgb(110, 110, 110);
            }
            else if (emDiaComArvore)
            {
                string sufixoData = string.IsNullOrEmpty(logLocal.TextoDownload)
                    ? ""
                    : " (atualizado em " + logLocal.TextoDownload + ")";
                lblStatusVersao.Text = nomePack + ": EM DIA" + sufixoData;
                lblStatusVersao.ForeColor = canalBeta ? Color.FromArgb(106, 54, 176) : Color.FromArgb(24, 128, 66);
            }
            else
            {
                int mudancas = _divergenciasDiscoAtuais > 0
                    ? _divergenciasDiscoAtuais
                    : SyncConfigService.ContarTotalMudancas(manifestoLocal, _fonteCanalAtivo.Arquivos);
                lblStatusVersao.Text = (ativoNosso || guardadoNosso) && (manifestoLocal.Count > 0 || _divergenciasDiscoAtuais > 0)
                    ? $"{nomePack}: ATUALIZAÇÃO DISPONÍVEL ({mudancas} arquivo(s) diferente(s))"
                    : $"{nomePack}: PRONTO PARA BAIXAR";
                lblStatusVersao.ForeColor = Color.FromArgb(196, 80, 20);
            }

            if (canalBeta && temBackupEstavel)
                lblStatusBackup.Text = ModoBetaOuAdmin
                    ? "Backup Estável: Salvo localmente (escolha 'ESTÁVEL' no seletor de canal para restaurar)"
                    : "Backup Estável: Salvo localmente (clique em 'Baixar / Atualizar' para restaurar)";
            else if (temBackupAmigo)
                lblStatusBackup.Text = "Mods Pessoais: Guardados no backup (voltam ao clicar em 'Desabilitar só ModPack')";
            else if (raizTemAmigo)
                lblStatusBackup.Text = "Mods Pessoais: Ativos no jogo agora (ficam salvos em backup ao habilitar NoobSupremo)";
            else
                lblStatusBackup.Text = "Mods Pessoais: Nenhum detectado";

            if (ModoAdmin)
            {
                var statusSv = SyncConfigService.ObterStatusServidorAdmin(_pastaJogo);
                if (statusSv.EhPublico)
                {
                    lblStatusServidor.Text = $"Modo ADM: PÚBLICO ({statusSv.QuantidadeArquivosOcultos} arquivo(s) privado(s) desabilitado(s))";
                    lblStatusServidor.ForeColor = Color.FromArgb(20, 125, 118);
                }
                else
                {
                    lblStatusServidor.Text = "Modo ADM: COMPLETO (todos os mods ativos, inclusive privados)";
                    lblStatusServidor.ForeColor = Color.FromArgb(42, 102, 178);
                }
            }

            AtualizarPainelGrafico();
            AtualizarPainelCanal();
            AtualizarLayoutJanela();
        }

        private async Task AbrirJogoSteamAsync()
        {
            if (_ocupado || _jogoAberto || JogoEstaAbrindo())
                return;

            // Trava imediatamente o botão para impedir múltiplos cliques enquanto a Steam abre o jogo
            _abrindoJogoAteUtc = DateTime.UtcNow.AddSeconds(SegundosCarenciaAberturaJogo);
            AtualizarEstadoJogoAberto();

            try
            {
                if (ModoAdmin && !_ocupado)
                {
                    await TentarAutoCarimbarAdminAsync(consultarOrigemAntes: true);
                    AtualizarPainelStatus();
                }

                Log("INFO", "Abrindo R.E.P.O. pela Steam...", Color.LightSkyBlue);
                Process.Start(new ProcessStartInfo("steam://rungameid/" + AppConfig.SteamAppId) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _abrindoJogoAteUtc = DateTime.MinValue;
                Log("ERRO", "Não foi possível abrir o jogo pela Steam: " + ex.Message, Color.Salmon);
                AtualizarEstadoJogoAberto();
            }
        }

        private void FecharJogo()
        {
            try
            {
                Process[] processos = Process.GetProcessesByName("REPO");
                if (processos.Length == 0)
                {
                    _abrindoJogoAteUtc = DateTime.MinValue;
                    Log("INFO", "O R.E.P.O. não está aberto no momento.", Color.Silver);
                    AtualizarEstadoJogoAberto();
                    return;
                }

                int fechados = 0;
                foreach (Process p in processos)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(2000) && !p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(2000);
                            }
                            fechados++;
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }

                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                _abrindoJogoAteUtc = DateTime.MinValue;
                Log("OK", $"R.E.P.O. fechado com sucesso ({fechados} processo(s) encerrado(s)).", Color.LightGreen);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível fechar o R.E.P.O.: " + ex.Message, Color.Salmon);
            }
            finally
            {
                AtualizarEstadoJogoAberto();
            }
        }

        private void AtualizarEstadoJogoAberto()
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(AtualizarEstadoJogoAberto));
                return;
            }

            bool abertoAgora = Process.GetProcessesByName("REPO").Length > 0;
            _jogoAberto = abertoAgora;

            if (abertoAgora)
                _abrindoJogoAteUtc = DateTime.MinValue;

            bool abrindoAgora = JogoEstaAbrindo();
            bool baseLiberada = !_ocupado && (!_instaladorDesatualizado || PodeIgnorarTravaInstalador());

            if (abertoAgora)
                btnAbrirJogo.Text = "R.E.P.O. já está aberto";
            else if (abrindoAgora)
                btnAbrirJogo.Text = "Abrindo R.E.P.O....";
            else
                btnAbrirJogo.Text = "Abrir R.E.P.O. pela Steam";

            AplicarEstadoBotao(btnAbrirJogo, baseLiberada && !abertoAgora && !abrindoAgora);

            btnFecharJogo.Text = abertoAgora ? "Fechar R.E.P.O. (Aberto)" : "Fechar R.E.P.O.";
            AplicarEstadoBotao(btnFecharJogo, baseLiberada && abertoAgora);

            AtualizarPainelGrafico();
            AtualizarPainelCanal();
        }

        private void DefinirControlesAtivos(bool ativo)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => DefinirControlesAtivos(ativo)));
                return;
            }

            bool liberarModBotoes = ativo && (!_instaladorDesatualizado || PodeIgnorarTravaInstalador());

            AplicarEstadoBotao(btnHabilitar, liberarModBotoes);
            AplicarEstadoBotao(btnAtualizar, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarNoob, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarTodos, liberarModBotoes);
            AplicarEstadoBotao(btnAlterarPasta, liberarModBotoes);
            AplicarEstadoBotao(btnAbrirJogo, liberarModBotoes && !_jogoAberto && !JogoEstaAbrindo());
            AplicarEstadoBotao(btnFecharJogo, liberarModBotoes && _jogoAberto);

            AplicarEstadoBotao(btnAtualizarInstalador, ativo);
            AplicarEstadoBotao(btnAcesso, ativo);

            // Controles do painel ADM (caixinhas ficam sempre clicáveis quando ocioso para permitir liberar a trava)
            AplicarEstadoBotao(btnAdminCarimbarSync, liberarModBotoes && ModoAdmin);
            AplicarEstadoBotao(btnAdminWhitelist, ativo && ModoAdmin);
            AplicarEstadoBotao(btnAdminListaPublico, ativo && ModoAdmin);
            AplicarEstadoBotao(btnAdminPromoverBetaEstavel, ativo && ModoAdmin);
            chkIgnorarUpdateLauncher.Enabled = ativo && ModoAdmin;
            chkIgnorarUpdateMods.Enabled = ativo && ModoAdmin;

            AtualizarPainelGrafico(forcar: true);
            AtualizarPainelCanal(forcar: true);
        }

        // ============================================================
        // MODO GRÁFICO (DESEMPENHO / ORIGINAL / QUALIDADE)
        // BepInEx\grafico\<Perfil>  <->  BepInEx\plugins\<Perfil>
        // ============================================================
        private async Task AplicarModoGraficoAsync(ModoGrafico alvo)
        {
            ModoGrafico atual = GraficoService.ObterModo(_pastaJogo);
            if (atual == alvo)
            {
                Log("GRÁFICO", "O modo " + GraficoService.RotuloModo(alvo) + " já está ativo. Nada a fazer.", Color.Silver);
                return;
            }

            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("GRÁFICO", "--- TROCAR MODO GRÁFICO: " + GraficoService.RotuloModo(atual) + " -> " + GraficoService.RotuloModo(alvo) + " ---", Color.Orange);
            DefinirProgresso(0, ProgressBarStyle.Marquee);

            ResultadoGrafico resultado = await Task.Run(() =>
                GraficoService.Aplicar(_pastaJogo, alvo, msg => LogSeguro("GRÁFICO", msg, Color.Silver)));

            DefinirProgresso(resultado.Sucesso ? 100 : 0, ProgressBarStyle.Continuous);

            if (resultado.Sucesso)
            {
                Log("OK", "Modo gráfico agora: " + GraficoService.RotuloModo(resultado.ModoFinal) + ".", Color.LightGreen);
            }
            else
            {
                Log("ERRO", "Não foi possível aplicar o modo " + GraficoService.RotuloModo(alvo) + ": " + resultado.Erro, Color.Salmon);
                Log("INFO", "Modo gráfico atual no disco: " + GraficoService.RotuloModo(resultado.ModoFinal) + ".", Color.Silver);
            }

            _assinaturaGrafico = null;
            AtualizarPainelGrafico(forcar: true);
        }

        // Relê o disco e atualiza selo, textos e botões. Só mexe na tela quando algo mudou (sem piscar).
        private void AtualizarPainelGrafico(bool forcar = false)
        {
            if (IsDisposed || Disposing || painelGrafico == null) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => AtualizarPainelGrafico(forcar)));
                return;
            }

            bool pastaOk = !string.IsNullOrEmpty(_pastaJogo);
            bool pluginsOk = pastaOk && GraficoService.PastaPluginsExiste(_pastaJogo);
            ModoGrafico modo = pluginsOk ? GraficoService.ObterModo(_pastaJogo) : ModoGrafico.Original;
            bool dispDesempenho = pluginsOk && GraficoService.PerfilDisponivel(_pastaJogo, GraficoService.PerfilDesempenho);
            bool dispQualidade = pluginsOk && GraficoService.PerfilDisponivel(_pastaJogo, GraficoService.PerfilQualidade);

            bool instaladorLiberado = !_instaladorDesatualizado || PodeIgnorarTravaInstalador();
            bool jogoTravando = _jogoAberto || JogoEstaAbrindo();
            bool livre = !_ocupado && instaladorLiberado && !jogoTravando && pluginsOk;

            string assinatura = string.Join("|", pastaOk, pluginsOk, modo, dispDesempenho, dispQualidade, livre, jogoTravando, _ocupado);
            if (!forcar && assinatura == _assinaturaGrafico)
                return;
            _assinaturaGrafico = assinatura;

            // Selo "MODO ATUAL"
            string rotuloAtual;
            Color corAtual;
            if (!pastaOk)
            {
                rotuloAtual = "MODO ATUAL: PASTA NÃO SELECIONADA";
                corAtual = CorBotaoDesabilitado;
            }
            else if (!pluginsOk)
            {
                rotuloAtual = "MODO ATUAL: ORIGINAL (sem mods)";
                corAtual = CorGraficoOriginal;
            }
            else
            {
                rotuloAtual = "MODO ATUAL: " + GraficoService.RotuloModo(modo);
                corAtual = modo == ModoGrafico.Desempenho ? CorGraficoDesempenho
                         : modo == ModoGrafico.Qualidade ? CorGraficoQualidade
                         : modo == ModoGrafico.Misto ? CorGraficoErro
                         : CorGraficoOriginal;
            }
            lblGraficoAtual.Text = rotuloAtual;
            lblGraficoAtual.BackColor = corAtual;

            // Botões: o ativo ganha borda dourada e a marca "ATIVO"
            AplicarVisualBotaoGrafico(btnGraficoDesempenho, "DESEMPENHO", "Mais FPS, visual leve",
                modo == ModoGrafico.Desempenho || modo == ModoGrafico.Misto, livre && dispDesempenho, dispDesempenho || !pluginsOk);
            AplicarVisualBotaoGrafico(btnGraficoOriginal, "ORIGINAL", "Visual padrão do jogo",
                modo == ModoGrafico.Original, livre, true);
            AplicarVisualBotaoGrafico(btnGraficoQualidade, "QUALIDADE", "Visual mais bonito",
                modo == ModoGrafico.Qualidade || modo == ModoGrafico.Misto, livre && dispQualidade, dispQualidade || !pluginsOk);

            // Dica / explicação sempre clara embaixo
            string dica;
            if (!pastaOk)
                dica = "Selecione a pasta do jogo para escolher o modo gráfico.";
            else if (!pluginsOk)
                dica = "ModPack não está ativo. Clique em 'Habilitar ModPack' para liberar o modo gráfico.";
            else if (jogoTravando)
                dica = "Feche o R.E.P.O. para trocar o modo gráfico.";
            else if (modo == ModoGrafico.Misto)
                dica = "ATENÇÃO: Desempenho e Qualidade estão juntos em plugins. Clique em um modo para corrigir.";
            else if (!dispDesempenho && !dispQualidade)
                dica = "Pastas BepInEx\\grafico\\Desempenho e \\Qualidade não encontradas. Clique em 'Baixar / Atualizar'.";
            else if (modo == ModoGrafico.Desempenho)
                dica = "Em uso: BepInEx\\plugins\\Desempenho  |  Qualidade guardada em BepInEx\\grafico";
            else if (modo == ModoGrafico.Qualidade)
                dica = "Em uso: BepInEx\\plugins\\Qualidade  |  Desempenho guardada em BepInEx\\grafico";
            else
                dica = "Jogo com visual original. Desempenho e Qualidade guardados em BepInEx\\grafico.";
            lblGraficoDica.Text = dica;
            lblGraficoDica.ForeColor = modo == ModoGrafico.Misto ? Color.FromArgb(255, 150, 140) : Color.FromArgb(190, 198, 210);
        }

        // Relê o disco e atualiza selo, textos e botões do painel de Canal (Estável / Beta).
        private void AtualizarPainelCanal(bool forcar = false)
        {
            if (IsDisposed || Disposing || painelBeta == null) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => AtualizarPainelCanal(forcar)));
                return;
            }

            if (!ModoBetaOuAdmin)
            {
                _assinaturaCanal = null;
                return;
            }

            bool pastaOk = !string.IsNullOrEmpty(_pastaJogo);
            bool canalBeta = pastaOk && GameStorageService.CanalAtualEhBeta(_pastaJogo);
            bool temBackupEstavel = pastaOk && GameStorageService.TemBackupEstavel(_pastaJogo);
            bool temBackupBeta = pastaOk && GameStorageService.TemBackupBeta(_pastaJogo);

            bool instaladorLiberado = !_instaladorDesatualizado || PodeIgnorarTravaInstalador();
            bool jogoTravando = _jogoAberto || JogoEstaAbrindo();
            bool livre = !_ocupado && instaladorLiberado && !jogoTravando && pastaOk;

            string assinatura = string.Join("|", pastaOk, canalBeta, temBackupEstavel, temBackupBeta, livre, jogoTravando, _ocupado, ModoAdmin);
            if (!forcar && assinatura == _assinaturaCanal)
                return;
            _assinaturaCanal = assinatura;

            lblBetaTitulo.Text = ModoAdmin ? "CANAL DO MODPACK (ADM)" : "CANAL DO MODPACK";

            if (!pastaOk)
            {
                lblBetaAtual.Text = "CANAL ATUAL: SEM PASTA";
                lblBetaAtual.BackColor = CorBotaoDesabilitado;
            }
            else if (canalBeta)
            {
                lblBetaAtual.Text = "CANAL ATUAL: BETA";
                lblBetaAtual.BackColor = CorCanalBeta;
            }
            else
            {
                lblBetaAtual.Text = "CANAL ATUAL: ESTÁVEL";
                lblBetaAtual.BackColor = CorCanalEstavel;
            }

            AplicarVisualBotaoGrafico(btnCanalEstavel, "ESTÁVEL", "Versão oficial do grupo",
                pastaOk && !canalBeta, livre, true);
            AplicarVisualBotaoGrafico(btnCanalBeta, "BETA", "Versão de testes",
                pastaOk && canalBeta, livre, true);

            string dica;
            if (!pastaOk)
                dica = "Selecione a pasta do jogo para escolher entre Estável e Beta.";
            else if (jogoTravando)
                dica = "Feche o R.E.P.O. para trocar o canal do ModPack.";
            else if (canalBeta)
                dica = temBackupEstavel
                    ? "Em uso: repo_mods_git_beta  |  Backup Estável pronto p/ retorno rápido"
                    : "Em uso: repo_mods_git_beta  |  Use 'Baixar / Atualizar' para atualizar o Beta";
            else
                dica = temBackupBeta
                    ? "Em uso: repo_mods (Estável)  |  Backup Beta salvo p/ retorno rápido"
                    : "Em uso: repo_mods (Estável)  |  Clique em BETA para testar novidades";

            lblBetaDica.Text = dica;
        }

        private void AplicarVisualBotaoGrafico(Button btn, string nome, string descricao, bool ativo, bool habilitado, bool disponivel)
        {
            btn.Text = ativo
                ? "● " + nome + " (ATIVO)\n" + descricao
                : nome + "\n" + (disponivel ? descricao : "(Em trabalho)");

            btn.FlatAppearance.BorderSize = ativo ? 3 : 0;
            btn.FlatAppearance.BorderColor = Color.Gold;

            // O botão ativo mantém a cor viva quando ocioso; durante operação bloqueia junto com o restante
            AplicarEstadoBotao(btn, habilitado || (ativo && !_ocupado));
        }

        private void AplicarEstadoBotao(Button btn, bool habilitado)
        {
            btn.Enabled = habilitado;
            if (btn.Tag is Color corOriginal)
                btn.BackColor = habilitado ? corOriginal : CorBotaoDesabilitado;
            btn.ForeColor = habilitado ? Color.White : Color.FromArgb(235, 238, 242);
        }

        private void DefinirProgresso(int valor, ProgressBarStyle estilo)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => DefinirProgresso(valor, estilo)));
                return;
            }

            barraProgresso.Style = estilo;
            if (estilo == ProgressBarStyle.Continuous)
                barraProgresso.Value = Math.Max(barraProgresso.Minimum, Math.Min(barraProgresso.Maximum, valor));
        }

        private void LogSeguro(string tipo, string mensagem, Color cor)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
                Invoke(new Action(() => Log(tipo, mensagem, cor)));
            else
                Log(tipo, mensagem, cor);
        }

        private void Log(string tipo, string mensagem, Color cor)
        {
            if (IsDisposed || Disposing) return;
            string hora = DateTime.Now.ToString("HH:mm:ss");

            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.SelectionLength = 0;

            txtLog.SelectionColor = Color.Gray;
            txtLog.AppendText($"[{hora}] ");

            txtLog.SelectionColor = cor;
            txtLog.AppendText($"[{tipo}] ");

            txtLog.SelectionColor = Color.FromArgb(230, 235, 242);
            txtLog.AppendText(mensagem + Environment.NewLine);

            txtLog.ScrollToCaret();
        }
    }
}
