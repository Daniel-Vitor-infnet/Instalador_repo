using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RepoModManager
{
    public enum ModoGrafico
    {
        Original,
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
        public const string PerfilDesempenho = "Desempenho";
        public const string PerfilQualidade = "Qualidade";

        public static readonly string[] Perfis = { PerfilDesempenho, PerfilQualidade };

        public static string CaminhoPastaGraficoOrigem(string pastaJogo)
            => Path.Combine(pastaJogo, AppConfig.PastaBepInEx, PastaGrafico);

        public static string CaminhoPastaPlugins(string pastaJogo)
            => Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");

        public static string CaminhoPastaGraficoAtivo(string pastaJogo)
            => Path.Combine(CaminhoPastaPlugins(pastaJogo), PastaGrafico);

        public static string CaminhoPerfilOrigem(string pastaJogo, string perfil)
            => Path.Combine(CaminhoPastaGraficoOrigem(pastaJogo), perfil);

        public static string NomePerfil(ModoGrafico modo)
            => modo == ModoGrafico.Desempenho ? PerfilDesempenho : (modo == ModoGrafico.Qualidade ? PerfilQualidade : null);

        public static string RotuloModo(ModoGrafico modo)
        {
            switch (modo)
            {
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
            return (Directory.Exists(origem) && Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories).Length > 0) ||
                   Directory.Exists(legado);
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
                return ObterModo(pastaJogoFallback);

            return ModoGrafico.Original;
        }

        public static void SalvarPreferenciaGlobal(ModoGrafico modo)
        {
            try
            {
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

            SalvarPreferenciaGlobal(ObterModo(pastaJogo));
        }

        private static ModoGrafico ParseModo(string valor)
        {
            if (string.Equals(valor, PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Desempenho;
            if (string.Equals(valor, PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Qualidade;
            return ModoGrafico.Original;
        }

        public static ModoGrafico ObterModo(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return ModoGrafico.Original;

            EstadoLocal estado = EstadoLocalService.Ler(pastaJogo);
            ModoGrafico modoTxt = estado.ObterModoGraficoEnum();

            if (modoTxt == ModoGrafico.Desempenho || modoTxt == ModoGrafico.Qualidade)
            {
                string pastaAtiva = CaminhoPastaGraficoAtivo(pastaJogo);
                if (Directory.Exists(pastaAtiva) && Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories).Length > 0)
                    return modoTxt;

                return ModoGrafico.Original;
            }

            return ModoGrafico.Original;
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

                MigrarPastasLegadas(pastaJogo);

                string perfilAlvo = NomePerfil(alvo);
                string pastaDestino = CaminhoPastaGraficoAtivo(pastaJogo);

                if (perfilAlvo != null && !PerfilDisponivel(pastaJogo, perfilAlvo))
                {
                    resultado.Erro = $"A pasta BepInEx\\{PastaGrafico}\\{perfilAlvo} não foi encontrada. Clique em 'Baixar / Atualizar'.";
                    resultado.ModoFinal = ObterModo(pastaJogo);
                    return resultado;
                }

                if (Directory.Exists(pastaDestino))
                    GameStorageService.ExcluirDiretorioSeguro(pastaDestino);

                if (perfilAlvo != null)
                {
                    string origem = CaminhoPerfilOrigem(pastaJogo, perfilAlvo);
                    GameStorageService.CopiarDiretorioRecursivo(origem, pastaDestino);
                    aoLog?.Invoke($"Copiado: BepInEx\\{PastaGrafico}\\{perfilAlvo} -> BepInEx\\plugins\\{PastaGrafico}");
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

        // Sincroniza BepInEx\plugins\grafico com a preferência global usando os arquivos/versões do canal atual.
        // Detecta qualquer DLL adicionada, removida, renomeada ou atualizada entre Estável e Beta (via SHA-1).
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
                    bool tinhaPasta = Directory.Exists(pastaAtiva);
                    if (tinhaPasta)
                        GameStorageService.ExcluirDiretorioSeguro(pastaAtiva);

                    EstadoLocalService.Atualizar(pastaJogo, e => e.Grafico = "Original");
                    if (tinhaPasta)
                        aoLog?.Invoke("Modo gráfico global ORIGINAL aplicado neste canal (arquivos gráficos removidos de plugins).");

                    resultado.ModoFinal = ModoGrafico.Original;
                    return resultado;
                }

                string perfil = NomePerfil(alvoGlobal);
                if (!PerfilDisponivel(pastaJogo, perfil))
                {
                    if (Directory.Exists(pastaAtiva))
                        GameStorageService.ExcluirDiretorioSeguro(pastaAtiva);

                    // Mantém a preferência global intacta, mas registra Original no estado.txt deste canal
                    EstadoLocalService.Atualizar(pastaJogo, e => e.Grafico = "Original");
                    aoLog?.Invoke($"Perfil global {RotuloModo(alvoGlobal)} não existe nesta versão/canal; usando ORIGINAL temporariamente.");

                    resultado.Sucesso = false;
                    resultado.ModoFinal = ModoGrafico.Original;
                    resultado.Erro = $"Perfil {perfil} indisponível neste canal.";
                    return resultado;
                }

                string origemPerfil = CaminhoPerfilOrigem(pastaJogo, perfil);
                bool estadoJaBate = EstadoLocalService.Ler(pastaJogo).ObterModoGraficoEnum() == alvoGlobal;

                if (estadoJaBate && DiretoriosSaoIdenticos(origemPerfil, pastaAtiva))
                {
                    resultado.ModoFinal = alvoGlobal;
                    return resultado;
                }

                aoLog?.Invoke($"Sincronizando modo gráfico global {RotuloModo(alvoGlobal)} com os arquivos desta versão...");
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
