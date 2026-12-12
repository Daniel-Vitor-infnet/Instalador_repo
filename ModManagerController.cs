using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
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
        public bool BetaIgualEstavel { get; set; }
        public string TextoVersaoLocal { get; set; }
        public string TextoGitEstavel { get; set; }
        public string TextoGitBeta { get; set; }
        public string TextoCompatCanais { get; set; }
        public bool EstavelMaisRecenteQueBeta { get; set; }
        public bool BetaMaisRecenteQueEstavel { get; set; }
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
        public bool PodeCancelarOperacao { get; set; }
        public string TituloOperacao { get; set; }
        public string DetalheOperacao { get; set; }
        public ModoGrafico ModoGraficoGlobal { get; set; }
        public bool AguardandoConfirmacao { get; set; }
        public bool ConclusaoSucesso { get; set; }
        public string ConclusaoTitulo { get; set; }
        public string ConclusaoResumo { get; set; }
    }

    public sealed partial class ModManagerController : IDisposable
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

        private sealed class CacheDiscoSnapshot
        {
            public bool Valido;
            public bool PluginsOk;
            public bool CanalBeta;
            public bool AtivoNosso;
            public bool BaseVazia;
            public bool GuardadoNosso;
            public bool TemBackupEstavel;
            public bool TemBackupBeta;
            public bool TemBackupAmigo;
            public bool RaizTemAmigo;
            public bool EstavelBaixado;
            public bool BetaBaixado;
            public EstadoLocal EstadoTxt = new EstadoLocal();
            public DadosLogLocal LogLocal = new DadosLogLocal();
            public Dictionary<string, string> ManifestoLocal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public ModoGrafico ModoGraficoGlobal = ModoGrafico.Original;
            public ModoGrafico ModoGrafico = ModoGrafico.Original;
            public bool DispBatata;
            public bool DispDesempenho;
            public bool DispQualidade;
            public StatusServidorAdmin StatusSv = new StatusServidorAdmin();
            public bool ExisteLogsConfig;
            public LogConfigState EstadoLogs = new LogConfigState();
        }

#if !STORE_BUILD
        private readonly string[] _argsInicio;
        private InfoCommitRemoto _ultimoCommitInstalador;
        private InfoInstaladorRemoto _instaladorRemoto;
        private string _repoInstaladorRemoto = AppConfig.GitHubRepo;
        private string _shaExeLocal;
        private bool _encerrandoParaUpdate;
#endif
        private readonly object _logLock = new object();
        private readonly List<EntradaLog> _historicoLogs = new List<EntradaLog>();

        private System.Windows.Forms.Timer _timerVerificacaoPeriodica;
        private System.Windows.Forms.Timer _timerMonitorJogo;
        private CancellationTokenSource _opCts;

        private string _pastaJogo;
        private FonteModpack _fonteCanalAtivo;
        private InfoCommitRemoto _commitEstavelRemoto;
        private Dictionary<string, string> _arvoreEstavelRemota;
        private InfoCommitRemoto _commitModpackEstavel;
        private InfoCommitRemoto _commitModpackBeta;
        private int _diffModsEstavelBeta = -1;
        private int _diffConfigsEstavelBeta = -1;
        private bool _estavelMaisAtualQueBeta;
        private bool _betaMaisAtualQueEstavel;
        private bool _betaIgualEstavel;
        private bool _avisouEstavelMaisAtualNaSessao;
        private bool _instaladorDesatualizado;
        private TipoAcesso _acessoAtual = TipoAcesso.Nenhum;
        private bool _ignorarUpdateLauncher;
        private bool _ignorarUpdateMods;
        private bool _ocupado;
        private bool _verificandoPeriodicamente;
        private bool _jogoAberto;
        private bool _inicializado;
        private DateTime _abrindoJogoAteUtc = DateTime.MinValue;
        private DateTime _ultimaVerificacaoRemotaUtc = DateTime.MinValue;
        private string _ultimoCommitShaAtivoChecado = "";
        private int _divergenciasDiscoAtuais = -1;
        private bool _sincronizandoCatalogoMods;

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

        public bool EstaOcupado => _ocupado || _enviandoLog;
        public bool AguardandoConfirmacao => _aguardandoConfirmacao;
        public CancellationToken TokenOperacaoAtual => _opCts != null ? _opCts.Token : CancellationToken.None;
#if STORE_BUILD
        public bool EncerrandoParaUpdate => false;
#else
        public bool EncerrandoParaUpdate => _encerrandoParaUpdate;
#endif
        public bool ModoAdmin => _acessoAtual == TipoAcesso.Admin;
        public bool ModoBetaOuAdmin => _acessoAtual == TipoAcesso.Admin || _acessoAtual == TipoAcesso.Beta;

        public event Action<EstadoSnapshot> EstadoAtualizado;
        public event Action<EntradaLog> LogRecebido;
        public event Action<int, ProgressBarStyle> ProgressoAlterado;
        public event Action<string, string> StatusOperacaoAlterado;

        public Action<string, string, bool> SolicitarAvisoInterno;
        public Func<string, string, string, string, bool, Task<bool>> SolicitarConfirmacaoInternaAsync;
        public Func<string, string, Task<string>> SolicitarSenhaInternaAsync;

        public ModManagerController(string[] args)
        {
#if !STORE_BUILD
            _argsInicio = args ?? new string[0];
#endif
            _timerVerificacaoPeriodica = new System.Windows.Forms.Timer { Interval = IntervaloVerificacaoMs };
            _timerVerificacaoPeriodica.Tick += async (s, e) => await VerificacaoPeriodicaAsync();

            _timerMonitorJogo = new System.Windows.Forms.Timer { Interval = IntervaloMonitorJogoMs };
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
            try { _opCts?.Cancel(); _opCts?.Dispose(); } catch { }
            _opCts = null;
        }

        public void CancelarOperacaoAtual()
        {
            var cts = _opCts;
            if (cts == null || cts.IsCancellationRequested) return;
            try
            {
                cts.Cancel();
                DefinirStatusOperacao(null, "Cancelando operação com segurança...");
                Log("AVISO", "Solicitação de cancelamento recebida. Interrompendo download...", Color.Gold);
            }
            catch { }
        }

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
#if !STORE_BUILD
            if (EstaOcupado || _ignorarUpdateLauncher == valor) return;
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
            if (EstaOcupado || _ignorarUpdateMods == valor) return;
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
            bool jogoJaAberto = JogoEstaAbertoNoWindows();
            await Task.Run(() =>
            {
                GitHubService.LimparZipsTemporariosAntigos();
                SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                if (!jogoJaAberto)
                    GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold));
                AplicarCorrecaoInicialLogsSeNecessario();
                GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
                if (!jogoJaAberto)
                {
                    GraficoService.CorrigirSeBugadoOuMisto(_pastaJogo, m => Log("GRÁFICO", m, Color.Orange));
                    SincronizarSomentePublicoSeAdmin();
                }
            });

            DefinirStatusOperacao("Iniciando Gerenciador", "Consultando atualizações no GitHub...");
            await SincronizarEstadoRemotoAsync();

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Launcher' para continuar.", Color.Salmon);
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
                await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(
                    _pastaJogo, _fonteCanalAtivo?.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota));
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
            await VerificarEMigrarBetaParaEstavelSeMaisAtualAsync(owner);
            _timerVerificacaoPeriodica.Start();
            _timerMonitorJogo.Start();
            GameStorageService.OtimizarMemoriaProcesso();
            DiskHashCache.FlushIfDirty();
        }

        private async Task VerificacaoPeriodicaAsync()
        {
            if (_ocupado || _verificandoPeriodicamente || JogoEstaAbertoNoWindows() || JogoEstaAbrindo())
                return;

            _verificandoPeriodicamente = true;
            try
            {
                bool instAntes = _instaladorDesatualizado;
                bool modsAntes = ModsEstaoDesatualizados();

                await SincronizarEstadoRemotoAsync(silencioso: true);
                _ultimaVerificacaoRemotaUtc = DateTime.UtcNow;
                await TentarAutoCarimbarAdminAsync();
                await RecalcularCacheDiscoAsync();
                NotificarEstado();

                if (_instaladorDesatualizado && !instAntes)
                    Log("AVISO", "Nova versão do instalador detectada! Botões bloqueados até atualizar o instalador.", Color.Salmon);

                if (ModsEstaoDesatualizados() && !modsAntes && !(ModoAdmin && _ignorarUpdateMods))
                    Log("AVISO", "Nova atualização de mods disponível!", Color.Salmon);

                if (!ModoAdmin &&
                    !string.IsNullOrEmpty(_pastaJogo) &&
                    GameStorageService.CanalAtualEhBeta(_pastaJogo) &&
                    _estavelMaisAtualQueBeta &&
                    !_avisouEstavelMaisAtualNaSessao)
                {
                    _avisouEstavelMaisAtualNaSessao = true;
                    Log("AVISO", "A versão Estável ficou mais atual que a versão Beta! Clique em 'Baixar / Atualizar' para migrar para o Estável.", Color.Gold);
                    if (!JogoEstaAbertoNoWindows() && !JogoEstaAbrindo())
                        _ = VerificarEMigrarBetaParaEstavelSeMaisAtualAsync(null, silenciosoSeJogoAberto: true);
                }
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
            bool estavaAberto = _jogoAberto;
            bool abertoAgora = JogoEstaAbertoNoWindows();
            bool mudou = abertoAgora != _jogoAberto;
            bool estavaAbrindo = JogoEstaAbrindo();

            _jogoAberto = abertoAgora;
            if (abertoAgora)
                _abrindoJogoAteUtc = DateTime.MinValue;

            bool abrindoAgora = JogoEstaAbrindo();
            if (notificarSempre || mudou || estavaAbrindo != abrindoAgora)
                NotificarEstado();

            if (estavaAberto && !abertoAgora &&
                !_ocupado &&
                (DateTime.UtcNow - _ultimaVerificacaoRemotaUtc).TotalMinutes >= 5.0)
            {
                _ = VerificacaoPeriodicaAsync();
            }
        }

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

            _opCts?.Dispose();
            _opCts = new CancellationTokenSource();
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
            catch (OperationCanceledException)
            {
                Log("AVISO", "Operação cancelada pelo usuário.", Color.Gold);
                RegistrarConclusao("Operação Cancelada", "A operação foi cancelada com segurança.", sucesso: false);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Erro inesperado: " + ex.Message, Color.Salmon);
                RegistrarConclusao("Erro durante a operação", ex.Message, sucesso: false);
            }
            finally
            {
                try { _opCts?.Dispose(); } catch { }
                _opCts = null;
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
                DiskHashCache.FlushIfDirty();
            }
        }

        // ============================================================
        // CACHE DE DISCO E SNAPSHOT (ZERO LEITURA DE DISCO NA THREAD UI)
        // ============================================================
        private CacheDiscoSnapshot ColetarCacheDiscoInterno(string pasta, bool modoAdmin)
        {
            var c = new CacheDiscoSnapshot { Valido = true };
            if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta))
                return c;

            c.PluginsOk = GraficoService.PastaPluginsExiste(pasta);
            c.CanalBeta = GameStorageService.CanalAtualEhBeta(pasta);
            c.AtivoNosso = GameStorageService.RaizTemNossoModpackIntegro(pasta);
            c.BaseVazia = GameStorageService.RaizEhApenasBaseVazia(pasta);
            c.GuardadoNosso = !string.IsNullOrEmpty(GameStorageService.ObterPastaBackupDoCanal(pasta, c.CanalBeta));
            c.TemBackupEstavel = GameStorageService.TemBackupEstavel(pasta);
            c.TemBackupBeta = GameStorageService.TemBackupBeta(pasta);
            c.TemBackupAmigo = GameStorageService.PastaTemModsPessoaisReais(RepoPaths.De(pasta).BackupAmigo);
            c.RaizTemAmigo = !GameStorageService.RaizTemMarcadorNosso(pasta) && !c.BaseVazia &&
                             !GameStorageService.RaizTemApenasPastaAdmin(pasta) && GameStorageService.PastaTemAlgumItemDeMod(pasta);
            c.EstavelBaixado = GameStorageService.CanalEstaBaixado(pasta, false, modoAdmin);
            c.BetaBaixado = GameStorageService.CanalEstaBaixado(pasta, true, modoAdmin);
            c.EstadoTxt = EstadoLocalService.Ler(pasta);
            c.LogLocal = SyncConfigService.LerLogLocal(pasta);
            c.ManifestoLocal = SyncConfigService.LerManifestoLocal(pasta);
            c.ModoGraficoGlobal = GraficoService.ObterPreferenciaGlobal(pasta);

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

        public EstadoSnapshot ObterSnapshot()
        {
            bool pastaOk = !string.IsNullOrEmpty(_pastaJogo);
            var cache = _cacheDisco;
            bool pluginsOk = pastaOk && (cache.Valido ? cache.PluginsOk : GraficoService.PastaPluginsExiste(_pastaJogo));
            bool canalBeta = pastaOk && (cache.Valido ? cache.CanalBeta : GameStorageService.CanalAtualEhBeta(_pastaJogo));
            bool ativoNosso = pastaOk && (cache.Valido ? cache.AtivoNosso : GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo));
            bool baseVazia = pastaOk && (cache.Valido ? cache.BaseVazia : GameStorageService.RaizEhApenasBaseVazia(_pastaJogo));
            bool guardadoNosso = pastaOk && (cache.Valido ? cache.GuardadoNosso : !string.IsNullOrEmpty(GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, canalBeta)));
            bool temBackupEstavel = pastaOk && (cache.Valido ? cache.TemBackupEstavel : GameStorageService.TemBackupEstavel(_pastaJogo));
            bool temBackupBeta = pastaOk && (cache.Valido ? cache.TemBackupBeta : GameStorageService.TemBackupBeta(_pastaJogo));
            bool temBackupAmigo = pastaOk && (cache.Valido ? cache.TemBackupAmigo : GameStorageService.PastaTemModsPessoaisReais(RepoPaths.De(_pastaJogo).BackupAmigo));
            bool raizTemAmigo = pastaOk && (cache.Valido ? cache.RaizTemAmigo : (!GameStorageService.RaizTemMarcadorNosso(_pastaJogo) && !baseVazia && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo) && GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo)));

            var statusSv = (pastaOk && ModoAdmin)
                ? (cache.Valido ? cache.StatusSv : new StatusServidorAdmin())
                : new StatusServidorAdmin();
            EstadoLocal estadoTxt = pastaOk ? (cache.Valido ? cache.EstadoTxt : EstadoLocalService.Ler(_pastaJogo)) : new EstadoLocal();
            DadosLogLocal logLocalSnap = pastaOk ? (cache.Valido ? cache.LogLocal : SyncConfigService.LerLogLocal(_pastaJogo)) : new DadosLogLocal();
            var manifestoLocalSnap = pastaOk ? (cache.Valido ? cache.ManifestoLocal : SyncConfigService.LerManifestoLocal(_pastaJogo)) : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            ModoJogo modoJogo = canalBeta ? ModoJogo.Beta : ModoJogo.Estavel;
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
                BetaIgualEstavel = _betaIgualEstavel,
                TextoVersaoLocal = FormatarTextoVersaoLocal(estadoTxt, logLocalSnap, pastaOk, canalBeta, ModoAdmin && statusSv.EhPublico),
                TextoGitEstavel = FormatarInfoCommitAdmin(_commitModpackEstavel, _estavelMaisAtualQueBeta),
                TextoGitBeta = FormatarInfoCommitAdmin(_commitModpackBeta, _betaMaisAtualQueEstavel),
                TextoCompatCanais = FormatarTextoCompatCanais(),
                EstavelMaisRecenteQueBeta = _estavelMaisAtualQueBeta,
                BetaMaisRecenteQueEstavel = _betaMaisAtualQueEstavel,
                EstavelBaixado = pastaOk && (cache.Valido ? cache.EstavelBaixado : GameStorageService.CanalEstaBaixado(_pastaJogo, false, ModoAdmin)),
                BetaBaixado = pastaOk && (cache.Valido ? cache.BetaBaixado : GameStorageService.CanalEstaBaixado(_pastaJogo, true, ModoAdmin)),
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
                PodeCancelarOperacao = _ocupado && _opCts != null && !_opCts.IsCancellationRequested,
                AguardandoConfirmacao = _aguardandoConfirmacao,
                ConclusaoSucesso = _conclusaoSucesso,
                ConclusaoTitulo = _conclusaoTitulo,
                ConclusaoResumo = _conclusaoResumo,
                TituloOperacao = _tituloOperacao,
                DetalheOperacao = _detalheOperacao,
                ModoGraficoGlobal = cache.Valido ? cache.ModoGraficoGlobal : GraficoService.ObterPreferenciaGlobal(_pastaJogo),
                TextoBtnAcesso = _acessoAtual == TipoAcesso.Admin ? "Deslogar (ADM)" : (_acessoAtual == TipoAcesso.Beta ? "Deslogar (Beta)" : "ADM / Beta"),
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
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar [BETA - ADM]\nPreserva Admin e extras" : "Baixar / Atualizar (ADM)\nPreserva Admin e extras";
            else if (ModoBetaOuAdmin)
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar [BETA]\nVerifica mudanças no Beta" : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";
            else
                s.TextoBtnAtualizar = canalBeta ? "Baixar / Atualizar (Estável)\nVolta p/ Estável e atualiza" : "Baixar / Atualizar (mods)\nVerifica mudanças no pacote";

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

                string nomePack = canalBeta ? "Modpack BETA" : "Modpack NoobSupremo";
                bool emDia = (ativoNosso || guardadoNosso) && _fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.Arquivos != null &&
                             (_divergenciasDiscoAtuais >= 0 ? _divergenciasDiscoAtuais == 0 : SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocalSnap, _fonteCanalAtivo.Arquivos));

                if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                {
                    s.TextoStatusVersao = string.IsNullOrEmpty(logLocalSnap.TextoDownload) ? nomePack + ": Sem conexão com GitHub" : "Último download: " + logLocalSnap.TextoDownload + " (offline)";
                    s.CorStatusVersao = Color.FromArgb(110, 110, 110);
                }
                else if (emDia)
                {
                    s.TextoStatusVersao = nomePack + ": EM DIA" + (string.IsNullOrEmpty(logLocalSnap.TextoDownload) ? "" : " (" + logLocalSnap.TextoDownload + ")");
                    s.CorStatusVersao = canalBeta ? Color.FromArgb(106, 54, 176) : Color.FromArgb(24, 128, 66);
                }
                else
                {
                    int mudancas = _divergenciasDiscoAtuais > 0 ? _divergenciasDiscoAtuais : SyncConfigService.ContarTotalMudancas(manifestoLocalSnap, _fonteCanalAtivo.Arquivos);
                    s.TextoStatusVersao = (ativoNosso || guardadoNosso) ? $"{nomePack}: ATUALIZAÇÃO DISPONÍVEL ({mudancas} arquivo(s))" : $"{nomePack}: PRONTO PARA BAIXAR";
                    s.CorStatusVersao = Color.FromArgb(196, 80, 20);
                }

                if (canalBeta && temBackupEstavel)
                    s.TextoStatusBackup = ModoBetaOuAdmin ? "Backup Estável: Salvo (escolha 'ESTÁVEL' em Versão e Gráficos)" : "Backup Estável: Salvo (clique em 'Baixar / Atualizar')";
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

            s.TextoModoJogoTitulo = ModoAdmin ? "MODO DE JOGO (ADM)" : "MODO DE JOGO";
            if (!pastaOk) s.TextoModoJogoAtual = "MODO ATUAL: SEM PASTA";
            else if (modoJogo == ModoJogo.Beta) s.TextoModoJogoAtual = "MODO ATUAL: BETA";
            else s.TextoModoJogoAtual = "MODO ATUAL: ESTÁVEL";

            if (!pastaOk) s.TextoModoJogoDica = "Selecione a pasta do jogo para escolher a versão.";
            else if (jogoTravando) s.TextoModoJogoDica = "Feche o R.E.P.O. para trocar entre Estável e Beta.";
            else if (modoJogo == ModoJogo.Beta)
            {
                string compatTxt = _betaIgualEstavel ? " • Idêntico ao Estável (aceita jogadores Estável)" : "";
                s.TextoModoJogoDica = (temBackupEstavel
                    ? "Em uso: Beta (repo_mods_git_beta) • Backup Estável salvo para troca rápida"
                    : "Em uso: Beta (repo_mods_git_beta)") + compatTxt;
            }
            else s.TextoModoJogoDica = temBackupBeta ? "Em uso: Estável (repo_mods) • Backup Beta salvo para troca rápida" : "Em uso: Estável (repo_mods)";

            _ultimoSnapshotCache = s;
            return s;
        }

        // ============================================================
        // AUXILIARES COMUNS
        // ============================================================
        private bool JogoEstaAbrindo() => !_jogoAberto && DateTime.UtcNow < _abrindoJogoAteUtc;

        private static string FormatarTextoVersaoLocal(
            EstadoLocal estadoTxt,
            DadosLogLocal logLocal,
            bool pastaOk,
            bool canalBeta,
            bool modoPublico)
        {
            if (!pastaOk)
                return $"Sem pasta configurada  •  Launcher v{AppConfig.VersaoApp}";

            string tipo = canalBeta
                ? (modoPublico ? "BETA • PÚBLICO" : "BETA")
                : (modoPublico ? "ESTÁVEL • PÚBLICO" : "ESTÁVEL");

            if (estadoTxt != null && !estadoTxt.ModpackAtivo)
                tipo = (estadoTxt.EstadoInstalacao ?? "Vanilla").ToUpperInvariant();

            string shaCurto = (logLocal != null && !string.IsNullOrEmpty(logLocal.CommitSha) && logLocal.CommitSha.Length >= 7)
                ? logLocal.CommitSha.Substring(0, 7)
                : "";

            string dataPack = !string.IsNullOrEmpty(estadoTxt?.PackVersao)
                ? estadoTxt.PackVersao
                : (!string.IsNullOrEmpty(shaCurto) ? shaCurto : "não instalado");

            string hash = !string.IsNullOrEmpty(estadoTxt?.PackHash) ? $"  •  Hash {estadoTxt.PackHash}" : "";
            return $"{tipo}  •  {dataPack}{hash}  •  v{AppConfig.VersaoApp}";
        }

        private static string FormatarTempoRelativo(DateTimeOffset dataLocal)
        {
            TimeSpan diff = DateTimeOffset.Now - dataLocal;
            if (diff.TotalSeconds < 60) return "agora mesmo";
            if (diff.TotalMinutes < 60) return $"há {(int)diff.TotalMinutes} min";
            if (diff.TotalHours < 24)
            {
                int h = (int)diff.TotalHours;
                int m = diff.Minutes;
                return m > 0 ? $"há {h}h {m}min" : $"há {h}h";
            }
            int d = (int)diff.TotalDays;
            int hr = diff.Hours;
            return hr > 0 ? $"há {d}d {hr}h" : $"há {d}d";
        }

        private static string FormatarInfoCommitAdmin(InfoCommitRemoto info, bool ehMaisRecente)
        {
            if (info == null || !info.Sucesso || !info.DataConfiavel)
                return "Aguardando consulta ao GitHub...";

            string tag = ehMaisRecente ? "  ★ MAIS RECENTE" : "";
            return $"{info.CommitCurto}  •  {info.DataLocal:dd/MM/yyyy HH:mm} ({FormatarTempoRelativo(info.DataLocal)}){tag}";
        }

        private string FormatarTextoCompatCanais()
        {
            if (_diffModsEstavelBeta < 0)
                return "Consultando compatibilidade...";
            if (_betaIgualEstavel)
                return _diffConfigsEstavelBeta > 0
                    ? $"✓ COMPATÍVEL (mods iguais • {_diffConfigsEstavelBeta} cfg dif.)"
                    : "✓ COMPATÍVEL (Estável e Beta idênticos)";
            return $"≠ DIVERGENTE ({_diffModsEstavelBeta} mod(s) diferente(s))";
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

        private bool ModsEstaoDesatualizados()
        {
            if (string.IsNullOrEmpty(_pastaJogo) || _fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                return false;

            if (string.IsNullOrEmpty(WorkspaceStateDetector.ResolverPastaBaseDoCanalAtivo(_pastaJogo, ModoAdmin)))
                return false;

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
            Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Launcher' primeiro.", Color.Salmon);
            return true;
#endif
        }

        private bool ValidarAmbienteAntesDeAlterar(IWin32Window owner, bool exigirJogoFechado = true)
        {
            if (BloquearSeInstaladorDesatualizado())
            {
                AvisoInterno("Instalador desatualizado",
                    "Seu instalador está desatualizado!\n\nClique em 'Atualizar Launcher' antes de mexer nos mods.");
                return false;
            }

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                AvisoInterno("Pasta do jogo necessária",
                    "A pasta do jogo R.E.P.O. não está configurada.\n\nClique em 'Pasta do Jogo' no menu lateral e selecione a pasta onde fica o arquivo REPO.exe.");
                return false;
            }

            if (exigirJogoFechado && (JogoEstaAbertoNoWindows() || JogoEstaAbrindo()))
            {
                bool abrindo = !JogoEstaAbertoNoWindows() && JogoEstaAbrindo();
                Log("ERRO", abrindo ? "O R.E.P.O. está iniciando pela Steam! Aguarde abrir e feche antes de mexer nos mods." : "O R.E.P.O. está aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                AvisoInterno("Feche o jogo primeiro",
                    abrindo
                        ? "O jogo R.E.P.O. está iniciando pela Steam neste momento.\n\nAguarde terminar de abrir e feche o jogo antes de alterar os mods ou gráficos."
                        : "O jogo R.E.P.O. está aberto no momento.\n\nClique em 'Fechar R.E.P.O.' no rodapé (ou feche o jogo manualmente) e tente novamente.");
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

        private void SincronizarSomentePublicoSeAdmin()
        {
#if !STORE_BUILD
            if (!ModoAdmin || string.IsNullOrEmpty(_pastaJogo))
                return;

            bool pubAtivo = SyncConfigService.ObterStatusServidorAdmin(_pastaJogo).EhPublico;
            PublicoAdminService.SincronizarSomentePublico(_pastaJogo, pubAtivo, (t, m) => Log(t, m, Color.Cyan));
#endif
        }
    }
}
