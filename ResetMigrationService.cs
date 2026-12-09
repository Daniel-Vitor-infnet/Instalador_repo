using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace RepoModManager
{
    internal static class ResetMigrationService
    {
        public static bool JaExecutouReset1(string pastaJogo)
        {
            if (EstadoLocalService.ObterReset1Global())
                return true;

            if (!string.IsNullOrEmpty(pastaJogo) && EstadoLocalService.Ler(pastaJogo).Reset1)
                return true;

            return false;
        }

        public static void MarcarReset1Concluido(string pastaJogo)
        {
            EstadoLocalService.SalvarReset1Global(true);

            if (!string.IsNullOrEmpty(pastaJogo) &&
                Directory.Exists(Path.Combine(pastaJogo, AppConfig.PastaBepInEx)))
            {
                EstadoLocalService.Atualizar(pastaJogo, e =>
                {
                    e.Reset1 = true;
                    e.TemChaveReset1 = true;
                });
            }
        }

        // Detecta qualquer rastro do nosso modpack (Estavel, Beta, SomenteMenu ou gavetas antigas em Vanilla)
        public static bool PossuiRastroDoNossoModpack(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return false;

            if (GameStorageService.RaizTemMarcadorNosso(pastaJogo) ||
                GameStorageService.RaizEhApenasBaseVazia(pastaJogo) ||
                Directory.Exists(SyncConfigService.CaminhoPastaNoobSupremo(pastaJogo)))
                return true;

            string[] gavetas =
            {
                Path.Combine(pastaJogo, AppConfig.PastaNossoOff),
                Path.Combine(pastaJogo, AppConfig.PastaNossoOffLegado),
                Path.Combine(pastaJogo, AppConfig.PastaBackupEstavel),
                Path.Combine(pastaJogo, AppConfig.PastaBackupBeta),
                Path.Combine(pastaJogo, AppConfig.PastaDadosInternos)
            };

            foreach (string g in gavetas)
            {
                if (Directory.Exists(g))
                    return true;
            }

            return false;
        }

        // Resgata o camerin.REPOLAST.cfg mais recente antes da limpeza (raiz ou qualquer gaveta)
        public static byte[] ResgatarCamerinCfg(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return null;

            string[] bases =
            {
                pastaJogo,
                Path.Combine(pastaJogo, AppConfig.PastaNossoOff),
                Path.Combine(pastaJogo, AppConfig.PastaNossoOffLegado),
                Path.Combine(pastaJogo, AppConfig.PastaBackupEstavel),
                Path.Combine(pastaJogo, AppConfig.PastaBackupBeta)
            };

            string melhorCaminho = null;
            DateTime melhorData = DateTime.MinValue;

            foreach (string b in bases)
            {
                string cand = Path.Combine(b, AppConfig.PastaBepInEx, "config", AppConfig.ArquivoConfigPreservadaReset);
                if (File.Exists(cand))
                {
                    DateTime dt = File.GetLastWriteTimeUtc(cand);
                    if (melhorCaminho == null || dt > melhorData)
                    {
                        melhorCaminho = cand;
                        melhorData = dt;
                    }
                }
            }

            if (string.IsNullOrEmpty(melhorCaminho))
                return null;

            try { return File.ReadAllBytes(melhorCaminho); }
            catch { return null; }
        }

        // Limpa 100% dos rastros do nosso modpack (preservando _Mods_Amigo_Backup e mods pessoais na raiz)
        public static void LimparEstruturaAntigaParaReset1(string pastaJogo, Action<string, string> aoLog)
        {
            GameStorageService.EncerrarProcessosAuxiliaresDoJogo(pastaJogo);

            // Salva preferencia grafica antes de remover a raiz
            GraficoService.GarantirPreferenciaGlobalInicializada(pastaJogo);

            // Se a raiz tiver mods pessoais reais (que NAO sao do nosso modpack), protege em _Mods_Amigo_Backup
            bool raizEhNossa = GameStorageService.RaizTemMarcadorNosso(pastaJogo) ||
                               GameStorageService.RaizEhApenasBaseVazia(pastaJogo) ||
                               Directory.Exists(SyncConfigService.CaminhoPastaNoobSupremo(pastaJogo));

            if (!raizEhNossa && GameStorageService.PastaTemAlgumItemDeMod(pastaJogo))
            {
                GameStorageService.GuardarModsDoAmigoSeExistirem(pastaJogo, m => aoLog?.Invoke("BACKUP", m));
            }
            else if (GameStorageService.PastaTemAlgumItemDeMod(pastaJogo))
            {
                GameStorageService.RemoverArquivosDeModDaRaiz(pastaJogo);
                aoLog?.Invoke("RESET", "Arquivos antigos do modpack removidos da raiz.");
            }

            // Remove todas as gavetas antigas do nosso modpack (mantendo _Mods_Amigo_Backup intacta!)
            string[] pastasApagar =
            {
                Path.Combine(pastaJogo, AppConfig.PastaNossoOff),
                Path.Combine(pastaJogo, AppConfig.PastaNossoOffLegado),
                Path.Combine(pastaJogo, AppConfig.PastaBackupEstavel),
                Path.Combine(pastaJogo, AppConfig.PastaBackupBeta),
                Path.Combine(pastaJogo, AppConfig.PastaDadosInternos)
            };

            foreach (string p in pastasApagar)
            {
                if (Directory.Exists(p))
                {
                    GameStorageService.ExcluirDiretorioSeguro(p);
                    aoLog?.Invoke("RESET", "Pasta antiga removida: " + Path.GetFileName(p));
                }
            }

            string logAntigo = Path.Combine(pastaJogo, AppConfig.ArquivoLog);
            if (File.Exists(logAntigo))
                GameStorageService.ExcluirArquivoSeguro(logAntigo);
        }
    }
}
