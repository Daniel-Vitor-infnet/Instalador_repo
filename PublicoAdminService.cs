using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RepoModManager
{
    internal sealed class ConfigPublicoSecoes
    {
        public List<string> Plugins { get; } = new List<string>();
        public List<string> Patchers { get; } = new List<string>();
        public List<string> SomentePublico { get; } = new List<string>();

        public int TotalEntradas => Plugins.Count + Patchers.Count + SomentePublico.Count;
    }

    internal static class PublicoAdminService
    {
        public static ConfigPublicoSecoes LerSecoes(string pastaJogo)
        {
            var cfg = new ConfigPublicoSecoes();
            if (string.IsNullOrEmpty(pastaJogo))
                return cfg;

            string caminho = RepoPaths.De(pastaJogo).ListaPublicoTxt;
            if (!File.Exists(caminho))
                return cfg;

            string secaoAtual = "Plugins";

            foreach (string raw in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                string linha = BepInExCfgHelper.StripBom(raw).Trim().Trim('"');
                if (string.IsNullOrEmpty(linha) || linha.StartsWith("#") || linha.StartsWith(";"))
                    continue;

                if (linha.StartsWith("[") && linha.EndsWith("]"))
                {
                    string sec = linha.Substring(1, linha.Length - 2).Trim();
                    if (sec.Equals("Patchers", StringComparison.OrdinalIgnoreCase))
                        secaoAtual = "Patchers";
                    else if (sec.Equals("SomentePublico", StringComparison.OrdinalIgnoreCase) ||
                             sec.Equals("Somente Público", StringComparison.OrdinalIgnoreCase))
                        secaoAtual = "SomentePublico";
                    else
                        secaoAtual = "Plugins";
                    continue;
                }

                string norm = linha.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
                if (string.IsNullOrEmpty(norm)) continue;

                List<string> alvo = secaoAtual == "Patchers" ? cfg.Patchers
                    : (secaoAtual == "SomentePublico" ? cfg.SomentePublico : cfg.Plugins);

                if (!alvo.Contains(norm, StringComparer.OrdinalIgnoreCase))
                    alvo.Add(norm);
            }

            return cfg;
        }

        public static void SalvarSecoes(string pastaJogo, ConfigPublicoSecoes cfg)
        {
            if (string.IsNullOrEmpty(pastaJogo) || cfg == null)
                return;

            string caminho = RepoPaths.De(pastaJogo).ListaPublicoTxt;
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var sb = new StringBuilder();
            sb.AppendLine("# Lista do Modo Público (gerenciada na aba 'Todos os Mods' — exclusivo ADM)");
            sb.AppendLine("# [Plugins] / [Patchers]: itens mantidos ativos tanto no Privado quanto no Público.");
            sb.AppendLine("# [SomentePublico]: itens ativados APENAS no Modo Público e desativados automaticamente no Privado.");
            sb.AppendLine("# Itens listados que não existirem no disco são ignorados silenciosamente.");
            sb.AppendLine();

            sb.AppendLine("[Plugins]");
            foreach (string item in cfg.Plugins.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);
            sb.AppendLine();

            sb.AppendLine("[Patchers]");
            foreach (string item in cfg.Patchers.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);
            sb.AppendLine();

            sb.AppendLine("[SomentePublico]");
            foreach (string item in cfg.SomentePublico.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);

            GameStorageService.EscreverTextoSeguro(caminho, sb.ToString());
        }

        public static bool EhEntradaSomentePublico(string caminhoRelativoDentroSecao, ConfigPublicoSecoes cfg)
        {
            if (cfg == null || cfg.SomentePublico.Count == 0 || string.IsNullOrEmpty(caminhoRelativoDentroSecao))
                return false;

            return SyncConfigService.ArquivoConfirmadoParaPublico(caminhoRelativoDentroSecao, cfg.SomentePublico);
        }

        public static ResultadoAlternanciaServidor AplicarModoPublico(string pastaJogo, Action<string, string> aoLog)
        {
            var res = new ResultadoAlternanciaServidor();
            SyncConfigService.GarantirEstruturaAdmin(pastaJogo, aoLog);

            var p = RepoPaths.De(pastaJogo);
            var cfg = LerSecoes(pastaJogo);
            res.TotalEntradasLista = cfg.TotalEntradas;

            // 1. Plugins <-> _Mods_Privados\plugins
            ProcessarRaizComLista(
                p.Plugins,
                p.ModsPrivadosPlugins,
                cfg.Plugins,
                cfg.SomentePublico,
                "plugins",
                res,
                aoLog);

            // 2. Patchers <-> _Mods_Privados\patchers
            if (Directory.Exists(p.Patchers) || Directory.Exists(p.ModsPrivadosPatchers))
            {
                ProcessarRaizComLista(
                    p.Patchers,
                    p.ModsPrivadosPatchers,
                    cfg.Patchers,
                    cfg.SomentePublico,
                    "patchers",
                    res,
                    aoLog);
            }

            // 3. Ativa itens de [SomentePublico] que estejam guardados em _Mods_Desativados ou _Mods_Privados
            int ativadosSoPub = SincronizarSomentePublico(pastaJogo, modoPublicoAtivo: true, aoLog);
            if (ativadosSoPub > 0)
            {
                res.ArquivosReativados += ativadosSoPub;
                res.ArquivosMantidos += ativadosSoPub;
            }

            GameStorageService.LimparPastasVazias(p.Plugins);
            GameStorageService.LimparPastasVazias(p.Patchers);
            GameStorageService.LimparPastasVazias(p.ModsPrivados);
            GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);
            GameStorageService.LimparPastasVazias(p.ModsDesativados);
            GameStorageService.RemoverPastaSeVazia(p.ModsDesativados);

            bool ficouPublico = SyncConfigService.ObterStatusServidorAdmin(pastaJogo).EhPublico;
            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.ModoLobbyAdm = ficouPublico ? "Publico" : "Completo";
                e.GravarModoLobbyAdm = true;
            }, incluirCamposAdmin: true);

            return res;
        }

        public static ResultadoAlternanciaServidor RestaurarModoCompleto(string pastaJogo, Action<string, string> aoLog)
        {
            var res = new ResultadoAlternanciaServidor();
            if (string.IsNullOrEmpty(pastaJogo)) return res;

            var p = RepoPaths.De(pastaJogo);

            RestaurarSubarvore(p.ModsPrivadosPlugins, p.Plugins, res, aoLog);
            RestaurarSubarvore(p.ModsPrivadosPatchers, p.Patchers, res, aoLog);

            // Desativa tudo que pertence a [SomentePublico] (nunca fica ativo no Modo Privado)
            int movidosSoPub = SincronizarSomentePublico(pastaJogo, modoPublicoAtivo: false, aoLog);
            if (movidosSoPub > 0)
                res.ArquivosMovidos += movidosSoPub;

            GameStorageService.LimparPastasVazias(p.ModsPrivados);
            GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);
            GameStorageService.LimparPastasVazias(p.ModsDesativados);
            GameStorageService.RemoverPastaSeVazia(p.ModsDesativados);

            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.ModoLobbyAdm = "Completo";
                e.GravarModoLobbyAdm = true;
            }, incluirCamposAdmin: true);

            return res;
        }

        /// <summary>
        /// Aplica a regra [SomentePublico] de forma generica (substitui o antigo hardcode de MoreShopItems.dll).
        /// Itens listados que nao existirem no disco sao ignorados silenciosamente sem erro.
        /// </summary>
        public static int SincronizarSomentePublico(string pastaJogo, bool modoPublicoAtivo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return 0;

            var cfg = LerSecoes(pastaJogo);
            if (cfg.SomentePublico.Count == 0)
                return 0;

            var p = RepoPaths.De(pastaJogo);
            int movidos = 0;

            movidos += SincronizarSecaoSomentePublico(
                p.Plugins, p.ModsDesativadosPlugins, p.ModsPrivadosPlugins,
                cfg.SomentePublico, modoPublicoAtivo, "plugins", aoLog);

            movidos += SincronizarSecaoSomentePublico(
                p.Patchers, p.ModsDesativadosPatchers, p.ModsPrivadosPatchers,
                cfg.SomentePublico, modoPublicoAtivo, "patchers", aoLog);

            if (movidos > 0)
            {
                GameStorageService.LimparPastasVazias(p.ModsDesativados);
                GameStorageService.RemoverPastaSeVazia(p.ModsDesativados);
                GameStorageService.LimparPastasVazias(p.ModsPrivados);
                GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);
            }

            return movidos;
        }

        private static int SincronizarSecaoSomentePublico(
            string dirAtivo,
            string dirDesativado,
            string dirPrivado,
            List<string> somentePublico,
            bool modoPublicoAtivo,
            string rotulo,
            Action<string, string> aoLog)
        {
            int movidos = 0;

            if (modoPublicoAtivo)
            {
                foreach (string origemBase in new[] { dirDesativado, dirPrivado })
                {
                    if (!Directory.Exists(origemBase)) continue;
                    foreach (string arq in Directory.GetFiles(origemBase, "*.*", SearchOption.AllDirectories))
                    {
                        string rel = GameStorageService.ObterCaminhoRelativo(origemBase, arq);
                        if (!SyncConfigService.ArquivoConfirmadoParaPublico(rel, somentePublico))
                            continue;

                        string destino = Path.Combine(dirAtivo, rel);
                        GameStorageService.MoverArquivoSeguro(arq, destino);
                        movidos++;
                        aoLog?.Invoke("PUB-ON", $"[SomentePublico/{rotulo}] Ativado: {rel}");
                    }
                }
            }
            else
            {
                if (!Directory.Exists(dirAtivo))
                    return 0;

                foreach (string arq in Directory.GetFiles(dirAtivo, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(dirAtivo, arq);
                    if (!SyncConfigService.ArquivoConfirmadoParaPublico(rel, somentePublico))
                        continue;

                    string destino = Path.Combine(dirDesativado, rel);
                    GameStorageService.MoverArquivoSeguro(arq, destino);
                    movidos++;
                    aoLog?.Invoke("PRIV-OFF", $"[SomentePublico/{rotulo}] Desativado no modo Privado: {rel}");
                }
            }

            return movidos;
        }

        private static void ProcessarRaizComLista(
            string pastaAtiva,
            string pastaPrivada,
            List<string> confirmados,
            List<string> somentePublico,
            string rotulo,
            ResultadoAlternanciaServidor res,
            Action<string, string> aoLog)
        {
            if (Directory.Exists(pastaAtiva))
            {
                foreach (string arq in Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(pastaAtiva, arq);
                    if (rotulo == "plugins" &&
                        rel.Replace('\\', '/').StartsWith(GraficoService.PastaGrafico + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        res.ArquivosMantidos++;
                        continue;
                    }

                    bool confirmado = SyncConfigService.ArquivoConfirmadoParaPublico(rel, confirmados) ||
                                      SyncConfigService.ArquivoConfirmadoParaPublico(rel, somentePublico);
                    if (confirmado)
                    {
                        res.ArquivosMantidos++;
                        continue;
                    }

                    string destino = Path.Combine(pastaPrivada, rel);
                    GameStorageService.MoverArquivoSeguro(arq, destino);
                    res.ArquivosMovidos++;
                    aoLog?.Invoke("PRIV-OFF", $"[{rotulo}] Movido p/ privados: {rel}");
                }
            }

            if (Directory.Exists(pastaPrivada))
            {
                foreach (string arq in Directory.GetFiles(pastaPrivada, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(pastaPrivada, arq);
                    bool confirmado = SyncConfigService.ArquivoConfirmadoParaPublico(rel, confirmados) ||
                                      SyncConfigService.ArquivoConfirmadoParaPublico(rel, somentePublico);
                    if (!confirmado)
                        continue;

                    string destino = Path.Combine(pastaAtiva, rel);
                    GameStorageService.MoverArquivoSeguro(arq, destino);
                    res.ArquivosReativados++;
                    res.ArquivosMantidos++;
                    aoLog?.Invoke("PUB-ON", $"[{rotulo}] Reativado: {rel}");
                }
            }
        }

        private static void RestaurarSubarvore(
            string origem,
            string destinoBase,
            ResultadoAlternanciaServidor res,
            Action<string, string> aoLog)
        {
            if (!Directory.Exists(origem)) return;

            string[] arquivos = Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories);
            if (arquivos.Length > 0) Directory.CreateDirectory(destinoBase);

            foreach (string arq in arquivos)
            {
                string rel = GameStorageService.ObterCaminhoRelativo(origem, arq);
                GameStorageService.MoverArquivoSeguro(arq, Path.Combine(destinoBase, rel));
                res.ArquivosMovidos++;
                aoLog?.Invoke("PRIV-ON", "Restaurado: " + rel);
            }

            GameStorageService.LimparPastasVazias(origem);
            GameStorageService.RemoverPastaSeVazia(origem);
        }
    }
}
