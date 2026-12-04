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
        public bool BloquearInterface { get; set; }
        public string TituloOperacao { get; set; }
        public string DetalheOperacao { get; set; }
        public ModoGrafico ModoGraficoGlobal { get; set; }
    }

    public sealed class ModManagerController : IDisposable
    {
        private const int IntervaloVerificacaoMs = 5 * 60 * 1000;
        private const int IntervaloMonitorJogoMs = 1000;
        private const int SegundosCarenciaAberturaJogo = 25;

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

        private readonly string[] _argsInicio;
        private readonly object _logLock = new object();
        private readonly List<EntradaLog> _historicoLogs = new List<EntradaLog>();

        private Timer _timerVerificacaoPeriodica;
        private Timer _timerMonitorJogo;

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
        private bool _inicializado;
        private DateTime _abrindoJogoAteUtc = DateTime.MinValue;
        private int _divergenciasDiscoAtuais = -1;
        private int _progressoValor;
        private ProgressBarStyle _progressoEstilo = ProgressBarStyle.Continuous;
        private bool _enviandoLog;
        private string _statusEnvioLog = "";
        private string _tituloOperacao = "";
        private string _detalheOperacao = "";
        private bool _encerrandoParaUpdate;

        public bool EstaOcupado => _ocupado || _enviandoLog;
        public bool EncerrandoParaUpdate => _encerrandoParaUpdate;

        public event Action<EstadoSnapshot> EstadoAtualizado;
        public event Action<EntradaLog> LogRecebido;
        public event Action<int, ProgressBarStyle> ProgressoAlterado;

        public bool ModoAdmin => _acessoAtual == TipoAcesso.Admin;
        public bool ModoBetaOuAdmin => _acessoAtual == TipoAcesso.Admin || _acessoAtual == TipoAcesso.Beta;

        public ModManagerController(string[] args)
        {
            _argsInicio = args ?? new string[0];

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

        public List<EntradaLog> ObterHistoricoLogs()
        {
            lock (_logLock)
                return new List<EntradaLog>(_historicoLogs);
        }

        public void DefinirIgnorarUpdateLauncher(bool valor)
        {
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

            string exePath = Application.ExecutablePath;
            _ = Task.Run(() => GameStorageService.LimparExecutaveisAntigos(_argsInicio, exePath));
            _shaExeLocal = await Task.Run(() => GameStorageService.CalcularGitBlobSha1(exePath));
            _pastaJogo = await Task.Run(() => GameStorageService.EncontrarPastaRepo());
            await Task.Run(() =>
            {
                SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            });

            DefinirStatusOperacao("Iniciando Gerenciador", "Consultando atualizações no GitHub...");
            await SincronizarEstadoRemotoAsync();

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Instalador (Nova versão!)' para continuar.", Color.Salmon);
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
                Log("AVISO", "Não foi possível localizar o R.E.P.O. automaticamente. Selecione a pasta do jogo.", Color.Gold);
                await SelecionarPastaManualInternoAsync(owner);
            }
            else
            {
                Log("OK", "R.E.P.O. localizado em: " + _pastaJogo, Color.LightGreen);
                await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                await TentarAutoCarimbarAdminAsync();
            }

            if (ModsEstaoDesatualizados() && !(ModoAdmin && _ignorarUpdateMods))
                Log("AVISO", "Mods desatualizados! Clique em 'Baixar / Atualizar' quando quiser atualizar.", Color.Salmon);

            _ocupado = false;
            _tituloOperacao = "";
            _detalheOperacao = "";
            DefinirProgresso(0, ProgressBarStyle.Continuous);
            AtualizarEstadoJogoAberto(notificarSempre: true);
            _timerVerificacaoPeriodica.Start();
            _timerMonitorJogo.Start();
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

        private void AtualizarEstadoJogoAberto(bool notificarSempre = false)
        {
            bool abertoAgora = Process.GetProcessesByName("REPO").Length > 0;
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
            if (EstaOcupado)
            {
                MessageBox.Show(owner,
                    "Já existe uma operação em andamento no momento.\nAguarde concluir antes de fazer outra ação.",
                    "Aguarde", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _ocupado = true;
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
                MessageBox.Show(owner, "Ocorreu um erro durante a operação:\n\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                await RecalcularDivergenciasDiscoAsync();
                _ocupado = false;
                _tituloOperacao = "";
                _detalheOperacao = "";
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                AtualizarEstadoJogoAberto(notificarSempre: true);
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

                var resp = MessageBox.Show(
                    owner,
                    $"Deseja sair do modo {perfil}?{avisoExtra}",
                    "Sair do acesso",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes)
                    return;

                AppConfig.RemoverTodasSessoes();
                _acessoAtual = TipoAcesso.Nenhum;
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                Log("INFO", $"Sessão de {perfil} encerrada (deslogado).", Color.Silver);

                NotificarEstado();
                return;
            }

            string digitada = SolicitarSenhaAcesso(owner);
            if (digitada == null) return;

            if (AppConfig.ValidarSenhaAdmin(digitada))
            {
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
            MessageBox.Show(owner, "Senha incorreta para acesso ADM ou Beta.", "Acesso negado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                        MessageBox.Show(
                            owner,
                            "O arquivo REPO.exe não está na pasta escolhida.\nSelecione a pasta principal do jogo.",
                            "Pasta inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    _pastaJogo = escolhida;
                    GameStorageService.SalvarCaminhoLocal(_pastaJogo);
                    Log("OK", "Pasta definida manualmente: " + _pastaJogo, Color.LightGreen);
                    DefinirStatusOperacao("Configurando Pasta do Jogo", "Verificando arquivos e consultando GitHub...");
                    await Task.Run(() =>
                    {
                        SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                        GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
                    });
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit));
                    NotificarEstado();
                }
            }
        }

        public async Task AtualizarInstaladorAsync(IWin32Window owner)
        {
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
                    MessageBox.Show(owner, msg, "Instalador atualizado", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        }

        public Task HabilitarModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => HabilitarModsInternoAsync(owner), owner, "Habilitando ModPack");
        public Task VerificarEAtualizarAsync(IWin32Window owner) => ExecutarComTravaAsync(() => VerificarEAtualizarInternoAsync(owner), owner, "Atualizando ModPack");
        public Task DesabilitarApenasNoobSupremoAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarApenasNoobInternoAsync(owner), owner, ModoAdmin ? "Aplicando Modo Público" : "Desabilitando ModPack");
        public Task DesabilitarTodosModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarTodosInternoAsync(owner), owner, "Desabilitando Todos os Mods");
        public Task AplicarModoGraficoAsync(IWin32Window owner, ModoGrafico alvo) => ExecutarComTravaAsync(() => AplicarModoGraficoInternoAsync(owner, alvo), owner, "Aplicando Perfil Gráfico: " + GraficoService.RotuloModo(alvo));
        public Task SelecionarModoJogoAsync(IWin32Window owner, ModoJogo destino) => ExecutarComTravaAsync(() => SelecionarModoJogoInternoAsync(owner, destino), owner, destino == ModoJogo.Beta ? "Trocando para Versão BETA" : "Trocando para Versão ESTÁVEL");
        public Task CarimbarNetSyncAdminAsync(IWin32Window owner) => ExecutarComTravaAsync(() => CarimbarNetSyncInternoAsync(owner), owner, "Carimbando net_sync.dat");
        public Task PromoverBetaParaEstavelGitAsync(IWin32Window owner) => ExecutarComTravaAsync(() => PromoverBetaInternoAsync(owner), owner, "Promovendo Beta → Estável (Git)");

        public async Task AbrirJogoSteamAsync(IWin32Window owner)
        {
            if (EstaOcupado)
            {
                MessageBox.Show(owner, "Aguarde a operação atual terminar antes de abrir o R.E.P.O.", "Aguarde", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (BloquearSeInstaladorDesatualizado())
            {
                MessageBox.Show(owner, "Atualize o instalador clicando em 'Atualizar Launcher' antes de abrir o jogo.", "Instalador desatualizado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (_jogoAberto)
            {
                MessageBox.Show(owner, "O R.E.P.O. já está aberto no seu PC.\nSe quiser reiniciar o jogo, clique em 'Fechar Jogo' primeiro.", "Jogo já aberto", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (JogoEstaAbrindo())
            {
                MessageBox.Show(owner, "A Steam já está iniciando o R.E.P.O. Aguarde alguns segundos.", "Iniciando jogo", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(owner, "Não foi possível abrir o R.E.P.O. pela Steam:\n\n" + ex.Message, "Erro ao abrir", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                    MessageBox.Show(owner, "O R.E.P.O. não está aberto no momento.", "Jogo fechado", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(owner, "Não foi possível fechar o R.E.P.O.:\n\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                AtualizarEstadoJogoAberto(notificarSempre: true);
            }
        }

        public void AbrirEditarWhitelistHost()
        {
            if (EstaOcupado) return;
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
        }

        public void AbrirEditarListaPublico()
        {
            if (EstaOcupado) return;
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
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
                Log("ERRO", "Não foi possível abrir " + AppConfig.ArquivoListaPublico + ": " + ex.Message, Color.Salmon);
            }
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
                MessageBox.Show(owner,
                    "A troca entre Versão Estável e Beta é exclusiva para contas Beta Tester ou ADM.\n\nClique em 'Acesso ADM / Beta' no menu lateral para entrar.",
                    "Acesso restrito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ModoJogo atual = ObterModoJogoAtual();
            if (atual == destino)
            {
                Log("VERSÃO", $"A versão {(destino == ModoJogo.Beta ? "BETA" : "ESTÁVEL")} já está ativa.", Color.Silver);
                MessageBox.Show(owner,
                    $"A versão {(destino == ModoJogo.Beta ? "BETA" : "ESTÁVEL")} já está ativa.\n\nPara buscar atualizações, use o botão 'Baixar / Atualizar' na aba Início.",
                    "Versão já ativa", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

            bool estavaPublico = ModoAdmin && SyncConfigService.ObterStatusServidorAdmin(_pastaJogo).EhPublico;
            bool temBackupDestino = paraBeta
                ? GameStorageService.TemBackupBeta(_pastaJogo)
                : GameStorageService.TemBackupEstavel(_pastaJogo);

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

            string pastaBackupOrigem = Path.Combine(_pastaJogo, paraBeta ? AppConfig.PastaBackupEstavel : AppConfig.PastaBackupBeta);
            string pastaBackupDestino = Path.Combine(_pastaJogo, paraBeta ? AppConfig.PastaBackupBeta : AppConfig.PastaBackupEstavel);

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Salvando {nomeOrigem} no backup e preparando {nomeDestino}...");
            bool guardouOrigem = false;

            await Task.Run(() =>
            {
                guardouOrigem = GameStorageService.GuardarCanalCompletoNaGaveta(_pastaJogo, pastaBackupOrigem, ModoAdmin);

                if (temBackupDestino)
                {
                    GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, pastaBackupDestino, msg => Log("INFO", msg, Color.Gold));
                    if (ModoAdmin && guardouOrigem)
                        GameStorageService.SincronizarListasAdminEntreCanais(pastaBackupOrigem, _pastaJogo);
                }
                else if (paraBeta && ModoAdmin && guardouOrigem)
                {
                    GameStorageService.SemearBetaDoBackupEstavelAdmin(_pastaJogo);
                }
                else
                {
                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                    if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                        GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }

                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                if (ModoAdmin) SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
            });

            if (guardouOrigem)
                Log("BACKUP", $"Versão {nomeOrigem} salva em '{Path.GetFileName(pastaBackupOrigem)}'.", Color.Silver);

            // Modo offline com backup local
            if (!fonteDestino.Sucesso || fonteDestino.Arquivos == null)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Sincronizando gráfico global ({GraficoService.RotuloModo(graficoGlobal)})...");
                await Task.Run(() =>
                {
                    SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, null);
                    GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
                    if (estavaPublico && ModoAdmin)
                        SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan));
                });
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", $"Backup local da versão {nomeDestino} restaurado (modo offline).", Color.LightGreen);
                return;
            }

            if (temBackupDestino)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", "Comparando arquivos do backup local com o GitHub...");
                var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
                int divergencias = await Task.Run(() =>
                    SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, fonteDestino.Arquivos, manifestoLocal, ModoAdmin));
                _divergenciasDiscoAtuais = divergencias;

                bool backupJaAtualizado = divergencias == 0 &&
                                          (ModoAdmin || SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonteDestino.Arquivos));

                if (backupJaAtualizado)
                {
                    DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Aplicando gráfico global ({GraficoService.RotuloModo(graficoGlobal)}) e finalizando...");
                    await Task.Run(() =>
                    {
                        GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                        SyncConfigService.SalvarManifestoLocal(_pastaJogo, fonteDestino.Arquivos);
                        SyncConfigService.SalvarMarcadorELog(_pastaJogo, fonteDestino.Commit);
                        SyncConfigService.GerarArquivoSyncAssinado(
                            _pastaJogo,
                            fonteDestino.Commit.CommitSha,
                            fonteDestino.Commit.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                            fonteDestino.Arquivos);
                        GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
                        if (estavaPublico && ModoAdmin)
                            SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan));
                    });

                    DefinirProgresso(100, ProgressBarStyle.Continuous);
                    Log("OK", $"Backup local da versão {nomeDestino} já está na última versão ({fonteDestino.Commit.CommitCurto})! Reaproveitado sem baixar nada.", Color.LightGreen);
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

        private async Task SincronizarEstadoRemotoAsync(bool silencioso = false)
        {
            if (!silencioso)
                Log("INFO", "Consultando GitHub...", Color.LightSkyBlue);

            bool canalBeta = GameStorageService.CanalAtualEhBeta(_pastaJogo);

            var commitEstavel = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch);
            ResultadoArvore arvoreEstavel = null;
            if (commitEstavel.Sucesso)
                arvoreEstavel = await GitHubService.ConsultarArvoreGitHubAsync(commitEstavel.TreeSha, AppConfig.GitHubRepo, permitirFallbackZip: false);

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
                        Sucesso = true, EhBeta = true, RepoGitHub = AppConfig.GitHubRepoBeta,
                        Commit = commitBeta, Arquivos = arvoreBeta.ArquivosMod, ArvoreTruncada = arvoreBeta.Truncada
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
                    _fonteCanalAtivo = new FonteModpack
                    {
                        Sucesso = true, EhBeta = false, RepoGitHub = AppConfig.GitHubRepo,
                        Commit = commitEstavel, Arquivos = arvoreEstavel.ArquivosMod, ArvoreTruncada = arvoreEstavel.Truncada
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
            var arquivos = _fonteCanalAtivo.Arquivos;
            bool adm = ModoAdmin;

            _divergenciasDiscoAtuais = await Task.Run(() =>
            {
                var manifesto = SyncConfigService.LerManifestoLocal(pasta);
                return SyncConfigService.ContarDivergenciasNoDisco(pasta, arquivos, manifesto, adm);
            });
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

            bool restaurouDaGaveta = false;
            bool jaEstavaMarcadoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);

            if (!jaEstavaMarcadoNaRaiz &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));
                restaurouDaGaveta = true;
            }

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold)));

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
                    if (!arquivosOrigem.ContainsKey(par.Key) && !SyncConfigService.EhItemPastaConfig(par.Key))
                        paraRemover.Add(par.Key);
                }
            });

            Log("INFO", $"Resultado ADM ({rotuloCanal}): {paraAplicar.Count} aplicar, {paraRemover.Count} removido(s), {inalterados} inalterado(s), {configsExistentesIntactas} config(s) protegida(s).", Color.LightSkyBlue);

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
                    resumoJaOk = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosOrigem);
                    GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string msgOk = origemHabilitar
                    ? $"Os mods ({rotuloCanal}) já estão habilitados e em dia no Modo ADM!"
                    : $"Os mods ({rotuloCanal}) já estão na versão mais recente no Modo ADM!";

                Log("OK", msgOk, Color.LightGreen);
                if (resumoJaOk != null && resumoJaOk.Gerado)
                    Log("OK", $"net_sync.dat verificado | Hash={resumoJaOk.PackHash} | DLLs oficiais={resumoJaOk.QuantidadeDlls}.", Color.LightGreen);

                MessageBox.Show(owner, msgOk + "\n\nSuas configurações locais e mods extras continuam preservados.",
                    origemHabilitar ? "ModPack já habilitado" : "Mods já atualizados", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                        DefinirStatusOperacao(null, $"Baixando arquivo {i + 1} de {paraAplicar.Count}: {Path.GetFileName(rel)}");
                        byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);
                        bool novaCfg = false;
                        await Task.Run(() => SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, bytes, out novaCfg));
                        if (novaCfg)
                        {
                            configsNovas++;
                            Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                        }
                        DefinirProgresso((int)Math.Round(((i + 1) * 100.0) / paraAplicar.Count), ProgressBarStyle.Continuous);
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
                                    if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel)) continue;

                                    using (var ms = new MemoryStream())
                                    using (var stream = entry.Open())
                                    {
                                        stream.CopyTo(ms);
                                        SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, ms.ToArray(), out bool novaCfg);
                                        if (novaCfg)
                                        {
                                            configsNovas++;
                                            Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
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

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoletoAdmin(_pastaJogo, relRemovido, (tag, msg) => Log(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                string pastaPriv = SyncConfigService.CaminhoPastaModsPrivados(_pastaJogo);
                GameStorageService.LimparPastasVazias(pastaPriv);
                GameStorageService.RemoverPastaSeVazia(pastaPriv);
                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosOrigem);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosOrigem);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            await Task.Run(() => GraficoService.ReaplicarSeAtivo(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange)));
            await Task.Run(() => AplicarLogsAposInstalacaoOuAtualizacao());
            Log("OK", $"Sincronização ADM ({rotuloCanal}) concluída! Configs existentes e mods extras mantidos intactos.", Color.LightGreen);
            if (configsNovas > 0) Log("INFO", $"{configsNovas} config(s) nova(s) adicionada(s).", Color.LightGreen);
            if (resumo != null && resumo.Gerado) Log("OK", $"net_sync.dat assinado | Hash={resumo.PackHash} | DLLs oficiais={resumo.QuantidadeDlls}.", Color.LightGreen);
        }

        private async Task HabilitarModsInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;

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
                bool guardadoNaGavetaAdm = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
                bool restaurouDaGaveta = false;
                int privadosReativados = 0;

                if (!ativoNaRaizAdm && guardadoNaGavetaAdm)
                {
                    await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));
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
                        MessageBox.Show(owner, msgJaAtivo, "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    Log("OK", $"Todos os mods{rotuloCanal} habilitados (update ignorado no Modo ADM)!", Color.LightGreen);
                    return;
                }

                await AtualizarModoAdminInternoAsync(owner, paraBeta: canalBeta, origemHabilitar: true, trocouDeCanalAgora: restaurouDaGaveta || privadosReativados > 0);
                return;
            }

            await SincronizarEstadoRemotoAsync();
            if (BloquearSeInstaladorDesatualizado()) return;

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            bool fonteDisponivel = _fonteCanalAtivo != null && _fonteCanalAtivo.Sucesso && _fonteCanalAtivo.Arquivos != null;
            bool precisaBaixar = !ativoNaRaiz && !guardadoNaGaveta;
            int divergencias = fonteDisponivel && !precisaBaixar
                ? await Task.Run(() => SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, _fonteCanalAtivo.Arquivos, manifestoLocal, false))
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
                });
                string msg = $"Os mods do NoobSupremo{rotuloCanal} já estão habilitados e na versão mais recente!";
                Log("OK", msg, Color.LightGreen);
                MessageBox.Show(owner, msg + "\n\nNenhuma alteração foi necessária.", "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await Task.Run(() =>
            {
                GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit);
                GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
            });
            Log("OK", $"Mods do NoobSupremo{rotuloCanal} HABILITADOS com sucesso!", Color.LightGreen);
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
                ? await Task.Run(() => SyncConfigService.ContarDivergenciasNoDisco(_pastaJogo, fonte.Arquivos, manifestoLocal, false))
                : -1;

            if (modpackExiste && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonte.Arquivos) && div == 0)
            {
                if (ativoNaRaiz)
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, fonte.Commit));

                string estado = ativoNaRaiz ? "habilitados" : "desabilitados (guardados)";
                Log("OK", $"Os mods{rotuloCanal} já estão na versão mais recente!", Color.LightGreen);
                var resp = MessageBox.Show(owner,
                    $"Os mods do NoobSupremo{rotuloCanal} já estão atualizados!\n\nBaixado em: {logLocal.TextoDownload}\nEstado: {estado}\n\nDeseja baixar tudo do zero e RESETAR as configurações para o padrão?",
                    "Mods já atualizados", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                if (resp != DialogResult.Yes) return;
                await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: true);
                return;
            }

            await ExecutarAtualizacaoInteligenteAsync(fonte, forcarReinstalacaoLimpa: false);
        }

        private async Task ExecutarAtualizacaoInteligenteAsync(FonteModpack fonte, bool forcarReinstalacaoLimpa)
        {
            if (fonte != null && fonte.Sucesso) _fonteCanalAtivo = fonte;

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
                            string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase) && File.Exists(caminhoDisco))
                        {
                            inalterados++;
                            SyncConfigService.GarantirConfigBaseSeAusenteEIgual(_pastaJogo, caminhoRel, shaRemoto);
                        }
                        else paraBaixar.Add(caminhoRel);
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
                    if (!arquivosRemotos.ContainsKey(par.Key)) paraRemover.Add(par.Key);
            });

            Log("INFO", $"Diferenças: {paraBaixar.Count} baixar/atualizar, {paraRemover.Count} remover, {inalterados} inalterado(s).", Color.LightSkyBlue);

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
                Log("OK", "Todos os arquivos já estão idênticos ao GitHub!", Color.LightGreen);
                return;
            }

            string pastaBackupCfg = await Task.Run(() => SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, false));
            if (!string.IsNullOrEmpty(pastaBackupCfg)) Log("BACKUP", "Backup das configs: " + Path.GetFileName(pastaBackupCfg), Color.Silver);

            int configsPreservadas = 0;
            if (paraBaixar.Count > 0 && paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    DefinirStatusOperacao(null, $"Baixando arquivo {i + 1} de {paraBaixar.Count}: {Path.GetFileName(rel)}");
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel, fonte.RepoGitHub);
                    bool preservou = await Task.Run(() => SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, bytes));
                    if (SyncConfigService.EhArquivoConfigBepInEx(rel) && preservou)
                    {
                        configsPreservadas++;
                        Log("CFG", "Config mesclada: " + Path.GetFileName(rel), Color.Cyan);
                    }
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
                    await GitHubService.ObterOuBaixarZipCommitAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind) =>
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    DefinirStatusOperacao(null, "Extraindo arquivos e preservando suas configurações...");
                    var conjunto = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);
                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;
                                string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                if (string.IsNullOrEmpty(rel) || !conjunto.Contains(rel)) continue;
                                using (var ms = new MemoryStream())
                                using (var stream = entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    if (SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, ms.ToArray()) &&
                                        SyncConfigService.EhArquivoConfigBepInEx(rel))
                                        configsPreservadas++;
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
                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, fonte.EhBeta);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosRemotos);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            await Task.Run(() => AplicarLogsAposInstalacaoOuAtualizacao());
            Log("OK", "Atualização inteligente concluída com sucesso!", Color.LightGreen);
            if (configsPreservadas > 0) Log("INFO", $"{configsPreservadas} config(s) mantiveram seus ajustes pessoais.", Color.LightGreen);
        }

        private async Task BaixarEInstalarZipCompletoAsync(FonteModpack fonte, bool forcarReinstalacaoLimpa)
        {
            var git = fonte.Commit;
            var arvoreRemota = fonte.Arquivos;
            string zipTemp = Path.Combine(Path.GetTempPath(), "repo_full_" + Guid.NewGuid().ToString("N") + ".zip");
            string pastaBaseTemp = null;
            string pastaNsTemp = null;
            int configsPreservadas = 0;

            try
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                DefinirStatusOperacao(null, "Baixando pacote atualizado do GitHub...");
                Log("INFO", $"Obtendo pacote completo do GitHub ({fonte.RepoGitHub})...", Color.LightSkyBlue);
                await GitHubService.ObterOuBaixarZipCommitAsync(git.CommitSha, fonte.RepoGitHub, zipTemp, (pct, ind) =>
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                DefinirProgresso(0, ProgressBarStyle.Marquee);
                DefinirStatusOperacao(null, "Extraindo arquivos e preservando suas configurações...");
                await Task.Run(() =>
                {
                    GameStorageService.ValidarZipDoModpack(zipTemp);
                    string pastaBackupConfigs = SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, true);
                    string pastaBaseCfg = SyncConfigService.CaminhoPastaConfigBase(_pastaJogo);
                    if (!forcarReinstalacaoLimpa && Directory.Exists(pastaBaseCfg))
                    {
                        pastaBaseTemp = Path.Combine(Path.GetTempPath(), "repo_cfgbase_" + Guid.NewGuid().ToString("N"));
                        GameStorageService.CopiarDiretorioRecursivo(pastaBaseCfg, pastaBaseTemp);
                    }

                    string pastaNsAtual = SyncConfigService.CaminhoPastaNoobSupremo(_pastaJogo);
                    if (Directory.Exists(pastaNsAtual))
                    {
                        pastaNsTemp = Path.Combine(Path.GetTempPath(), "repo_ns_" + Guid.NewGuid().ToString("N"));
                        GameStorageService.CopiarDiretorioRecursivo(pastaNsAtual, pastaNsTemp);
                    }

                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                    if (Directory.Exists(pastaBaseCfg)) GameStorageService.ExcluirDiretorioSeguro(pastaBaseCfg);

                    GameStorageService.ExtrairZipDoGitHubESalvarBase(zipTemp, _pastaJogo);

                    if (!string.IsNullOrEmpty(pastaNsTemp) && Directory.Exists(pastaNsTemp))
                    {
                        string adminTemp = Path.Combine(pastaNsTemp, AppConfig.PastaAdmin);
                        if (Directory.Exists(adminTemp))
                            GameStorageService.CopiarDiretorioRecursivo(adminTemp, SyncConfigService.CaminhoPastaAdmin(_pastaJogo));

                        string backupTemp = Path.Combine(pastaNsTemp, "ConfigBackup");
                        if (Directory.Exists(backupTemp))
                            GameStorageService.CopiarDiretorioRecursivo(backupTemp, SyncConfigService.CaminhoPastaConfigBackup(_pastaJogo));
                    }

                    if (!forcarReinstalacaoLimpa && !string.IsNullOrEmpty(pastaBackupConfigs))
                        configsPreservadas = SyncConfigService.AplicarMergePosExtracaoZip(_pastaJogo, pastaBackupConfigs, pastaBaseTemp, (t, m) => Log(t, m, Color.Cyan));

                    if (arvoreRemota != null && arvoreRemota.Count > 0)
                        SyncConfigService.SalvarManifestoLocal(_pastaJogo, arvoreRemota);

                    GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, fonte.EhBeta);
                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                        arvoreRemota ?? SyncConfigService.LerManifestoLocal(_pastaJogo));
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                await Task.Run(() => AplicarLogsAposInstalacaoOuAtualizacao());
                Log("OK", "Modpack instalado e HABILITADO com sucesso!", Color.LightGreen);
                if (configsPreservadas > 0) Log("INFO", $"{configsPreservadas} config(s) mantiveram seus ajustes pessoais.", Color.LightGreen);
            }
            finally
            {
                if (File.Exists(zipTemp)) { try { File.Delete(zipTemp); } catch { } }
                if (!string.IsNullOrEmpty(pastaBaseTemp) && Directory.Exists(pastaBaseTemp)) { try { GameStorageService.ExcluirDiretorioSeguro(pastaBaseTemp); } catch { } }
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
                }
                else if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || (GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    MessageBox.Show(owner, "Os mods do NoobSupremo já estão desabilitados!", "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (temGavetaOff)
                {
                    List<string> mantidos = await Task.Run(() => GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo));
                    Log("OK", "BepInEx ativado em modo limpo (" + string.Join(", ", mantidos) + ").", Color.LightGreen);
                }
                else
                {
                    MessageBox.Show(owner, "Nenhum mod está instalado neste PC no momento.", "Nenhum mod instalado", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(owner, "Nenhum mod está instalado neste PC no momento.\n\nUse 'Baixar / Atualizar' primeiro.", "Nenhum mod instalado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!temNaRaiz && temNaGaveta)
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold)));
            List<string> entradasConfirmadas = await Task.Run(() => SyncConfigService.LerEntradasListaPublico(_pastaJogo));

            if (entradasConfirmadas.Count == 0)
            {
                Log("AVISO", "Publico.txt está vazio. Nenhum mod está confirmado para o Modo Público.", Color.Gold);
                var resp = MessageBox.Show(owner,
                    "O arquivo Publico.txt está vazio.\n\nTudo que não estiver listado nele será movido para '" + AppConfig.PastaModsPrivados + "'.\n\nDeseja abrir o Publico.txt agora?",
                    "Lista Publico.txt vazia", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (resp == DialogResult.Yes) AbrirEditarListaPublico();
                return;
            }

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Cyan)));

            if (res.ArquivosMovidos == 0 && res.ArquivosReativados == 0)
            {
                Log("INFO", "Modo Público já está ativo.", Color.Silver);
                MessageBox.Show(owner,
                    $"O Modo Público já está ativo!\n\nApenas os {res.ArquivosMantidos} arquivo(s) confirmado(s) em Publico.txt estão em BepInEx\\plugins.",
                    "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Log("OK", $"Modo Público ATIVADO! {res.ArquivosMovidos} arquivo(s) movido(s) para {AppConfig.PastaModsPrivados}, {res.ArquivosMantidos} mantido(s) em plugins ({res.ArquivosReativados} reativado(s)).", Color.LightGreen);
        }

        private async Task DesabilitarTodosInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner)) return;

            Log("AÇÃO", "--- DESABILITAR TODOS OS MODS (JOGO ORIGINAL) ---", Color.Cyan);
            if (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo))
            {
                MessageBox.Show(owner, "Todos os mods já estão desabilitados!\n\nO R.E.P.O. já está 100% original (vanilla).", "Estado atual já é esse", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool eraNosso = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            bool eraBaseVazia = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);

            await Task.Run(() =>
            {
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                if (eraNosso || (ModoAdmin && !eraBaseVazia))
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
        }

        private async Task AplicarModoGraficoInternoAsync(IWin32Window owner, ModoGrafico alvo)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;
            if (!GraficoService.PastaPluginsExiste(_pastaJogo))
            {
                MessageBox.Show(owner,
                    "O ModPack ainda não está ativo.\n\nVá em 'Início' e clique em 'Habilitar ModPack' primeiro para liberar os perfis gráficos.",
                    "ModPack inativo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ModoGrafico atual = GraficoService.ObterModo(_pastaJogo);
            if (atual == alvo)
            {
                Log("GRÁFICO", "O modo " + GraficoService.RotuloModo(alvo) + " já está ativo.", Color.Silver);
                MessageBox.Show(owner,
                    $"O perfil gráfico {GraficoService.RotuloModo(alvo)} já está ativo no seu jogo.",
                    "Já está ativo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Log("GRÁFICO", "--- MODO GRÁFICO: " + GraficoService.RotuloModo(atual) + " -> " + GraficoService.RotuloModo(alvo) + " ---", Color.Orange);
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            ResultadoGrafico resultado = await Task.Run(() => GraficoService.Aplicar(_pastaJogo, alvo, msg => Log("GRÁFICO", msg, Color.Silver)));
            DefinirProgresso(resultado.Sucesso ? 100 : 0, ProgressBarStyle.Continuous);

            if (resultado.Sucesso) Log("OK", "Modo gráfico agora: " + GraficoService.RotuloModo(resultado.ModoFinal) + ".", Color.LightGreen);
            else
            {
                Log("ERRO", "Falha ao aplicar modo gráfico: " + resultado.Erro, Color.Salmon);
                MessageBox.Show(owner, resultado.Erro, "Não foi possível trocar o gráfico", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                Log("OK", $"net_sync.dat carimbado ({rotulo}) | Hash={resumo.PackHash} | DLLs={resumo.QuantidadeDlls}.", Color.LightGreen);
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

        private async Task PromoverBetaInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            Log("ADM", "--- PROMOVER BETA (GITHUB) -> REPO ESTÁVEL LOCAL (GIT) ---", Color.Gold);

            string pastaRepoEstavel = RepoPromotionService.ObterPastaRepoEstavelSalvaOuPadrao();
            string erroValidacao, remoteUrl;

            while (!RepoPromotionService.ValidarPastaRepoEstavel(pastaRepoEstavel, out erroValidacao, out remoteUrl))
            {
                Log("AVISO", erroValidacao, Color.Gold);
                if (MessageBox.Show(owner, erroValidacao + "\n\nDeseja selecionar manualmente a pasta do repositório Estável?",
                    "Repositório Estável não localizado", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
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
                MessageBox.Show(owner, "Erro no git pull:\n\n" + det.Trim(), "Erro Git", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var fonteBeta = await ObterFonteModpackAsync(paraBeta: true);
            if (!fonteBeta.Sucesso || fonteBeta.Arquivos == null || fonteBeta.Arquivos.Count == 0)
            {
                Log("ERRO", "Falha ao consultar Beta no GitHub: " + fonteBeta.Erro, Color.Salmon);
                return;
            }

            PlanoPromocaoBeta plano = await Task.Run(() =>
                RepoPromotionService.CalcularPlanoPromocao(pastaRepoEstavel, fonteBeta.Commit, fonteBeta.Arquivos));

            string statusGitAtual = await Task.Run(() => RepoPromotionService.ObterStatusCurtoGit(pastaRepoEstavel));
            if (plano.TotalMudancas == 0 && string.IsNullOrWhiteSpace(statusGitAtual))
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "O repositório Estável local já está 100% igual ao Beta online!", Color.LightGreen);
                MessageBox.Show(owner, "O repositório Estável já está 100% idêntico ao Beta online!", "Já sincronizado", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

            if (fazerGitPush)
            {
                DefinirProgresso(0, ProgressBarStyle.Marquee);
                string msgTitulo = string.IsNullOrWhiteSpace(tituloFinal) ? tituloSugerido : tituloFinal.Trim();
                var resGit = await Task.Run(() => RepoPromotionService.ExecutarCommitEPush(pastaRepoEstavel, plano, msgTitulo, corpoDetalhado, (t, m) => Log(t, m, Color.Cyan)));
                if (!resGit.Sucesso)
                {
                    string err = string.IsNullOrWhiteSpace(resGit.StdErr) ? resGit.StdOut : resGit.StdErr;
                    Log("ERRO", "Erro no Git: " + err.Trim(), Color.Salmon);
                    MessageBox.Show(owner, "Erro no Git:\n\n" + err.Trim(), "Erro Git", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Promoção Beta -> Estável enviada ao GitHub com sucesso!", Color.LightGreen);
                await SincronizarEstadoRemotoAsync(silencioso: true);
                MessageBox.Show(owner, "Promoção Beta -> Estável concluída e enviada para o GitHub!", "Promoção concluída", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Diff aplicado localmente em '" + pastaRepoEstavel + "' (sem commit/push).", Color.LightGreen);
            }
        }

        // ============================================================
        // SNAPSHOT UNIFICADO PARA TODAS AS INTERFACES
        // ============================================================
        public EstadoSnapshot ObterSnapshot()
        {
            bool pastaOk = !string.IsNullOrEmpty(_pastaJogo);
            bool pluginsOk = pastaOk && GraficoService.PastaPluginsExiste(_pastaJogo);
            bool canalBeta = pastaOk && GameStorageService.CanalAtualEhBeta(_pastaJogo);
            bool ativoNosso = pastaOk && GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool baseVazia = pastaOk && GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);
            bool guardadoNosso = pastaOk && GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool temBackupEstavel = pastaOk && GameStorageService.TemBackupEstavel(_pastaJogo);
            bool temBackupBeta = pastaOk && GameStorageService.TemBackupBeta(_pastaJogo);
            bool temBackupAmigo = pastaOk && GameStorageService.PastaTemModsPessoaisReais(Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo));
            bool raizTemAmigo = pastaOk && !GameStorageService.RaizTemMarcadorNosso(_pastaJogo) && !baseVazia &&
                                !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo) && GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo);

            var statusSv = (pastaOk && ModoAdmin) ? SyncConfigService.ObterStatusServidorAdmin(_pastaJogo) : new StatusServidorAdmin();
            EstadoLocal estadoTxt = pastaOk ? EstadoLocalService.Ler(_pastaJogo) : new EstadoLocal();
            ModoJogo modoJogo = ObterModoJogoAtual();
            ModoGrafico modoGrafico = pluginsOk ? GraficoService.ObterModo(_pastaJogo) : ModoGrafico.Original;
            bool dispDesempenho = pluginsOk && GraficoService.PerfilDisponivel(_pastaJogo, GraficoService.PerfilDesempenho);
            bool dispQualidade = pluginsOk && GraficoService.PerfilDisponivel(_pastaJogo, GraficoService.PerfilQualidade);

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
                MostrarAvisoMods = mostrarAvisoMods,
                TextoAvisoMods = canalBeta
                    ? (ModoBetaOuAdmin ? "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\"." : "MODS BETA DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para voltar ao Estável.")
                    : "MODS DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar.",
                ModoGraficoAtual = modoGrafico,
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
                BloquearInterface = EstaOcupado,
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
            else if (modoGrafico == ModoGrafico.Misto) s.TextoGraficoDica = "ATENÇÃO: Desempenho e Qualidade ativos juntos. Clique em um modo para corrigir.";
            else if (!dispDesempenho && !dispQualidade) s.TextoGraficoDica = "Pastas de gráfico não encontradas. Clique em 'Baixar / Atualizar'.";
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

            return s;
        }

        public async Task EnviarLogJogoAsync(IWin32Window owner)
        {
            if (EstaOcupado)
            {
                MessageBox.Show(owner, "Já existe uma operação em andamento. Aguarde concluir.", "Aguarde", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                MessageBox.Show(owner, "Selecione primeiro a pasta do R.E.P.O. em 'Pasta do Jogo'.", "Pasta não selecionada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _enviandoLog = true;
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
                }
                else
                {
                    Log("ERRO", "Falha ao enviar log do jogo: " + res.Erro, Color.Salmon);
                    MessageBox.Show(owner, "Não foi possível enviar o log do jogo:\n\n" + res.Erro, "Erro no envio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                NotificarEstado();
            }
        }

        public async Task EnviarLogInstaladorAsync(IWin32Window owner)
        {
            if (EstaOcupado)
            {
                MessageBox.Show(owner, "Já existe uma operação em andamento. Aguarde concluir.", "Aguarde", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _enviandoLog = true;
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
                    MessageBox.Show(owner, "O log do instalador está vazio no momento.", "Log vazio", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                }
                else
                {
                    Log("ERRO", "Falha ao enviar log do instalador: " + res.Erro, Color.Salmon);
                    MessageBox.Show(owner, "Não foi possível enviar o log do instalador:\n\n" + res.Erro, "Erro no envio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                NotificarEstado();
            }
        }

        public async Task EnviarEstadoAsync(IWin32Window owner)
        {
            if (EstaOcupado)
            {
                MessageBox.Show(owner, "Já existe uma operação em andamento. Aguarde concluir.", "Aguarde", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                MessageBox.Show(owner, "Selecione primeiro a pasta do R.E.P.O. em 'Pasta do Jogo'.", "Pasta não selecionada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _enviandoLog = true;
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
                }
                else
                {
                    Log("ERRO", "Falha ao enviar estado.txt: " + res.Erro, Color.Salmon);
                    MessageBox.Show(owner, "Não foi possível enviar o estado.txt:\n\n" + res.Erro, "Erro no envio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _enviandoLog = false;
                _statusEnvioLog = "";
                _tituloOperacao = "";
                _detalheOperacao = "";
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                NotificarEstado();
            }
        }

        public void SalvarEstadoManualAdmin(IWin32Window owner, string canal, string grafico, string modoServidor, bool modpackAtivo, bool baseVazia)
        {
            if (EstaOcupado) return;
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(_pastaJogo))
            {
                MessageBox.Show(owner, "Selecione a pasta do jogo antes de salvar o estado.txt.", "Sem pasta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var novo = new EstadoLocal
            {
                Canal = canal,
                Grafico = grafico,
                ModoServidor = modoServidor,
                ModpackAtivo = modpackAtivo,
                BaseVazia = baseVazia
            };

            EstadoLocalService.Salvar(_pastaJogo, novo);
            GraficoService.SalvarPreferenciaGlobal(novo.ObterModoGraficoEnum());
            EstadoLocalService.LimparMarcadoresOcultosAntigos(_pastaJogo);
            Log("ADM", $"estado.txt salvo manualmente: Canal={novo.Canal} | Grafico={novo.Grafico} | Servidor={novo.ModoServidor} | ModpackAtivo={novo.ModpackAtivo} | BaseVazia={novo.BaseVazia}", Color.LightGreen);
            NotificarEstado();
        }

        public void AbrirEstadoTxtAdmin(IWin32Window owner)
        {
            if (EstaOcupado) return;
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo))
            {
                MessageBox.Show(owner, "Selecione a pasta do jogo primeiro.", "Sem pasta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show(owner, "Não foi possível abrir estado.txt:\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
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
            if (!_instaladorDesatualizado) return false;
            if (ModoAdmin && _ignorarUpdateLauncher) return false;
            Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versão!)' primeiro.", Color.Salmon);
            return true;
        }

        private bool ValidarAmbienteAntesDeAlterar(IWin32Window owner, bool exigirJogoFechado = true)
        {
            if (BloquearSeInstaladorDesatualizado())
            {
                MessageBox.Show(owner,
                    "Seu instalador está desatualizado!\n\nClique em 'Atualizar Launcher' no menu lateral esquerdo antes de mexer nos mods.",
                    "Instalador desatualizado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                MessageBox.Show(owner,
                    "A pasta do jogo R.E.P.O. não está configurada.\n\nClique em 'Pasta do Jogo' no menu lateral e selecione a pasta onde fica o arquivo REPO.exe.",
                    "Pasta do jogo necessária", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (exigirJogoFechado && Process.GetProcessesByName("REPO").Length > 0)
            {
                Log("ERRO", "O R.E.P.O. está aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                MessageBox.Show(owner,
                    "O jogo R.E.P.O. está aberto no momento.\n\nClique em 'Fechar Jogo' no rodapé (ou feche o jogo manualmente) e tente novamente.",
                    "Feche o jogo primeiro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            NotificarEstado();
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
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return false;

            return File.Exists(LogConfigManager.GetRulesTxtPath(_pastaJogo));
        }

        public LogConfigState InspecionarLogsExtras()
        {
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return new LogConfigState();

            string configDir = LogConfigManager.GetConfigDir(_pastaJogo);
            string rulesTxt = LogConfigManager.GetRulesTxtPath(_pastaJogo);
            return LogConfigManager.InspectState(configDir, rulesTxt);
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

            var currentState = LogConfigManager.InspectState(configDir, rulesTxt);
            bool nextMode = !currentState.IsFullLogsEnabled;
            var res = LogConfigManager.ApplyLogsMode(configDir, rulesTxt, nextMode);

            Log(res.Success ? "LOGS" : "AVISO", res.Summary, res.Success ? (nextMode ? Color.Cyan : Color.LightGreen) : Color.Orange);
            foreach (string w in res.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);

            return res;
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

        private string SolicitarSenhaAcesso(IWin32Window owner)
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

                var lbl = new Label { Text = "Digite a senha de ADM ou Beta:", AutoSize = true, Location = new Point(14, 14) };
                var txt = new TextBox { Location = new Point(14, 38), Size = new Size(282, 24), UseSystemPasswordChar = true };
                var btnOk = new Button { Text = "Entrar", DialogResult = DialogResult.OK, Location = new Point(136, 78), Size = new Size(76, 28) };
                var btnCancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(220, 78), Size = new Size(76, 28) };

                dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                dlg.Shown += (s, e) => txt.Focus();
                return dlg.ShowDialog(owner) == DialogResult.OK ? txt.Text : null;
            }
        }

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
    }
}
