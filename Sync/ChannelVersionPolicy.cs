using System;
using System.IO;

namespace RepoModManager
{
    internal sealed class AvaliacaoCanaisResult
    {
        public bool BetaIgualEstavel { get; set; }
        public bool EstavelMaisRecenteQueBeta { get; set; }
        public bool BetaMaisRecenteQueEstavel { get; set; }
        public bool DevePularBetaParaEstavel { get; set; }
        public bool PuloZeroBytes { get; set; }
        public int DiffMods { get; set; } = -1;
        public int DiffConfigs { get; set; } = -1;
    }

    /// <summary>
    /// Regras matematicas fechadas da v20 para comparacao Estavel vs Beta.
    /// Considera apenas commits de ModPack (BepInEx/ + large_files.json) e diff real de conteudo.
    /// </summary>
    internal static class ChannelVersionPolicy
    {
        public static AvaliacaoCanaisResult Avaliar(
            InfoCommitRemoto modpackEstavel,
            ResultadoArvore arvoreEstavel,
            InfoCommitRemoto modpackBeta,
            ResultadoArvore arvoreBeta)
        {
            var res = new AvaliacaoCanaisResult();

            bool arvoresOk = arvoreEstavel != null && arvoreEstavel.Sucesso &&
                             arvoreBeta != null && arvoreBeta.Sucesso;

            if (arvoresOk)
            {
                SyncConfigService.CompararArvoresMods(
                    arvoreEstavel.ArquivosMod,
                    arvoreBeta.ArquivosMod,
                    out int diffMods,
                    out int diffCfgs);

                bool largeIgual = string.Equals(
                    arvoreEstavel.LargeFilesJsonSha ?? "",
                    arvoreBeta.LargeFilesJsonSha ?? "",
                    StringComparison.OrdinalIgnoreCase);

                res.DiffMods = diffMods + (largeIgual ? 0 : 1);
                res.DiffConfigs = diffCfgs;
                res.BetaIgualEstavel = res.DiffMods == 0;
            }

            bool datasOk =
                modpackEstavel != null && modpackEstavel.Sucesso && modpackEstavel.DataConfiavel &&
                modpackBeta != null && modpackBeta.Sucesso && modpackBeta.DataConfiavel;

            if (datasOk)
            {
                DateTimeOffset dtEst = modpackEstavel.DataLocal.ToUniversalTime();
                DateTimeOffset dtBet = modpackBeta.DataLocal.ToUniversalTime();

                res.EstavelMaisRecenteQueBeta = dtEst > dtBet;
                res.BetaMaisRecenteQueEstavel = dtBet > dtEst;

                // Trava segura: pula para Estavel se Estavel for mais recente, OU se Estavel == Beta (promovido)
                bool estavelIgualOuSuperior = dtEst > dtBet || (dtEst >= dtBet && res.BetaIgualEstavel);
                res.DevePularBetaParaEstavel = estavelIgualOuSuperior;
            }
            else if (arvoresOk && res.BetaIgualEstavel && res.DiffConfigs == 0)
            {
                // Mesmo sem data confiavel, se o conteudo e 100% identico, Estavel == Beta -> pulo seguro de 0 bytes
                res.DevePularBetaParaEstavel = true;
            }

            res.PuloZeroBytes = arvoresOk && res.BetaIgualEstavel && res.DiffConfigs == 0;
            return res;
        }

        /// <summary>
        /// Escolhe a base mais recente (Backup Estavel salvo vs Beta atual) ao migrar Beta -> Estavel
        /// para minimizar o download do diff.
        /// </summary>
        public static bool BackupEstavelEhMaisRecenteQueBetaAtual(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return false;

            string bkpEstavel = RepoPaths.De(pastaJogo).BackupEstavel;
            if (!Directory.Exists(bkpEstavel) || !GameStorageService.TemBackupEstavel(pastaJogo))
                return false;

            long tsBeta = SyncConfigService.LerLogLocal(pastaJogo).CommitTimestampUtc;
            long tsEstavelBkp = SyncConfigService.LerLogLocal(bkpEstavel).CommitTimestampUtc;

            return tsEstavelBkp > 0 && tsEstavelBkp > tsBeta;
        }
    }
}
