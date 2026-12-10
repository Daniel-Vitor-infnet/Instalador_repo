using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RepoModManager
{
    public enum ModoGrafico
    {
        Original,
        Batata,
        Desempenho,
        Qualidade,
        Misto
    }

    public sealed class ResultadoGrafico
    {
        public bool Sucesso { get; set; }
        public ModoGrafico ModoFinal { get; set; }
        public string Erro { get; set; }
    }

    public static class GraficoService
    {
        public const string PastaGrafico = "grafico";
        public const string PerfilBatata = "Batata";
        public const string PerfilDesempenho = "Desempenho";
        public const string PerfilQualidade = "Qualidade";

        public static readonly string[] Perfis = { PerfilBatata, PerfilDesempenho, PerfilQualidade };

        public static string CaminhoPastaGraficoOrigem(string pastaJogo)
            => Path.Combine(pastaJogo, AppConfig.PastaBepInEx, PastaGrafico);

        public static string CaminhoPastaPlugins(string pastaJogo)
            => Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");

        public static string CaminhoPastaGraficoAtivo(string pastaJogo)
            => Path.Combine(CaminhoPastaPlugins(pastaJogo), PastaGrafico);

        public static string CaminhoPerfilOrigem(string pastaJogo, string perfil)
            => Path.Combine(CaminhoPastaGraficoOrigem(pastaJogo), perfil);

        public static string NomePerfil(ModoGrafico modo)
        {
            switch (modo)
            {
                case ModoGrafico.Batata: return PerfilBatata;
                case ModoGrafico.Desempenho: return PerfilDesempenho;
                case ModoGrafico.Qualidade: return PerfilQualidade;
                default: return null;
            }
        }

        public static string RotuloModo(ModoGrafico modo)
        {
            switch (modo)
            {
                case ModoGrafico.Batata: return "BATATA";
                case ModoGrafico.Desempenho: return "DESEMPENHO";
                case ModoGrafico.Qualidade: return "QUALIDADE";
                case ModoGrafico.Misto: return "MISTO";
                default: return "ORIGINAL";
            }
        }

        public static bool PastaPluginsExiste(string pastaJogo)
            => !string.IsNullOrEmpty(pastaJogo) && Directory.Exists(CaminhoPastaPlugins(pastaJogo));

        public static bool PerfilDisponivel(string pastaJogo, string perfil)
        {
            if (string.IsNullOrEmpty(pastaJogo) || string.IsNullOrEmpty(perfil)) return false;
            string origem = CaminhoPerfilOrigem(pastaJogo, perfil);
            string legado = Path.Combine(CaminhoPastaPlugins(pastaJogo), perfil);
            bool proprio = (Directory.Exists(origem) && Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories).Length > 0) ||
                           Directory.Exists(legado);
            if (proprio) return true;

            // Batata pode operar usando apenas as DLLs de Desempenho + NoobPerfomeConfig.txt
            if (string.Equals(perfil, PerfilBatata, StringComparison.OrdinalIgnoreCase))
                return PerfilDisponivel(pastaJogo, PerfilDesempenho) &&
                       File.Exists(LogConfigManager.GetPerformanceRulesTxtPath(pastaJogo));

            return false;
        }

        // ============================================================
        // PREFERÊNCIA GLOBAL (VALE PARA ESTÁVEL E BETA)
        // ============================================================
        public static ModoGrafico ObterPreferenciaGlobal(string pastaJogoFallback = null)
        {
            try
            {
                if (File.Exists(AppConfig.CaminhoModoGraficoGlobal))
                {
                    string salvo = File.ReadAllText(AppConfig.CaminhoModoGraficoGlobal, Encoding.UTF8).Trim();
                    return ParseModo(salvo);
                }
            }
            catch { }

            if (!string.IsNullOrEmpty(pastaJogoFallback))
            {
                ModoGrafico atual = ObterModo(pastaJogoFallback);
                return atual == ModoGrafico.Misto ? ModoGrafico.Original : atual;
            }

            return ModoGrafico.Original;
        }

        public static void SalvarPreferenciaGlobal(ModoGrafico modo)
        {
            try
            {
                if (modo == ModoGrafico.Misto)
                    modo = ModoGrafico.Original;

                string nome = NomePerfil(modo) ?? "Original";
                Directory.CreateDirectory(AppConfig.PastaDadosAppLocal);
                File.WriteAllText(AppConfig.CaminhoModoGraficoGlobal, nome, AppConfig.Utf8SemBom);
            }
            catch { }
        }

        public static void GarantirPreferenciaGlobalInicializada(string pastaJogo)
        {
            if (File.Exists(AppConfig.CaminhoModoGraficoGlobal))
                return;

            if (string.IsNullOrEmpty(pastaJogo) || !PastaPluginsExiste(pastaJogo))
                return;

            ModoGrafico detectado = ObterModo(pastaJogo);
            if (detectado == ModoGrafico.Misto)
            {
                ModoGrafico doEstado = EstadoLocalService.Ler(pastaJogo).ObterModoGraficoEnum();
                detectado = doEstado != ModoGrafico.Misto ? doEstado : ModoGrafico.Original;
            }

            SalvarPreferenciaGlobal(detectado);
        }

        private static ModoGrafico ParseModo(string valor)
        {
            if (string.Equals(valor, PerfilBatata, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Batata;
            if (string.Equals(valor, PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Desempenho;
            if (string.Equals(valor, PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Qualidade;
            return ModoGrafico.Original;
        }

        public static string[] PerfisCompostos(string pastaJogo, ModoGrafico modo)
            => PackManifestService.ObterPastasCompostasGrafico(pastaJogo, modo);

        public static string[] PerfisCompostos(ModoGrafico modo)
        {
            switch (modo)
            {
                case ModoGrafico.Batata: return new[] { PerfilDesempenho, PerfilBatata };
                case ModoGrafico.Desempenho: return new[] { PerfilDesempenho };
                case ModoGrafico.Qualidade: return new[] { PerfilQualidade };
                default: return new string[0];
            }
        }

        private static Dictionary<string, string> ConstruirMapaEsperado(string pastaJogo, ModoGrafico modo)
        {
            string[] perfis = PerfisCompostos(pastaJogo, modo);
            if (perfis.Length == 0)
                return null;

            // Para Batata, exige que a pasta Batata exista com arquivos (evita confundir com Desempenho puro)
            string perfilPrincipal = NomePerfil(modo);
            if (string.IsNullOrEmpty(perfilPrincipal) || !PerfilDisponivel(pastaJogo, perfilPrincipal))
                return null;

            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string perfil in perfis)
            {
                string dirOrigem = CaminhoPerfilOrigem(pastaJogo, perfil);
                if (!Directory.Exists(dirOrigem))
                    continue;

                foreach (string arq in Directory.GetFiles(dirOrigem, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(dirOrigem, arq);
                    mapa[rel] = arq; // Batata vence se houver mesmo caminho relativo que Desempenho
                }
            }

            return mapa.Count > 0 ? mapa : null;
        }

        private static bool PastaAtivaBateComModo(string pastaJogo, ModoGrafico modo, string pastaAtiva)
        {
            if (!Directory.Exists(pastaAtiva))
                return false;

            var esperado = ConstruirMapaEsperado(pastaJogo, modo);
            if (esperado == null)
                return false;

            string[] arquivosAtivos = Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories);
            if (arquivosAtivos.Length != esperado.Count)
                return false;

            var mapaAtivo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string arq in arquivosAtivos)
                mapaAtivo[GameStorageService.ObterCaminhoRelativo(pastaAtiva, arq)] = arq;

            foreach (var kv in esperado)
            {
                if (!mapaAtivo.TryGetValue(kv.Key, out string arqAtivo))
                    return false;

                var fiOrig = new FileInfo(kv.Value);
                var fiAtivo = new FileInfo(arqAtivo);
                if (fiOrig.Length != fiAtivo.Length)
                    return false;

                if (!string.Equals(
                    GameStorageService.CalcularGitBlobSha1(kv.Value),
                    GameStorageService.CalcularGitBlobSha1(arqAtivo),
                    StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        public static bool PastaAtivaConfereComModo(string pastaJogo, ModoGrafico modo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            string pastaAtiva = CaminhoPastaGraficoAtivo(pastaJogo);
            if (modo == ModoGrafico.Original)
                return !Directory.Exists(pastaAtiva) || Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories).Length == 0;
            return PastaAtivaBateComModo(pastaJogo, modo, pastaAtiva);
        }

        // Detecta o modo real no disco (inclusive se mais de um perfil estiver ativo ao mesmo tempo -> Misto)
        public static ModoGrafico ObterModo(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return ModoGrafico.Original;

            string pastaPlugins = CaminhoPastaPlugins(pastaJogo);
            bool legBat = Directory.Exists(Path.Combine(pastaPlugins, PerfilBatata));
            bool legDes = Directory.Exists(Path.Combine(pastaPlugins, PerfilDesempenho));
            bool legQua = Directory.Exists(Path.Combine(pastaPlugins, PerfilQualidade));
            int qtdLeg = (legBat ? 1 : 0) + (legDes ? 1 : 0) + (legQua ? 1 : 0);
            if (qtdLeg > 1) return ModoGrafico.Misto;

            string pastaAtiva = CaminhoPastaGraficoAtivo(pastaJogo);
            if (Directory.Exists(pastaAtiva))
            {
                bool subBat = Directory.Exists(Path.Combine(pastaAtiva, PerfilBatata));
                bool subDes = Directory.Exists(Path.Combine(pastaAtiva, PerfilDesempenho));
                bool subQua = Directory.Exists(Path.Combine(pastaAtiva, PerfilQualidade));
                if ((subBat ? 1 : 0) + (subDes ? 1 : 0) + (subQua ? 1 : 0) > 1)
                    return ModoGrafico.Misto;

                string[] arquivosAtivos = Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories);
                if (arquivosAtivos.Length > 0)
                {
                    bool bateBat = PastaAtivaBateComModo(pastaJogo, ModoGrafico.Batata, pastaAtiva);
                    bool bateDes = PastaAtivaBateComModo(pastaJogo, ModoGrafico.Desempenho, pastaAtiva);
                    bool bateQua = PastaAtivaBateComModo(pastaJogo, ModoGrafico.Qualidade, pastaAtiva);

                    int matches = (bateBat ? 1 : 0) + (bateDes ? 1 : 0) + (bateQua ? 1 : 0);
                    if (matches == 1)
                    {
                        if (bateBat) return ModoGrafico.Batata;
                        if (bateDes) return ModoGrafico.Desempenho;
                        if (bateQua) return ModoGrafico.Qualidade;
                    }

                    // Desempate seguro apenas se Batata e Desempenho estiverem momentaneamente com os mesmos arquivos
                    if (bateBat && bateDes && !bateQua)
                    {
                        ModoGrafico salvo = EstadoLocalService.Ler(pastaJogo).ObterModoGraficoEnum();
                        return salvo == ModoGrafico.Batata ? ModoGrafico.Batata : ModoGrafico.Desempenho;
                    }

                    return ModoGrafico.Misto;
                }
            }

            if (legBat) return ModoGrafico.Batata;
            if (legDes) return ModoGrafico.Desempenho;
            if (legQua) return ModoGrafico.Qualidade;

            return ModoGrafico.Original;
        }

        // Auto-fix: se detectar ambos os perfis ativos (Misto) ou divergência com o perfil escolhido,
        // limpa tudo e reaplica somente o perfil único correto.
        public static void CorrigirSeBugadoOuMisto(string pastaJogo, Action<string> aoLog)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !PastaPluginsExiste(pastaJogo))
                return;

            try
            {
                MigrarPastasLegadas(pastaJogo);

                ModoGrafico modoNoDisco = ObterModo(pastaJogo);
                EstadoLocal estado = EstadoLocalService.Ler(pastaJogo);
                ModoGrafico modoEstado = estado.ObterModoGraficoEnum();

                // Descobre qual perfil único deve prevalecer
                ModoGrafico alvo = File.Exists(AppConfig.CaminhoModoGraficoGlobal)
                    ? ObterPreferenciaGlobal(pastaJogo)
                    : (modoEstado != ModoGrafico.Misto ? modoEstado : ModoGrafico.Original);

                if (modoNoDisco == ModoGrafico.Misto || modoNoDisco != alvo)
                {
                    aoLog?.Invoke($"Corrigindo perfil gráfico ({RotuloModo(modoNoDisco)} -> {RotuloModo(alvo)}) para manter apenas 1 modo ativo...");
                    Aplicar(pastaJogo, alvo, aoLog, salvarPreferenciaGlobal: true);
                }
            }
            catch (Exception ex)
            {
                aoLog?.Invoke("Aviso ao verificar perfil gráfico: " + ex.Message);
            }
        }

        public static ResultadoGrafico Aplicar(string pastaJogo, ModoGrafico alvo, Action<string> aoLog, bool salvarPreferenciaGlobal = true)
        {
            var resultado = new ResultadoGrafico();
            try
            {
                if (string.IsNullOrEmpty(pastaJogo) || !PastaPluginsExiste(pastaJogo))
                {
                    resultado.Erro = "A pasta BepInEx\\plugins não existe. Habilite o ModPack primeiro.";
                    resultado.ModoFinal = ModoGrafico.Original;
                    return resultado;
                }

                if (alvo == ModoGrafico.Misto)
                    alvo = ModoGrafico.Original;

                MigrarPastasLegadas(pastaJogo);

                string perfilAlvo = NomePerfil(alvo);
                string pastaDestino = CaminhoPastaGraficoAtivo(pastaJogo);

                if (perfilAlvo != null && !PerfilDisponivel(pastaJogo, perfilAlvo))
                {
                    resultado.Erro = $"A pasta BepInEx\\{PastaGrafico}\\{perfilAlvo} não foi encontrada. Clique em 'Baixar / Atualizar'.";
                    resultado.ModoFinal = ObterModo(pastaJogo);
                    return resultado;
                }

                // 1) Garante remoção completa de qualquer perfil anterior ou duplicado em plugins
                LimparTodosPerfisAtivosEmPlugins(pastaJogo);

                // 2) Copia os arquivos do perfil escolhido (Batata = Desempenho + Batata)
                if (perfilAlvo != null)
                {
                    var aplicados = new List<string>();
                    Directory.CreateDirectory(pastaDestino);
                    foreach (string p in PerfisCompostos(pastaJogo, alvo))
                    {
                        string origem = CaminhoPerfilOrigem(pastaJogo, p);
                        if (Directory.Exists(origem) && Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories).Length > 0)
                        {
                            GameStorageService.CopiarDiretorioRecursivo(origem, pastaDestino);
                            aplicados.Add(p);
                        }
                    }

                    string[] dllsCopiadas = Directory.Exists(pastaDestino)
                        ? Directory.GetFiles(pastaDestino, "*.dll", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray()
                        : new string[0];
                    string resumoDlls = dllsCopiadas.Length > 0 ? $" | DLLs: {string.Join(", ", dllsCopiadas)}" : " | Nenhuma DLL encontrada!";
                    aoLog?.Invoke($"Ativado {perfilAlvo} ({string.Join(" + ", aplicados)}): BepInEx\\{PastaGrafico} -> BepInEx\\plugins\\{PastaGrafico}{resumoDlls}");
                }
                else
                {
                    aoLog?.Invoke($"Removido: BepInEx\\plugins\\{PastaGrafico} (visual Original ativo).");
                }

                EstadoLocalService.Atualizar(pastaJogo, e => e.Grafico = perfilAlvo ?? "Original");
                if (salvarPreferenciaGlobal)
                    SalvarPreferenciaGlobal(alvo);

                resultado.ModoFinal = ObterModo(pastaJogo);
                resultado.Sucesso = resultado.ModoFinal == alvo;
                if (PackManifestService.PerfilUsaPresetPerforme(pastaJogo, alvo, out _))
                {
                    var perfRes = LogConfigManager.ApplyPerformancePreset(pastaJogo, alvo);
                    if (!string.IsNullOrWhiteSpace(perfRes.Summary))
                        aoLog?.Invoke(perfRes.Summary);
                    foreach (string w in perfRes.Warnings)
                        aoLog?.Invoke("[NoobPerformeConfig] " + w);
                }
                if (!resultado.Sucesso)
                    resultado.Erro = "Estado final no disco não corresponde ao modo pedido.";
            }
            catch (Exception ex)
            {
                resultado.Erro = ex.Message;
                try { resultado.ModoFinal = ObterModo(pastaJogo); } catch { resultado.ModoFinal = ModoGrafico.Original; }
            }
            return resultado;
        }

        private static void LimparTodosPerfisAtivosEmPlugins(string pastaJogo)
        {
            string pastaAtiva = CaminhoPastaGraficoAtivo(pastaJogo);
            if (Directory.Exists(pastaAtiva))
                GameStorageService.ExcluirDiretorioSeguro(pastaAtiva);

            string pastaPlugins = CaminhoPastaPlugins(pastaJogo);
            foreach (string p in Perfis)
            {
                string leg = Path.Combine(pastaPlugins, p);
                if (Directory.Exists(leg))
                    GameStorageService.ExcluirDiretorioSeguro(leg);
            }
        }

        // Sincroniza BepInEx\plugins\grafico com a preferência global usando os arquivos/versões do canal atual.
        public static ResultadoGrafico SincronizarComPreferenciaGlobal(string pastaJogo, Action<string> aoLog)
        {
            var resultado = new ResultadoGrafico { Sucesso = true, ModoFinal = ModoGrafico.Original };
            if (string.IsNullOrEmpty(pastaJogo) || !PastaPluginsExiste(pastaJogo))
                return resultado;

            GarantirPreferenciaGlobalInicializada(pastaJogo);
            ModoGrafico alvoGlobal = ObterPreferenciaGlobal(pastaJogo);

            try
            {
                MigrarPastasLegadas(pastaJogo);
                string pastaAtiva = CaminhoPastaGraficoAtivo(pastaJogo);

                if (alvoGlobal == ModoGrafico.Original)
                {
                    bool tinhaPasta = Directory.Exists(pastaAtiva) ||
                                      Perfis.Any(p => Directory.Exists(Path.Combine(CaminhoPastaPlugins(pastaJogo), p)));
                    LimparTodosPerfisAtivosEmPlugins(pastaJogo);

                    EstadoLocalService.Atualizar(pastaJogo, e => e.Grafico = "Original");
                    if (tinhaPasta)
                        aoLog?.Invoke("Modo gráfico global ORIGINAL aplicado (arquivos gráficos removidos de plugins).");

                    resultado.ModoFinal = ModoGrafico.Original;
                    return resultado;
                }

                string perfil = NomePerfil(alvoGlobal);
                if (!PerfilDisponivel(pastaJogo, perfil))
                {
                    LimparTodosPerfisAtivosEmPlugins(pastaJogo);

                    EstadoLocalService.Atualizar(pastaJogo, e => e.Grafico = "Original");
                    aoLog?.Invoke($"Perfil global {RotuloModo(alvoGlobal)} não existe nesta versão/canal; usando ORIGINAL temporariamente.");

                    resultado.Sucesso = false;
                    resultado.ModoFinal = ModoGrafico.Original;
                    resultado.Erro = $"Perfil {perfil} indisponível neste canal.";
                    return resultado;
                }

                bool estadoJaBate = EstadoLocalService.Ler(pastaJogo).ObterModoGraficoEnum() == alvoGlobal;

                if (estadoJaBate && PastaAtivaBateComModo(pastaJogo, alvoGlobal, pastaAtiva))
                {
                    if (PackManifestService.PerfilUsaPresetPerforme(pastaJogo, alvoGlobal, out _))
                    {
                        var perfRes = LogConfigManager.ApplyPerformancePreset(pastaJogo, alvoGlobal);
                        if (perfRes.Success && perfRes.KeysUpdated > 0)
                            aoLog?.Invoke(perfRes.Summary);
                    }
                    resultado.ModoFinal = alvoGlobal;
                    return resultado;
                }

                aoLog?.Invoke($"Sincronizando modo gráfico global {RotuloModo(alvoGlobal)} (apenas 1 perfil ativo)...");
                return Aplicar(pastaJogo, alvoGlobal, aoLog, salvarPreferenciaGlobal: false);
            }
            catch (Exception ex)
            {
                resultado.Sucesso = false;
                resultado.Erro = ex.Message;
                try { resultado.ModoFinal = ObterModo(pastaJogo); } catch { resultado.ModoFinal = ModoGrafico.Original; }
                return resultado;
            }
        }

        public static void ReaplicarSeAtivo(string pastaJogo, Action<string> aoLog)
        {
            SincronizarComPreferenciaGlobal(pastaJogo, aoLog);
        }

        private static void MigrarPastasLegadas(string pastaJogo)
        {
            foreach (string p in Perfis)
            {
                string leg = Path.Combine(CaminhoPastaPlugins(pastaJogo), p);
                if (Directory.Exists(leg))
                {
                    string destOrigem = CaminhoPerfilOrigem(pastaJogo, p);
                    if (!Directory.Exists(destOrigem))
                        GameStorageService.MoverDiretorioSeguro(leg, destOrigem);
                    else
                        GameStorageService.ExcluirDiretorioSeguro(leg);
                }
            }
        }

        private static bool DiretoriosSaoIdenticos(string dirOrigem, string dirAtivo)
        {
            if (!Directory.Exists(dirOrigem) || !Directory.Exists(dirAtivo))
                return false;

            string[] arquivosOrigem = Directory.GetFiles(dirOrigem, "*.*", SearchOption.AllDirectories);
            string[] arquivosAtivos = Directory.GetFiles(dirAtivo, "*.*", SearchOption.AllDirectories);
            if (arquivosOrigem.Length != arquivosAtivos.Length)
                return false;

            var mapaAtivo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string arq in arquivosAtivos)
                mapaAtivo[GameStorageService.ObterCaminhoRelativo(dirAtivo, arq)] = arq;

            foreach (string arqOrig in arquivosOrigem)
            {
                string rel = GameStorageService.ObterCaminhoRelativo(dirOrigem, arqOrig);
                if (!mapaAtivo.TryGetValue(rel, out string arqAtivo))
                    return false;

                var fiOrig = new FileInfo(arqOrig);
                var fiAtivo = new FileInfo(arqAtivo);
                if (fiOrig.Length != fiAtivo.Length)
                    return false;

                string shaOrig = GameStorageService.CalcularGitBlobSha1(arqOrig);
                string shaAtivo = GameStorageService.CalcularGitBlobSha1(arqAtivo);
                if (!string.Equals(shaOrig, shaAtivo, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        public static string CombinarCaminhoRelativoComModoGrafico(string baseDir, string caminhoRelativoComBarras)
        {
            return Path.Combine(baseDir, caminhoRelativoComBarras.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
