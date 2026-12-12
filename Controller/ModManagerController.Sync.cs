using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed partial class ModManagerController
    {
        public ModoJogo ObterModoJogoAtual()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return ModoJogo.Estavel;
            return GameStorageService.CanalAtualEhBeta(_pastaJogo) ? ModoJogo.Beta : ModoJogo.Estavel;
        }

        private void ResolverParametrosSync(
            bool ehBeta,
            InfoCommitRemoto commitCanal,
            out string commitShaSync,
            out long timestampSync,
            out string repoSync,
            out bool usouCompatEstavel)
        {
            if (ehBeta && _betaIgualEstavel && _commitEstavelRemoto != null && _commitEstavelRemoto.Sucesso)
            {
                commitShaSync = _commitEstavelRemoto.CommitSha;
                timestampSync = _commitEstavelRemoto.DataLocal.ToUniversalTime().ToUnixTimeSeconds();
                repoSync = AppConfig.GitHubRepo;
                usouCompatEstavel = true;
                return;
            }

            commitShaSync = commitCanal != null ? commitCanal.CommitSha : "";
            timestampSync = commitCanal != null ? commitCanal.DataLocal.ToUniversalTime().ToUnixTimeSeconds() : 0;
            repoSync = ehBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;
            usouCompatEstavel = false;
        }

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
                ResolverParametrosSync(ehBeta, commit, out string shaSync, out long tsSync, out string repoSync, out bool compatEstavel);
                var manifestoParaSync = (compatEstavel && _arvoreEstavelRemota != null && _arvoreEstavelRemota.Count > 0)
                    ? _arvoreEstavelRemota
                    : baseSync;
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo, shaSync, tsSync, manifestoParaSync, repoSync);
                if (compatEstavel && resumo != null && resumo.Gerado)
                    Log("SYNC", "Beta e Estável estão compatíveis — net_sync.dat assinado com PackHash do Estável (jogadores do Estável podem entrar!).", Color.LightGreen);
            }
            else
            {
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, null, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota);
            }

            GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));

            if (aplicarLogs)
                AplicarLogsAposInstalacaoOuAtualizacao();

            if (reaplicarModoPublico && ModoAdmin)
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan));

            SincronizarSomentePublicoSeAdmin();
            return resumo;
        }

        private async Task ReverterParaEstavelInternoAsync(IWin32Window owner, bool chamadoPeloBotaoEstavel)
        {
            await TrocarCanalInternoAsync(owner, paraBeta: false, chamadoAutomaticamente: chamadoPeloBotaoEstavel);
        }

        private async Task TrocarCanalInternoAsync(IWin32Window owner, bool paraBeta, bool chamadoAutomaticamente)
        {
            if (!chamadoAutomaticamente && !ModoBetaOuAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            string nomeOrigem = paraBeta ? "ESTÁVEL" : "BETA";
            string nomeDestino = paraBeta ? "BETA" : "ESTÁVEL";
            Log("VERSÃO", $"--- TROCAR VERSÃO: {nomeOrigem} -> {nomeDestino} ---", paraBeta ? Color.Plum : Color.Cyan);

            GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            ModoGrafico graficoGlobal = GraficoService.ObterPreferenciaGlobal(_pastaJogo);

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            if (!paraBeta && GameStorageService.CanalAtualEhBeta(_pastaJogo))
            {
                Log("INFO", "Verificando se há atualizações pendentes no GitHub Beta antes de trocar para Estável...", Color.Cyan);
                try
                {
                    var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta, TokenOperacaoAtual);
                    var logLocalBeta = SyncConfigService.LerLogLocal(_pastaJogo);
                    bool betaDesatualizado = commitBeta.Sucesso &&
                        !string.Equals(commitBeta.CommitSha, logLocalBeta.CommitSha, StringComparison.OrdinalIgnoreCase);

                    if (betaDesatualizado)
                    {
                        Log("UPDATE", "Beta local desatualizado. Atualizando Beta automaticamente antes da troca...", Color.Gold);
                        if (ModoAdmin)
                            await AtualizarModoAdminInternoAsync(owner, paraBeta: true, origemHabilitar: false);
                        else
                        {
                            var fonteBeta = await ObterFonteModpackAsync(true);
                            if (fonteBeta.Sucesso && fonteBeta.Arquivos != null && fonteBeta.Arquivos.Count > 0)
                                await ExecutarAtualizacaoInteligenteAsync(fonteBeta, forcarReinstalacaoLimpa: false);
                        }
                    }
                }
                catch (OperationCanceledException) { throw; }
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
                await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);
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
                    guardouOrigem = GameStorageService.ClonarCanalAtualComoBackupMantendoRaiz(_pastaJogo, ModoAdmin, out eraBetaGuardado);
                    pastaBackupOrigem = Path.Combine(_pastaJogo, eraBetaGuardado ? AppConfig.PastaBackupBeta : AppConfig.PastaBackupEstavel);
                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                    if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                        GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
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

                    if (!ModoAdmin && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                    {
                        var regrasDest = ConfigLocksAdminService.CarregarRegras(_pastaJogo);
                        ConfigLocksAdminService.CopiarSomenteChavesNeutrasEntreCanais(pastaBackupOrigem, _pastaJogo, regrasDest);
                    }
                }

                if (guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                    GameStorageService.SincronizarListasELojasEntreCanais(pastaBackupOrigem, _pastaJogo, ModoAdmin);

                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, paraBeta);
                if (ModoAdmin) SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
            });

            if (guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                Log("BACKUP", $"Versão {nomeOrigem} salva em '{Path.GetFileName(pastaBackupOrigem)}'.", Color.Silver);

            if (!fonteDestino.Sucesso || fonteDestino.Arquivos == null)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Sincronizando gráfico global ({GraficoService.RotuloModo(graficoGlobal)})...");
                await Task.Run(() => FinalizarEstadoModpack(paraBeta, null, null, null, reaplicarModoPublico: estavaPublico, aplicarLogs: true));
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", $"Backup local da versão {nomeDestino} restaurado (modo offline).", Color.LightGreen);
                RegistrarConclusao($"Versão {nomeDestino} Ativa!", $"Troca para a versão {nomeDestino} concluída com sucesso.");
                return;
            }

            if (temBackupDestino)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", "Comparando arquivos do backup local com o GitHub...");
                var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
                int divergencias = await Task.Run(() => ContarDivergenciasTotaisNoDisco(_pastaJogo, fonteDestino, manifestoLocal, ModoAdmin));
                _divergenciasDiscoAtuais = divergencias;

                bool backupJaAtualizado = divergencias == 0 &&
                                          (ModoAdmin || SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonteDestino.Arquivos));

                if (backupJaAtualizado)
                {
                    if (ModoAdmin && !paraBeta && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
                    {
                        await Task.Run(() => GameStorageService.SincronizarModsExtrasAdminEntreCanais(
                            pastaBackupOrigem, _pastaJogo, fonteDestino?.Arquivos, (t, m) => Log(t, m, Color.Cyan)));
                    }

                    DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", $"Aplicando gráfico global ({GraficoService.RotuloModo(graficoGlobal)}) e finalizando...");
                    await Task.Run(() => FinalizarEstadoModpack(
                        paraBeta, fonteDestino.Commit, fonteDestino.Arquivos, fonteDestino.Arquivos, reaplicarModoPublico: estavaPublico, aplicarLogs: true));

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

            if (ModoAdmin)
                await AtualizarModoAdminInternoAsync(owner, paraBeta, origemHabilitar: false, fontePreCarregada: fonteDestino, trocouDeCanalAgora: true);
            else
                await ExecutarAtualizacaoInteligenteAsync(fonteDestino, forcarReinstalacaoLimpa: false);

            if (ModoAdmin && !paraBeta && guardouOrigem && !string.IsNullOrEmpty(pastaBackupOrigem))
            {
                await Task.Run(() => GameStorageService.SincronizarModsExtrasAdminEntreCanais(
                    pastaBackupOrigem, _pastaJogo, fonteDestino?.Arquivos, (t, m) => Log(t, m, Color.Cyan)));
            }

            if (estavaPublico && ModoAdmin)
            {
                DefinirStatusOperacao($"Trocando para Versão {nomeDestino}", "Reaplicando Modo Público...");
                Log("ADM", "Reaplicando Modo Público na nova versão...", Color.Cyan);
                await Task.Run(() => SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (t, m) => Log(t, m, Color.Cyan)));
            }
        }

        private async Task<FonteModpack> ObterFonteModpackAsync(bool paraBeta, bool silencioso = false)
        {
            string repoAlvo = paraBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;
            string branchAlvo = paraBeta ? AppConfig.GitHubBranchBeta : AppConfig.GitHubBranch;

            if (!silencioso)
                Log("INFO", paraBeta ? "Consultando repositório BETA no GitHub..." : "Consultando repositório Estável no GitHub...", Color.LightSkyBlue);

            var commit = await GitHubService.ConsultarUltimoCommitAsync(repoAlvo, branchAlvo, TokenOperacaoAtual);
            if (!commit.Sucesso)
                return new FonteModpack { Sucesso = false, EhBeta = paraBeta, RepoGitHub = repoAlvo, Erro = commit.Erro };

            var arvore = await GitHubService.ConsultarArvoreGitHubAsync(
                commit.TreeSha,
                repoAlvo,
                permitirFallbackZip: !silencioso,
                aoAvisoFallback: msg => { if (!silencioso) Log("AVISO", msg, Color.Gold); },
                aoProgressoZip: (pct, ind) => { if (!silencioso) DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous); },
                ct: TokenOperacaoAtual);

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
                commit.CommitSha, repoAlvo, arvore.LargeFilesJsonSha, TokenOperacaoAtual);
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
            _commitEstavelRemoto = commitEstavel.Sucesso ? commitEstavel : null;
            ResultadoArvore arvoreEstavel = commitEstavel.Sucesso
                ? await GitHubService.ConsultarArvoreGitHubAsync(commitEstavel.TreeSha, AppConfig.GitHubRepo, permitirFallbackZip: false)
                : null;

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

            // Consulta leve do Beta tambem para exibir ambos no card de Versoes do Inicio (todos os perfis)
            var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
            ResultadoArvore arvoreBeta = commitBeta.Sucesso
                ? await GitHubService.ConsultarArvoreGitHubAsync(commitBeta.TreeSha, AppConfig.GitHubRepoBeta, permitirFallbackZip: false)
                : null;

            InfoCommitRemoto modpackEstavel = commitEstavel.Sucesso
                ? await GitHubService.ConsultarUltimoCommitModpackAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch, commitEstavel.CommitSha)
                : null;
            InfoCommitRemoto modpackBeta = commitBeta.Sucesso
                ? await GitHubService.ConsultarUltimoCommitModpackAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta, commitBeta.CommitSha)
                : null;

            AtualizarComparacaoEstavelVsBeta(modpackEstavel, arvoreEstavel, modpackBeta, arvoreBeta);

            var commitAtivo = canalBeta ? commitBeta : commitEstavel;
            var arvoreAtiva = canalBeta ? arvoreBeta : arvoreEstavel;
            string repoAtivo = canalBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;

            if (commitAtivo.Sucesso && arvoreAtiva != null && arvoreAtiva.Sucesso)
            {
                var grandes = await LargeFilesService.ObterManifestoRemotoAsync(commitAtivo.CommitSha, repoAtivo, arvoreAtiva.LargeFilesJsonSha);
                _fonteCanalAtivo = grandes.Sucesso
                    ? new FonteModpack
                    {
                        Sucesso = true, EhBeta = canalBeta, RepoGitHub = repoAtivo,
                        Commit = commitAtivo, Arquivos = arvoreAtiva.ArquivosMod,
                        ArquivosGrandes = grandes.Arquivos, ArvoreTruncada = arvoreAtiva.Truncada
                    }
                    : new FonteModpack
                    {
                        Sucesso = false, EhBeta = canalBeta, RepoGitHub = repoAtivo,
                        Commit = commitAtivo, Erro = grandes.Erro
                    };
            }
            else
            {
                string erro = !commitAtivo.Sucesso ? commitAtivo.Erro
                    : (arvoreAtiva != null && arvoreAtiva.AtingiuLimiteApi
                        ? "API do GitHub no limite temporário — clique em 'Baixar / Atualizar' para sincronizar no modo direto."
                        : "Não foi possível ler a lista de arquivos do GitHub.");
                _fonteCanalAtivo = new FonteModpack
                {
                    Sucesso = false, EhBeta = canalBeta, RepoGitHub = repoAtivo,
                    Commit = commitAtivo.Sucesso ? commitAtivo : null, Erro = erro
                };
                if (!silencioso) Log("AVISO", erro, Color.Gold);
            }

            string shaAtivoAgora = _fonteCanalAtivo?.Commit?.CommitSha ?? "";
            bool shaMudou = !string.Equals(shaAtivoAgora, _ultimoCommitShaAtivoChecado, StringComparison.OrdinalIgnoreCase);
            _ultimoCommitShaAtivoChecado = shaAtivoAgora;

            if (!silencioso || shaMudou || _divergenciasDiscoAtuais < 0)
                await RecalcularDivergenciasDiscoAsync();

            _ultimaVerificacaoRemotaUtc = DateTime.UtcNow;
        }

        private void AtualizarComparacaoEstavelVsBeta(
            InfoCommitRemoto commitEstavel,
            ResultadoArvore arvoreEstavel,
            InfoCommitRemoto commitBeta,
            ResultadoArvore arvoreBeta)
        {
            _commitModpackEstavel = commitEstavel;
            _commitModpackBeta = commitBeta;
            if (arvoreEstavel != null && arvoreEstavel.Sucesso && arvoreEstavel.ArquivosMod != null)
                _arvoreEstavelRemota = arvoreEstavel.ArquivosMod;

            var aval = ChannelVersionPolicy.Avaliar(commitEstavel, arvoreEstavel, commitBeta, arvoreBeta);
            _diffModsEstavelBeta = aval.DiffMods;
            _diffConfigsEstavelBeta = aval.DiffConfigs;
            _betaIgualEstavel = aval.BetaIgualEstavel;
            _estavelMaisAtualQueBeta = aval.DevePularBetaParaEstavel;
            _betaMaisAtualQueEstavel = aval.BetaMaisRecenteQueEstavel;
        }

        private async Task AvaliarRelacaoEstavelVsBetaAsync(bool silencioso = true)
        {
            var commitEstavel = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch);
            var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
            if (commitEstavel.Sucesso) _commitEstavelRemoto = commitEstavel;

            ResultadoArvore arvoreEstavel = commitEstavel.Sucesso
                ? await GitHubService.ConsultarArvoreGitHubAsync(commitEstavel.TreeSha, AppConfig.GitHubRepo, permitirFallbackZip: !silencioso)
                : null;
            ResultadoArvore arvoreBeta = commitBeta.Sucesso
                ? await GitHubService.ConsultarArvoreGitHubAsync(commitBeta.TreeSha, AppConfig.GitHubRepoBeta, permitirFallbackZip: !silencioso)
                : null;

            InfoCommitRemoto modpackEstavel = commitEstavel.Sucesso
                ? await GitHubService.ConsultarUltimoCommitModpackAsync(AppConfig.GitHubRepo, AppConfig.GitHubBranch, commitEstavel.CommitSha)
                : null;
            InfoCommitRemoto modpackBeta = commitBeta.Sucesso
                ? await GitHubService.ConsultarUltimoCommitModpackAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta, commitBeta.CommitSha)
                : null;

            AtualizarComparacaoEstavelVsBeta(modpackEstavel, arvoreEstavel, modpackBeta, arvoreBeta);
        }

        private async Task VerificarEMigrarBetaParaEstavelSeMaisAtualAsync(IWin32Window owner, bool silenciosoSeJogoAberto = false)
        {
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
                return;
            if (!GameStorageService.CanalAtualEhBeta(_pastaJogo))
                return;
            if (!_estavelMaisAtualQueBeta)
                return;

            if (ModoAdmin)
            {
                Log("INFO", "A versão Estável está igual ou mais recente que o Beta (Modo ADM permanece no canal Beta).", Color.Gold);
                return;
            }

            if (JogoEstaAbertoNoWindows() || JogoEstaAbrindo())
            {
                if (silenciosoSeJogoAberto) return;

                bool fecharEMigrar = await ConfirmarInternoAsync(
                    "Versão Estável Mais Atual",
                    "A versão Estável agora está igual ou mais atualizada que a versão Beta!\n\nO jogo R.E.P.O. está aberto no momento. Deseja fechar o jogo agora para migrar do Beta para o Estável automaticamente?",
                    txtSim: "Fechar R.E.P.O. e Migrar",
                    txtNao: "Depois",
                    alerta: true);

                if (!fecharEMigrar) return;

                foreach (Process p in Process.GetProcessesByName("REPO"))
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(2000) && !p.HasExited) { p.Kill(); p.WaitForExit(2000); }
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(_pastaJogo);
                _abrindoJogoAteUtc = DateTime.MinValue;
                await Task.Delay(400);
            }
            else
            {
                await ConfirmarInternoAsync(
                    "Versão Estável Mais Atual",
                    "A versão Estável agora está igual ou mais atualizada que a versão Beta.\n\nVamos aproveitar sua base mais recente e sincronizar apenas o que mudou no GitHub Estável.",
                    txtSim: "✓  Migrar para o Estável",
                    txtNao: null,
                    alerta: false);
            }

            await ExecutarComTravaAsync(
                () => MigrarBetaParaEstavelUsandoBaseBetaInternoAsync(owner),
                owner,
                "Migrando Beta → Estável");
        }

        private async Task MigrarBetaParaEstavelUsandoBaseBetaInternoAsync(IWin32Window owner)
        {
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true))
                return;

            Log("VERSÃO", "--- MIGRAÇÃO AUTOMÁTICA: BETA → ESTÁVEL (ESTÁVEL MAIS ATUAL) ---", Color.Cyan);
            GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, ModoAdmin, (t, m) => Log(t, m, Color.Gold)));

            DefinirStatusOperacao("Migrando Beta → Estável", "Consultando versão Estável no GitHub...");
            var fonteEstavel = await ObterFonteModpackAsync(paraBeta: false);
            if (!fonteEstavel.Sucesso || fonteEstavel.Arquivos == null || fonteEstavel.Arquivos.Count == 0)
            {
                Log("ERRO", "Não foi possível consultar a versão Estável no GitHub: " + (fonteEstavel.Erro ?? "erro desconhecido."), Color.Salmon);
                return;
            }

            _fonteCanalAtivo = fonteEstavel;
            _commitEstavelRemoto = fonteEstavel.Commit;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao("Migrando Beta → Estável", "Selecionando a base local mais recente para o Estável...");

            await Task.Run(() =>
            {
                string gavetaOff = RepoPaths.De(_pastaJogo).GavetaOff;
                if (!GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo) &&
                    GameStorageService.GavetaTemNossoModpack(gavetaOff))
                {
                    GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold));
                }

                string bkpEstavelAntigo = RepoPaths.De(_pastaJogo).BackupEstavel;
                if (ChannelVersionPolicy.BackupEstavelEhMaisRecenteQueBetaAtual(_pastaJogo))
                {
                    GameStorageService.GuardarCanalAtualNaGavetaCorreta(_pastaJogo, ModoAdmin, out _);
                    GameStorageService.RestaurarCanalCompletoDaGaveta(_pastaJogo, bkpEstavelAntigo, msg => Log("INFO", msg, Color.Gold));
                }
                else
                {
                    if (Directory.Exists(bkpEstavelAntigo))
                        GameStorageService.ExcluirDiretorioSeguro(bkpEstavelAntigo);
                    GameStorageService.ClonarCanalAtualComoBackupMantendoRaiz(_pastaJogo, ModoAdmin, out _);
                }

                GameStorageService.MarcarOuLimparBetaNaRaiz(_pastaJogo, false);
            });

            Log("INFO", "Base preparada. Verificando diferenças no GitHub Estável...", Color.LightSkyBlue);
            await ExecutarAtualizacaoInteligenteAsync(fonteEstavel, forcarReinstalacaoLimpa: false);

            _estavelMaisAtualQueBeta = false;
            _betaIgualEstavel = false;
            _avisouEstavelMaisAtualNaSessao = false;
            RegistrarConclusao(
                "Migrado para a Versão Estável!",
                "A versão Estável estava igual ou mais atualizada que o Beta.\n\nSeus arquivos foram sincronizados com o GitHub Estável.");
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
                TokenOperacaoAtual.ThrowIfCancellationRequested();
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
                    },
                    TokenOperacaoAtual);

                Log("OK", $"Arquivo grande verificado (SHA-256 OK): {item.Path}", Color.LightGreen);
            }

            if (plano.ParaRemover.Count > 0)
            {
                await Task.Run(() =>
                {
                    foreach (string relRem in plano.ParaRemover)
                        LargeFilesService.RemoverArquivoGrandeObsoleto(_pastaJogo, relRem, modoAdmin, (tag, msg) => Log(tag, msg, Color.Silver));

                    var p = RepoPaths.De(_pastaJogo);
                    GameStorageService.LimparPastasVazias(p.Plugins);
                    if (modoAdmin)
                    {
                        GameStorageService.LimparPastasVazias(p.ModsPrivados);
                        GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);
                    }
                });
            }

            await Task.Run(() => LargeFilesService.SalvarManifestoLocal(_pastaJogo, arquivosGrandes, modoAdmin));
        }

        private async Task<bool> ConfirmarPreviewAtualizacaoAsync(
            string rotuloCanal,
            SyncPlan plano,
            Dictionary<string, string> manifestoLocal,
            Dictionary<string, InfoArquivoGrande> arquivosGrandes)
        {
            if (plano == null || plano.NadaParaAlterar)
                return true;

            string resumo = await Task.Run(() =>
                UpdatePreviewBuilder.ConstruirResumo(_pastaJogo, rotuloCanal, plano, manifestoLocal, arquivosGrandes));
            if (string.IsNullOrWhiteSpace(resumo))
                return true;

            return await ConfirmarInternoAsync(
                "O que mudou nesta atualização",
                resumo,
                txtSim: "✓  Baixar e Aplicar",
                txtNao: "Cancelar",
                alerta: false);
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
            Log("ADM", $"--- SINCRONIZAR MODPACK {rotuloCanal} (MODO ADM) ---", Color.Gold);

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

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            Log("INFO", "Verificando diferenças (mods, configs e arquivos extras)...", Color.LightSkyBlue);

            SyncPlan planoAdm = await Task.Run(() => SyncEngine.CalcularPlano(
                _pastaJogo, arquivosOrigem, fonte.ArquivosGrandes, manifestoLocal, regrasTrava, rulesValidas: true, modoAdmin: true));

            Log("INFO", $"Resultado ADM ({rotuloCanal}): {planoAdm.ParaBaixar.Count} aplicar, {planoAdm.ParaRemover.Count} removido(s), {planoAdm.Inalterados} inalterado(s), {planoAdm.ConfigsPreservadas} config(s) preservada(s).", Color.LightSkyBlue);

            if (planoAdm.NadaParaAlterar && jaEstavaMarcadoNaRaiz && !restaurouDaGaveta && !trocouDeCanalAgora)
            {
                ResumoSyncAssinado resumoJaOk = await Task.Run(() => FinalizarEstadoModpack(
                    paraBeta, git, arquivosOrigem, arquivosOrigem, reaplicarModoPublico: false, aplicarLogs: true));

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string msgOk = origemHabilitar
                    ? $"Os mods ({rotuloCanal}) já estão habilitados e em dia no Modo ADM!"
                    : $"Os mods ({rotuloCanal}) já estão na versão mais recente no Modo ADM!";

                Log("OK", msgOk, Color.LightGreen);
                if (resumoJaOk != null && resumoJaOk.Gerado)
                    Log("OK", $"net_sync.dat verificado | Hash={resumoJaOk.PackHash} | DLLs oficiais={resumoJaOk.QuantidadeDlls}.", Color.LightGreen);

                RegistrarConclusao(
                    origemHabilitar ? "ModPack já habilitado" : "Mods já atualizados",
                    msgOk + "\n\nSuas configurações Admin e mods extras continuam preservados.",
                    sucesso: true);
                return;
            }

            var execAdm = await SyncEngine.AplicarPlanoAsync(
                _pastaJogo, git.CommitSha, fonte.RepoGitHub, planoAdm, regrasTrava, rulesValidas: true, modoAdmin: true,
                (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                det => DefinirStatusOperacao(null, det),
                (tag, msg) => Log(tag, msg, tag == "CFG" ? Color.Cyan : (tag == "DEL" ? Color.Silver : Color.LightSkyBlue)),
                TokenOperacaoAtual);

            await SincronizarArquivosGrandesAsync(fonte.ArquivosGrandes, modoAdmin: true);
            ResumoSyncAssinado resumo = await Task.Run(() => FinalizarEstadoModpack(
                paraBeta, git, arquivosOrigem, arquivosOrigem, reaplicarModoPublico: false, aplicarLogs: true));

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", $"Sincronização ADM ({rotuloCanal}) concluída! Configs Admin e mods extras preservados.", Color.LightGreen);
            if (execAdm.ConfigsNovas > 0) Log("INFO", $"{execAdm.ConfigsNovas} config(s) nova(s) adicionada(s).", Color.LightGreen);
            if (resumo != null && resumo.Gerado) Log("OK", $"net_sync.dat assinado | Hash={resumo.PackHash} | DLLs oficiais={resumo.QuantidadeDlls}.", Color.LightGreen);
            RegistrarConclusao($"ModPack {rotuloCanal} Sincronizado!", "Sincronização ADM concluída com sucesso.");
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
            bool guardadoNaGaveta = !string.IsNullOrEmpty(GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, fonte.EhBeta));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
            bool podeIncremental = !forcarReinstalacaoLimpa && (ativoNaRaiz || guardadoNaGaveta) && manifestoLocal.Count > 0;

            try
            {
                if (podeIncremental && !string.IsNullOrEmpty(logLocal.CommitSha) &&
                    !string.Equals(logLocal.CommitSha, git.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    var resumo = await GitHubService.ConsultarHistoricoCommitsAsync(logLocal.CommitSha, git.CommitSha, fonte.RepoGitHub, ct: TokenOperacaoAtual);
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
            catch (OperationCanceledException) { throw; }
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
                GameStorageService.GavetaTemNossoModpack(RepoPaths.De(_pastaJogo).GavetaOff))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => Log("INFO", msg, Color.Gold)));
            }

            bool rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(_pastaJogo, out var regrasComum);
            SyncPlan planoComum = await Task.Run(() => SyncEngine.CalcularPlano(
                _pastaJogo, arquivosRemotos, fonte.ArquivosGrandes, manifestoLocal, regrasComum, rulesValidas, modoAdmin: false));

            Log("INFO", $"Diferenças: {planoComum.ParaBaixar.Count} baixar/atualizar, {planoComum.ParaRemover.Count} remover, {planoComum.Inalterados} inalterado(s).", Color.LightSkyBlue);

            if (planoComum.NadaParaAlterar)
            {
                await Task.Run(() => FinalizarEstadoModpack(
                    fonte.EhBeta, git, arquivosRemotos, arquivosRemotos, reaplicarModoPublico: false, aplicarLogs: true));
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Todos os arquivos já estão idênticos ao GitHub!", Color.LightGreen);
                RegistrarConclusao("ModPack Atualizado!", "Atualização inteligente concluída com sucesso!");
                return;
            }

            string rotuloPrev = fonte.EhBeta ? "BETA" : "ESTÁVEL";
            bool confirmarPrev = await ConfirmarPreviewAtualizacaoAsync(rotuloPrev, planoComum, manifestoLocal, fonte.ArquivosGrandes);
            if (!confirmarPrev)
            {
                Log("INFO", "Atualização cancelada na pré-visualização.", Color.Gold);
                return;
            }

            await SyncEngine.AplicarPlanoAsync(
                _pastaJogo, git.CommitSha, fonte.RepoGitHub, planoComum, regrasComum, rulesValidas, modoAdmin: false,
                (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                det => DefinirStatusOperacao(null, det),
                (tag, msg) => Log(tag, msg, tag == "DEL" ? Color.Silver : Color.LightSkyBlue),
                TokenOperacaoAtual);

            await SincronizarArquivosGrandesAsync(fonte.ArquivosGrandes, modoAdmin: false);
            await Task.Run(() => FinalizarEstadoModpack(
                fonte.EhBeta, git, arquivosRemotos, arquivosRemotos, reaplicarModoPublico: false, aplicarLogs: true));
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
                }, TokenOperacaoAtual);

                TokenOperacaoAtual.ThrowIfCancellationRequested();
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

                    string gavetaOff = RepoPaths.De(_pastaJogo).GavetaOff;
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

                            string nomeArq = Path.GetFileName(relDentroNs);
                            if (relDentroNs.IndexOf(Path.DirectorySeparatorChar) < 0 &&
                                (nomeArq.Equals(AppConfig.ArquivoManifesto, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoSyncAssinado, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoLog, StringComparison.OrdinalIgnoreCase) ||
                                 nomeArq.Equals(AppConfig.ArquivoEstado, StringComparison.OrdinalIgnoreCase)))
                                continue;

                            string dest = Path.Combine(nsDest, relDentroNs);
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
                    fonte.EhBeta, git, arvoreRemota, arvoreRemota, reaplicarModoPublico: false, aplicarLogs: true));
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

        private async Task VerificarEExecutarReset1SeNecessarioAsync(IWin32Window owner)
        {
            if (ModoAdmin || string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(_pastaJogo))
                return;
            if (ResetMigrationService.JaExecutouReset1(_pastaJogo))
                return;

            if (!ResetMigrationService.PossuiRastroDoNossoModpack(_pastaJogo))
            {
                ResetMigrationService.MarcarReset1Concluido(_pastaJogo);
                return;
            }

            await ConfirmarInternoAsync(
                "Atualização Estrutural Obrigatória",
                "Nova estrutura do ModPack NoobSupremo (limpeza de sobras, shaders e otimização).\n\n" +
                "• Reinstalação limpa da versão Estável (única vez)\n" +
                "• Mantém seu Perfil Gráfico, Logs otimizados e camerin.REPOLAST.cfg\n" +
                "• Seus mods pessoais em backup continuam intactos.",
                txtSim: "✓  Iniciar Limpeza e Atualizar Agora",
                txtNao: null,
                alerta: true);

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
                            if (!p.WaitForExit(2000) && !p.HasExited) { p.Kill(); p.WaitForExit(2000); }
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
                    _pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold)));

                DefinirStatusOperacao("Atualização Estrutural", "Baixando versão limpa do ModPack Estável...");
                var fonte = await ObterFonteModpackAsync(paraBeta: false);
                if (fonte.Sucesso && fonte.Arquivos != null && fonte.Arquivos.Count > 0)
                {
                    _fonteCanalAtivo = fonte;
                    await BaixarEInstalarZipCompletoAsync(fonte, forcarReinstalacaoLimpa: false);
                    if (camerinBytes != null && camerinBytes.Length > 0)
                    {
                        string destCamerin = Path.Combine(RepoPaths.De(_pastaJogo).Config, AppConfig.ArquivoConfigPreservadaReset);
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
                        string destCamerin = Path.Combine(RepoPaths.De(_pastaJogo).Config, AppConfig.ArquivoConfigPreservadaReset);
                        GameStorageService.EscreverBytesSeguro(destCamerin, camerinBytes);
                    }
                    Log("AVISO", "Limpeza concluída, mas o GitHub não respondeu agora. Clique em 'Baixar / Atualizar' para instalar.", Color.Orange);
                }
            }, owner, "Atualização Estrutural");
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
            if (ehBeta) await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);

            ResolverParametrosSync(ehBeta, fonte.Commit, out string shaSync, out long tsSync, out string repoSync, out bool compatEstavel);
            var manifestoParaSync = (compatEstavel && _arvoreEstavelRemota != null && _arvoreEstavelRemota.Count > 0)
                ? _arvoreEstavelRemota : fonte.Arquivos;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, fonte.Arquivos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, fonte.Commit);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, shaSync, tsSync, manifestoParaSync, repoSync);
            });

            if (resumo != null && resumo.Gerado)
            {
                string extraCompat = compatEstavel ? " [COMPATÍVEL C/ ESTÁVEL]" : "";
                Log("OK", $"net_sync.dat carimbado ({rotulo}{extraCompat}) | Hash={resumo.PackHash} | DLLs={resumo.QuantidadeDlls}.", Color.LightGreen);
                RegistrarConclusao("net_sync.dat Carimbado!", $"Assinatura atualizada ({rotulo}{extraCompat}) | Hash: {resumo.PackHash}");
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

            if (ehBeta && (consultarOrigemAntes || _commitEstavelRemoto == null || _arvoreEstavelRemota == null))
                await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);

            if (_fonteCanalAtivo == null || !_fonteCanalAtivo.Sucesso || _fonteCanalAtivo.Arquivos == null)
                return false;

            var git = _fonteCanalAtivo.Commit;
            var arquivos = _fonteCanalAtivo.Arquivos;

            ResolverParametrosSync(ehBeta, git, out string shaSync, out long tsSync, out string repoSync, out bool compatEstavel);
            var manifestoParaSync = (compatEstavel && _arvoreEstavelRemota != null && _arvoreEstavelRemota.Count > 0)
                ? _arvoreEstavelRemota : arquivos;

            if (SyncConfigService.NetSyncJaEstaNoCommit(_pastaJogo, shaSync, repoSync) &&
                SyncConfigService.ModpackEstaEmDiaComArvore(SyncConfigService.LerManifestoLocal(_pastaJogo), arquivos))
                return false;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                if (!SyncConfigService.ArquivosOficiaisBatemComDiscoAdmin(_pastaJogo, arquivos)) return;
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, shaSync, tsSync, manifestoParaSync, repoSync);
            });

            if (resumo != null && resumo.Gerado)
            {
                string extraCompat = compatEstavel ? " | Compatível c/ Estável" : "";
                Log("ADM", $"net_sync.dat atualizado automaticamente ({git.CommitCurto} | Hash={resumo.PackHash}{extraCompat}).", Color.LightGreen);
                return true;
            }
            return false;
        }
    }
}
