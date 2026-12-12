using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed partial class ModManagerController
    {
        public Task HabilitarModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => HabilitarModsInternoAsync(owner), owner, "Habilitando ModPack");
        public Task VerificarEAtualizarAsync(IWin32Window owner) => ExecutarComTravaAsync(() => VerificarEAtualizarInternoAsync(owner), owner, "Atualizando ModPack");
        public Task DesabilitarApenasNoobSupremoAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarApenasNoobInternoAsync(owner), owner, ModoAdmin ? "Aplicando Modo Público" : "Desabilitando ModPack");
        public Task DesabilitarTodosModsAsync(IWin32Window owner) => ExecutarComTravaAsync(() => DesabilitarTodosInternoAsync(owner), owner, "Desabilitando Todos os Mods");
        public Task AplicarModoGraficoAsync(IWin32Window owner, ModoGrafico alvo) => ExecutarComTravaAsync(() => AplicarModoGraficoInternoAsync(owner, alvo), owner, "Aplicando Perfil Gráfico: " + GraficoService.RotuloModo(alvo));
        public Task SelecionarModoJogoAsync(IWin32Window owner, ModoJogo destino) => ExecutarComTravaAsync(() => SelecionarModoJogoInternoAsync(owner, destino), owner, destino == ModoJogo.Beta ? "Trocando para Versão BETA" : "Trocando para Versão ESTÁVEL");
        public Task CarimbarNetSyncAdminAsync(IWin32Window owner) => ExecutarComTravaAsync(() => CarimbarNetSyncInternoAsync(owner), owner, "Carimbando net_sync.dat");

        public async Task AtualizarStatusCanaisAsync()
        {
            if (EstaOcupado) return;
            try
            {
                GitHubService.InvalidarCacheCommits();
                await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);
                if (ModoAdmin && !string.IsNullOrEmpty(_pastaJogo) && File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
                    await TentarAutoCarimbarAdminAsync(consultarOrigemAntes: false);
                await RecalcularCacheDiscoAsync();
                NotificarEstado();
            }
            catch { }
        }

        public Task ExecutarReparoRapidoAsync(IWin32Window owner)
        {
            return ExecutarComTravaAsync(async () =>
            {
                if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true))
                    return;

                Log("REPARO", "--- DIAGNÓSTICO E REPARO RÁPIDO (1 CLIQUE) ---", Color.Cyan);
                DefinirStatusOperacao("Reparando Instalação", "Verificando estrutura, gráficos, logs, net_sync.dat e temporários...");
                DefinirProgresso(0, ProgressBarStyle.Marquee);

                var res = await Task.Run(() => DiagnosticsRepairService.ExecutarReparo(
                    _pastaJogo,
                    ModoAdmin,
                    _fonteCanalAtivo?.Commit,
                    _betaIgualEstavel,
                    _commitEstavelRemoto,
                    _arvoreEstavelRemota,
                    (tag, msg) => Log(tag, msg, tag == "ERRO" ? Color.Salmon : Color.LightSkyBlue)));

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                string resumo = res.GerarResumo();
                Log("OK", $"Diagnóstico concluído: {res.Corrigidos} correção(ões), {res.Avisos} aviso(s).", Color.LightGreen);
                RegistrarConclusao(
                    res.Avisos > 0 ? "Diagnóstico Concluído com Avisos" : "Diagnóstico e Reparo Concluídos!",
                    resumo,
                    sucesso: res.Avisos == 0);
            }, owner, "Diagnóstico e Reparo Rápido");
        }

        public async Task AlternarAcessoAsync(IWin32Window owner)
        {
            if (EstaOcupado) return;

            if (_acessoAtual != TipoAcesso.Nenhum)
            {
                string perfil = ModoAdmin ? "Administrador (ADM)" : "Beta Tester";
                bool betaAtivo = GameStorageService.CanalAtualEhBeta(_pastaJogo);
                string tituloSaida = ModoAdmin ? "Deslogar da conta ADM" : "Deslogar da conta Beta Tester";
                string msgSaida;

                if (ModoAdmin)
                {
                    msgSaida = betaAtivo
                        ? "Deseja encerrar apenas o login de Administrador?\n\nSeus mods continuam na versão BETA até você trocar em 'Versão e Gráficos' ou clicar em 'Baixar / Atualizar'."
                        : "Deseja encerrar a sessão de Administrador neste PC?";
                }
                else
                {
                    msgSaida = betaAtivo
                        ? "Isso encerra apenas o seu LOGIN de Beta Tester (não troca os mods do jogo automaticamente).\n\n• Seus mods continuam na versão BETA.\n• Para voltar o jogo para o ESTÁVEL, troque em 'Versão e Gráficos' antes de sair ou clique em 'Baixar / Atualizar' depois."
                        : "Isso encerra apenas o seu LOGIN de Beta Tester neste instalador.\n\nSeus mods já estão na versão Estável e não serão alterados.";
                }

                bool confirmarSaida = await ConfirmarInternoAsync(tituloSaida, msgSaida, "Deslogar conta", "Cancelar");
                if (!confirmarSaida) return;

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
                    await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);
                }, owner, "Verificando versão Beta");

                bool pastaValida = !string.IsNullOrEmpty(_pastaJogo) && File.Exists(Path.Combine(_pastaJogo, "REPO.exe"));
                if (pastaValida && !GameStorageService.CanalAtualEhBeta(_pastaJogo))
                {
                    if (_estavelMaisAtualQueBeta)
                    {
                        AvisoInterno(
                            "Acesso Beta Liberado!",
                            "Seu acesso de Beta Tester foi ativado.\n\nNo momento a versão Estável já está igual ou mais atualizada que a versão Beta, então você continuará na versão Estável até sair uma nova atualização de testes.",
                            sucesso: true);
                    }
                    else
                    {
                        bool entrarNoBeta = await ConfirmarInternoAsync(
                            "Acesso Beta Liberado!",
                            "Seu acesso de Beta Tester foi ativado com sucesso!\n\nEscolha o que deseja fazer agora:\n• Entrar na Versão BETA: salva backup do Estável e baixa apenas o que mudou no Beta.\n• Manter Versão Atual: continua no Estável (você pode trocar depois em 'Versão e Gráficos').",
                            txtSim: "Entrar na Versão BETA",
                            txtNao: "Manter Versão Atual");

                        if (entrarNoBeta)
                            await SelecionarModoJogoAsync(owner, ModoJogo.Beta);
                        else
                            Log("BETA", "Usuário optou por manter a versão Estável atual.", Color.Silver);
                    }
                }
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
                    bool jogoAbertoSel = JogoEstaAbertoNoWindows();
                    await Task.Run(() =>
                    {
                        SyncConfigService.MigrarEstruturaLegadaParaNoobSupremo(_pastaJogo, (t, m) => Log(t, m, Color.Gold));
                        AplicarCorrecaoInicialLogsSeNecessario();
                        GraficoService.GarantirPreferenciaGlobalInicializada(_pastaJogo);
                        if (!jogoAbertoSel)
                            GraficoService.CorrigirSeBugadoOuMisto(_pastaJogo, m => Log("GRÁFICO", m, Color.Orange));
                    });
                    await SincronizarEstadoRemotoAsync(silencioso: true);
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(
                        _pastaJogo, _fonteCanalAtivo?.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota));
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
                try { Process.Start(new ProcessStartInfo("ms-windows-store://downloadsandupdates") { UseShellExecute = true }); }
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
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous), TokenOperacaoAtual);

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
                catch (OperationCanceledException) { throw; }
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

        private async Task SelecionarModoJogoInternoAsync(IWin32Window owner, ModoJogo destino)
        {
            if (!ModoBetaOuAdmin)
            {
                AvisoInterno("Acesso restrito",
                    "A troca entre Versão Estável e Beta é exclusiva para contas Beta Tester ou ADM.\n\nClique em 'Acesso ADM / Beta' no topo para entrar.");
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

            if (destino == ModoJogo.Beta && !ModoAdmin)
            {
                await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);
                if (_estavelMaisAtualQueBeta)
                {
                    Log("INFO", "Troca para Beta ignorada: a versão Estável já está igual ou mais atualizada que o Beta.", Color.Gold);
                    RegistrarConclusao(
                        "Estável já está mais atual",
                        "A versão Estável já está igual ou mais atualizada que a versão Beta no momento.\n\nNão há novidades pendentes no Beta para testar agora — continue na versão Estável.",
                        sucesso: true);
                    return;
                }
            }

            await TrocarCanalInternoAsync(owner, paraBeta: destino == ModoJogo.Beta, chamadoAutomaticamente: false);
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

                if (ativoNaRaizAdm || (Directory.Exists(RepoPaths.De(_pastaJogo).BepInEx) && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    var resPriv = await Task.Run(() => SyncConfigService.RestaurarModsPrivadosAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.LightSkyBlue)));
                    privadosReativados = resPriv.ArquivosMovidos;
                    if (privadosReativados > 0)
                        Log("OK", $"{privadosReativados} arquivo(s) retornado(s) de {AppConfig.PastaModsPrivados}!", Color.LightGreen);
                }

                if (_ignorarUpdateMods)
                {
                    await Task.Run(() =>
                    {
                        string gavetaOff = RepoPaths.De(_pastaJogo).GavetaOff;
                        if (ativoNaRaizAdm && Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                        SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                        SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota);
                        GraficoService.SincronizarComPreferenciaGlobal(_pastaJogo, msg => Log("GRÁFICO", msg, Color.Orange));
                        SincronizarSomentePublicoSeAdmin();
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
                    string gavetaOff = RepoPaths.De(_pastaJogo).GavetaOff;
                    if (Directory.Exists(gavetaOff)) GameStorageService.ExcluirDiretorioSeguro(gavetaOff);
                    SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota);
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
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _fonteCanalAtivo?.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota);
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
            if (canalBeta && !ModoAdmin)
            {
                await AvaliarRelacaoEstavelVsBetaAsync(silencioso: true);
                if (_estavelMaisAtualQueBeta)
                {
                    Log("INFO", "A versão Estável está igual ou mais atual que o Beta. Migrando automaticamente para o Estável...", Color.Gold);
                    await MigrarBetaParaEstavelUsandoBaseBetaInternoAsync(owner);
                    return;
                }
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
            bool guardadoNaGaveta = !string.IsNullOrEmpty(GameStorageService.ObterPastaBackupDoCanal(_pastaJogo, canalBeta));
            bool modpackExiste = ativoNaRaiz || guardadoNaGaveta;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);

            int div = modpackExiste
                ? await Task.Run(() => ContarDivergenciasTotaisNoDisco(_pastaJogo, fonte, manifestoLocal, false))
                : -1;

            if (modpackExiste && SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, fonte.Arquivos) && div == 0)
            {
                if (ativoNaRaiz)
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, fonte.Commit, _betaIgualEstavel, _commitEstavelRemoto, _arvoreEstavelRemota));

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
            var p = RepoPaths.De(_pastaJogo);
            bool temBackupPessoal = GameStorageService.PastaTemModsPessoaisReais(p.BackupAmigo);
            bool temGavetaOff = GameStorageService.GavetaTemNossoModpack(p.GavetaOff);

            if (!nossoAtivo)
            {
                if (temBackupPessoal && (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) || GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    await Task.Run(() =>
                    {
                        if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo) || GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo))
                            GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                        GameStorageService.MoverItensDeMod(p.BackupAmigo, _pastaJogo);
                        GameStorageService.RemoverPastaSeVazia(p.BackupAmigo);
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
                    List<string> mantidos = await Task.Run(() => GameStorageService.MontarBaseBepInExSemMods(p.GavetaOff, _pastaJogo));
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
                if (Directory.Exists(p.GavetaOff)) GameStorageService.ExcluirDiretorioSeguro(p.GavetaOff);
                GameStorageService.MoverItensDeMod(_pastaJogo, p.GavetaOff);
                if (GameStorageService.PastaTemModsPessoaisReais(p.BackupAmigo))
                {
                    GameStorageService.MoverItensDeMod(p.BackupAmigo, _pastaJogo);
                    GameStorageService.RemoverPastaSeVazia(p.BackupAmigo);
                    restaurouPessoais = true;
                }
                else pluginsBase = GameStorageService.MontarBaseBepInExSemMods(p.GavetaOff, _pastaJogo);
            });

            Log("OK", restaurouPessoais
                ? "Mods do NoobSupremo DESABILITADOS! Seus mods pessoais foram restaurados."
                : "Mods do NoobSupremo DESABILITADOS! Base limpa BepInEx ativa (" + string.Join(", ", pluginsBase) + ").", Color.LightGreen);
            RegistrarConclusao("ModPack Desabilitado!", restaurouPessoais ? "Mods do NoobSupremo desabilitados e seus mods pessoais foram restaurados." : "Mods do NoobSupremo desabilitados. Base limpa do BepInEx ativa.");
        }

        private async Task DesabilitarModsPrivadosAdminInternoAsync(IWin32Window owner)
        {
            Log("ADM", "--- ATIVAR MODO PÚBLICO (VIA Publico.txt -> " + AppConfig.PastaModsPrivados + ") ---", Color.Gold);

            string gavetaOff = RepoPaths.De(_pastaJogo).GavetaOff;
            bool temNaRaiz = WorkspaceStateDetector.RaizTemModpackAtivo(_pastaJogo, modoAdmin: true);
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
                Log("AVISO", "Publico.txt está vazio. Marque os mods públicos na aba 'Todos os Mods' ou edite o Publico.txt.", Color.Gold);
                bool abrirPub = await ConfirmarInternoAsync(
                    "Lista Publico.txt vazia",
                    "O arquivo Publico.txt está vazio.\n\nMarque os mods públicos na aba 'Todos os Mods' ou abra o Publico.txt agora.",
                    "Abrir Publico.txt", "Cancelar");
                if (abrirPub)
                {
                    try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + SyncConfigService.CaminhoArquivoListaPublico(_pastaJogo) + "\"") { UseShellExecute = true }); }
                    catch { }
                }
                return;
            }

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.DesabilitarModsPrivadosAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Cyan)));

            if (res.ArquivosMovidos == 0 && res.ArquivosReativados == 0)
            {
                Log("INFO", "Modo Público já está ativo.", Color.Silver);
                RegistrarConclusao("Estado atual já é esse",
                    $"O Modo Público já está ativo!\n\nApenas os {res.ArquivosMantidos} arquivo(s) confirmado(s) em Publico.txt estão ativos.",
                    sucesso: true);
                return;
            }

            Log("OK", $"Modo Público ATIVADO! {res.ArquivosMovidos} arquivo(s) movido(s) para {AppConfig.PastaModsPrivados}, {res.ArquivosMantidos} mantido(s) ({res.ArquivosReativados} reativado(s)).", Color.LightGreen);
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
                var p = RepoPaths.De(_pastaJogo);
                if (eraNosso || (ModoAdmin && !eraBaseVazia && !GameStorageService.RaizTemApenasPastaAdmin(_pastaJogo)))
                {
                    if (ModoAdmin) SyncConfigService.RestaurarModsPrivadosAdmin(_pastaJogo, null);
                    if (Directory.Exists(p.GavetaOff)) GameStorageService.ExcluirDiretorioSeguro(p.GavetaOff);
                    GameStorageService.MoverItensDeMod(_pastaJogo, p.GavetaOff);
                }
                else if (eraBaseVazia)
                {
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
                    if (Directory.Exists(p.BackupAmigo)) GameStorageService.ExcluirDiretorioSeguro(p.BackupAmigo);
                    GameStorageService.MoverItensDeMod(_pastaJogo, p.BackupAmigo);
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

            // #30: Calculo de ObterModo fora da thread da UI
            ModoGrafico atual = await Task.Run(() => GraficoService.ObterModo(_pastaJogo));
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
                            if (!p.WaitForExit(2000) && !p.HasExited) { p.Kill(); p.WaitForExit(2000); }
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

        // ============================================================
        // ABA TODOS OS MODS + LOGS
        // ============================================================
        public List<ModItemInfo> ListarTodosMods(out bool pastaValida)
        {
            pastaValida = !string.IsNullOrEmpty(_pastaJogo) && Directory.Exists(RepoPaths.De(_pastaJogo).BepInEx);
            if (!pastaValida) return new List<ModItemInfo>();
            return ModCatalogService.EscanearTodosMods(_pastaJogo, ModoAdmin);
        }

        public async Task<bool> AlternarModAtivoAsync(IWin32Window owner, ModItemInfo item, bool ativar)
        {
            if (item == null) return false;
            if (!ativar && item.EhProtegidoNoob)
            {
                AvisoInterno("Mod Essencial Protegido",
                    $"O mod '{item.NomeExibicao}' pertence ao núcleo NoobSupremo e não pode ser desativado.");
                return false;
            }
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true))
                return false;

            bool ok = false;
            string erro = null;
            await ExecutarComTravaAsync(async () =>
            {
                DefinirStatusOperacao(ativar ? "Reativando Arquivo" : "Desativando Arquivo", item.EntradaDisco);
                ok = await Task.Run(() => ModCatalogService.AlternarModAtivo(
                    _pastaJogo, item, ativar, ModoAdmin, (t, m) => Log(t, m, ativar ? Color.LightGreen : Color.Gold), out erro));
                if (!ok && !string.IsNullOrEmpty(erro))
                {
                    Log("ERRO", erro, Color.Salmon);
                    RegistrarConclusao("Não foi possível alterar o mod", erro, sucesso: false);
                }
            }, owner, ativar ? "Reativando Arquivo" : "Desativando Arquivo");

            return ok;
        }

        public async Task<ResultadoAtualizarCatalogo> SincronizarCatalogoModsAsync(Action<string> aoStatus = null, bool silencioso = false, bool forcar = false)
        {
            if (_sincronizandoCatalogoMods)
                return new ResultadoAtualizarCatalogo { Sucesso = false, Erro = "Sincronização já em andamento." };

            if (string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(RepoPaths.De(_pastaJogo).BepInEx))
                return new ResultadoAtualizarCatalogo { Sucesso = false, Erro = "Pasta do R.E.P.O. não configurada ou sem BepInEx." };

            _sincronizandoCatalogoMods = true;
            try
            {
                if (!silencioso)
                    Log("MODS", "Atualizando lista de mods e catálogo Thunderstore...", Color.LightSkyBlue);

                var res = await ModCatalogService.AtualizarCatalogoThunderstoreAsync(_pastaJogo, ModoAdmin, aoStatus, forcar: forcar);
                if (res.Sucesso && !res.UsouCacheSemRede)
                {
                    string extraBeta = res.SalvouNoGitBeta ? " (+ repo Git Beta)" : "";
                    Log("MODS", $"Catálogo sincronizado: {res.TotalEncontradosThunderstore} Thunderstore, {res.TotalNoobExclusivos} NoobSupremo ({res.TotalEscaneados} arquivos){extraBeta}.", Color.LightGreen);
                }
                else if (!res.Sucesso && !silencioso)
                {
                    Log("AVISO", "Catálogo Thunderstore indisponível agora: " + res.Erro, Color.Gold);
                }
                return res;
            }
            finally
            {
                _sincronizandoCatalogoMods = false;
            }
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

            if (JogoEstaAbertoNoWindows() || JogoEstaAbrindo())
            {
                var errJogo = new LogConfigApplyResult { Success = false, Summary = "Feche o R.E.P.O. antes de alterar o modo de logs." };
                Log("ERRO", errJogo.Summary, Color.Salmon);
                AvisoInterno("Feche o jogo primeiro", "O jogo R.E.P.O. está aberto no momento.\n\nClique em 'Fechar R.E.P.O.' no rodapé e tente novamente.");
                return errJogo;
            }

            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo))
            {
                var err = new LogConfigApplyResult { Success = false, Summary = "Pasta do R.E.P.O. não selecionada ou não encontrada." };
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
                _ = RecalcularCacheDiscoAsync().ContinueWith(_ => NotificarEstado());
            }

            Log(res.Success ? "LOGS" : "AVISO", res.Summary, res.Success ? (nextMode ? Color.Cyan : Color.LightGreen) : Color.Orange);
            foreach (string w in res.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);

            return res;
        }

        private void AplicarCorrecaoInicialLogsSeNecessario()
        {
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo)) return;
            if (Process.GetProcessesByName("REPO").Length > 0) return;

            EstadoLocal estado = EstadoLocalService.Ler(_pastaJogo);
            if (estado.TemChaveLogsCompletos) return;
            if (!File.Exists(LogConfigManager.GetRulesTxtPath(_pastaJogo))) return;

            var res = LogConfigManager.ApplyAfterInstallOrUpdate(_pastaJogo);
            Log(res.Success ? "LOGS" : "INFO", "[Correção inicial] " + res.Summary, res.Success ? Color.LightSkyBlue : Color.Silver);
            foreach (string w in res.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);
        }

        private void AplicarLogsAposInstalacaoOuAtualizacao()
        {
            if (string.IsNullOrWhiteSpace(_pastaJogo) || !Directory.Exists(_pastaJogo)) return;
            var logInitRes = LogConfigManager.ApplyAfterInstallOrUpdate(_pastaJogo);
            Log(logInitRes.Success ? "LOGS" : "INFO", logInitRes.Summary, logInitRes.Success ? Color.LightSkyBlue : Color.Silver);
            foreach (string w in logInitRes.Warnings)
                Log("AVISO", "[LogsConfig] " + w, Color.Orange);
        }

        // #17: Helper unificado de envio de logs (elimina 3 blocos duplicados)
        private async Task EnviarLogComTravaAsync(
            string tituloOp,
            string statusInicial,
            string tagLog,
            string nomeAlvoErro,
            bool exigirPasta,
            Func<Action<string>, Task<ResultadoUploadLog>> executarEnvio,
            Action<ResultadoUploadLog> logSucessoCustom = null)
        {
            if (EstaOcupado || _aguardandoConfirmacao)
            {
                AvisoInterno("Aguarde",
                    _aguardandoConfirmacao
                        ? "Confirme o aviso de conclusão na tela antes de iniciar outra ação."
                        : "Já existe uma operação em andamento. Aguarde concluir.");
                return;
            }
            if (exigirPasta && string.IsNullOrEmpty(_pastaJogo))
            {
                AvisoInterno("Pasta não selecionada", "Selecione primeiro a pasta do R.E.P.O. em 'Pasta do Jogo'.");
                return;
            }

            _enviandoLog = true;
            _mostrarConclusaoAoFinalizar = false;
            _conclusaoTitulo = "";
            _conclusaoResumo = "";
            _conclusaoSucesso = true;
            _tituloOperacao = tituloOp;
            _statusEnvioLog = statusInicial;
            _detalheOperacao = statusInicial;
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            NotificarEstado();

            try
            {
                var res = await executarEnvio(msg =>
                {
                    _statusEnvioLog = msg;
                    _detalheOperacao = msg;
                    NotificarEstado();
                });

                if (res == null)
                    return;

                if (res.Sucesso)
                {
                    try { Clipboard.SetText(res.Url); } catch { }
                    if (logSucessoCustom != null) logSucessoCustom(res);
                    else Log(tagLog, $"{nomeAlvoErro} enviado e copiado para o Ctrl+V: {res.Url}", Color.LightGreen);

                    RegistrarConclusao("Enviado e Copiado!", "Link gerado e copiado automaticamente para o Ctrl+V:\n" + res.Url);
                }
                else
                {
                    Log("ERRO", $"Falha ao enviar {nomeAlvoErro}: {res.Erro}", Color.Salmon);
                    RegistrarConclusao("Erro no envio", $"Não foi possível enviar {nomeAlvoErro}:\n\n{res.Erro}", sucesso: false);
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

        public Task EnviarLogJogoAsync(IWin32Window owner)
        {
            return EnviarLogComTravaAsync(
                "Enviando Log do Jogo",
                "Preparando log do jogo...",
                "LOG",
                "o log do jogo",
                exigirPasta: true,
                aoStatus => LogUploadService.EnviarLogDoJogoAsync(_pastaJogo, aoStatus),
                res =>
                {
                    Log("LOG", $"Log do jogo enviado ({res.LinhasOriginais} -> {res.LinhasFinais} linhas, {res.LinhasSpamCompactadas} spam filtradas)!", Color.LightGreen);
                    Log("LINK", "Copiado para o Ctrl+V: " + res.Url, Color.Cyan);
                });
        }

        public Task EnviarLogInstaladorAsync(IWin32Window owner)
        {
            return EnviarLogComTravaAsync(
                "Enviando Log do Instalador",
                "Transcrevendo log do instalador...",
                "LOG",
                "o log do instalador",
                exigirPasta: false,
                async aoStatus =>
                {
                    var sb = new StringBuilder();
                    foreach (var e in ObterHistoricoLogs())
                        sb.AppendLine($"[{e.Hora}] [{e.Tipo}] {e.Mensagem}");

                    if (sb.Length == 0)
                    {
                        Log("AVISO", "O log do instalador está vazio.", Color.Gold);
                        RegistrarConclusao("Log vazio", "O log do instalador está vazio no momento.", sucesso: false);
                        return null;
                    }

                    return await LogUploadService.EnviarTextoLogAsync(sb.ToString(), aoStatus);
                });
        }

        public Task EnviarEstadoAsync(IWin32Window owner)
        {
            return EnviarLogComTravaAsync(
                "Enviando estado.txt",
                "Coletando estado.txt...",
                "ESTADO",
                "o estado.txt",
                exigirPasta: true,
                aoStatus => LogUploadService.EnviarEstadoAsync(_pastaJogo, aoStatus));
        }
    }
}
