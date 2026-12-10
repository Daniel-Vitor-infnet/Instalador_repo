using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public enum ModoJogo
    {
        Estavel,
        Beta
    }

    public sealed class EntradaLog
    {
        public string Hora { get; set; }
        public string Tipo { get; set; }
        public string Mensagem { get; set; }
        public Color Cor { get; set; }
    }

    public sealed class EstadoSnapshot
    {
        public string VersaoApp { get; set; }
        public TipoAcesso AcessoAtual { get; set; }
        public bool ModoAdmin { get; set; }
        public bool ModoBetaOuAdmin { get; set; }
        public bool Ocupado { get; set; }
        public bool JogoAberto { get; set; }
        public bool JogoAbrindo { get; set; }
        public bool InstaladorDesatualizado { get; set; }
        public bool IgnorarUpdateLauncher { get; set; }
        public bool IgnorarUpdateMods { get; set; }

        public string PastaJogo { get; set; }
        public string TextoCaminhoJogo { get; set; }
        public bool PastaOk { get; set; }
        public bool PluginsOk { get; set; }

        public bool CanalBeta { get; set; }
        public bool EstavelBaixado { get; set; }
        public bool BetaBaixado { get; set; }
        public bool MostrarAvisoMods { get; set; }
        public string TextoAvisoMods { get; set; }

        public string TextoStatusMod { get; set; }
        public Color CorStatusMod { get; set; }
        public string TextoStatusVersao { get; set; }
        public Color CorStatusVersao { get; set; }
        public string TextoStatusBackup { get; set; }
        public string TextoStatusServidor { get; set; }
        public Color CorStatusServidor { get; set; }

        public ModoGrafico ModoGraficoAtual { get; set; }
        public bool DispBatata { get; set; }
        public bool DispDesempenho { get; set; }
        public bool DispQualidade { get; set; }
        public string TextoGraficoAtual { get; set; }
        public string TextoGraficoDica { get; set; }

        public ModoJogo ModoJogoAtual { get; set; }
        public int QtdArquivosPrivadosOcultos { get; set; }
        public string TextoModoJogoTitulo { get; set; }
        public string TextoModoJogoAtual { get; set; }
        public string TextoModoJogoDica { get; set; }

        public string TextoBtnAcesso { get; set; }
        public string TextoBtnInstalador { get; set; }
        public string TextoBtnHabilitar { get; set; }
        public string TextoBtnAtualizar { get; set; }
        public string TextoBtnDesabilitarNoob { get; set; }
        public string TextoBtnAbrirJogo { get; set; }
        public string TextoBtnFecharJogo { get; set; }

        public bool LiberarModBotoes { get; set; }
        public bool PodeAbrirJogo { get; set; }
        public bool PodeFecharJogo { get; set; }
        public bool PodeTrocarGrafico { get; set; }
        public bool PodeTrocarModoJogo { get; set; }

        public int ProgressoValor { get; set; }
        public ProgressBarStyle ProgressoEstilo { get; set; }
        public bool ModoPublicoAtivo { get; set; }
        public bool EnviandoLog { get; set; }
        public string StatusEnvioLog { get; set; }
        public bool EstadoModpackAtivo { get; set; }
        public bool EstadoBaseVazia { get; set; }
        public string EstadoInstalacao { get; set; } = "Vanilla";
        public bool EstadoLogsCompletos { get; set; }
        public bool BloquearInterface { get; set; }
        public string TituloOperacao { get; set; }
        public string DetalheOperacao { get; set; }
        public ModoGrafico ModoGraficoGlobal { get; set; }
        public bool AguardandoConfirmacao { get; set; }
        public bool ConclusaoSucesso { get; set; }
        public string ConclusaoTitulo { get; set; }
        public string ConclusaoResumo { get; set; }
    }

    public sealed class ModManagerController : IDisposable
    {
        private const int IntervaloVerificacaoMs = 5 * 60 * 1000;
        private const int IntervaloMonitorJogoMs = 2000;
        private const int SegundosCarenciaAberturaJogo = 25;

        private sealed class FonteModpack
        {
            public bool Sucesso { get; set; }
            public bool EhBeta { get; set; }
            public string RepoGitHub { get; set; }
            public InfoCommitRemoto Commit { get; set; }
            public Dictionary<string, string> Arquivos { get; set; }
            public Dictionary<string, InfoArquivoGrande> ArquivosGrandes { get; set; } =
                new Dictionary<string, InfoArquivoGrande>(StringComparer.OrdinalIgnoreCase);
            public bool ArvoreTruncada { get; set; }
            public string Erro { get; set; }
        }

#if !STORE_BUILD
        private readonly string[] _argsInicio;
#endif
        private readonly object _logLock = new object();
        private readonly List<EntradaLog> _historicoLogs = new List<EntradaLog>();

        private Timer _timerVerificacaoPeriodica;
        private Timer _timerMonitorJogo;

        private string _pastaJogo;
        private FonteModpack _fonteCanalAtivo;
#if !STORE_BUILD
        private InfoCommitRemoto _ultimoCommitInstalador;
        private InfoInstaladorRemoto _instaladorRemoto;
        private string _repoInstaladorRemoto = AppConfig.GitHubRepo;
        private string _shaExeLocal;
#endif
        private bool _instaladorDesatualizado;
        private TipoAcesso _acessoAtual = TipoAcesso.Nenhum;
        private bool _ignorarUpdateLauncher;
        private bool _ignorarUpdateMods;
        private bool _ocupado;
        private bool _verificandoPeriodicamente;
        private bool _jogoAberto;
        private bool _inicializado;
        private DateTime _abrindoJogoAteUtc = DateTime.MinValue;
        private int _divergenciasDiscoAtuais = -1;

        private sealed class CacheDiscoSnapshot
        {
            public bool Valido;
            public bool PluginsOk;
            public ModoGrafico ModoGrafico = ModoGrafico.Original;
            public bool DispBatata;
            public bool DispDesempenho;
            public bool DispQualidade;
            public StatusServidorAdmin StatusSv = new StatusServidorAdmin();
            public bool ExisteLogsConfig;
            public LogConfigState EstadoLogs = new LogConfigState();
        }

        private volatile CacheDiscoSnapshot _cacheDisco = new CacheDiscoSnapshot();
        private EstadoSnapshot _ultimoSnapshotCache;
        private int _progressoValor;
        private ProgressBarStyle _progressoEstilo = ProgressBarStyle.Continuous;
        private bool _enviandoLog;
        private string _statusEnvioLog = "";
        private string _tituloOperacao = "";
        private string _detalheOperacao = "";
        private bool _aguardandoConfirmacao;
        private bool _conclusaoSucesso = true;
        private string _conclusaoTitulo = "";
        private string _conclusaoResumo = "";
        private bool _mostrarConclusaoAoFinalizar;
#if !STORE_BUILD
        private bool _encerrandoParaUpdate;
#endif

        public bool EstaOcupado => _ocupado || _enviandoLog;
        public bool AguardandoConfirmacao => _aguardandoConfirmacao;
#if STORE_BUILD
        public bool EncerrandoParaUpdate => false;
#else
        public bool EncerrandoParaUpdate => _encerrandoParaUpdate;
#endif

        private void RegistrarConclusao(string titulo, string resumo, bool sucesso = true)
        {
            _conclusaoTitulo = titulo;
            _conclusaoResumo = resumo;
            _conclusaoSucesso = sucesso;
            _mostrarConclusaoAoFinalizar = true;
        }

        public void ConfirmarConclusaoOperacao()
        {
            if (!_aguardandoConfirmacao) return;
            _aguardandoConfirmacao = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            NotificarEstado();
        }

        public event Action<EstadoSnapshot> EstadoAtualizado;
        public event Action<EntradaLog> LogRecebido;
        public event Action<int, ProgressBarStyle> ProgressoAlterado;
        public event Action<string, string> StatusOperacaoAlterado;

        public bool ModoAdmin => _acessoAtual == TipoAcesso.Admin;
        public bool ModoBetaOuAdmin => _acessoAtual == TipoAcesso.Admin || _acessoAtual == TipoAcesso.Beta;

        public ModManagerController(string[] args)
        {
#if !STORE_BUILD
            _argsInicio = args ?? new string[0];
#endif

            _timerVerificacaoPeriodica = new Timer { Interval = IntervaloVerificacaoMs };
            _timerVerificacaoPeriodica.Tick += async (s, e) => await VerificacaoPeriodicaAsync();

            _timerMonitorJogo = new Timer { Interval = IntervaloMonitorJogoMs };
            _timerMonitorJogo.Tick += (s, e) => AtualizarEstadoJogoAberto();
        }

        public void Dispose()
        {
            if (_timerVerificacaoPeriodica != null)
            {
                _timerVerificacaoPeriodica.Stop();
                _timerVerificacaoPeriodica.Dispose();
                _timerVerificacaoPeriodica = null;
            }
            if (_timerMonitorJogo != null)
            {
                _timerMonitorJogo.Stop();
                _timerMonitorJogo.Dispose();
                _timerMonitorJogo = null;
            }
        }

        public Action<string, string, bool> SolicitarAvisoInterno;
        public Func<string, string, string, string, bool, Task<bool>> SolicitarConfirmacaoInternaAsync;
        public Func<string, string, Task<string>> SolicitarSenhaInternaAsync;

        public void ExibirAvisoNaTela(string titulo, string mensagem, bool sucesso)
        {
            _conclusaoTitulo = titulo;
            _conclusaoResumo = mensagem;
            _conclusaoSucesso = sucesso;
            _aguardandoConfirmacao = true;
            NotificarEstado();
        }

        private void AvisoInterno(string titulo, string mensagem, bool sucesso = false)
        {
            if (SolicitarAvisoInterno != null) SolicitarAvisoInterno(titulo, mensagem, sucesso);
            else ExibirAvisoNaTela(titulo, mensagem, sucesso);
        }

        private Task<bool> ConfirmarInternoAsync(string titulo, string mensagem, string txtSim = "Sim", string txtNao = "Não", bool alerta = false)
        {
            if (SolicitarConfirmacaoInternaAsync != null)
                return SolicitarConfirmacaoInternaAsync(titulo, mensagem, txtSim, txtNao, alerta);
            return Task.FromResult(false);
        }

        public List<EntradaLog> ObterHistoricoLogs()
        {
            lock (_logLock)
                return new List<EntradaLog>(_historicoLogs);
        }

        public void DefinirIgnorarUpdateLauncher(bool valor)
        {
#if STORE_BUILD
            return;
#else
            if (EstaOcupado) return;
            if (_ignorarUpdateLauncher == valor) return;
            _ignorarUpdateLauncher = valor;
            if (ModoAdmin)
            {
                Log("ADM", _ignorarUpdateLauncher
                    ? "Trava de atualização do launcher ignorada (somente aviso)."
                    : "Trava de atualização do launcher reativada.", Color.Gold);
                NotificarEstado();
            }
#endif
        }

        public void DefinirIgnorarUpdateMods(bool valor)
        {
            if (EstaOcupado) return;
            if (_ignorarUpdateMods == valor) return;
            _ignorarUpdateMods = valor;
            if (ModoAdmin)
            {
                Log("ADM", _ignorarUpdateMods
                    ? "Atualização automática e aviso de update de mods ignorados no Modo ADM."
                    : "Atualização e aviso de update de mods reativados.", Color.Gold);
                NotificarEstado();
            }
        }

        // ============================================================
        // INICIALIZAÇÃO E MONITORAMENTO
        // ============================================================
        public async Task InicializarSeNecessarioAsync(IWin32Window owner)
        {
            if (_inicializado)
            {
                NotificarEstado();
                return;
            }

            _inicializado = true;
            _ocupado = true;
            _tituloOperacao = "Iniciando Gerenciador";
            _detalheOperacao = "Procurando pasta do R.E.P.O. e consultando GitHub...";
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            Log("INFO", "Iniciando Gerenciador v" + AppConfig.VersaoApp + "...", Color.LightSkyBlue);

            TipoAcesso sessaoSalva = AppConfig.ObterSessaoSalva();
            if (sessaoSalva == TipoAcesso.Admin)
            {
                _acessoAtual = TipoAcesso.Admin;
                Log("ADM", "Sessão de Administrador restaurada automaticamente.", Color.Gold);
            }
            else if (sessaoSalva == TipoAcesso.Beta)
            {
                _acessoAtual = TipoAcesso.Beta;
                Log("BETA", "Sessão de Beta Tester restaurada automaticamente.", Color.Plum);
            }
            NotificarEstado();

#if !STORE_BUILD
            string exePath = Application.ExecutablePath;
            _ = Task.Run(() => GameStorageService.LimparExecutaveisAntigos(_argsInicio, exePath));
            _shaExeLocal = await Task.Run(() => GameStorageService.CalcularGitBlobSha1(exePath));
#endif
            _pastaJogo = await Task.Run(() => GameStorageService.EncontrarPastaRepo());
            await Task.Run(() =>
            {
                SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold));
                AplicarCorrecaoInicialLogsSeNecessario();
                GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
                GraficoService.CorrigirSeBugadoOuMisto(_pastaJogo, m => Log("GRÁFICO", m, Color.Orange));
            });

            DefinirStatusOperacao("Iniciando Gerenciador", "Consultando atualizações no GitHub...");
            await SincronizarEstadoRemotoAsync();

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Instalador (Nova versão!)' para continuar.", Color.Salmon);
                await RecalcularCacheDiscoAsync();
                _ocupado = false;
                _tituloOperacao = "";
                _detalheOperacao = "";
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                AtualizarEstadoJogoAberto(notificarSempre: true);
                _timerVerificacaoPeriodica.Start();
                _timerMonitorJogo.Start();
                return;
            }

            if (string.IsNullOrEmpty(_pastaJogo))
            {
                Log("AVISO", "Não foi possível localizar o R.E.P.O. automaticamente. Clique em 'Pasta do Jogo' no menu lateral.", Color.Gold);
            }
            else
            {
                Log("OK", "R.E.P.O. localizado em: " + _pastaJogo, Color.LightGreen);
                await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                await TentarAutoCarimbarAdminAsync();
            }

            if (ModsEstaoDesatualizados() && !(ModoAdmin && _ignorarUpdateMods))
                Log("AVISO", "Mods desatualizados! Clique em 'Baixar / Atualizar' quando quiser atualizar.", Color.Salmon);

            await RecalcularCacheDiscoAsync();
            _ocupado = false;
            _tituloOperacao = "";
            _detalheOperacao = "";
            DefinirProgresso(0, ProgressBarStyle.Continuous);
            AtualizarEstadoJogoAberto(notificarSempre: true);
            await VerificarEExecutarReset1SeNecessarioAsync(owner);
            _timerVerificacaoPeriodica.Start();
            _timerMonitorJogo.Start();
            GameStorageService.OtimizarMemoriaProcesso();
        }

        private async Task VerificarEExecutarReset1SeNecessarioAsync(IWin32Window owner)
        {
            if (ModoAdmin || string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return;
            if (ResetMigrationService.JaExecutouReset1(_pastaJogo))
                return;

            // Se não há rastro do modpack anterior, apenas marca reset_1=true sem perturbar o usuário novo
            if (!ResetMigrationService.PossuiRastroDoNossoModpack(_pastaJogo))
            {
                ResetMigrationService.MarcarReset1Concluido(_pastaJogo);
                return;
            }

            // Aviso OBRIGATÓRIO (1 único botão, sem opção de pular)
            await ConfirmarInternoAsync(
                "Atualização Estrutural Obrigatória",
                "Nova estrutura do ModPack NoobSupremo (limpeza de sobras, shaders e otimização).\n\n" +
                "• Reinstalação limpa da versão Estável (única vez)\n" +
                "• Mantém seu Perfil Gráfico, Logs otimizados e camerin.REPOLAST.cfg\n" +
                "• Seus mods pessoais em backup continuam intactos.",
                txtSim: "✓  Iniciar Limpeza e Atualizar Agora",
                txtNao: null,
                alerta: true);

            // Se o R.E.P.O. estiver aberto, encerra automaticamente antes da limpeza
            while (Process.GetProcessesByName("REPO").Length > 0)
            {
                await ConfirmarInternoAsync(
                    "R.E.P.O. Aberto",
                    "O jogo R.E.P.O. está aberto no momento e precisa ser fechado para concluir a atualização estrutural obrigatória.",
                    txtSim: "Fechar R.E.P.O. e Continuar",
                    txtNao: null,
                    alerta: true);

                foreach (Process p in Process.GetProcessesByName("REPO"))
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
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                await Task.Delay(400);
            }

            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true))
                return;

            await ExecutarComTravaAsync(async () =>
            {
                Log("MIGRAÇÃO", "--- INICIANDO RESET ESTRUTURAL (reset_1) ---", Color.Gold);
                DefinirStatusOperacao("Atualização Estrutural", "Resgatando configurações e limpando estrutura antiga...");
                DefinirProgresso(0, ProgressBarStyle.Marquee);

                byte[] camerinBytes = await Task.Run(() => ResetMigrationService.ResgatarCamerinCfg(_pastaJogo));
                await Task.Run(() => ResetMigrationService.LimparEstruturaAntigaParaReset1(
                    _pastaJogo,
                    (tag, msg) => Log(tag, msg, Color.Gold)));

                // Reinstala automaticamente o canal Estável limpo após o reset
                DefinirStatusOperacao("Atualização Estrutural", "Baixando versão limpa do ModPack Estável...");
                var fonte = await ObterFonteModpackAsync(paraBeta: false);
                if (fonte.Sucesso && fonte.Arquivos != null && fonte.Arquivos.Count > 0)
                {
                    _fonteCanalAtivo = fonte;
                    await BaixarEInstalarZipCompletoAsync(fonte, forcarReinstalacaoLimpa: false);
                    if (camerinBytes != null && camerinBytes.Length > 0)
                    {
                        string destCamerin = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config", AppConfig.ArquivoConfigPreservadaReset);
                        GameStorageService.EscreverBytesSeguro(destCamerin, camerinBytes);
                        Log("CFG", AppConfig.ArquivoConfigPreservadaReset + " restaurado com sucesso após o reset!", Color.Cyan);
                    }
                    ResetMigrationService.MarcarReset1Concluido(_pastaJogo);
                    Log("OK", "Reset estrutural (reset_1) concluído com sucesso!", Color.LightGreen);
                }
                else
                {
                    if (camerinBytes != null && camerinBytes.Length > 0)
                    {
                        string destCamerin = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config", AppConfig.ArquivoConfigPreservadaReset);
                        GameStorageService.EscreverBytesSeguro(destCamerin, camerinBytes);
                    }
                    Log("AVISO", "Limpeza concluída, mas o GitHub não respondeu agora. Clique em 'Baixar / Atualizar' para instalar.", Color.Orange);
                }
            }, owner, "Atualização Estrutural");
        }

        private async Task VerificacaoPeriodicaAsync()
        {
            if (_ocupado || _verificandoPeriodicamente)
                return;

            _verificandoPeriodicamente = true;
            try
            {
                bool instAntes = _instaladorDesatualizado;
                bool modsAntes = ModsEstaoDesatualizados();

                await SincronizarEstadoRemotoAsync(silencioso: true);
                await TentarAutoCarimbarAdminAsync();
                NotificarEstado();

                if (_instaladorDesatualizado && !instAntes)
                    Log("AVISO", "Nova versão do instalador detectada! Botões bloqueados até atualizar o instalador.", Color.Salmon);

                if (ModsEstaoDesatualizados() && !modsAntes && !(ModoAdmin && _ignorarUpdateMods))
                    Log("AVISO", "Nova atualização de mods disponível!", Color.Salmon);
            }
            catch { }
            finally
            {
                _verificandoPeriodicamente = false;
            }
        }

        private static bool JogoEstaAbertoNoWindows()
        {
            Process[] processos = Process.GetProcessesByName("REPO");
            bool aberto = processos.Length > 0;
            for (int i = 0; i < processos.Length; i++)
            {
                try { processos[i].Dispose(); } catch { }
            }
            return aberto;
        }

        private void AtualizarEstadoJogoAberto(bool notificarSempre = false)
        {
            bool abertoAgora = JogoEstaAbertoNoWindows();
            bool mudou = abertoAgora != _jogoAberto;
            bool estavaAbrindo = JogoEstaAbrindo();

            _jogoAberto = abertoAgora;
            if (abertoAgora)
                _abrindoJogoAteUtc = DateTime.MinValue;

            bool abrindoAgora = JogoEstaAbrindo();
            if (notificarSempre || mudou || estavaAbrindo != abrindoAgora)
                NotificarEstado();
        }

        // ============================================================
        // COMANDOS PÚBLICOS (CHAMADOS POR QUALQUER UMA DAS INTERFACES)
        // ============================================================
        public async Task ExecutarComTravaAsync(Func<Task> acao, IWin32Window owner = null, string tituloOperacao = "Processando operação...")
        {
            if (EstaOcupado || _aguardandoConfirmacao)
            {
                AvisoInterno("Aguarde",
                    _aguardandoConfirmacao
                        ? "Confirme o aviso de conclusão na tela antes de iniciar outra ação."
                        : "Já existe uma operação em andamento no momento.\nAguarde concluir antes de fazer outra ação.");
                return;
            }

            _ocupado = true;
            _mostrarConclusaoAoFinalizar = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            _conclusaoSucesso = true;
            _tituloOperacao = tituloOperacao;
            _detalheOperacao = "Aguarde a conclusão. Não feche o instalador.";
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            try
            {
                await acao();
            }
            catch (Exception ex)
            {
                Log("ERRO", "Erro inesperado: " + ex.Message, Color.Salmon);
                RegistrarConclusao("Erro durante a operação", ex.Message, sucesso: false);
            }
            finally
            {
                await RecalcularDivergenciasDiscoAsync();
                await RecalcularCacheDiscoAsync();
                _ocupado = false;
                _tituloOperacao = "";
                _detalheOperacao = "";

                if (_mostrarConclusaoAoFinalizar && !EncerrandoParaUpdate)
                {
                    _aguardandoConfirmacao = true;
                    DefinirProgresso(_conclusaoSucesso ? 100 : 0, ProgressBarStyle.Continuous);
                }
                else
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                }

                AtualizarEstadoJogoAberto(notificarSempre: true);
                GameStorageService.OtimizarMemoriaProcesso();
            }
        }

        public async Task AlternarAcessoAsync(IWin32Window owner)
        {
            if (EstaOcupado) return;

            if (_acessoAtual != TipoAcesso.Nenhum)
            {
                string perfil = ModoAdmin ? "Administrador (ADM)" : "Beta Tester";
                bool betaAtivo = GameStorageService.CanalAtualEhBeta(_pastaJogo);
                string avisoExtra = betaAtivo
                    ? "\n\nObservação: o modo BETA continuará ativo na pasta do jogo até você clicar em 'Baixar / Atualizar' (ou logar novamente e trocar para Estável)."
                    : "";

                bool confirmarSaida = await ConfirmarInternoAsync(
                    "Sair do acesso",
                    $"Deseja sair do modo {perfil}?{avisoExtra}",
                    "Sim, sair", "Cancelar");
                if (!confirmarSaida)
                    return;

                AppConfig.RemoverTodasSessoes();
                _acessoAtual = TipoAcesso.Nenhum;
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                Log("INFO", $"Sessão de {perfil} encerrada (deslogado).", Color.Silver);

                NotificarEstado();
                _ = RecalcularCacheDiscoAsync().ContinueWith(_ => NotificarEstado());
                return;
            }

            string digitada = SolicitarSenhaInternaAsync != null
                ? await SolicitarSenhaInternaAsync("Acesso ADM / Beta", "Digite a senha de Administrador ou Beta Tester:")
                : null;
            if (digitada == null) return;

            if (AppConfig.ValidarSenhaAdmin(digitada))
            {
#if STORE_BUILD
                Log("AVISO", "Acesso Administrador (Host) disponível apenas na versão .exe oficial.", Color.Gold);
                AvisoInterno(
                    "Função apenas do .exe oficial",
                    "O painel de Administrador (Host) está disponível apenas no executável (.exe) oficial.\n\nNa versão da Microsoft Store você pode usar normalmente o modo Jogador e o acesso Beta Tester.");
                return;
#else
                AppConfig.SalvarSessaoAdmin();
                _acessoAtual = TipoAcesso.Admin;
                NotificarEstado();
                Log("ADM", "Modo Administrador (ADM + Beta) DESBLOQUEADO e salvo neste PC.", Color.Gold);
                await ExecutarComTravaAsync(async () =>
                {
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await TentarAutoCarimbarAdminAsync();
                });
                return;
#endif
            }

            if (AppConfig.ValidarSenhaBeta(digitada))
            {
                AppConfig.SalvarSessaoBeta();
                _acessoAtual = TipoAcesso.Beta;
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                NotificarEstado();
                Log("BETA", "Modo Beta Tester DESBLOQUEADO e salvo neste PC.", Color.Plum);
                await ExecutarComTravaAsync(async () =>
                {
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                });
                return;
            }

            Log("AVISO", "Senha incorreta.", Color.Salmon);
            AvisoInterno("Acesso negado", "Senha incorreta para acesso ADM ou Beta.");
        }

        public async Task SelecionarPastaManualAsync(IWin32Window owner)
        {
            await ExecutarComTravaAsync(
                () => SelecionarPastaManualInternoAsync(owner),
                owner,
                "Configurando Pasta do Jogo");
        }

        private async Task SelecionarPastaManualInternoAsync(IWin32Window owner)
        {
            using (var dialogo = new FolderBrowserDialog())
            {
                dialogo.Description = "Selecione a pasta onde está o arquivo REPO.exe";
                if (!string.IsNullOrEmpty(_pastaJogo) && Directory.Exists(_pastaJogo))
                    dialogo.SelectedPath = _pastaJogo;

                if (dialogo.ShowDialog(owner) == DialogResult.OK)
                {
                    string escolhida = dialogo.SelectedPath;
                    if (!File.Exists(Path.Combine(escolhida, "REPO.exe")))
                    {
                        Log("ERRO", "O arquivo REPO.exe não foi encontrado nessa pasta.", Color.Salmon);
                        AvisoInterno("Pasta inválida", "O arquivo REPO.exe não está na pasta escolhida.\nSelecione a pasta principal do jogo.");
                        return;
                    }

                    _pastaJogo = escolhida;
                    GameStorageService.SalvarCaminhoLocal(_pastaJogo);
                    Log("OK", "Pasta definida manualmente: " + _pastaJogo, Color.LightGreen);
                    DefinirStatusOperacao("Configurando Pasta do Jogo", "Verificando arquivos e consultando GitHub...");
                    await Task.Run(() =>
                    {
                        SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                        AplicarCorrecaoInicialLogsSeNecessario();
                        GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
                        GraficoService.CorrigirSeBugadoOuMisto(_pastaJogo, m => Log("GRÁFICO", m, Color.Orange));
                    });
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                    RegistrarConclusao("Pasta Configurada!", "Pasta do R.E.P.O. definida:\n" + _pastaJogo);
                    NotificarEstado();
                }
            }
        }

        public async Task AtualizarInstaladorAsync(IWin32Window owner)
        {
#if STORE_BUILD
            bool abrirLoja = await ConfirmarInternoAsync(
                "Função apenas do .exe oficial",
                "A atualização direta do executável está disponível apenas no .exe oficial.\n\nNesta versão da Microsoft Store, as atualizações do aplicativo são baixadas automaticamente pela Loja do Windows.\n\nDeseja abrir a página de atualizações da Microsoft Store agora?",
                "Abrir Microsoft Store", "Fechar");
            if (abrirLoja)
            {
                try
                {
                    Process.Start(new ProcessStartInfo("ms-windows-store://downloadsandupdates") { UseShellExecute = true });
                }
                catch { }
            }
            return;
#else
            await ExecutarComTravaAsync(async () =>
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
                    string msg = "Este instalador já está na versão mais recente (v" + AppConfig.VersaoApp + ").";
                    Log("OK", msg, Color.LightGreen);
                    NotificarEstado();
                    AvisoInterno("Instalador atualizado", msg, sucesso: true);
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

                    _encerrandoParaUpdate = true;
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
            }, owner, "Atualizando Instalador");
#endif
        }

        public Task HabilitarModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => HabilitarModsInternoAsync(owner), owner, "Habilitando ModPack");
        public Task VerificarEAtualizarAsync(IWin32Window owner) => ExecutarComTravaAsync(() => VerificarEAtualizarInternoAsync(owner), owner, "Atualizando ModPack");
        public Task DesabilitarApenasNoobSupremoAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarApenasNoobInternoAsync(owner), owner, ModoAdmin ? "Aplicando Modo Público" : "Desabilitando ModPack");
        public Task DesabilitarTodosModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarTodosInternoAsync(owner), owner, "Desabilitando Todos os Mods");
        public Task AplicarModoGraficoAsync(IWin32Window owner, ModoGrafico alvo) => ExecutarComTravaAsync(() => AplicarModoGraficoInternoAsync(owner, alvo), owner, "Aplicando Perfil Gráfico: " + GraficoService.RotuloModo(alvo));
        public Task SelecionarModoJogoAsync(IWin32Window owner, ModoJogo destino) => ExecutarComTravaAsync(() => SelecionarModoJogoInternoAsync(owner, destino), owner, destino == ModoJogo.Beta ? "Trocando para Versão BETA" : "Trocando para Versão ESTÁVEL");
        public Task CarimbarNetSyncAdminAsync(IWin32Window owner) => ExecutarComTravaAsync(() => CarimbarNetSyncInternoAsync(owner), owner, "Carimbando net_sync.dat");
        public void AbrirEditorTravasConfigAdmin(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "As Travas de Config (ADM) estão disponíveis apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado)
            {
                AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela.");
                return;
            }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                return;
            }
            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                using (var dlg = new FormGerenciarTravasConfig(_pastaJogo, (tag, msg, cor) => Log(tag, msg, cor)))
                    dlg.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir o gerenciador de travas de config: " + ex.Message, Color.Salmon);
            }
#endif
        }
        public Task AbrirMigracaoCanalAdminAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A migração de canais (ADM) está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            if (!ModoAdmin) return Task.CompletedTask;
            if (EstaOcupado)
            {
                AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela.");
                return Task.CompletedTask;
            }
            return ExecutarComTravaAsync(() => MigrarCanalAdminInternoAsync(owner), owner, "Migrando Configs entre Canais");
#endif
        }

#if !STORE_BUILD
        private async Task MigrarCanalAdminInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, true, (t, m) => Log(t, m, Color.Gold)));

            string pastaEst = GameStorageService.ResolverPastaRealDoCanal(_pastaJogo, false, true);
            string pastaBet = GameStorageService.ResolverPastaRealDoCanal(_pastaJogo, true, true);
            bool temEst = !string.IsNullOrEmpty(pastaEst);
            bool temBet = !string.IsNullOrEmpty(pastaBet);

            string stEst = !temEst ? "Não baixado" : (string.Equals(pastaEst, _pastaJogo, StringComparison.OrdinalIgnoreCase) ? "Ativo na raiz do jogo" : "Salvo em backup local");
            string stBet = !temBet ? "Não baixado" : (string.Equals(pastaBet, _pastaJogo, StringComparison.OrdinalIgnoreCase) ? "Ativo na raiz do jogo" : "Salvo em backup local");

            bool betaParaEstavel;
            using (var dlgDir = new FormEscolherDirecaoMigracao(stEst, stBet, temEst, temBet))
            {
                if (dlgDir.ShowDialog(owner) != DialogResult.OK || !dlgDir.EscolheuBetaParaEstavel.HasValue)
                    return;
                betaParaEstavel = dlgDir.EscolheuBetaParaEstavel.Value;
            }

            var dir = new DirecaoMigracaoCanal
            {
                OrigemEhBeta = betaParaEstavel,
                PastaOrigem = betaParaEstavel ? pastaBet : pastaEst,
                PastaDestino = betaParaEstavel ? pastaEst : pastaBet
            };

            var regras = ConfigLocksAdminService.CarregarRegras(_pastaJogo, fallbackGlobalAdmin: true);
            Log("MIGRAR", $"=== MIGRAÇÃO ADM (3 ETAPAS): {dir.NomeOrigem} → {dir.NomeDestino} ===", Color.Gold);

            // =========================================================================
            // ETAPA 1/3 — LOCAL: Configs locais da Origem -> Destino (aplica na hora!)
            // =========================================================================
            DefinirStatusOperacao($"Etapa 1/3 — {dir.NomeOrigem} Local → {dir.NomeDestino}", "Comparando configs locais...");
            var itensLocal = await Task.Run(() => ChannelMigrationService.ColetarDiffConfigsLocal(dir.PastaOrigem, dir.PastaDestino, regras));
            int aplicadosLocal = 0;

            if (itensLocal.Count > 0)
            {
                using (var dlg1 = new FormRevisaoMigracaoConfigs(
                    "Etapa 1/3 — Local",
                    dir.NomeOrigem + " (Local)",
                    dir.NomeDestino,
                    itensLocal,
                    "Aplicar e Avançar"))
                {
                    var res1 = dlg1.ShowDialog(owner);
                    if (res1 == DialogResult.Cancel)
                    {
                        Log("MIGRAR", "Migração cancelada pelo usuário na Etapa 1/3.", Color.Gold);
                        return;
                    }
                    if (res1 == DialogResult.OK && dlg1.Confirmado)
                    {
                        aplicadosLocal = await Task.Run(() => ChannelMigrationService.AplicarItensEscolhidos(dir.PastaDestino, itensLocal));
                        Log("MIGRAR", $"Etapa 1/3 aplicada na hora: {aplicadosLocal} config(s) de {dir.NomeOrigem} Local → {dir.NomeDestino}.", Color.LightGreen);
                    }
                }
            }
            else
            {
                Log("MIGRAR", $"Etapa 1/3 (Local): nenhuma diferença entre {dir.NomeOrigem} Local e {dir.NomeDestino}.", Color.Silver);
            }

            // =========================================================================
            // ETAPA 2/3 — GIT ORIGEM: GitHub da Origem -> Destino (ja filtrado pela Etapa 1!)
            // =========================================================================
            DefinirStatusOperacao($"Etapa 2/3 — GitHub {dir.NomeOrigem} → {dir.NomeDestino}", $"Consultando GitHub {dir.NomeOrigem}...");
            var fonteOrigem = await ObterFonteModpackAsync(paraBeta: betaParaEstavel);
            int aplicadosGitOrigem = 0;

            if (fonteOrigem.Sucesso && fonteOrigem.Arquivos != null)
            {
                var resEtapa2 = await ExecutarEtapaGitMigracaoAsync(
                    owner,
                    "Etapa 2/3 — Git Origem",
                    $"GitHub {dir.NomeOrigem}",
                    dir.NomeDestino,
                    dir.PastaDestino,
                    fonteOrigem,
                    regras,
                    sugerirImutavelMarcado: false,
                    textoAcaoFinal: "Aplicar e Avançar");

                if (resEtapa2.CancelouTudo)
                {
                    Log("MIGRAR", "Migração cancelada pelo usuário na Etapa 2/3 (alterações da Etapa 1 mantidas).", Color.Gold);
                    return;
                }
                aplicadosGitOrigem = resEtapa2.Aplicados;
            }
            else
            {
                Log("AVISO", $"Etapa 2/3 pulada: falha ao consultar GitHub {dir.NomeOrigem} ({fonteOrigem.Erro}).", Color.Orange);
            }

            // =========================================================================
            // ETAPA 3/3 — GIT DESTINO: Alinha mods (se Beta->Estavel) + GitHub do Destino
            // =========================================================================
            DefinirStatusOperacao($"Etapa 3/3 — GitHub {dir.NomeDestino} → {dir.NomeDestino}", $"Consultando GitHub {dir.NomeDestino}...");
            var fonteDest = await ObterFonteModpackAsync(paraBeta: !betaParaEstavel);
            int aplicadosGitDestino = 0;

            if (fonteDest.Sucesso && fonteDest.Arquivos != null)
            {
                if (betaParaEstavel)
                {
                    DefinirStatusOperacao("Etapa 3/3 — Alinhando Mods", "Levando mods do Beta e alinhando oficiais com o Git Estável...");
                    await Task.Run(() => ChannelMigrationService.CopiarModsExtrasBetaParaEstavel(
                        dir.PastaOrigem, dir.PastaDestino, fonteDest.Arquivos, (t, m) => Log(t, m, Color.Cyan)));

                    var oficiaisDivergentes = fonteDest.Arquivos
                        .Where(kv => !SyncConfigService.EhItemPastaConfig(kv.Key))
                        .Where(kv =>
                        {
                            string c = SyncConfigService.CombinarCaminhoRelativo(dir.PastaDestino, kv.Key);
                            return !File.Exists(c) || !string.Equals(GameStorageService.CalcularGitBlobSha1(c), kv.Value, StringComparison.OrdinalIgnoreCase);
                        })
                        .Select(kv => kv.Key)
                        .ToList();

                    var swOf = Stopwatch.StartNew();
                    long bytesOf = 0;
                    for (int i = 0; i < oficiaisDivergentes.Count; i++)
                    {
                        string rel = oficiaisDivergentes[i];
                        byte[] b = await GitHubService.BaixarArquivoRawAsync(fonteDest.Commit.CommitSha, rel, fonteDest.RepoGitHub);
                        bytesOf += b.Length;
                        DefinirStatusOperacao(null, $"Alinhando mod oficial {i + 1}/{oficiaisDivergentes.Count} (faltam {oficiaisDivergentes.Count - i - 1}): {Path.GetFileName(rel)}\n{FormatarVelocidadeECronometro(bytesOf / Math.Max(0.1, swOf.Elapsed.TotalSeconds), swOf)}");
                        await Task.Run(() => GameStorageService.EscreverBytesSeguro(SyncConfigService.CombinarCaminhoRelativo(dir.PastaDestino, rel), b));
                        DefinirProgresso((int)Math.Round(((i + 1) * 100.0) / oficiaisDivergentes.Count), ProgressBarStyle.Continuous);
                    }
                }

                var resEtapa3 = await ExecutarEtapaGitMigracaoAsync(
                    owner,
                    "Etapa 3/3 — Git Destino",
                    $"GitHub {dir.NomeDestino}",
                    dir.NomeDestino,
                    dir.PastaDestino,
                    fonteDest,
                    regras,
                    sugerirImutavelMarcado: true,
                    textoAcaoFinal: "Aplicar e Concluir");

                if (resEtapa3.CancelouTudo)
                {
                    Log("MIGRAR", "Migração encerrada na Etapa 3/3 (alterações das etapas anteriores mantidas).", Color.Gold);
                    return;
                }
                aplicadosGitDestino = resEtapa3.Aplicados;
            }
            else
            {
                Log("AVISO", $"Etapa 3/3 pulada: falha ao consultar GitHub {dir.NomeDestino} ({fonteDest.Erro}).", Color.Orange);
            }

            string resumo =
                $"Etapa 1 ({dir.NomeOrigem} Local): {aplicadosLocal} config(s)\n" +
                $"Etapa 2 (GitHub {dir.NomeOrigem}): {aplicadosGitOrigem} config(s)\n" +
                $"Etapa 3 (GitHub {dir.NomeDestino}): {aplicadosGitDestino} config(s)\n\n" +
                "Sua versão ativa atual permaneceu inalterada.";

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", $"Migração {dir.NomeOrigem} → {dir.NomeDestino} concluída (Local: {aplicadosLocal} | Git Origem: {aplicadosGitOrigem} | Git Destino: {aplicadosGitDestino}).", Color.LightGreen);
            RegistrarConclusao($"Migração {dir.NomeOrigem} → {dir.NomeDestino} Concluída!", resumo);
        }

        private sealed class ResultadoEtapaGitMigracao
        {
            public bool CancelouTudo;
            public int Aplicados;
        }

        private async Task<ResultadoEtapaGitMigracao> ExecutarEtapaGitMigracaoAsync(
            IWin32Window owner,
            string tituloEtapa,
            string rotuloGit,
            string rotuloDestino,
            string pastaDestino,
            FonteModpack fonteGit,
            List<RegraTravaConfig> regras,
            bool sugerirImutavelMarcado,
            string textoAcaoFinal)
        {
            var res = new ResultadoEtapaGitMigracao();

            // Compara contra o disco JA ATUALIZADO pelas etapas anteriores -> o que ja bate nem e baixado!
            var cfgsDivergentes = fonteGit.Arquivos
                .Where(kv => SyncConfigService.EhItemPastaConfig(kv.Key))
                .Where(kv =>
                {
                    string c = SyncConfigService.CombinarCaminhoRelativo(pastaDestino, kv.Key);
                    return !File.Exists(c) || !string.Equals(GameStorageService.CalcularGitBlobSha1(c), kv.Value, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (cfgsDivergentes.Count == 0)
            {
                Log("MIGRAR", $"{tituloEtapa}: nenhuma diferença em relação a {rotuloGit}.", Color.Silver);
                return res;
            }

            var bytesGit = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            DefinirProgresso(0, ProgressBarStyle.Continuous);
            for (int i = 0; i < cfgsDivergentes.Count; i++)
            {
                DefinirStatusOperacao(tituloEtapa, $"Lendo config de {rotuloGit}: {i + 1}/{cfgsDivergentes.Count} ({Path.GetFileName(cfgsDivergentes[i].Key)})");
                bytesGit[cfgsDivergentes[i].Key] = await GitHubService.BaixarArquivoRawAsync(fonteGit.Commit.CommitSha, cfgsDivergentes[i].Key, fonteGit.RepoGitHub);
                DefinirProgresso((int)Math.Round(((i + 1) * 100.0) / cfgsDivergentes.Count), ProgressBarStyle.Continuous);
            }

            var itensGit = await Task.Run(() => ChannelMigrationService.ColetarDiffConfigsComGit(pastaDestino, bytesGit, regras, sugerirImutavelMarcado));
            if (itensGit.Count == 0)
            {
                Log("MIGRAR", $"{tituloEtapa}: chaves já idênticas a {rotuloGit}.", Color.Silver);
                return res;
            }

            using (var dlg = new FormRevisaoMigracaoConfigs(tituloEtapa, rotuloGit, rotuloDestino, itensGit, textoAcaoFinal))
            {
                var r = dlg.ShowDialog(owner);
                if (r == DialogResult.Cancel)
                {
                    res.CancelouTudo = true;
                    return res;
                }
                if (r == DialogResult.OK && dlg.Confirmado)
                {
                    res.Aplicados = await Task.Run(() => ChannelMigrationService.AplicarItensEscolhidos(pastaDestino, itensGit));
                    Log("MIGRAR", $"{tituloEtapa} aplicada na hora: {res.Aplicados} config(s) de {rotuloGit} → {rotuloDestino}.", Color.LightGreen);
                }
            }

            return res;
        }
#endif
        public Task AuditarPackAdminAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A auditoria de ModPack (ADM) está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            return ExecutarComTravaAsync(() => AuditarPackAdminInternoAsync(owner), owner, "Auditando integridade do ModPack");
#endif
        }
        public Task PromoverBetaParaEstavelGitAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno(
                "Função apenas do .exe oficial",
                "A promoção Beta → Estável via Git local está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            return ExecutarComTravaAsync(() => PromoverBetaInternoAsync(owner), owner, "Promovendo Beta → Estável (Git)");
#endif
        }

        public async Task AbrirJogoSteamAsync(IWin32Window owner)
        {
            if (EstaOcupado)
            {
                AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir o R.E.P.O.");
                return;
            }
            if (BloquearSeInstaladorDesatualizado())
            {
                AvisoInterno("Instalador desatualizado", "Atualize o instalador clicando em 'Atualizar Launcher' antes de abrir o jogo.");
                return;
            }
            if (_jogoAberto)
            {
                AvisoInterno("Jogo já aberto", "O R.E.P.O. já está aberto no seu PC.\nSe quiser reiniciar o jogo, clique em 'Fechar Jogo' primeiro.");
                return;
            }
            if (JogoEstaAbrindo())
            {
                AvisoInterno("Iniciando jogo", "A Steam já está iniciando o R.E.P.O. Aguarde alguns segundos.");
                return;
            }

            _abrindoJogoAteUtc = DateTime.UtcNow.AddSeconds(SegundosCarenciaAberturaJogo);
            NotificarEstado();

            try
            {
                if (ModoAdmin && !_ocupado)
                {
                    await TentarAutoCarimbarAdminAsync(consultarOrigemAntes: true);
                    NotificarEstado();
                }

                Log("INFO", "Abrindo R.E.P.O. pela Steam...", Color.LightSkyBlue);
                Process.Start(new ProcessStartInfo("steam://rungameid/" + AppConfig.SteamAppId) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _abrindoJogoAteUtc = DateTime.MinValue;
                Log("ERRO", "Não foi possível abrir o jogo pela Steam: " + ex.Message, Color.Salmon);
                AvisoInterno("Erro ao abrir", "Não foi possível abrir o R.E.P.O. pela Steam:\n\n" + ex.Message);
                NotificarEstado();
            }
        }

        public void FecharJogo(IWin32Window owner)
        {
            if (EstaOcupado) return;
            try
            {
                Process[] processos = Process.GetProcessesByName("REPO");
                if (processos.Length == 0)
                {
                    _abrindoJogoAteUtc = DateTime.MinValue;
                    Log("INFO", "O R.E.P.O. não está aberto no momento.", Color.Silver);
                    AvisoInterno("Jogo fechado", "O R.E.P.O. não está aberto no momento.", sucesso: true);
                    AtualizarEstadoJogoAberto(notificarSempre: true);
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
                    finally { p.Dispose(); }
                }

                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                _abrindoJogoAteUtc = DateTime.MinValue;
                Log("OK", $"R.E.P.O. fechado com sucesso ({fechados} processo(s) encerrado(s)).", Color.LightGreen);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível fechar o R.E.P.O.: " + ex.Message, Color.Salmon);
                AvisoInterno("Erro", "Não foi possível fechar o R.E.P.O.:\n\n" + ex.Message);
            }
            finally
            {
                AtualizarEstadoJogoAberto(notificarSempre: true);
                GameStorageService.OtimizarMemoriaProcesso();
            }
        }

        public void AbrirEditarWhitelistHost(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A Whitelist do Host (ADM) está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado)
            {
                AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela.");
                return;
            }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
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
                Log("ERRO", "Não foi possível abrir " + AppConfig.ArquivoWhitelistHost + ": " + ex.Message, Color.Salmon);
            }
#endif
        }

        public void AbrirEditarListaPublico(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "O gerenciador de Modo Público está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado)
            {
                AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela.");
                return;
            }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                return;
            }
            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                using (var dlg = new FormGerenciarModoPublico(_pastaJogo))
                {
                    if (dlg.ShowDialog(owner) == DialogResult.OK && dlg.SalvouAlteracoes)
                        Log("ADM", "Publico.txt atualizado (plugins/patchers/recursos).", Color.LightGreen);
                }
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir o gerenciador de Publico.txt: " + ex.Message, Color.Salmon);
            }
#endif
        }

        // ============================================================
        // MODO DE JOGO (ESTÁVEL <-> BETA <-> PÚBLICO)
        // ============================================================
        public ModoJogo ObterModoJogoAtual()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return ModoJogo.Estavel;
            return GameStorageService.CanalAtualEhBeta(_pastaJogo) ? ModoJogo.Beta : ModoJogo.Estavel;
        }

        private async Task SelecionarModoJogoInternoAsync(IWin32Window owner, ModoJogo destino)
        {
            if (!ModoBetaOuAdmin)
            {
                AvisoInterno("Acesso restrito",
                    "A troca entre Versão Estável e Beta é exclusiva para contas Beta Tester ou ADM.\n\nClique em 'Acesso ADM / Beta' no menu lateral para entrar.");
                return;
            }
            ModoJogo atual = ObterModoJogoAtual();
            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            if (atual == destino && ativoNaRaiz)
            {
                Log("VERSÃO", $"A versão {(destino == ModoJogo.Beta ? "BETA" : "ESTÁVEL")} já está ativa.", Color.Silver);
                AvisoInterno("Versão já ativa",
                    $"A versão {(destino == ModoJogo.Beta ? "BETA" : "ESTÁVEL")} já está ativa.\n\nPara buscar atualizações, use o botão 'Baixar / Atualizar' na aba Início.",
                    sucesso: true);
                return;
            }
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            await TrocarCanalInternoAsync(owner, paraBeta: destino == ModoJogo.Beta, chamadoAutomaticamente: false);
        }

        private async Task ReverterParaEstavelInternoAsync(IWin32Window owner, bool chamadoPeloBotaoEstavel)
        {
            await TrocarCanalInternoAsync(owner, paraBeta: false, chamadoAutomaticamente: chamadoPeloBotaoEstavel);
        }

        // Troca unificada Estável <-> Beta:
        // 1) Consulta sempre a última versão do canal alvo no GitHub
        // 2) Restaura o backup local do canal alvo (se existir)
        // 3) Se o backup já estiver 100% na versão mais recente -> reaproveita sem baixar nada
        // 4) Se houver novidade (ou arquivos alterados) -> atualiza APENAS o que mudou em cima do backup
        private ResumoSyncAssinado FinalizarEstadoModpack(
            bool ehBeta,
            InfoCommitRemoto commit,
            Dictionary<string, string> manifestoSalvar,
            Dictionary<string, string> arquivosOficiaisSync,
            bool reaplicarModoPublico,
            bool aplicarLogs = true)
        {
            GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, ehBeta);
            if (ModoAdmin) SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);

            if (manifestoSalvar != null && manifestoSalvar.Count > 0)
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, manifestoSalvar);

            if (commit != null && commit.Sucesso)
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, commit);

            ResumoSyncAssinado resumo = null;
            if (commit != null && commit.Sucesso)
            {
                var baseSync = arquivosOficiaisSync ?? manifestoSalvar ?? SyncConfigService.LerManifestoLocal(_pastaJogo);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    commit.CommitSha,
                    commit.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    baseSync);
            }
            else
            {
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, null);
            }

            GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));

            if (aplicarLogs)
                AplicarLogsAposInstalacaoOuAtualizacao();

            if (reaplicarModoPublico && ModoAdmin)
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan));

            return resumo;
        }

        private async Task TrocarCanalInternoAsync(IWin32Window owner, bool paraBeta, bool chamadoAutomaticamente)
        {
            if (!chamadoAutomaticamente && !ModoBetaOuAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            string nomeOrigem = paraBeta ? "ESTÁVEL" : "BETA";
            string nomeDestino = paraBeta ? "BETA" : "ESTÁVEL";
            Log("VERSÃO", $"--- TROCAR VERSÃO: {nomeOrigem} -> {nomeDestino} ---", paraBeta ? Color.Plum : Color.Cyan);

            // Garante que o modo gráfico atual seja capturado globalmente ANTES de guardar o canal atual
            GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            ModoGrafico graficoGlobal = GraficoService.ObterPreferenciaGlobal(_pastaJogo);

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            // PASSO 0 (Beta -> Estável): garante que o Beta local esteja em dia com o Git Beta
            // antes de arquivá-lo na gaveta e seguir para o Estável.
            if (!paraBeta && GameStorageService.CanalAtualEhBeta(_pastaJogo))
            {
                Log("INFO", "Verificando se há atualizações pendentes no GitHub Beta antes de trocar para Estável...", Color.Cyan);
                try
                {
                    var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
                    var logLocalBeta = SyncConfigService.LerLogLocal(_pastaJogo);
                    bool betaDesatualizado = commitBeta.Sucesso &&
                        !string.Equals(commitBeta.CommitSha, logLocalBeta.CommitSha, StringComparison.OrdinalIgnoreCase);

                    if (betaDesatualizado)
                    {
                        Log("UPDATE", "Beta local desatualizado. Atualizando Beta automaticamente antes da troca...", Color.Gold);
                        if (ModoAdmin)
                        {
                            await AtualizarModoAdminInternoAsync(owner, paraBeta: true, origemHabilitar: false);
                        }
                        else
                        {
                            var fonteBeta = await ObterFonteModpackAsync(true);
                            if (fonteBeta.Sucesso && fonteBeta.Arquivos != null && fonteBeta.Arquivos.Count > 0)
                                await ExecutarAtualizacaoInteligenteAsync(fonteBeta, forcarReinstalacaoLimpa: false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("AVISO", "Não foi possível pré-atualizar o Beta antes da troca: " + ex.Message, Color.Orange);
                }
            }

            bool estavaPublico = ModoAdmin && SyncConfigService.ObterStatusServidorAdmin(_pastaJogo).EhPublico;
            string pastaBackupDestino = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, paraBeta);
            bool temBackupDestino = !string.IsNullOrEmpty(pastaBackupDestino);
            bool origemEhMesmoCanalQueDestino = GameStorageService.CanalAtualEhBeta(_pastaJogo) == paraBeta;

            DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Consultando versão mais recente ({nomeDestino}) no GitHub...");
            var fonteDestino = await ObterFonteModpackAsync(paraBeta);
            if (!fonteDestino.Sucesso || fonteDestino.Arquivos == null || fonteDestino.Arquivos.Count == 0)
            {
                if (!temBackupDestino)
                {
                    Log("ERRO", $"Não foi possível acessar a versão {nomeDestino} no GitHub e não existe backup local: {fonteDestino.Erro}", Color.Salmon);
                    Log("INFO", $"Sua instalação {nomeOrigem} não foi alterada.", Color.Silver);
                    return;
                }

                Log("AVISO", $"GitHub indisponível agora ({fonteDestino.Erro}). Restaurando backup local da versão {nomeDestino}...", Color.Gold);
            }
            else
            {
                _fonteCanalAtivo = fonteDestino;
            }

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Verificando backup local e preparando {nomeDestino}...");
            bool guardouOrigem = false;
            bool eraBetaGuardado = !paraBeta;
            string pastaBackupOrigem = null;

            await Task.Run(() =>
            {
                string pastaRestaurar = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, paraBeta);
                temBackupDestino = !string.IsNullOrEmpty(pastaRestaurar);

                if (!temBackupDestino && !origemEhMesmoCanalQueDestino)
                {
                    // CASO A: Canal destino ainda NÃO baixado -> clona o canal atual para a gaveta de backup
                    // e MANTÉM a raiz intacta para baixar apenas o diff do novo canal!
                    guardouOrigem = GameStorageService.ClonarCanalAtualComoBackupMantendoRaiz(_pastaJogo, ModoAdmin, out eraBetaGuardado);
                    pastaBackupOrigem = Path.Combine(_pastaJogo, eraBetaGuardado ? AppConfig.PastaBackupBeta : AppConfig.PastaBackupEstavel);
                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                    if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                        GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
                    // CASO B: Canal destino JÁ existe em backup (ou já é o mesmo canal) -> troca direta de gavetas
                    if (!origemEhMesmoCanalQueDestino)
                    {
                        guardouOrigem = GameStorageService.GuardarCanalAtualNaGavetaCorreta(_pastaJogo, ModoAdmin, out eraBetaGuardado);
                        pastaBackupOrigem = Path.Combine(_pastaJogo, eraBetaGuardado ? AppConfig.PastaBackupBeta : AppConfig.PastaBackupEstavel);
                    }

                    pastaRestaurar = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, paraBeta);
                    temBackupDestino = !string.IsNullOrEmpty(pastaRestaurar);

                    if (temBackupDestino)
                    {
                        GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, pastaRestaurar, msg => Log("INFO", msg, Color.Gold));
                    }
                    else
                    {
                        GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                        if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                            GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                    }

                    // Usuário comum: ao trocar entre canais já baixados, herda configs do canal anterior
                    // (o update online logo abaixo aplicará as travas Imutavel/Admin do net_rules.dat do destino).
                    // No Modo ADM, a troca é rápida e mantém as configs independentes de cada canal.
                    if (!ModoAdmin && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                    {
                        string cfgOrig = Path.Combine(pastaBackupOrigem, AppConfig.PastaBepInEx, "config");
                        string cfgDest = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config");
                        if (Directory.Exists(cfgOrig))
                            GameStorageService.CopiarDiretorioRecursivo(cfgOrig, cfgDest);
                    }
                }

                if (guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                {
                    // Estável <-> Beta: espelha lojas/mapas (com remoções) e listas ADM
                    GameStorageService.SincronizarListasELojasEntreCanais(pastaBackupOrigem, _pastaJogo, ModoAdmin);
                }

                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                if (ModoAdmin) SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
            });

            if (guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                Log("BACKUP", $"Versão {nomeOrigem} salva em '{Path.GetFileName(pastaBackupOrigem)}'.", Color.Silver);

            // Modo offline com backup local
            if (!fonteDestino.Sucesso || fonteDestino.Arquivos == null)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Sincronizando gráfico global ({GraficoService.RotuloModo(graficoGlobal)})...");
                await Task.Run(() => FinalizarEstadoModpack(
                    paraBeta,
                    commit: null,
                    manifestoSalvar: null,
                    arquivosOficiaisSync: null,
                    reaplicarModoPublico: estavaPublico,
                    aplicarLogs: true));
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", $"Backup local da versão {nomeDestino} restaurado (modo offline).", Color.LightGreen);
                RegistrarConclusao($"Versão {nomeDestino} Ativa!", $"Troca para a versão {nomeDestino} concluída com sucesso.");
                return;
            }

            if (temBackupDestino)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", "Comparando arquivos do backup local com o GitHub...");
                var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
                int divergencias = await Task.Run(() =>
                    ContarDivergenciasTotaisNoDisco(_pastaJogo, fonteDestino, manifestoLocal, ModoAdmin));
                _divergenciasDiscoAtuais = divergencias;

                bool backupJaAtualizado = divergencias == 0 &&
                                          (ModoAdmin || SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonteDestino.Arquivos));

                if (backupJaAtualizado)
                {
                    if (ModoAdmin && !paraBeta && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                    {
                        await Task.Run(() =>
                        {
                            GameStorageService.SincronizarModsExtrasAdminEntreCanais(
                                pastaBackupOrigem,
                                _pastaJogo,
                                fonteDestino?.Arquivos,
                                (t, m) => Log(t, m, Color.Cyan));
                        });
                    }

                    DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Aplicando gráfico global ({GraficoService.RotuloModo(graficoGlobal)}) e finalizando...");
                    await Task.Run(() => FinalizarEstadoModpack(
                        paraBeta,
                        fonteDestino.Commit,
                        fonteDestino.Arquivos,
                        fonteDestino.Arquivos,
                        reaplicarModoPublico: estavaPublico,
                        aplicarLogs: true));

                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                    Log("OK", $"Backup local da versão {nomeDestino} já está na última versão ({fonteDestino.Commit.CommitCurto})! Reaproveitado sem baixar nada.", Color.LightGreen);
                    RegistrarConclusao($"Versão {nomeDestino} Ativa!", $"Troca para a versão {nomeDestino} concluída com sucesso.");
                    return;
                }

                Log("INFO", $"Nova versão encontrada em {nomeDestino} ({divergencias} diferença(s)). Atualizando somente os arquivos alterados...", Color.Gold);
            }
            else
            {
                Log("INFO", $"Nenhum backup local de {nomeDestino} encontrado. Baixando versão mais recente ({fonteDestino.Commit.CommitCurto})...", Color.LightSkyBlue);
            }

            // Aplica diff ou pacote completo (ambos já chamam GraficoService.SincronizarComPreferenciaGlobal no final)
            if (ModoAdmin)
                await AtualizarModoAdminInternoAsync(owner, paraBeta, origemHabilitar: false, fontePreCarregada: fonteDestino, trocouDeCanalAgora: true);
            else
                await ExecutarAtualizacaoInteligenteAsync(fonteDestino, forcarReinstalacaoLimpa: false);

            // APENAS em Beta -> Estável (Modo ADM): roda DEPOIS do download do Git Estável
            // para garantir que uma instalação virgem do Estável nunca apague nem mova seus mods extras pessoais.
            if (ModoAdmin && !paraBeta && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
            {
                await Task.Run(() =>
                {
                    GameStorageService.SincronizarModsExtrasAdminEntreCanais(
                        pastaBackupOrigem,
                        _pastaJogo,
                        fonteDestino?.Arquivos,
                        (t, m) => Log(t, m, Color.Cyan));
                });
            }

            if (estavaPublico && ModoAdmin)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", "Reaplicando Modo Público...");
                Log("ADM", "Reaplicando Modo Público na nova versão...", Color.Cyan);
                await Task.Run(() => SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan)));
            }
        }

        // ============================================================
        // SINCRONIZAÇÃO REMOTA, UPDATES E MODOS
        // ============================================================
        private async Task<FonteModpack> ObterFonteModpackAsync(bool paraBeta, bool silencioso = false)
        {
            string repoAlvo = paraBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;
            string branchAlvo = paraBeta ? AppConfig.GitHubBranchBeta : AppConfig.GitHubBranch;

            if (!silencioso)
                Log("INFO", paraBeta ? "Consultando repositório BETA no GitHub..." : "Consultando repositório Estável no GitHub...", Color.LightSkyBlue);

            var commit = await GitHubService.ConsultarUltimoCommitAsync(repoAlvo, branchAlvo);
            if (!commit.Sucesso)
                return new FonteModpack { Sucesso = false, EhBeta = paraBeta, RepoGitHub = repoAlvo, Erro = commit.Erro };

            var arvore = await GitHubService.ConsultarArvoreGitHubAsync(
                commit.TreeSha,
                repoAlvo,
                permitirFallbackZip: !silencioso,
                aoAvisoFallback: msg => { if (!silencioso) Log("AVISO", msg, Color.Gold); },
                aoProgressoZip: (pct, ind) => { if (!silencioso) DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous); });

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

            var grandes = await LargeFilesService.ObterManifestoRemotoAsync(
                commit.CommitSha,
                repoAlvo,
                arvore.LargeFilesJsonSha);
            if (!grandes.Sucesso)
            {
                return new FonteModpack
                {
                    Sucesso = false,
                    EhBeta = paraBeta,
                    RepoGitHub = repoAlvo,
                    Commit = commit,
                    Erro = grandes.Erro
                };
            }

            return new FonteModpack
            {
                Sucesso = true,
                EhBeta = paraBeta,
                RepoGitHub = repoAlvo,
                Commit = commit,
                Arquivos = arvore.ArquivosMod,
                ArquivosGrandes = grandes.Arquivos,
                ArvoreTruncada = arvore.Truncada
            };
        }

        private async Task SincronizarEstadoRemotoAsync(bool silencioso = false)
        {
            if (!silencioso)
                Log("INFO", "Consultando GitHub...", Color.LightSkyBlue);

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);

            var commitEstavel = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch);
            ResultadoArvore arvoreEstavel = null;
            if (commitEstavel.Sucesso)
                arvoreEstavel = await GitHubService.ConsultarArvoreGitHubAsync(commitEstavel.TreeSha, AppConfig.GitHubRepo, permitirFallbackZip: false);

#if !STORE_BUILD
            InfoInstaladorRemoto exeEstavel = (arvoreEstavel != null && arvoreEstavel.Sucesso) ? arvoreEstavel.Instalador : null;
            if (exeEstavel == null && commitEstavel.Sucesso)
                exeEstavel = await GitHubService.ConsultarInstaladorDiretoRawAsync(commitEstavel.CommitSha, AppConfig.GitHubRepo);

            if (exeEstavel != null && !string.IsNullOrEmpty(_shaExeLocal))
            {
                _instaladorDesatualizado = !string.Equals(_shaExeLocal, exeEstavel.Sha, StringComparison.OrdinalIgnoreCase);
                _instaladorRemoto = exeEstavel;
                _ultimoCommitInstalador = commitEstavel;
                _repoInstaladorRemoto = AppConfig.GitHubRepo;
            }
            else
            {
                _instaladorDesatualizado = false;
                _instaladorRemoto = null;
                _ultimoCommitInstalador = null;
                _repoInstaladorRemoto = AppConfig.GitHubRepo;
            }
#else
            _instaladorDesatualizado = false;
#endif

            if (canalBeta)
            {
                var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
                ResultadoArvore arvoreBeta = null;
                if (commitBeta.Sucesso)
                    arvoreBeta = await GitHubService.ConsultarArvoreGitHubAsync(commitBeta.TreeSha, AppConfig.GitHubRepoBeta, permitirFallbackZip: false);

                if (commitBeta.Sucesso && arvoreBeta != null && arvoreBeta.Sucesso)
                {
                    var grandesBeta = await LargeFilesService.ObterManifestoRemotoAsync(commitBeta.CommitSha, AppConfig.GitHubRepoBeta, arvoreBeta.LargeFilesJsonSha);
                    _fonteCanalAtivo = grandesBeta.Sucesso
                        ? new FonteModpack
                        {
                            Sucesso = true, EhBeta = true, RepoGitHub = AppConfig.GitHubRepoBeta,
                            Commit = commitBeta, Arquivos = arvoreBeta.ArquivosMod,
                            ArquivosGrandes = grandesBeta.Arquivos, ArvoreTruncada = arvoreBeta.Truncada
                        }
                        : new FonteModpack
                        {
                            Sucesso = false, EhBeta = true, RepoGitHub = AppConfig.GitHubRepoBeta,
                            Commit = commitBeta, Erro = grandesBeta.Erro
                        };
                }
                else
                {
                    string erroBeta = !commitBeta.Sucesso ? commitBeta.Erro
                        : (arvoreBeta != null && arvoreBeta.AtingiuLimiteApi
                            ? "API do GitHub no limite temporário — clique em 'Baixar / Atualizar' para sincronizar no modo direto."
                            : "Não foi possível ler a lista de arquivos do repositório Beta.");
                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = false, EhBeta = true, RepoGitHub = AppConfig.GitHubRepoBeta,
                        Commit = commitBeta.Sucesso ? commitBeta : null, Erro = erroBeta
                    };
                    if (!silencioso) Log("AVISO", erroBeta, Color.Gold);
                }
            }
            else
            {
                if (commitEstavel.Sucesso && arvoreEstavel != null && arvoreEstavel.Sucesso)
                {
                    var grandesEstavel = await LargeFilesService.ObterManifestoRemotoAsync(commitEstavel.CommitSha, AppConfig.GitHubRepo, arvoreEstavel.LargeFilesJsonSha);
                    _fonteCanalAtivo = grandesEstavel.Sucesso
                        ? new FonteModpack
                        {
                            Sucesso = true, EhBeta = false, RepoGitHub = AppConfig.GitHubRepo,
                            Commit = commitEstavel, Arquivos = arvoreEstavel.ArquivosMod,
                            ArquivosGrandes = grandesEstavel.Arquivos, ArvoreTruncada = arvoreEstavel.Truncada
                        }
                        : new FonteModpack
                        {
                            Sucesso = false, EhBeta = false, RepoGitHub = AppConfig.GitHubRepo,
                            Commit = commitEstavel, Erro = grandesEstavel.Erro
                        };
                }
                else
                {
                    string erroEstavel = !commitEstavel.Sucesso ? commitEstavel.Erro
                        : (arvoreEstavel != null && arvoreEstavel.AtingiuLimiteApi
                            ? "API do GitHub no limite temporário — clique em 'Baixar / Atualizar' para sincronizar no modo direto."
                            : "Não foi possível ler a lista de arquivos do GitHub.");
                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = false, EhBeta = false, RepoGitHub = AppConfig.GitHubRepo,
                        Commit = commitEstavel.Sucesso ? commitEstavel : null, Erro = erroEstavel
                    };
                    if (!silencioso) Log("AVISO", erroEstavel, Color.Gold);
                }
            }

            await RecalcularDivergenciasDiscoAsync();
        }

        private async Task RecalcularDivergenciasDiscoAsync()
        {
            if (string.IsNullOrEmpty(_pastaJogo) || _fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
            {
                _divergenciasDiscoAtuais = -1;
                return;
            }

            string pasta = _pastaJogo;
            var fonte = _fonteCanalAtivo;
            bool adm = ModoAdmin;

            _divergenciasDiscoAtuais = await Task.Run(() =>
            {
                var manifesto = SyncConfigService.LerManifestoLocal(pasta);
                return ContarDivergenciasTotaisNoDisco(pasta, fonte, manifesto, adm);
            });
        }

        private CacheDiscoSnapshot ColetarCacheDiscoInterno(string pasta, bool modoAdmin)
        {
            var c = new CacheDiscoSnapshot { Valido = true };
            if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta))
                return c;

            c.PluginsOk = GraficoService.PastaPluginsExiste(pasta);
            if (c.PluginsOk)
            {
                c.ModoGrafico = GraficoService.ObterModo(pasta);
                c.DispBatata = GraficoService.PerfilDisponivel(pasta, GraficoService.PerfilBatata);
                c.DispDesempenho = GraficoService.PerfilDisponivel(pasta, GraficoService.PerfilDesempenho);
                c.DispQualidade = GraficoService.PerfilDisponivel(pasta, GraficoService.PerfilQualidade);
            }

            if (modoAdmin)
                c.StatusSv = SyncConfigService.ObterStatusServidorAdmin(pasta);

            string rulesTxt = LogConfigManager.GetRulesTxtPath(pasta);
            c.ExisteLogsConfig = File.Exists(rulesTxt);
            if (c.ExisteLogsConfig)
                c.EstadoLogs = LogConfigManager.InspectState(LogConfigManager.GetConfigDir(pasta), rulesTxt);

            return c;
        }

        private async Task RecalcularCacheDiscoAsync()
        {
            string pasta = _pastaJogo;
            bool adm = ModoAdmin;
            _cacheDisco = await Task.Run(() => ColetarCacheDiscoInterno(pasta, adm));
        }

        public EstadoSnapshot ObterSnapshotRapido() => _ultimoSnapshotCache ?? ObterSnapshot();

        private static int ContarDivergenciasTotaisNoDisco(
            string pastaJogo,
            FonteModpack fonte,
            Dictionary<string, string> manifestoLocal,
            bool modoAdmin)
        {
            if (fonte == null || !fonte.Sucesso || fonte.Arquivos == null)
                return -1;

            int divNormais = SyncConfigService.ContarDivergenciasNoDisco(pastaJogo, fonte.Arquivos, manifestoLocal, modoAdmin);
            if (divNormais < 0)
                return -1;

            int divGrandes = LargeFilesService.ContarDivergenciasNoDisco(pastaJogo, fonte.ArquivosGrandes, modoAdmin);
            return divNormais + (divGrandes > 0 ? divGrandes : 0);
        }

        private static string FormatarVelocidadeECronometro(double bytesPorSeg, Stopwatch sw)
        {
            string tempo = sw != null ? sw.Elapsed.ToString(@"mm\:ss") : "00:00";
            if (bytesPorSeg <= 0) return tempo;
            double mbps = bytesPorSeg / (1024.0 * 1024.0);
            if (mbps >= 1.0)
                return $"{mbps:F1} MB/s • {tempo}";
            double kbps = bytesPorSeg / 1024.0;
            return $"{kbps:F0} KB/s • {tempo}";
        }

        private async Task SincronizarArquivosGrandesAsync(
            Dictionary<string, InfoArquivoGrande> arquivosGrandes,
            bool modoAdmin)
        {
            var plano = await Task.Run(() =>
                LargeFilesService.CalcularPlanoSync(_pastaJogo, arquivosGrandes, modoAdmin));

            if (plano.TotalMudancas == 0)
            {
                await Task.Run(() => LargeFilesService.SalvarManifestoLocal(_pastaJogo, arquivosGrandes, modoAdmin));
                return;
            }

            Log("GRANDE", $"Arquivos grandes: {plano.ParaBaixar.Count} baixar/atualizar, {plano.ParaRemover.Count} remover, {plano.Inalterados} inalterado(s).", Color.LightSkyBlue);

            for (int i = 0; i < plano.ParaBaixar.Count; i++)
            {
                var item = plano.ParaBaixar[i];
                string nome = Path.GetFileName(item.Path);
                double totalMbRef = item.Size / (1024.0 * 1024.0);
                var swGrande = Stopwatch.StartNew();

                Log("GRANDE", $"Baixando ({i + 1}/{plano.ParaBaixar.Count}): {item.Path} ({totalMbRef:F1} MB)...", Color.Cyan);
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                DefinirStatusOperacao(null, $"Baixando arquivo grande {i + 1}/{plano.ParaBaixar.Count}: {nome} (0.0 / {totalMbRef:F1} MB)");

                await LargeFilesService.BaixarEInstalarArquivoGrandeAsync(
                    _pastaJogo,
                    item,
                    modoAdmin,
                    (pct, recebido, total) =>
                    {
                        double recMb = recebido / (1024.0 * 1024.0);
                        double totMb = (total > 0 ? total : item.Size) / (1024.0 * 1024.0);
                        double bps = recebido / Math.Max(0.1, swGrande.Elapsed.TotalSeconds);
                        string tel = FormatarVelocidadeECronometro(bps, swGrande);
                        DefinirProgresso(pct, total > 0 ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee);
                        DefinirStatusOperacao(null, $"Baixando grande {i + 1}/{plano.ParaBaixar.Count}: {nome} ({recMb:F1}/{totMb:F1} MB • {tel})");
                    });

                Log("OK", $"Arquivo grande verificado (SHA-256 OK): {item.Path}", Color.LightGreen);
            }

            if (plano.ParaRemover.Count > 0)
            {
                await Task.Run(() =>
                {
                    foreach (string relRem in plano.ParaRemover)
                        LargeFilesService.RemoverArquivoGrandeObsoleto(_pastaJogo, relRem, modoAdmin, (tag, msg) => Log(tag, msg, Color.Silver));

                    GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                    if (modoAdmin)
                    {
                        string pastaPriv = SyncConfigService.CaminhoPastaModsPrivados(_pastaJogo);
                        GameStorageService.LimparPastasVazias(pastaPriv);
                        GameStorageService.RemoverPastaSeVazia(pastaPriv);
                    }
                });
            }

            await Task.Run(() => LargeFilesService.SalvarManifestoLocal(_pastaJogo, arquivosGrandes, modoAdmin));
        }

        private async Task AtualizarModoAdminInternoAsync(
            IWin32Window owner,
            bool paraBeta,
            bool origemHabilitar,
            FonteModpack fontePreCarregada = null,
            bool trocouDeCanalAgora = false)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            string rotuloCanal = paraBeta ? "BETA" : "ESTÁVEL";
            Log("ADM", $"--- SINCRONIZAR MODPACK {rotuloCanal} (MODO ADM - PRIORIDADE DE CONFIGS) ---", Color.Gold);

            FonteModpack fonte = fontePreCarregada ?? await ObterFonteModpackAsync(paraBeta);
            if (!fonte.Sucesso || fonte.Arquivos == null || fonte.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível consultar os arquivos do modo " + rotuloCanal + ": " + (fonte.Erro ?? "erro desconhecido."), Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonte;
            if (BloquearSeInstaladorDesatualizado()) return;

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, true, (t, m) => Log(t, m, Color.Gold)));

            bool restaurouDaGaveta = false;
            bool jaEstavaMarcadoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);

            if (!jaEstavaMarcadoNaRaiz)
            {
                string pastaBackupCanal = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, paraBeta);
                if (!string.IsNullOrEmpty(pastaBackupCanal))
                {
                    Log("BACKUP", $"Restaurando backup local ({Path.GetFileName(pastaBackupCanal)}) antes de atualizar...", Color.LightSkyBlue);
                    await Task.Run(() => GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, pastaBackupCanal, msg => Log("INFO", msg, Color.Gold)));
                    restaurouDaGaveta = true;
                }
            }

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold)));

            var git = fonte.Commit;
            var arquivosOrigem = fonte.Arquivos;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            var regrasTrava = ConfigLocksAdminService.CarregarRegras(_pastaJogo, fallbackGlobalAdmin: true);

            var paraAplicar = new List<string>();
            var paraRemover = new List<string>();
            var configsAdminDivergentes = new List<string>();
            int configsExistentesIntactas = 0;
            int inalterados = 0;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            Log("INFO", "Verificando diferenças (mods, configs e arquivos extras)...", Color.LightSkyBlue);

            await Task.Run(() =>
            {
                foreach (var par in arquivosOrigem)
                {
                    string rel = par.Key;
                    string shaOrigem = par.Value;

                    if (SyncConfigService.EhItemPastaConfig(rel))
                    {
                        string caminhoCfg = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, rel);
                        if (!File.Exists(caminhoCfg))
                        {
                            paraAplicar.Add(rel);
                            continue;
                        }

                        string shaDiscoCfg = GameStorageService.CalcularGitBlobSha1(caminhoCfg);
                        if (string.Equals(shaDiscoCfg, shaOrigem, StringComparison.OrdinalIgnoreCase))
                        {
                            inalterados++;
                            continue;
                        }

                        // Arquivo inteiro Admin: Git nao altera automaticamente, mas registra divergencia para perguntar
                        if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(rel, regrasTrava))
                        {
                            configsAdminDivergentes.Add(rel);
                            configsExistentesIntactas++;
                            continue;
                        }

                        bool gitMudou = !manifestoLocal.TryGetValue(rel, out string shaMan) ||
                                        !string.Equals(shaMan, shaOrigem, StringComparison.OrdinalIgnoreCase);
                        bool temChaveAdmin = ConfigLocksAdminService.ObterChavesAdminDoArquivo(rel, regrasTrava).Count > 0;
                        bool temImutavel = ConfigLocksAdminService.ArquivoTemAlgumaRegraImutavel(rel, regrasTrava);

                        if (temChaveAdmin)
                        {
                            configsAdminDivergentes.Add(rel);
                            // So baixa se o Git realmente mudou; na aplicacao, preserva intactas as chaves Admin
                            if (gitMudou) paraAplicar.Add(rel);
                            else configsExistentesIntactas++;
                        }
                        else if (temImutavel)
                        {
                            // Imutavel: so baixa se o Git realmente mudou o arquivo (evita falso positivo quando o jogo regrava o .cfg)
                            if (gitMudou) paraAplicar.Add(rel);
                            else configsExistentesIntactas++;
                        }
                        else
                        {
                            // 100% Neutro: so sobrescreve se houve mudanca nova no Git
                            if (gitMudou) paraAplicar.Add(rel);
                            else configsExistentesIntactas++;
                        }

                        continue;
                    }

                    string caminhoDisco = SyncConfigService.ResolverCaminhoAdminNoDisco(_pastaJogo, rel, out _);
                    if (!File.Exists(caminhoDisco))
                    {
                        paraAplicar.Add(rel);
                        continue;
                    }

                    string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
                    if (string.Equals(shaDisco, shaOrigem, StringComparison.OrdinalIgnoreCase))
                        inalterados++;
                    else
                        paraAplicar.Add(rel);
                }

                foreach (var par in manifestoLocal)
                {
                    if (!arquivosOrigem.ContainsKey(par.Key) &&
                        !SyncConfigService.EhItemPastaConfig(par.Key) &&
                        (fonte.ArquivosGrandes == null || !fonte.ArquivosGrandes.ContainsKey(par.Key)))
                        paraRemover.Add(par.Key);
                }
            });

            // No Modo ADM, o update aplica Neutro/Imutavel automaticamente e preserva Admin sem popups opcionais.
            // (Para forçar Admin manualmente, use o checkbox dentro da janela de Migrar Canal.)
            const bool forcarSobrescreverAdmin = false;

            Log("INFO", $"Resultado ADM ({rotuloCanal}): {paraAplicar.Count} aplicar, {paraRemover.Count} removido(s), {inalterados} inalterado(s), {configsExistentesIntactas} config(s) preservada(s).", Color.LightSkyBlue);

            var planoGrandes = await Task.Run(() => LargeFilesService.CalcularPlanoSync(_pastaJogo, fonte.ArquivosGrandes, modoAdmin: true));
            bool nadaParaAlterar = paraAplicar.Count == 0 && paraRemover.Count == 0 && planoGrandes.TotalMudancas == 0;
            if (nadaParaAlterar && jaEstavaMarcadoNaRaiz && !restaurouDaGaveta && !trocouDeCanalAgora)
            {
                ResumoSyncAssinado resumoJaOk = await Task.Run(() => FinalizarEstadoModpack(
                    paraBeta,
                    git,
                    arquivosOrigem,
                    arquivosOrigem,
                    reaplicarModoPublico: false,
                    aplicarLogs: true));

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string msgOk = origemHabilitar
                    ? $"Os mods ({rotuloCanal}) já estão habilitados e em dia no Modo ADM!"
                    : $"Os mods ({rotuloCanal}) já estão na versão mais recente no Modo ADM!";

                Log("OK", msgOk, Color.LightGreen);
                if (resumoJaOk != null && resumoJaOk.Gerado)
                    Log("OK", $"net_sync.dat verificado | Hash={resumoJaOk.PackHash} | DLLs oficiais={resumoJaOk.QuantidadeDlls}.", Color.LightGreen);

                RegistrarConclusao(
                    origemHabilitar ? "ModPack já habilitado" : "Mods já atualizados",
                    msgOk + "\n\nSuas configurações locais e mods extras continuam preservados.",
                    sucesso: true);
                return;
            }

            int configsNovas = 0;
            int totalBaixar = paraAplicar.Count;

            if (totalBaixar > 0)
            {
                if (totalBaixar <= AppConfig.LimiteArquivosDownloadIndividual)
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    int passo = 0;
                    long bytesAcumulados = 0;
                    var swLote = Stopwatch.StartNew();

                    foreach (string rel in paraAplicar)
                    {
                        passo++;
                        string tel = FormatarVelocidadeECronometro(bytesAcumulados / Math.Max(0.1, swLote.Elapsed.TotalSeconds), swLote);
                        DefinirStatusOperacao(null, $"Baixando {passo}/{totalBaixar}: {Path.GetFileName(rel)} ({tel})");
                        byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);
                        bytesAcumulados += bytes != null ? bytes.Length : 0;
                        bool novaCfg = false;
                        await Task.Run(() => SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, bytes, regrasTrava, out novaCfg, forcarSobrescreverAdmin));
                        if (novaCfg)
                        {
                            configsNovas++;
                            Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                        }
                        DefinirProgresso((int)Math.Round((passo * 100.0) / totalBaixar), ProgressBarStyle.Continuous);
                    }
                }
                else
                {
                    string zipTemp = Path.Combine(Path.GetTempPath(), "repo_adm_sync_" + Guid.NewGuid().ToString("N") + ".zip");
                    try
                    {
                        DefinirProgresso(0, ProgressBarStyle.Continuous);
                        Log("INFO", $"Obtendo pacote compactado ({fonte.RepoGitHub}) para aplicar diferenças no Modo ADM...", Color.LightSkyBlue);
                        var swZip = Stopwatch.StartNew();
                        await GitHubService.ObterOuBaixarZipCommitComTelemetriaAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind, rec, tot, bps) =>
                        {
                            DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous);
                            double recMb = rec / (1024.0 * 1024.0);
                            string tel = FormatarVelocidadeECronometro(bps, swZip);
                            DefinirStatusOperacao(null, tot > 0
                                ? $"Baixando pacote ({recMb:F1}/{tot / (1024.0 * 1024.0):F1} MB • {tel})"
                                : $"Baixando pacote ({recMb:F1} MB • {tel})");
                        });

                        DefinirProgresso(0, ProgressBarStyle.Marquee);
                        var conjAplicar = new HashSet<string>(paraAplicar, StringComparer.OrdinalIgnoreCase);

                        await Task.Run(() =>
                        {
                            using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                            {
                                foreach (ZipArchiveEntry entry in archive.Entries)
                                {
                                    if (string.IsNullOrEmpty(entry.Name)) continue;
                                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                    if (string.IsNullOrEmpty(rel)) continue;

                                    if (conjAplicar.Contains(rel))
                                    {
                                        using (var ms = new MemoryStream())
                                        using (var stream = entry.Open())
                                        {
                                            stream.CopyTo(ms);
                                            SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, ms.ToArray(), regrasTrava, out bool novaCfg, forcarSobrescreverAdmin);
                                            if (novaCfg)
                                            {
                                                configsNovas++;
                                                Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                                            }
                                        }
                                    }
                                }
                            }
                        });
                    }
                    finally
                    {
                        if (File.Exists(zipTemp)) { try { GameStorageService.ExcluirArquivoSeguro(zipTemp); } catch { } }
                    }
                }
            }

            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoletoAdmin(_pastaJogo, relRemovido, (tag, msg) => Log(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                string pastaPriv = SyncConfigService.CaminhoPastaModsPrivados(_pastaJogo);
                GameStorageService.LimparPastasVazias(pastaPriv);
                GameStorageService.RemoverPastaSeVazia(pastaPriv);
            });

            await SincronizarArquivosGrandesAsync(fonte.ArquivosGrandes, modoAdmin: true);
            ResumoSyncAssinado resumo = await Task.Run(() => FinalizarEstadoModpack(
                paraBeta,
                git,
                arquivosOrigem,
                arquivosOrigem,
                reaplicarModoPublico: false,
                aplicarLogs: true));
            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", $"Sincronização ADM ({rotuloCanal}) concluída! Configs existentes e mods extras mantidos intactos.", Color.LightGreen);
            if (configsNovas > 0) Log("INFO", $"{configsNovas} config(s) nova(s) adicionada(s).", Color.LightGreen);
            if (resumo != null && resumo.Gerado) Log("OK", $"net_sync.dat assinado | Hash={resumo.PackHash} | DLLs oficiais={resumo.QuantidadeDlls}.", Color.LightGreen);
            RegistrarConclusao($"ModPack {rotuloCanal} Sincronizado!", "Sincronização ADM concluída. Suas configs locais e mods extras foram mantidos.");
        }

        private async Task HabilitarModsInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;
            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            if (canalBeta && !ModoBetaOuAdmin)
            {
                Log("INFO", "Modo BETA ativo sem sessão Beta/ADM. Trocando para Estável...", Color.Gold);
                await ReverterParaEstavelInternoAsync(owner, chamadoPeloBotaoEstavel: true);
                return;
            }

            string rotuloCanal = canalBeta ? " [BETA]" : "";
            Log("AÇÃO", "--- HABILITAR MODPACK" + rotuloCanal + " ---", Color.Cyan);

            if (ModoAdmin)
            {
                bool ativoNaRaizAdm = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
                string bkpCanalAdm = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, canalBeta);
                bool restaurouDaGaveta = false;
                int privadosReativados = 0;

                if (!ativoNaRaizAdm && !string.IsNullOrEmpty(bkpCanalAdm))
                {
                    Log("BACKUP", $"Restaurando backup local ({Path.GetFileName(bkpCanalAdm)})...", Color.LightSkyBlue);
                    await Task.Run(() => GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, bkpCanalAdm, msg => Log("INFO", msg, Color.Gold)));
                    restaurouDaGaveta = true;
                    ativoNaRaizAdm = true;
                }

                if (ativoNaRaizAdm || (Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    var resPriv = await Task.Run(() => SyncConfigService.RestaurarModsPrivadosAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.LightSkyBlue)));
                    privadosReativados = resPriv.ArquivosMovidos;
                    if (privadosReativados > 0)
                        Log("OK", $"{privadosReativados} arquivo(s) retornado(s) de {AppConfig.PastaModsPrivados} para BepInEx\\plugins!", Color.LightGreen);
                }

                if (_ignorarUpdateMods)
                {
                    await Task.Run(() =>
                    {
                        string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                        if (ativoNaRaizAdm && Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                        SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                        SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                        GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
                    });

                    if (ativoNaRaizAdm && !restaurouDaGaveta && privadosReativados == 0)
                    {
                        const string msgJaAtivo = "Todos os mods (incluindo privados) já estão habilitados! (Update ignorado no Modo ADM.)";
                        Log("OK", msgJaAtivo, Color.LightGreen);
                        RegistrarConclusao("Estado atual já é esse", msgJaAtivo, sucesso: true);
                        return;
                    }

                    Log("OK", $"Todos os mods{rotuloCanal} habilitados (update ignorado no Modo ADM)!", Color.LightGreen);
                    RegistrarConclusao("ModPack Habilitado!", $"Mods do NoobSupremo{rotuloCanal} habilitados e prontos para jogar.");
                    return;
                }

                await AtualizarModoAdminInternoAsync(owner, paraBeta: canalBeta, origemHabilitar: true, trocouDeCanalAgora: restaurouDaGaveta || privadosReativados > 0);
                return;
            }

            await SincronizarEstadoRemotoAsync();
            if (BloquearSeInstaladorDesatualizado()) return;

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            string bkpCanalComum = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, canalBeta);
            bool guardadoNaGaveta = !string.IsNullOrEmpty(bkpCanalComum);
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            bool fonteDisponivel = _fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.Arquivos != null;
            bool precisaBaixar = !ativoNaRaiz && !guardadoNaGaveta;
            int divergencias = fonteDisponivel && !precisaBaixar
                ? await Task.Run(() => ContarDivergenciasTotaisNoDisco(_pastaJogo, _fonteCanalAtivo, manifestoLocal, false))
                : -1;
            _divergenciasDiscoAtuais = divergencias;

            bool modsEmDia = fonteDisponivel && !precisaBaixar &&
                             SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos) && divergencias == 0;

            if (precisaBaixar || (fonteDisponivel && !modsEmDia))
            {
                if (!fonteDisponivel)
                {
                    Log("ERRO", "O modpack ainda não está instalado e não foi possível conectar ao GitHub.", Color.Salmon);
                    return;
                }
                await ExecutarAtualizacaoInteligenteAsync(_fonteCanalAtivo, forcarReinstalacaoLimpa: false);
                return;
            }

            if (ativoNaRaiz)
            {
                await Task.Run(() =>
                {
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                    SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                    GraficoService.CorrigirSeBugadoOuMisto(_pastaJogo, m => Log("GRÁFICO", m, Color.Orange));
                });
                string msg = $"Os mods do NoobSupremo{rotuloCanal} já estão habilitados e na versão mais recente!";
                Log("OK", msg, Color.LightGreen);
                RegistrarConclusao("Estado atual já é esse", msg + "\n\nNenhuma alteração foi necessária.", sucesso: true);
                return;
            }

            await Task.Run(() =>
            {
                GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, bkpCanalComum, msg => Log("INFO", msg, Color.Gold));
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
            });
            Log("OK", $"Mods do NoobSupremo{rotuloCanal} HABILITADOS com sucesso!", Color.LightGreen);
            RegistrarConclusao("ModPack Habilitado!", $"Mods do NoobSupremo{rotuloCanal} habilitados e prontos para jogar.");
        }

        private async Task VerificarEAtualizarInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            if (canalBeta && !ModoBetaOuAdmin)
            {
                Log("INFO", "Modo BETA ativo sem sessão Beta/ADM. Trocando para Estável...", Color.Gold);
                await ReverterParaEstavelInternoAsync(owner, chamadoPeloBotaoEstavel: true);
                return;
            }

            if (ModoAdmin)
            {
                await AtualizarModoAdminInternoAsync(owner, paraBeta: canalBeta, origemHabilitar: false);
                return;
            }

            string rotuloCanal = canalBeta ? " [BETA]" : "";
            Log("AÇÃO", "--- VERIFICAR / ATUALIZAR MODPACK" + rotuloCanal + " ---", Color.Cyan);
            await SincronizarEstadoRemotoAsync();
            if (BloquearSeInstaladorDesatualizado()) return;

            FonteModpack fonte = (_fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.EhBeta == canalBeta)
                ? _fonteCanalAtivo : await ObterFonteModpackAsync(canalBeta);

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

            int div = modpackExiste
                ? await Task.Run(() => ContarDivergenciasTotaisNoDisco(_pastaJogo, fonte, manifestoLocal, false))
                : -1;

            if (modpackExiste && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonte.Arquivos) && div == 0)
            {
                if (ativoNaRaiz)
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, fonte.Commit));

                string estado = ativoNaRaiz ? "habilitados" : "desabilitados (guardados)";
                Log("OK", $"Os mods{rotuloCanal} já estão na versão mais recente!", Color.LightGreen);
                bool reinstalarZero = await ConfirmarInternoAsync(
                    "Mods já atualizados",
                    $"Os mods do NoobSupremo{rotuloCanal} já estão atualizados!\n\nBaixado em: {logLocal.TextoDownload}\nEstado: {estado}\n\nDeseja baixar tudo do zero e RESETAR as configurações para o padrão?",
                    "Sim, resetar tudo", "Não");

                if (!reinstalarZero) return;
                await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: true);
                return;
            }

            await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: false);
        }

        private async Task ExecutarAtualizacaoInteligenteAsync(FonteModpack fonte, bool forcarReinstalacaoLimpa)
        {
            if (fonte != null && fonte.Sucesso) _fonteCanalAtivo = fonte;

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            if (!forcarReinstalacaoLimpa && !GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo))
            {
                string bkpCanal = GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, fonte.EhBeta);
                if (!string.IsNullOrEmpty(bkpCanal))
                {
                    Log("BACKUP", $"Restaurando backup local ({Path.GetFileName(bkpCanal)}) para atualizar só o que mudou...", Color.LightSkyBlue);
                    await Task.Run(() => GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, bkpCanal, msg => Log("INFO", msg, Color.Gold)));
                }
            }

            var git = fonte.Commit;
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            bool podeIncremental = !forcarReinstalacaoLimpa && (ativoNaRaiz || guardadoNaGaveta) && manifestoLocal.Count > 0;

            try
            {
                if (podeIncremental && !string.IsNullOrEmpty(logLocal.CommitSha) &&
                    !string.Equals(logLocal.CommitSha, git.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    var resumo = await GitHubService.ConsultarHistoricoCommitsAsync(logLocal.CommitSha, git.CommitSha, fonte.RepoGitHub);
                    if (resumo.Sucesso && resumo.TotalCommits > 0)
                    {
                        Log("INFO", $"Commits desde o último update ({resumo.TotalCommits}):", Color.Gold);
                        for (int i = 0; i < Math.Min(6, resumo.Mensagens.Count); i++)
                            Log("GIT", "  • " + resumo.Mensagens[i], Color.Silver);
                    }
                }

                if (podeIncremental && fonte.Sucesso && !fonte.ArvoreTruncada)
                    await AplicarAtualizacaoIncrementalAsync(fonte, manifestoLocal);
                else
                    await BaixarEInstalarZipCompletoAsync(fonte, forcarReinstalacaoLimpa);
            }
            catch (Exception ex)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("ERRO", "Falha durante a atualização: " + ex.Message, Color.Salmon);
            }
            finally
            {
                DefinirStatusOperacao(null, "Sincronizando perfil gráfico global...");
                await Task.Run(() => GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange)));
            }
        }

        private async Task AplicarAtualizacaoIncrementalAsync(FonteModpack fonte, Dictionary<string, string> manifestoLocal)
        {
            var git = fonte.Commit;
            var arquivosRemotos = fonte.Arquivos;

            if (!GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo) &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));
            }

            var paraBaixar = new List<string>();
            var paraRemover = new List<string>();
            int inalterados = 0;

            bool rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(_pastaJogo, out var regrasComum);
            string relNetRules = (AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.ArquivoNetRules).Replace('\\', '/');

            await Task.Run(() =>
            {
                foreach (var par in arquivosRemotos)
                {
                    string caminhoRel = par.Key;
                    string shaRemoto = par.Value;
                    string caminhoDisco = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, caminhoRel);

                    if (SyncConfigService.EhItemPastaConfig(caminhoRel))
                    {
                        bool temTrava = rulesValidas && (
                            ConfigLocksAdminService.ArquivoInteiroTravadoParaUsuario(caminhoRel, regrasComum) ||
                            ConfigLocksAdminService.ObterChavesTravadasDoArquivo(caminhoRel, regrasComum).Count > 0);

                        bool shaManBate = File.Exists(caminhoDisco) &&
                            manifestoLocal.TryGetValue(caminhoRel, out string shaLocal) &&
                            string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase);

                        if (shaManBate)
                        {
                            if (temTrava && !string.Equals(GameStorageService.CalcularGitBlobSha1(caminhoDisco), shaRemoto, StringComparison.OrdinalIgnoreCase))
                                paraBaixar.Add(caminhoRel);
                            else
                                inalterados++;
                        }
                        else
                        {
                            paraBaixar.Add(caminhoRel);
                        }
                    }
                    else
                    {
                        if (File.Exists(caminhoDisco) &&
                            string.Equals(GameStorageService.CalcularGitBlobSha1(caminhoDisco), shaRemoto, StringComparison.OrdinalIgnoreCase))
                            inalterados++;
                        else
                            paraBaixar.Add(caminhoRel);
                    }
                }

                foreach (var par in manifestoLocal)
                    if (!arquivosRemotos.ContainsKey(par.Key) &&
                        (fonte.ArquivosGrandes == null || !fonte.ArquivosGrandes.ContainsKey(par.Key)))
                        paraRemover.Add(par.Key);

                // Garante que net_rules.dat seja baixado e aplicado ANTES de qualquer .cfg
                paraBaixar.Sort((a, b) =>
                {
                    bool aRules = string.Equals(a.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase);
                    bool bRules = string.Equals(b.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase);
                    if (aRules != bRules) return aRules ? -1 : 1;
                    return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                });
            });

            Log("INFO", $"Diferenças: {paraBaixar.Count} baixar/atualizar, {paraRemover.Count} remover, {inalterados} inalterado(s).", Color.LightSkyBlue);

            var planoGrandes = await Task.Run(() => LargeFilesService.CalcularPlanoSync(_pastaJogo, fonte.ArquivosGrandes, modoAdmin: false));
            if (paraBaixar.Count == 0 && paraRemover.Count == 0 && planoGrandes.TotalMudancas == 0)
            {
                await Task.Run(() => FinalizarEstadoModpack(
                    fonte.EhBeta,
                    git,
                    arquivosRemotos,
                    arquivosRemotos,
                    reaplicarModoPublico: false,
                    aplicarLogs: true));
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Todos os arquivos já estão idênticos ao GitHub!", Color.LightGreen);
                RegistrarConclusao("ModPack Atualizado!", "Atualização inteligente concluída com sucesso!");
                return;
            }

            if (paraBaixar.Count > 0 && paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                long bytesAcum = 0;
                var swLote = Stopwatch.StartNew();
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    string tel = FormatarVelocidadeECronometro(bytesAcum / Math.Max(0.1, swLote.Elapsed.TotalSeconds), swLote);
                    DefinirStatusOperacao(null, $"Baixando {i + 1}/{paraBaixar.Count}: {Path.GetFileName(rel)} ({tel})");
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);
                    bytesAcum += bytes != null ? bytes.Length : 0;
                    await Task.Run(() =>
                    {
                        SyncConfigService.AplicarArquivoUsuarioComum(_pastaJogo, rel, bytes, regrasComum, rulesValidas);
                        if (string.Equals(rel.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase))
                            rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(_pastaJogo, out regrasComum);
                    });
                    DefinirProgresso((int)Math.Round(((i + 1) * 100.0) / paraBaixar.Count), ProgressBarStyle.Continuous);
                }
            }
            else if (paraBaixar.Count > AppConfig.LimiteArquivosDownloadIndividual)
            {
                string zipTemp = Path.Combine(Path.GetTempPath(), "repo_diff_" + Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    DefinirStatusOperacao(null, "Baixando pacote atualizado do GitHub...");
                    var swZip = Stopwatch.StartNew();
                    await GitHubService.ObterOuBaixarZipCommitComTelemetriaAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind, rec, tot, bps) =>
                    {
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous);
                        double recMb = rec / (1024.0 * 1024.0);
                        string tel = FormatarVelocidadeECronometro(bps, swZip);
                        DefinirStatusOperacao(null, tot > 0
                            ? $"Baixando pacote ({recMb:F1}/{tot / (1024.0 * 1024.0):F1} MB • {tel})"
                            : $"Baixando pacote ({recMb:F1} MB • {tel})");
                    });

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    DefinirStatusOperacao(null, "Extraindo arquivos atualizados...");
                    var conjunto = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);
                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            // Aplica net_rules.dat antes dos demais arquivos do ZIP
                            var entradas = archive.Entries
                                .Where(e => !string.IsNullOrEmpty(e.Name))
                                .Select(e => new { Entry = e, Rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(e.FullName) })
                                .Where(x => !string.IsNullOrEmpty(x.Rel) && conjunto.Contains(x.Rel))
                                .OrderByDescending(x => string.Equals(x.Rel.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase))
                                .ToList();

                            foreach (var item in entradas)
                            {
                                using (var ms = new MemoryStream())
                                using (var stream = item.Entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    SyncConfigService.AplicarArquivoUsuarioComum(_pastaJogo, item.Rel, ms.ToArray(), regrasComum, rulesValidas);
                                    if (string.Equals(item.Rel.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase))
                                        rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(_pastaJogo, out regrasComum);
                                }
                            }
                        }
                    });
                }
                finally { if (File.Exists(zipTemp)) { try { GameStorageService.ExcluirArquivoSeguro(zipTemp); } catch { } } }
            }

            await Task.Run(() =>
            {
                foreach (string relRem in paraRemover)
                    SyncConfigService.RemoverArquivoObsoleto(_pastaJogo, relRem, (tag, msg) => Log(tag, msg, Color.Silver));
                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config"));
            });

            await SincronizarArquivosGrandesAsync(fonte.ArquivosGrandes, modoAdmin: false);
            await Task.Run(() => FinalizarEstadoModpack(
                fonte.EhBeta,
                git,
                arquivosRemotos,
                arquivosRemotos,
                reaplicarModoPublico: false,
                aplicarLogs: true));
            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", "Atualização inteligente concluída com sucesso!", Color.LightGreen);
            RegistrarConclusao("ModPack Atualizado!", "Atualização inteligente concluída com sucesso!");
        }

        private async Task BaixarEInstalarZipCompletoAsync(FonteModpack fonte, bool forcarReinstalacaoLimpa)
        {
            var git = fonte.Commit;
            var arvoreRemota = fonte.Arquivos;
            string zipTemp = Path.Combine(Path.GetTempPath(), "repo_full_" + Guid.NewGuid().ToString("N") + ".zip");
            string pastaNsTemp = null;

            try
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                DefinirStatusOperacao(null, "Baixando pacote atualizado do GitHub...");
                Log("INFO", $"Obtendo pacote completo do GitHub ({fonte.RepoGitHub})...", Color.LightSkyBlue);
                var swFull = Stopwatch.StartNew();
                await GitHubService.ObterOuBaixarZipCommitComTelemetriaAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind, rec, tot, bps) =>
                {
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous);
                    double recMb = rec / (1024.0 * 1024.0);
                    string tel = FormatarVelocidadeECronometro(bps, swFull);
                    DefinirStatusOperacao(null, tot > 0
                        ? $"Baixando pacote completo ({recMb:F1}/{tot / (1024.0 * 1024.0):F1} MB • {tel})"
                        : $"Baixando pacote completo ({recMb:F1} MB • {tel})");
                });

                DefinirProgresso(0, ProgressBarStyle.Marquee);
                DefinirStatusOperacao(null, "Extraindo arquivos do modpack...");
                await Task.Run(() =>
                {
                    GameStorageService.ValidarZipDoModpack(zipTemp);

                    string pastaNsAtual = SyncConfigService.CaminhoPastaNoobSupremo(_pastaJogo);
                    if (Directory.Exists(pastaNsAtual))
                    {
                        pastaNsTemp = Path.Combine(Path.GetTempPath(), "repo_ns_" + Guid.NewGuid().ToString("N"));
                        GameStorageService.CopiarDiretorioRecursivo(pastaNsAtual, pastaNsTemp);
                    }

                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                    EstadoLocal estadoAnterior = EstadoLocalService.Ler(_pastaJogo);
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);

                    GameStorageService.ExtrairZipDoGitHub(zipTemp, _pastaJogo);

                    if (!string.IsNullOrEmpty(pastaNsTemp) && Directory.Exists(pastaNsTemp))
                    {
                        string nsDest = SyncConfigService.CaminhoPastaNoobSupremo(_pastaJogo);
                        Directory.CreateDirectory(nsDest);

                        foreach (string arq in Directory.GetFiles(pastaNsTemp, "*.*", SearchOption.AllDirectories))
                        {
                            string relDentroNs = GameStorageService.ObterCaminhoRelativo(pastaNsTemp, arq);
                            string relRepo = (AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + relDentroNs).Replace('\\', '/');

                            // Não restaura arquivos internos de controle (já serão recriados pelo update)
                            string nomeArq = Path.GetFileName(relDentroNs);
                            if (relDentroNs.IndexOf(Path.DirectorySeparatorChar) < 0 &&
                                (nomeArq.Equals(AppConfig.ArquivoManifesto, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoSyncAssinado, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoLog, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoEstado, StringComparison.OrdinalIgnoreCase)))
                                continue;

                            string dest = Path.Combine(nsDest, relDentroNs);

                            // Se é arquivo gerenciado do Git (ex.: pack_manifest.json, LogsConfig.txt, NoobPerformeConfig.txt) e veio no ZIP novo, fica com o do ZIP
                            if (PackManifestService.EhArquivoGerenciadoNoobSupremo(relRepo) && File.Exists(dest))
                                continue;

                            GameStorageService.CopiarArquivoSeguro(arq, dest);
                        }
                    }

                    if (!forcarReinstalacaoLimpa && estadoAnterior.TemChaveLogsCompletos)
                    {
                        EstadoLocalService.Atualizar(_pastaJogo, e =>
                        {
                            e.LogsCompletos = estadoAnterior.LogsCompletos;
                            e.TemChaveLogsCompletos = true;
                        });
                    }
                });

                await SincronizarArquivosGrandesAsync(fonte.ArquivosGrandes, modoAdmin: false);
                await Task.Run(() => FinalizarEstadoModpack(
                    fonte.EhBeta,
                    git,
                    arvoreRemota,
                    arvoreRemota,
                    reaplicarModoPublico: false,
                    aplicarLogs: true));
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Modpack instalado e HABILITADO com sucesso!", Color.LightGreen);
                RegistrarConclusao("ModPack Instalado!", "Pacote instalado e habilitado com sucesso. Você já pode abrir o R.E.P.O.");
            }
            finally
            {
                if (File.Exists(zipTemp)) { try { File.Delete(zipTemp); } catch { } }
                if (!string.IsNullOrEmpty(pastaNsTemp) && Directory.Exists(pastaNsTemp))
                {
                    try { GameStorageService.ExcluirDiretorioSeguro(pastaNsTemp); } catch { }
                }
            }
        }

        private async Task DesabilitarApenasNoobInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;

            if (ModoAdmin)
            {
                await DesabilitarModsPrivadosAdminInternoAsync(owner);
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
                if (temBackupPessoal && (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) || GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    await Task.Run(() =>
                    {
                        if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo))
                            GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                        GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                        GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    });
                    Log("OK", "Mods pessoais restaurados!", Color.LightGreen);
                    RegistrarConclusao("ModPack Desabilitado!", "Mods do NoobSupremo desabilitados e seus mods pessoais foram restaurados.");
                }
                else if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || (GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    RegistrarConclusao("Estado atual já é esse", "Os mods do NoobSupremo já estão desabilitados!", sucesso: true);
                }
                else if (temGavetaOff)
                {
                    List<string> mantidos = await Task.Run(() => GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo));
                    Log("OK", "BepInEx ativado em modo limpo (" + string.Join(", ", mantidos) + ").", Color.LightGreen);
                    RegistrarConclusao("ModPack Desabilitado!", "Mods do NoobSupremo desabilitados. Base limpa do BepInEx ativa.");
                }
                else
                {
                    RegistrarConclusao("Nenhum mod instalado", "Nenhum mod está instalado neste PC no momento.", sucesso: false);
                }
                return;
            }

            bool restaurouPessoais = false;
            List<string> pluginsBase = new List<string>();
            await Task.Run(() =>
            {
                if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);
                if (GameStorageService.PastaTemModsPessoaisReais(pastaBackup))
                {
                    GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                    GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    restaurouPessoais = true;
                }
                else pluginsBase = GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo);
            });

            Log("OK", restaurouPessoais
                ? "Mods do NoobSupremo DESABILITADOS! Seus mods pessoais foram restaurados."
                : "Mods do NoobSupremo DESABILITADOS! Base limpa BepInEx ativa (" + string.Join(", ", pluginsBase) + ").", Color.LightGreen);
            RegistrarConclusao("ModPack Desabilitado!", restaurouPessoais ? "Mods do NoobSupremo desabilitados e seus mods pessoais foram restaurados." : "Mods do NoobSupremo desabilitados. Base limpa do BepInEx ativa.");
        }

        private async Task DesabilitarModsPrivadosAdminInternoAsync(IWin32Window owner)
        {
            Log("ADM", "--- ATIVAR MODO PÚBLICO (VIA Publico.txt -> " + AppConfig.PastaModsPrivados + ") ---", Color.Gold);

            string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
            bool temNaRaiz = GameStorageService.RaizTemMarcadorNosso(_pastaJogo) ||
                             (Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) &&
                              !GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) &&
                              !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo));
            bool temNaGaveta = GameStorageService.GavetaTemNossoModpack(gavetaOff);

            if (!temNaRaiz && !temNaGaveta)
            {
                RegistrarConclusao("Nenhum mod instalado", "Nenhum mod está instalado neste PC no momento.\n\nUse 'Baixar / Atualizar' primeiro.", sucesso: false);
                return;
            }

            if (!temNaRaiz && temNaGaveta)
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold)));
            List<string> entradasConfirmadas = await Task.Run(() => SyncConfigService.LerEntradasListaPublico(_pastaJogo));

            if (entradasConfirmadas.Count == 0)
            {
                Log("AVISO", "Publico.txt está vazio. Nenhum mod está confirmado para o Modo Público.", Color.Gold);
                bool abrirPub = await ConfirmarInternoAsync(
                    "Lista Publico.txt vazia",
                    "O arquivo Publico.txt está vazio.\n\nTudo que não estiver listado nele será movido para '" + AppConfig.PastaModsPrivados + "'.\n\nDeseja abrir o Publico.txt agora?",
                    "Abrir Publico.txt", "Cancelar");
                if (abrirPub)
                {
                    _ocupado = false;
                    AbrirEditarListaPublico(owner);
                }
                return;
            }

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Cyan)));

            if (res.ArquivosMovidos == 0 && res.ArquivosReativados == 0)
            {
                Log("INFO", "Modo Público já está ativo.", Color.Silver);
                RegistrarConclusao("Estado atual já é esse",
                    $"O Modo Público já está ativo!\n\nApenas os {res.ArquivosMantidos} arquivo(s) confirmado(s) em Publico.txt estão em BepInEx\\plugins.",
                    sucesso: true);
                return;
            }

            Log("OK", $"Modo Público ATIVADO! {res.ArquivosMovidos} arquivo(s) movido(s) para {AppConfig.PastaModsPrivados}, {res.ArquivosMantidos} mantido(s) em plugins ({res.ArquivosReativados} reativado(s)).", Color.LightGreen);
            RegistrarConclusao("Modo Público Ativado!", $"{res.ArquivosMovidos} arquivo(s) movido(s) para {AppConfig.PastaModsPrivados}. Apenas os itens de Publico.txt estão ativos.");
        }

        private async Task DesabilitarTodosInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;
            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            Log("AÇÃO", "--- DESABILITAR TODOS OS MODS (JOGO ORIGINAL) ---", Color.Cyan);
            if (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo))
            {
                RegistrarConclusao("Estado atual já é esse", "Todos os mods já estão desabilitados!\n\nO R.E.P.O. já está 100% original (vanilla).", sucesso: true);
                return;
            }

            bool eraNosso = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            bool eraBaseVazia = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);

            await Task.Run(() =>
            {
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                if (eraNosso || (ModoAdmin && !eraBaseVazia && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    if (ModoAdmin) SyncConfigService.RestaurarModsPrivadosAdmin(_pastaJogo, null);
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                    GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);
                }
                else if (eraBaseVazia)
                {
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
                    string marcadorBase = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
                    if (File.Exists(marcadorBase)) GameStorageService.ExcluirArquivoSeguro(marcadorBase);
                    string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
                    if (Directory.Exists(pastaBackup)) GameStorageService.ExcluirDiretorioSeguro(pastaBackup);
                    GameStorageService.MoverItensDeMod(_pastaJogo, pastaBackup);
                }
            });

            Log("OK", "TODOS os mods foram removidos da raiz! Jogo 100% original (vanilla).", Color.LightGreen);
            RegistrarConclusao("Jogo Original (Vanilla)!", "Todos os mods foram removidos da raiz. O R.E.P.O. está 100% original.");
        }

        private async Task AplicarModoGraficoInternoAsync(IWin32Window owner, ModoGrafico alvo)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;
            if (!GraficoService.PastaPluginsExiste(_pastaJogo))
            {
                RegistrarConclusao("ModPack inativo",
                    "O ModPack ainda não está ativo.\n\nVá em 'Início' e clique em 'Habilitar ModPack' primeiro para liberar os perfis gráficos.",
                    sucesso: false);
                return;
            }
            ModoGrafico atual = GraficoService.ObterModo(_pastaJogo);
            if (atual == alvo)
            {
                bool discoConfere = await Task.Run(() => GraficoService.PastaAtivaConfereComModo(_pastaJogo, alvo));
                if (discoConfere)
                {
                    GraficoService.SalvarPreferenciaGlobal(alvo);
                    if (PackManifestService.PerfilUsaPresetPerforme(_pastaJogo, alvo, out _))
                    {
                        var perfRes = await Task.Run(() => LogConfigManager.ApplyPerformancePreset(_pastaJogo, alvo));
                        if (perfRes.KeysUpdated > 0 || perfRes.FilesCreated > 0)
                        {
                            Log("GRÁFICO", perfRes.Summary, Color.LightGreen);
                            RegistrarConclusao("Perfil Revalidado!",
                                $"O perfil {GraficoService.RotuloModo(alvo)} já estava ativo e suas configurações do NoobPerforme foram atualizadas.\n\n{perfRes.Summary}",
                                sucesso: true);
                            return;
                        }
                    }

                    Log("GRÁFICO", "O modo " + GraficoService.RotuloModo(alvo) + " já está ativo.", Color.Silver);
                    RegistrarConclusao("Já está ativo",
                        $"O perfil gráfico {GraficoService.RotuloModo(alvo)} já está ativo no seu jogo.",
                        sucesso: true);
                    return;
                }

                Log("GRÁFICO", $"Perfil {GraficoService.RotuloModo(alvo)} estava incompleto no disco — reaplicando arquivos...", Color.Orange);
            }

            Log("GRÁFICO", "--- MODO GRÁFICO: " + GraficoService.RotuloModo(atual) + " -> " + GraficoService.RotuloModo(alvo) + " ---", Color.Orange);
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            ResultadoGrafico resultado = await Task.Run(() => GraficoService.Aplicar(_pastaJogo, alvo, msg => Log("GRÁFICO", msg, Color.Silver)));
            DefinirProgresso(resultado.Sucesso ? 100 : 0, ProgressBarStyle.Continuous);

            if (resultado.Sucesso)
            {
                Log("OK", "Modo gráfico agora: " + GraficoService.RotuloModo(resultado.ModoFinal) + ".", Color.LightGreen);
                RegistrarConclusao("Perfil Gráfico Aplicado!", "Modo gráfico alterado para: " + GraficoService.RotuloModo(resultado.ModoFinal) + ".");
            }
            else
            {
                Log("ERRO", "Falha ao aplicar modo gráfico: " + resultado.Erro, Color.Salmon);
                RegistrarConclusao("Não foi possível trocar o gráfico", resultado.Erro, sucesso: false);
            }
        }

        private async Task CarimbarNetSyncInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: false)) return;

            bool ehBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            string rotulo = ehBeta ? "BETA" : "ESTÁVEL";
            Log("ADM", $"--- CARIMBAR net_sync.dat ({rotulo}) ---", Color.Gold);
            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Gold)));

            var fonte = await ObterFonteModpackAsync(ehBeta);
            if (!fonte.Sucesso || fonte.Arquivos == null || fonte.Arquivos.Count == 0)
            {
                Log("ERRO", "Falha ao obter árvore: " + fonte.Erro, Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonte;
            if (BloquearSeInstaladorDesatualizado()) return;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, fonte.Arquivos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, fonte.Commit);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, fonte.Commit.CommitSha,
                    fonte.Commit.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), fonte.Arquivos);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("OK", $"net_sync.dat carimbado ({rotulo}) | Hash={resumo.PackHash} | DLLs={resumo.QuantidadeDlls}.", Color.LightGreen);
                RegistrarConclusao("net_sync.dat Carimbado!", $"Assinatura atualizada ({rotulo}) | Hash: {resumo.PackHash}");
            }
            else
                Log("ERRO", "Não foi possível gerar o net_sync.dat.", Color.Salmon);
        }

        private async Task<bool> TentarAutoCarimbarAdminAsync(bool consultarOrigemAntes = false)
        {
            if (!ModoAdmin || string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
                return false;

            bool ehBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);
            if (consultarOrigemAntes || _fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.EhBeta != ehBeta)
            {
                var fonteNova = await ObterFonteModpackAsync(ehBeta, silencioso: true);
                if (fonteNova.Sucesso) _fonteCanalAtivo = fonteNova;
            }

            if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                return false;

            var git = _fonteCanalAtivo.Commit;
            var arquivos = _fonteCanalAtivo.Arquivos;

            if (SyncConfigService.NetSyncJaEstaNoCommit(_pastaJogo, git.CommitSha) &&
                SyncConfigService.ModpackEstaEmDiaComArvore(SyncConfigService.LerManifestoLocal(_pastaJogo), arquivos))
                return false;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                if (!SyncConfigService.ArquivosOficiaisBatemComDiscoAdmin(_pastaJogo, arquivos)) return;
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivos);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("ADM", $"net_sync.dat atualizado automaticamente ({git.CommitCurto} | Hash={resumo.PackHash}).", Color.LightGreen);
                return true;
            }
            return false;
        }

#if !STORE_BUILD
        private async Task AuditarPackAdminInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: false)) return;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao("Fiscal de Integridade", "Auditando BepInEx, gráficos, configs, perfis e listas ADM...");
            Log("AUDITORIA", "Iniciando auditoria de integridade em: " + _pastaJogo, Color.Gold);

            RelatorioAuditoriaPack relatorio = await Task.Run(() =>
                PackIntegrityAuditor.AuditarPasta(_pastaJogo, incluirListasAdmin: true));

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log(relatorio.TotalErros > 0 ? "ERRO" : (relatorio.TotalAvisos > 0 ? "AVISO" : "OK"),
                $"Auditoria concluída: {relatorio.TotalErros} erro(s), {relatorio.TotalAvisos} aviso(s), {relatorio.Itens.Count} item(ns).",
                relatorio.TotalErros > 0 ? Color.Salmon : (relatorio.TotalAvisos > 0 ? Color.Gold : Color.LightGreen));

            using (var dlg = new FormAuditoriaPack(relatorio, modoPreFlight: false))
                dlg.ShowDialog(owner);
        }
#endif

#if !STORE_BUILD
        private async Task PromoverBetaInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            Log("ADM", "--- PROMOVER BETA (GITHUB) -> REPO ESTÁVEL LOCAL (GIT) ---", Color.Gold);

            string pastaRepoEstavel = RepoPromotionService.ObterPastaRepoEstavelSalvaOuPadrao();
            string erroValidacao, remoteUrl;

            while (!RepoPromotionService.ValidarPastaRepoEstavel(pastaRepoEstavel, out erroValidacao, out remoteUrl))
            {
                Log("AVISO", erroValidacao, Color.Gold);
                bool escolherManual = await ConfirmarInternoAsync(
                    "Repositório Estável não localizado",
                    erroValidacao + "\n\nDeseja selecionar manualmente a pasta do repositório Estável?",
                    "Selecionar pasta", "Cancelar", alerta: true);
                if (!escolherManual)
                    return;

                string escolhida = SelecionarPastaRepoEstavelLocal(owner, pastaRepoEstavel);
                if (string.IsNullOrEmpty(escolhida)) return;
                pastaRepoEstavel = escolhida;
            }

            RepoPromotionService.SalvarPastaRepoEstavel(pastaRepoEstavel);
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            var pullRes = await Task.Run(() => RepoPromotionService.TentarPullSeLimpo(pastaRepoEstavel, (t, m) => Log(t, m, Color.LightSkyBlue)));
            if (!pullRes.Sucesso)
            {
                string det = string.IsNullOrWhiteSpace(pullRes.StdErr) ? pullRes.StdOut : pullRes.StdErr;
                Log("ERRO", "Falha no git pull: " + det.Trim(), Color.Salmon);
                RegistrarConclusao("Erro Git", "Erro no git pull:\n\n" + det.Trim(), sucesso: false);
                return;
            }

            var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
            if (!commitBeta.Sucesso)
            {
                Log("ERRO", "Falha ao consultar último commit do Beta no GitHub: " + commitBeta.Erro, Color.Salmon);
                return;
            }

            var arquivosBetaCompletos = await GitHubService.ConsultarArvoreCompletaRepoAsync(
                commitBeta.CommitSha,
                AppConfig.GitHubRepoBeta,
                aoAvisoFallback: msg => Log("AVISO", msg, Color.Gold),
                aoProgressoZip: (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

            if (arquivosBetaCompletos == null || arquivosBetaCompletos.Count == 0)
            {
                Log("ERRO", "Não foi possível ler a árvore completa do repositório Beta no GitHub.", Color.Salmon);
                return;
            }

            PlanoPromocaoBeta plano = await Task.Run(() =>
                RepoPromotionService.CalcularPlanoPromocao(pastaRepoEstavel, commitBeta, arquivosBetaCompletos));

            string statusGitAtual = await Task.Run(() => RepoPromotionService.ObterStatusCurtoGit(pastaRepoEstavel));
            if (plano.TotalMudancas == 0 && string.IsNullOrWhiteSpace(statusGitAtual))
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "O repositório Estável local já está 100% igual ao Beta online!", Color.LightGreen);
                RegistrarConclusao("Já sincronizado", "O repositório Estável já está 100% idêntico ao Beta online!", sucesso: true);
                return;
            }

            string tituloSugerido = RepoPromotionService.GerarMensagemCommitSugerida(plano, out string corpoDetalhado);
            if (!MostrarDialogoConfirmacaoPromocao(owner, plano, tituloSugerido, out string tituloFinal, out bool fazerGitPush, out bool alterarPasta))
            {
                if (alterarPasta)
                {
                    string novaPasta = SelecionarPastaRepoEstavelLocal(owner, pastaRepoEstavel);
                    if (!string.IsNullOrEmpty(novaPasta)) RepoPromotionService.SalvarPastaRepoEstavel(novaPasta);
                }
                return;
            }

            if (plano.TotalMudancas > 0)
            {
                await RepoPromotionService.AplicarPlanoNoDiscoAsync(plano,
                    (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                    (t, m) => Log(t, m, t == "DEL" ? Color.Silver : Color.LightSkyBlue));
            }

            // Fiscal Automático (pré-push) no repositório Estável
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao("Fiscal Pré-Push", "Auditando integridade do repositório Estável antes do Git Push...");
            RelatorioAuditoriaPack aud = await Task.Run(() =>
                PackIntegrityAuditor.AuditarPasta(pastaRepoEstavel, incluirListasAdmin: false));

            if (aud.TotalErros > 0 || aud.TotalAvisos > 0)
            {
                Log(aud.TotalErros > 0 ? "ERRO" : "AVISO",
                    $"Fiscal Pré-Push detectou {aud.TotalErros} erro(s) e {aud.TotalAvisos} aviso(s) no repositório Estável.",
                    aud.TotalErros > 0 ? Color.Salmon : Color.Gold);

                using (var dlgAud = new FormAuditoriaPack(aud, modoPreFlight: true))
                {
                    if (dlgAud.ShowDialog(owner) != DialogResult.OK)
                    {
                        Log("AVISO", "Git Commit & Push abortado pelo Fiscal Pré-Push.", Color.Gold);
                        bool reverter = await ConfirmarInternoAsync(
                            "Reverter alterações no Estável?",
                            "O push foi cancelado pelo Fiscal Pré-Push.\n\nDeseja reverter/limpar as alterações locais em repo_mods_git para não deixar sujeira pendente?",
                            "Sim, limpar repo_mods_git", "Manter para corrigir", alerta: true);
                        if (reverter)
                        {
                            var revRes = await Task.Run(() => RepoPromotionService.ReverterAlteracoesLocais(pastaRepoEstavel));
                            Log(revRes.Sucesso ? "GIT" : "ERRO",
                                revRes.Sucesso ? "Alterações locais revertidas em repo_mods_git." : ("Falha ao reverter: " + revRes.StdErr),
                                revRes.Sucesso ? Color.LightSkyBlue : Color.Salmon);
                        }
                        return;
                    }
                }
            }
            else
            {
                Log("OK", "Fiscal Pré-Push aprovado (0 erros, 0 avisos).", Color.LightGreen);
            }

            if (fazerGitPush)
            {
                DefinirProgresso(0, ProgressBarStyle.Marquee);
                string msgTitulo = string.IsNullOrWhiteSpace(tituloFinal) ? tituloSugerido : tituloFinal.Trim();
                var resGit = await Task.Run(() => RepoPromotionService.ExecutarCommitEPush(pastaRepoEstavel, plano, msgTitulo, corpoDetalhado, (t, m) => Log(t, m, Color.Cyan)));
                if (!resGit.Sucesso)
                {
                    string err = string.IsNullOrWhiteSpace(resGit.StdErr) ? resGit.StdOut : resGit.StdErr;
                    Log("ERRO", "Erro no Git: " + err.Trim(), Color.Salmon);
                    RegistrarConclusao("Erro Git", "Erro no Git:\n\n" + err.Trim(), sucesso: false);
                    return;
                }
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Promoção Beta -> Estável enviada ao GitHub com sucesso!", Color.LightGreen);
                await SincronizarEstadoRemotoAsync(silencioso: true);
                RegistrarConclusao("Promoção Concluída!", fazerGitPush ? "Beta promovido para o Estável e enviado ao GitHub!" : "Diff aplicado localmente no repositório Estável.");
            }
            else
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Diff aplicado localmente em '" + pastaRepoEstavel + "' (sem commit/push).", Color.LightGreen);
                RegistrarConclusao("Promoção Concluída!", fazerGitPush ? "Beta promovido para o Estável e enviado ao GitHub!" : "Diff aplicado localmente no repositório Estável.");
            }
        }
#endif

        // ============================================================
        // SNAPSHOT UNIFICADO PARA TODAS AS INTERFACES
        // ============================================================
        public EstadoSnapshot ObterSnapshot()
        {
            bool pastaOk = !string.IsNullOrEmpty(_pastaJogo);
            var cache = _cacheDisco;
            bool pluginsOk = pastaOk && (cache.Valido ? cache.PluginsOk : GraficoService.PastaPluginsExiste(_pastaJogo));
            bool canalBeta = pastaOk && GameStorageService.CanalAtualEhBeta(_pastaJogo);
            bool ativoNosso = pastaOk && GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool baseVazia = pastaOk && GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);
            bool guardadoNosso = pastaOk && GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool temBackupEstavel = pastaOk && GameStorageService.TemBackupEstavel(_pastaJogo);
            bool temBackupBeta = pastaOk && GameStorageService.TemBackupBeta(_pastaJogo);
            bool temBackupAmigo = pastaOk && GameStorageService.PastaTemModsPessoaisReais(Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo));
            bool raizTemAmigo = pastaOk && !GameStorageService.RaizTemMarcadorNosso(_pastaJogo) && !baseVazia &&
                                !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo) && GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo);

            var statusSv = (pastaOk && ModoAdmin)
                ? (cache.Valido ? cache.StatusSv : new StatusServidorAdmin())
                : new StatusServidorAdmin();
            EstadoLocal estadoTxt = pastaOk ? EstadoLocalService.Ler(_pastaJogo) : new EstadoLocal();
            ModoJogo modoJogo = ObterModoJogoAtual();
            ModoGrafico modoGrafico = !pluginsOk
                ? ModoGrafico.Original
                : (EstaOcupado || !cache.Valido ? estadoTxt.ObterModoGraficoEnum() : cache.ModoGrafico);
            bool dispBatata = pluginsOk && !EstaOcupado && cache.Valido && cache.DispBatata;
            bool dispDesempenho = pluginsOk && !EstaOcupado && cache.Valido && cache.DispDesempenho;
            bool dispQualidade = pluginsOk && !EstaOcupado && cache.Valido && cache.DispQualidade;

            bool instaladorLiberado = !_instaladorDesatualizado || (ModoAdmin && _ignorarUpdateLauncher);
            bool liberarModBotoes = !_ocupado && instaladorLiberado;
            bool jogoTravando = _jogoAberto || JogoEstaAbrindo();
            bool mostrarAvisoMods = ModsEstaoDesatualizados() && !(ModoAdmin && _ignorarUpdateMods);

            var s = new EstadoSnapshot
            {
                VersaoApp = AppConfig.VersaoApp,
                AcessoAtual = _acessoAtual,
                ModoAdmin = ModoAdmin,
                ModoBetaOuAdmin = ModoBetaOuAdmin,
                Ocupado = _ocupado,
                JogoAberto = _jogoAberto,
                JogoAbrindo = JogoEstaAbrindo(),
                InstaladorDesatualizado = _instaladorDesatualizado,
                IgnorarUpdateLauncher = _ignorarUpdateLauncher,
                IgnorarUpdateMods = _ignorarUpdateMods,
                PastaJogo = _pastaJogo,
                TextoCaminhoJogo = !pastaOk ? "Pasta do R.E.P.O. não selecionada." : "Pasta: " + _pastaJogo,
                PastaOk = pastaOk,
                PluginsOk = pluginsOk,
                CanalBeta = canalBeta,
                EstavelBaixado = pastaOk && GameStorageService.CanalEstaBaixado(_pastaJogo, false, ModoAdmin),
                BetaBaixado = pastaOk && GameStorageService.CanalEstaBaixado(_pastaJogo, true, ModoAdmin),
                MostrarAvisoMods = mostrarAvisoMods,
                TextoAvisoMods = canalBeta
                    ? (ModoBetaOuAdmin ? "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\"." : "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para voltar ao Estável.")
                    : "MODS DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar.",
                ModoGraficoAtual = modoGrafico,
                DispBatata = dispBatata,
                DispDesempenho = dispDesempenho,
                DispQualidade = dispQualidade,
                ModoJogoAtual = modoJogo,
                QtdArquivosPrivadosOcultos = statusSv.QuantidadeArquivosOcultos,
                LiberarModBotoes = liberarModBotoes,
                PodeAbrirJogo = liberarModBotoes && !_jogoAberto && !JogoEstaAbrindo(),
                PodeFecharJogo = liberarModBotoes && _jogoAberto,
                PodeTrocarGrafico = liberarModBotoes && !jogoTravando && pluginsOk,
                PodeTrocarModoJogo = liberarModBotoes && !jogoTravando && pastaOk,
                ProgressoValor = _progressoValor,
                ProgressoEstilo = _progressoEstilo,
                ModoPublicoAtivo = ModoAdmin && statusSv.EhPublico,
                EnviandoLog = _enviandoLog,
                StatusEnvioLog = _statusEnvioLog,
                EstadoModpackAtivo = estadoTxt.ModpackAtivo,
                EstadoBaseVazia = estadoTxt.BaseVazia,
                EstadoInstalacao = estadoTxt.EstadoInstalacao,
                EstadoLogsCompletos = estadoTxt.LogsCompletos,
                BloquearInterface = EstaOcupado || _aguardandoConfirmacao,
                AguardandoConfirmacao = _aguardandoConfirmacao,
                ConclusaoSucesso = _conclusaoSucesso,
                ConclusaoTitulo = _conclusaoTitulo,
                ConclusaoResumo = _conclusaoResumo,
                TituloOperacao = _tituloOperacao,
                DetalheOperacao = _detalheOperacao,
                ModoGraficoGlobal = GraficoService.ObterPreferenciaGlobal(_pastaJogo),
                TextoBtnAcesso = _acessoAtual == TipoAcesso.Admin ? "Sair ADM" : (_acessoAtual == TipoAcesso.Beta ? "Sair Beta" : "ADM / Beta"),
                TextoBtnInstalador = _instaladorDesatualizado ? "Atualizar Instalador (Nova versão!)" : "Atualizar Instalador",
                TextoBtnHabilitar = ModoAdmin
                    ? (statusSv.EhPublico
                        ? "Voltar p/ Modo Privado (ADM)\nRestaura _Mods_Privados e atualiza"
                        : "Habilitar ModPack (ADM)\nTodos os mods ativos + atualiza")
                    : "Habilitar ModPack\nAtiva e atualiza os mods",
                TextoBtnDesabilitarNoob = ModoAdmin
                    ? (statusSv.EhPublico
                        ? $"Modo Público ATIVO ({statusSv.QuantidadeArquivosOcultos} ocultos)\nClique p/ re-sincronizar Publico.txt"
                        : "Ativar Modo Público\nMove privados p/ _Mods_Privados")
                    : "Desabilitar só ModPack\nMantém seus mods pessoais",
                TextoBtnAbrirJogo = _jogoAberto ? "R.E.P.O. já está aberto" : (JogoEstaAbrindo() ? "Abrindo R.E.P.O...." : "Abrir R.E.P.O. pela Steam"),
                TextoBtnFecharJogo = _jogoAberto ? "Fechar R.E.P.O. (Aberto)" : "Fechar R.E.P.O."
            };

            if (ModoAdmin)
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar [BETA - ADM]\nPreserva configs e extras" : "Baixar / Atualizar (ADM)\nPreserva configs e extras";
            else if (ModoBetaOuAdmin)
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar [BETA]\nVerifica mudanças no Beta" : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
            else
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar (Estável)\nVolta p/ Estável e atualiza" : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";

            // Status Principal
            if (!pastaOk)
            {
                s.TextoStatusMod = "Estado Atual: Pasta do jogo não selecionada";
                s.CorStatusMod = Color.DarkRed;
                s.TextoStatusVersao = "Modpack: Aguardando pasta do jogo";
                s.CorStatusVersao = Color.Gray;
                s.TextoStatusBackup = "Mods Pessoais: -";
                s.TextoStatusServidor = "Modo ADM: -";
                s.CorStatusServidor = Color.Gray;
            }
            else
            {
                if (ativoNosso)
                {
                    string sufixoPub = (ModoAdmin && statusSv.EhPublico) ? " [PÚBLICO]" : "";
                    if (canalBeta) { s.TextoStatusMod = $"Estado Atual: ModPack HABILITADO [BETA]{sufixoPub}"; s.CorStatusMod = Color.FromArgb(106, 54, 176); }
                    else if (ModoAdmin && statusSv.EhPublico) { s.TextoStatusMod = "Estado Atual: ModPack HABILITADO [MODO PÚBLICO]"; s.CorStatusMod = Color.FromArgb(20, 125, 118); }
                    else { s.TextoStatusMod = "Estado Atual: Mods do NoobSupremo HABILITADOS"; s.CorStatusMod = Color.FromArgb(24, 128, 66); }
                }
                else if (baseVazia) { s.TextoStatusMod = "Estado Atual: BepInEx ativo SEM mods (só menu)"; s.CorStatusMod = Color.FromArgb(196, 110, 15); }
                else if (raizTemAmigo) { s.TextoStatusMod = "Estado Atual: Apenas Mods Pessoais ATIVOS"; s.CorStatusMod = Color.FromArgb(37, 110, 196); }
                else { s.TextoStatusMod = canalBeta ? "Estado Atual: TODOS OS MODS DESABILITADOS [Beta guardado]" : "Estado Atual: TODOS OS MODS DESABILITADOS (Jogo Original)"; s.CorStatusMod = Color.FromArgb(176, 56, 48); }

                var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
                var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
                string nomePack = canalBeta ? "Modpack BETA" : "Modpack NoobSupremo";
                bool emDia = (ativoNosso || guardadoNosso) && _fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.Arquivos != null &&
                             (_divergenciasDiscoAtuais >= 0 ? _divergenciasDiscoAtuais == 0 : SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _fonteCanalAtivo.Arquivos));

                if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                {
                    s.TextoStatusVersao = string.IsNullOrEmpty(logLocal.TextoDownload) ? nomePack + ": Sem conexão com GitHub" : "Último download: " + logLocal.TextoDownload + " (offline)";
                    s.CorStatusVersao = Color.FromArgb(110, 110, 110);
                }
                else if (emDia)
                {
                    s.TextoStatusVersao = nomePack + ": EM DIA" + (string.IsNullOrEmpty(logLocal.TextoDownload) ? "" : " (" + logLocal.TextoDownload + ")");
                    s.CorStatusVersao = canalBeta ? Color.FromArgb(106, 54, 176) : Color.FromArgb(24, 128, 66);
                }
                else
                {
                    int mudancas = _divergenciasDiscoAtuais > 0 ? _divergenciasDiscoAtuais : SyncConfigService.ContarTotalMudancas(manifestoLocal, _fonteCanalAtivo.Arquivos);
                    s.TextoStatusVersao = (ativoNosso || guardadoNosso) ? $"{nomePack}: ATUALIZAÇÃO DISPONÍVEL ({mudancas} arquivo(s))" : $"{nomePack}: PRONTO PARA BAIXAR";
                    s.CorStatusVersao = Color.FromArgb(196, 80, 20);
                }

                if (canalBeta && temBackupEstavel)
                    s.TextoStatusBackup = ModoBetaOuAdmin ? "Backup Estável: Salvo (escolha 'ESTÁVEL' em Modo de Jogo)" : "Backup Estável: Salvo (clique em 'Baixar / Atualizar')";
                else if (temBackupAmigo) s.TextoStatusBackup = "Mods Pessoais: Guardados no backup";
                else if (raizTemAmigo) s.TextoStatusBackup = "Mods Pessoais: Ativos no jogo agora";
                else s.TextoStatusBackup = "Mods Pessoais: Nenhum detectado";

                if (statusSv.EhPublico)
                {
                    s.TextoStatusServidor = $"Modo ADM: PÚBLICO ({statusSv.QuantidadeArquivosOcultos} arquivo(s) em {AppConfig.PastaModsPrivados})";
                    s.CorStatusServidor = Color.FromArgb(20, 125, 118);
                }
                else
                {
                    s.TextoStatusServidor = "Modo ADM: COMPLETO (todos os mods ativos, inclusive privados)";
                    s.CorStatusServidor = Color.FromArgb(42, 102, 178);
                }
            }

            // Textos Gráfico
            s.TextoGraficoAtual = !pastaOk ? "GRÁFICO: SEM PASTA" : (!pluginsOk ? "GRÁFICO: ORIGINAL (sem mods)" : "MODO ATUAL: " + GraficoService.RotuloModo(modoGrafico));
            if (!pastaOk) s.TextoGraficoDica = "Selecione a pasta do jogo para escolher o modo gráfico.";
            else if (!pluginsOk) s.TextoGraficoDica = "Habilite o ModPack primeiro para liberar o modo gráfico.";
            else if (jogoTravando) s.TextoGraficoDica = "Feche o R.E.P.O. para trocar o modo gráfico.";
            else if (modoGrafico == ModoGrafico.Misto) s.TextoGraficoDica = "ATENÇÃO: Mais de um perfil gráfico ativo ao mesmo tempo. Clique em um modo para corrigir.";
            else if (!dispBatata && !dispDesempenho && !dispQualidade) s.TextoGraficoDica = "Pastas de gráfico não encontradas. Clique em 'Baixar / Atualizar'.";
            else if (modoGrafico == ModoGrafico.Batata)
                s.TextoGraficoDica = "Global: BATATA (Desempenho + Batata — Notebook / sem placa de vídeo) ativo em BepInEx\\plugins\\grafico.";
            else if (modoGrafico == ModoGrafico.Desempenho)
                s.TextoGraficoDica = "Global: DESEMPENHO ativo em BepInEx\\plugins\\grafico (mantido ao trocar Estável ↔ Beta).";
            else if (modoGrafico == ModoGrafico.Qualidade)
                s.TextoGraficoDica = "Global: QUALIDADE ativo em BepInEx\\plugins\\grafico (mantido ao trocar Estável ↔ Beta).";
            else
                s.TextoGraficoDica = "Global: ORIGINAL (perfis guardados em BepInEx\\grafico; mantido ao trocar Estável ↔ Beta).";

            // Textos Modo de Jogo
            s.TextoModoJogoTitulo = ModoAdmin ? "MODO DE JOGO (ADM)" : "MODO DE JOGO";
            if (!pastaOk) s.TextoModoJogoAtual = "MODO ATUAL: SEM PASTA";
            else if (modoJogo == ModoJogo.Beta) s.TextoModoJogoAtual = "MODO ATUAL: BETA";
            else s.TextoModoJogoAtual = "MODO ATUAL: ESTÁVEL";

            if (!pastaOk) s.TextoModoJogoDica = "Selecione a pasta do jogo para escolher a versão.";
            else if (jogoTravando) s.TextoModoJogoDica = "Feche o R.E.P.O. para trocar entre Estável e Beta.";
            else if (modoJogo == ModoJogo.Beta) s.TextoModoJogoDica = temBackupEstavel ? "Em uso: Beta (repo_mods_git_beta) • Backup Estável salvo para troca rápida" : "Em uso: Beta (repo_mods_git_beta)";
            else s.TextoModoJogoDica = temBackupBeta ? "Em uso: Estável (repo_mods) • Backup Beta salvo para troca rápida" : "Em uso: Estável (repo_mods)";

            _ultimoSnapshotCache = s;
            return s;
        }

        public async Task EnviarLogJogoAsync(IWin32Window owner)
        {
            if (EstaOcupado || _aguardandoConfirmacao)
            {
                AvisoInterno("Aguarde",
                    _aguardandoConfirmacao
                        ? "Confirme o aviso de conclusão na tela antes de iniciar outra ação."
                        : "Já existe uma operação em andamento. Aguarde concluir.");
                return;
            }
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                AvisoInterno("Pasta não selecionada", "Selecione primeiro a pasta do R.E.P.O. em 'Pasta do Jogo'.");
                return;
            }

            _enviandoLog = true;
            _mostrarConclusaoAoFinalizar = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            _conclusaoSucesso = true;
            _tituloOperacao = "Enviando Log do Jogo";
            _statusEnvioLog = "Preparando log do jogo...";
            _detalheOperacao = _statusEnvioLog;
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            try
            {
                var res = await LogUploadService.EnviarLogDoJogoAsync(_pastaJogo, msg =>
                {
                    _statusEnvioLog = msg;
                    _detalheOperacao = msg;
                    NotificarEstado();
                });

                if (res.Sucesso)
                {
                    try { Clipboard.SetText(res.Url); } catch { }
                    Log("LOG", $"Log do jogo enviado ({res.LinhasOriginais} -> {res.LinhasFinais} linhas, {res.LinhasSpamCompactadas} spam filtradas)!", Color.LightGreen);
                    Log("LINK", "Copiado para o Ctrl+V: " + res.Url, Color.Cyan);
                    RegistrarConclusao("Enviado e Copiado!", "Link gerado e copiado automaticamente para o Ctrl+V:\n" + res.Url);
                }
                else
                {
                    Log("ERRO", "Falha ao enviar log do jogo: " + res.Erro, Color.Salmon);
                    RegistrarConclusao("Erro no envio", "Não foi possível enviar o log do jogo:\n\n" + res.Erro, sucesso: false);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                if (_mostrarConclusaoAoFinalizar)
                {
                    _aguardandoConfirmacao = true;
                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                }
                else
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                }
                NotificarEstado();
            }
        }

        public async Task EnviarLogInstaladorAsync(IWin32Window owner)
        {
            if (EstaOcupado || _aguardandoConfirmacao)
            {
                AvisoInterno("Aguarde",
                    _aguardandoConfirmacao
                        ? "Confirme o aviso de conclusão na tela antes de iniciar outra ação."
                        : "Já existe uma operação em andamento. Aguarde concluir.");
                return;
            }

            _enviandoLog = true;
            _mostrarConclusaoAoFinalizar = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            _conclusaoSucesso = true;
            _tituloOperacao = "Enviando Log do Instalador";
            _statusEnvioLog = "Transcrevendo log do instalador...";
            _detalheOperacao = _statusEnvioLog;
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            try
            {
                var sb = new StringBuilder();
                foreach (var e in ObterHistoricoLogs())
                    sb.AppendLine($"[{e.Hora}] [{e.Tipo}] {e.Mensagem}");

                if (sb.Length == 0)
                {
                    Log("AVISO", "O log do instalador está vazio.", Color.Gold);
                    RegistrarConclusao("Log vazio", "O log do instalador está vazio no momento.", sucesso: false);
                    return;
                }

                var res = await LogUploadService.EnviarTextoLogAsync(sb.ToString(), msg =>
                {
                    _statusEnvioLog = msg;
                    _detalheOperacao = msg;
                    NotificarEstado();
                });

                if (res.Sucesso)
                {
                    try { Clipboard.SetText(res.Url); } catch { }
                    Log("LOG", "Log do instalador enviado e copiado para o Ctrl+V: " + res.Url, Color.LightGreen);
                    RegistrarConclusao("Enviado e Copiado!", "Link gerado e copiado automaticamente para o Ctrl+V:\n" + res.Url);
                }
                else
                {
                    Log("ERRO", "Falha ao enviar log do instalador: " + res.Erro, Color.Salmon);
                    RegistrarConclusao("Erro no envio", "Não foi possível enviar o log do instalador:\n\n" + res.Erro, sucesso: false);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                if (_mostrarConclusaoAoFinalizar)
                {
                    _aguardandoConfirmacao = true;
                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                }
                else
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                }
                NotificarEstado();
            }
        }

        public async Task EnviarEstadoAsync(IWin32Window owner)
        {
            if (EstaOcupado || _aguardandoConfirmacao)
            {
                AvisoInterno("Aguarde",
                    _aguardandoConfirmacao
                        ? "Confirme o aviso de conclusão na tela antes de iniciar outra ação."
                        : "Já existe uma operação em andamento. Aguarde concluir.");
                return;
            }
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                AvisoInterno("Pasta não selecionada", "Selecione primeiro a pasta do R.E.P.O. em 'Pasta do Jogo'.");
                return;
            }

            _enviandoLog = true;
            _mostrarConclusaoAoFinalizar = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            _conclusaoSucesso = true;
            _tituloOperacao = "Enviando estado.txt";
            _statusEnvioLog = "Coletando estado.txt...";
            _detalheOperacao = _statusEnvioLog;
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            try
            {
                var res = await LogUploadService.EnviarEstadoAsync(_pastaJogo, msg =>
                {
                    _statusEnvioLog = msg;
                    _detalheOperacao = msg;
                    NotificarEstado();
                });

                if (res.Sucesso)
                {
                    try { Clipboard.SetText(res.Url); } catch { }
                    Log("ESTADO", "estado.txt enviado e link copiado para o Ctrl+V: " + res.Url, Color.LightGreen);
                    RegistrarConclusao("Enviado e Copiado!", "Link gerado e copiado automaticamente para o Ctrl+V:\n" + res.Url);
                }
                else
                {
                    Log("ERRO", "Falha ao enviar estado.txt: " + res.Erro, Color.Salmon);
                    RegistrarConclusao("Erro no envio", "Não foi possível enviar o estado.txt:\n\n" + res.Erro, sucesso: false);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                if (_mostrarConclusaoAoFinalizar)
                {
                    _aguardandoConfirmacao = true;
                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                }
                else
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                }
                NotificarEstado();
            }
        }

        public void SalvarEstadoManualAdmin(IWin32Window owner, string versaoModpack, string perfilGrafico, string modoLobbyAdm, string estadoInstalacao, bool logsDiagnostico)
        {
            if (EstaOcupado) return;
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(_pastaJogo))
            {
                AvisoInterno("Sem pasta", "Selecione a pasta do jogo antes de salvar o estado.txt.");
                return;
            }

            var novo = new EstadoLocal
            {
                VersaoModpack = versaoModpack,
                PerfilGrafico = perfilGrafico,
                ModoLobbyAdm = modoLobbyAdm,
                GravarModoLobbyAdm = true,
                EstadoInstalacao = EstadoLocalService.NormalizarEstadoInstalacao(estadoInstalacao),
                LogsDiagnostico = logsDiagnostico,
                TemChaveLogsDiagnostico = true
            };

            EstadoLocalService.Salvar(_pastaJogo, novo, incluirCamposAdmin: true);
            GraficoService.SalvarPreferenciaGlobal(novo.ObterModoGraficoEnum());
            EstadoLocalService.SalvarLogsGlobal(logsDiagnostico);
            EstadoLocalService.LimparMarcadoresOcultosAntigos(_pastaJogo);

            string rulesTxt = LogConfigManager.GetRulesTxtPath(_pastaJogo);
            if (File.Exists(rulesTxt))
            {
                if (Process.GetProcessesByName("REPO").Length == 0)
                {
                    var resLogs = LogConfigManager.ApplyLogsMode(LogConfigManager.GetConfigDir(_pastaJogo), rulesTxt, logsDiagnostico);
                    Log(resLogs.Success ? "LOGS" : "AVISO", "[ADM estado.txt] " + resLogs.Summary, resLogs.Success ? Color.Cyan : Color.Orange);
                }
                else
                {
                    Log("AVISO", "estado.txt salvo com LogsDiagnostico=" + logsDiagnostico + ", mas o R.E.P.O. está aberto (será aplicado nos .cfg no próximo update/toggle).", Color.Gold);
                }
            }

            Log("ADM", $"estado.txt salvo manualmente: VersaoModpack={novo.VersaoModpack} | PerfilGrafico={novo.PerfilGrafico} | EstadoInstalacao={novo.EstadoInstalacao} | ModoLobbyAdm={novo.ModoLobbyAdm} | LogsDiagnostico={novo.LogsDiagnostico}", Color.LightGreen);
            NotificarEstado();
            _ = RecalcularCacheDiscoAsync().ContinueWith(_ => NotificarEstado());
        }

        public void AbrirEstadoTxtAdmin(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "O editor de estado.txt (ADM) está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado) return;
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                AvisoInterno("Sem pasta", "Selecione a pasta do jogo primeiro.");
                return;
            }

            try
            {
                EstadoLocalService.MigrarSeNecessario(_pastaJogo);
                string caminho = EstadoLocalService.CaminhoEstado(_pastaJogo);
                if (!File.Exists(caminho)) EstadoLocalService.Salvar(_pastaJogo, new EstadoLocal());
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AvisoInterno("Erro", "Não foi possível abrir estado.txt:\n" + ex.Message);
            }
#endif
        }

        // ============================================================
        // AUXILIARES INTERNOS E DIÁLOGOS
        // ============================================================
        private bool JogoEstaAbrindo() => !_jogoAberto && DateTime.UtcNow < _abrindoJogoAteUtc;

        private bool ModsEstaoDesatualizados()
        {
            if (string.IsNullOrEmpty(_pastaJogo) || _fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                return false;

            bool ativoNosso = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNosso = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool temAdmin = ModoAdmin && Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx)) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo);
            if (!ativoNosso && !guardadoNosso && !temAdmin) return false;
            if (_divergenciasDiscoAtuais >= 0) return _divergenciasDiscoAtuais > 0;
            return !SyncConfigService.ModpackEstaEmDiaComArvore(SyncConfigService.LerManifestoLocal(_pastaJogo), _fonteCanalAtivo.Arquivos);
        }

        private bool BloquearSeInstaladorDesatualizado()
        {
#if STORE_BUILD
            return false;
#else
            if (!_instaladorDesatualizado) return false;
            if (ModoAdmin && _ignorarUpdateLauncher) return false;
            Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versão!)' primeiro.", Color.Salmon);
            return true;
#endif
        }

        private bool ValidarAmbienteAntesDeAlterar(IWin32Window owner, bool exigirJogoFechado = true)
        {
            if (BloquearSeInstaladorDesatualizado())
            {
                AvisoInterno("Instalador desatualizado",
                    "Seu instalador está desatualizado!\n\nClique em 'Atualizar Launcher' no menu lateral esquerdo antes de mexer nos mods.");
                return false;
            }

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                AvisoInterno("Pasta do jogo necessária",
                    "A pasta do jogo R.E.P.O. não está configurada.\n\nClique em 'Pasta do Jogo' no menu lateral e selecione a pasta onde fica o arquivo REPO.exe.");
                return false;
            }

            if (exigirJogoFechado && Process.GetProcessesByName("REPO").Length > 0)
            {
                Log("ERRO", "O R.E.P.O. está aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                AvisoInterno("Feche o jogo primeiro",
                    "O jogo R.E.P.O. está aberto no momento.\n\nClique em 'Fechar Jogo' no rodapé (ou feche o jogo manualmente) e tente novamente.");
                return false;
            }

            return true;
        }

        private void DefinirStatusOperacao(string titulo, string detalhe = null)
        {
            if (!string.IsNullOrEmpty(titulo))
                _tituloOperacao = titulo;
            if (detalhe != null)
                _detalheOperacao = detalhe;
            StatusOperacaoAlterado?.Invoke(_tituloOperacao, _detalheOperacao);
        }

        private void NotificarEstado()
        {
            EstadoAtualizado?.Invoke(ObterSnapshot());
        }

        private void DefinirProgresso(int valor, ProgressBarStyle estilo)
        {
            _progressoValor = Math.Max(0, Math.Min(100, valor));
            _progressoEstilo = estilo;
            ProgressoAlterado?.Invoke(_progressoValor, _progressoEstilo);
        }

        public bool ExisteArquivoLogsConfig()
        {
            return _cacheDisco.Valido
                ? _cacheDisco.ExisteLogsConfig
                : (!string.IsNullOrWhiteSpace(_pastaJogo) && File.Exists(LogConfigManager.GetRulesTxtPath(_pastaJogo)));
        }

        public LogConfigState InspecionarLogsExtras()
        {
            return _cacheDisco.Valido ? _cacheDisco.EstadoLogs : new LogConfigState();
        }

        public LogConfigApplyResult AlternarLogsExtras()
        {
            if (EstaOcupado)
                return new LogConfigApplyResult { Success = false, Summary = "Operação em andamento." };

            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
            {
                var err = new LogConfigApplyResult
                {
                    Success = false,
                    Summary = "Pasta do R.E.P.O. não selecionada ou não encontrada."
                };
                Log("AVISO", err.Summary, Color.Orange);
                return err;
            }

            string configDir = LogConfigManager.GetConfigDir(_pastaJogo);
            string rulesTxt = LogConfigManager.GetRulesTxtPath(_pastaJogo);

            var estado = EstadoLocalService.Ler(_pastaJogo);
            var currentState = LogConfigManager.InspectState(configDir, rulesTxt);
            bool ativoAgora = estado.TemChaveLogsCompletos
                ? estado.LogsCompletos
                : (currentState.ToggleRulesMatchedOnDisk > 0 && currentState.IsFullLogsEnabled);

            bool nextMode = !ativoAgora;
            var res = LogConfigManager.ApplyLogsMode(configDir, rulesTxt, nextMode);

            if (res.Success)
            {
                EstadoLocalService.Atualizar(_pastaJogo, e =>
                {
                    e.LogsCompletos = nextMode;
                    e.TemChaveLogsCompletos = true;
                });
                EstadoLocalService.SalvarLogsGlobal(nextMode);
                var atual = _cacheDisco;
                _cacheDisco = new CacheDiscoSnapshot
                {
                    Valido = atual.Valido,
                    PluginsOk = atual.PluginsOk,
                    ModoGrafico = atual.ModoGrafico,
                    DispBatata = atual.DispBatata,
                    DispDesempenho = atual.DispDesempenho,
                    DispQualidade = atual.DispQualidade,
                    StatusSv = atual.StatusSv,
                    ExisteLogsConfig = true,
                    EstadoLogs = LogConfigManager.InspectState(configDir, rulesTxt)
                };
                NotificarEstado();
            }

            Log(res.Success ? "LOGS" : "AVISO", res.Summary, res.Success ? (nextMode ? Color.Cyan : Color.LightGreen) : Color.Orange);
            foreach (string w in res.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);

            return res;
        }

        private void AplicarCorrecaoInicialLogsSeNecessario()
        {
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return;

            if (Process.GetProcessesByName("REPO").Length > 0)
                return;

            EstadoLocal estado = EstadoLocalService.Ler(_pastaJogo);
            if (estado.TemChaveLogsCompletos)
                return;

            if (!File.Exists(LogConfigManager.GetRulesTxtPath(_pastaJogo)))
                return;

            var res = LogConfigManager.ApplyAfterInstallOrUpdate(_pastaJogo);
            Log(res.Success ? "LOGS" : "INFO", "[Correção inicial] " + res.Summary, res.Success ? Color.LightSkyBlue : Color.Silver);
            foreach (string w in res.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);
        }

        private void AplicarLogsAposInstalacaoOuAtualizacao()
        {
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return;

            var logInitRes = LogConfigManager.ApplyAfterInstallOrUpdate(_pastaJogo);
            Log(logInitRes.Success ? "LOGS" : "INFO", logInitRes.Summary, logInitRes.Success ? Color.LightSkyBlue : Color.Silver);
            foreach (string w in logInitRes.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);
        }

        private void Log(string tipo, string mensagem, Color cor)
        {
            var entrada = new EntradaLog
            {
                Hora = DateTime.Now.ToString("HH:mm:ss"),
                Tipo = tipo,
                Mensagem = mensagem,
                Cor = cor
            };
            lock (_logLock)
            {
                _historicoLogs.Add(entrada);
                if (_historicoLogs.Count > 500)
                    _historicoLogs.RemoveAt(0);
            }
            LogRecebido?.Invoke(entrada);
        }

#if !STORE_BUILD
        private string SelecionarPastaRepoEstavelLocal(IWin32Window owner, string caminhoInicial)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Selecione a pasta local do repositório Git ESTÁVEL (repo_mods_git)";
                if (!string.IsNullOrEmpty(caminhoInicial) && Directory.Exists(caminhoInicial))
                    dlg.SelectedPath = caminhoInicial;
                return dlg.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath)
                    ? dlg.SelectedPath.Trim() : null;
            }
        }

        private bool MostrarDialogoConfirmacaoPromocao(
            IWin32Window owner, PlanoPromocaoBeta plano, string tituloSugerido,
            out string tituloFinal, out bool fazerGitCommitPush, out bool alterarPasta)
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

                var lblOrigem = new Label { Text = $"Origem: {AppConfig.GitHubRepoBeta} @ {plano.CommitBeta.CommitCurto}", AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(14, 12) };
                var lblDestino = new Label { Text = "Destino: " + plano.PastaRepoEstavel, AutoEllipsis = true, Size = new Size(465, 20), Location = new Point(14, 34) };
                bool clicouAlterar = false;
                var btnTrocar = new Button { Text = "Alterar Pasta", Location = new Point(488, 30), Size = new Size(118, 25) };
                btnTrocar.Click += (s, e) => { clicouAlterar = true; dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

                var lblResumo = new Label
                {
                    Text = $"Resumo: +{plano.Adicionados.Count} add | ~{plano.ModificadosMod.Count} mod | ~{plano.ModificadosConfig.Count} cfg | -{plano.Removidos.Count} del",
                    AutoSize = true, ForeColor = Color.FromArgb(24, 96, 62), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(14, 62)
                };

                var txtLista = new RichTextBox
                {
                    Location = new Point(14, 84), Size = new Size(592, 232), ReadOnly = true,
                    BackColor = Color.FromArgb(24, 27, 32), ForeColor = Color.FromArgb(225, 230, 238), Font = new Font("Consolas", 8.5F)
                };
                var sb = new StringBuilder();
                foreach (string f in plano.Adicionados) sb.AppendLine("[+ ADD] " + f);
                foreach (string f in plano.ModificadosMod) sb.AppendLine("[~ MOD] " + f);
                foreach (string f in plano.ModificadosConfig) sb.AppendLine("[~ CFG] " + f);
                foreach (string f in plano.Removidos) sb.AppendLine("[- DEL] " + f);
                txtLista.Text = sb.ToString();

                var lblMsg = new Label { Text = "Mensagem do commit:", AutoSize = true, Location = new Point(14, 326) };
                var txtMsg = new TextBox { Location = new Point(14, 346), Size = new Size(592, 24), Text = tituloSugerido };
                var chkPush = new CheckBox { Text = "Fazer git add + commit + push automaticamente", AutoSize = true, Checked = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(14, 380) };
                chkPush.CheckedChanged += (s, e) => txtMsg.Enabled = chkPush.Checked;

                var btnOk = new Button { Text = "Aplicar e Sincronizar", DialogResult = DialogResult.OK, BackColor = Color.FromArgb(24, 134, 92), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Location = new Point(358, 418), Size = new Size(156, 34) };
                var btnCancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(522, 418), Size = new Size(84, 34) };

                dlg.Controls.AddRange(new Control[] { lblOrigem, lblDestino, btnTrocar, lblResumo, txtLista, lblMsg, txtMsg, chkPush, btnOk, btnCancel });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                var r = dlg.ShowDialog(owner);
                alterarPasta = clicouAlterar;
                if (r == DialogResult.OK)
                {
                    tituloFinal = txtMsg.Text;
                    fazerGitCommitPush = chkPush.Checked;
                    return true;
                }
                return false;
            }
        }
#endif
    }
}
