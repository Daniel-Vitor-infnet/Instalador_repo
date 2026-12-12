using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RepoModManager
{
    internal static class UpdatePreviewBuilder
    {
        public static string ConstruirResumo(
            string pastaJogo,
            string rotuloCanal,
            SyncPlan plano,
            Dictionary<string, string> manifestoLocal,
            Dictionary<string, InfoArquivoGrande> arquivosGrandes)
        {
            if (plano == null || plano.NadaParaAlterar)
                return "";

            var catalogo = ModCatalogService.LerCatalogoLocal(pastaJogo);
            var local = manifestoLocal ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var adicionados = new List<string>();
            var atualizados = new List<string>();
            int qtdConfigs = 0;

            foreach (string rel in plano.ParaBaixar)
            {
                if (SyncConfigService.EhItemPastaConfig(rel))
                {
                    qtdConfigs++;
                    continue;
                }

                string nome = ResolverNomeLegivel(rel, catalogo);
                if (!local.ContainsKey(rel))
                {
                    if (!adicionados.Contains(nome, StringComparer.OrdinalIgnoreCase))
                        adicionados.Add(nome);
                }
                else
                {
                    if (!atualizados.Contains(nome, StringComparer.OrdinalIgnoreCase))
                        atualizados.Add(nome);
                }
            }

            var removidos = new List<string>();
            foreach (string rel in plano.ParaRemover)
            {
                if (SyncConfigService.EhItemPastaConfig(rel)) continue;
                string nome = ResolverNomeLegivel(rel, catalogo);
                if (!removidos.Contains(nome, StringComparer.OrdinalIgnoreCase))
                    removidos.Add(nome);
            }

            int grandesBaixar = plano.PlanoGrandes != null ? plano.PlanoGrandes.ParaBaixar.Count : 0;
            long bytesGrandes = plano.PlanoGrandes != null ? plano.PlanoGrandes.ParaBaixar.Sum(g => Math.Max(0, g.Size)) : 0;

            var sb = new StringBuilder();
            sb.AppendLine($"Atualização pronta ({rotuloCanal}):");
            sb.AppendLine($"• {plano.ParaBaixar.Count} arquivo(s) baixar/atualizar  |  {plano.ParaRemover.Count} remover");
            if (grandesBaixar > 0)
            {
                double mb = bytesGrandes / (1024.0 * 1024.0);
                sb.AppendLine($"• {grandesBaixar} arquivo(s) grande(s) (~{mb.ToString("F1", CultureInfo.InvariantCulture)} MB)");
            }
            if (qtdConfigs > 0)
                sb.AppendLine($"• {qtdConfigs} arquivo(s) de config (.cfg)");

            if (adicionados.Count > 0)
                sb.AppendLine("\n+ Novos: " + FormatarListaCurta(adicionados, 5));
            if (atualizados.Count > 0)
                sb.AppendLine("~ Atualizados: " + FormatarListaCurta(atualizados, 5));
            if (removidos.Count > 0)
                sb.AppendLine("- Removidos: " + FormatarListaCurta(removidos, 4));

            return sb.ToString().Trim();
        }

        private static string ResolverNomeLegivel(string relRepo, Dictionary<string, ModCatalogEntry> catalogo)
        {
            string norm = (relRepo ?? "").Replace('\\', '/');
            string chaveMod = norm.StartsWith(AppConfig.PastaBepInEx + "/", StringComparison.OrdinalIgnoreCase)
                ? norm.Substring((AppConfig.PastaBepInEx + "/").Length)
                : norm;

            if (catalogo != null && catalogo.TryGetValue(chaveMod, out var entry) && !string.IsNullOrEmpty(entry.Nome))
                return entry.Nome;

            return Path.GetFileName(norm);
        }

        private static string FormatarListaCurta(List<string> itens, int max)
        {
            if (itens.Count <= max)
                return string.Join(", ", itens);
            return string.Join(", ", itens.Take(max)) + $" (+{itens.Count - max})";
        }
    }
}
