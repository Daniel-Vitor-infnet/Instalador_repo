using System;
using System.IO;

namespace RepoModManager
{
    internal sealed class RepoPaths
    {
        public string Root { get; }

        public RepoPaths(string pastaBase)
        {
            Root = pastaBase ?? "";
        }

        public static RepoPaths De(string pastaBase) => new RepoPaths(pastaBase);

        // Pastas principais
        public string BepInEx => Path.Combine(Root, AppConfig.PastaBepInEx);
        public string Plugins => Path.Combine(BepInEx, "plugins");
        public string Patchers => Path.Combine(BepInEx, "patchers");
        public string Config => Path.Combine(BepInEx, "config");
        public string Cache => Path.Combine(BepInEx, "cache");
        public string GraficoOrigem => Path.Combine(BepInEx, GraficoService.PastaGrafico);
        public string GraficoAtivo => Path.Combine(Plugins, GraficoService.PastaGrafico);

        // Central NoobSupremo (tudo organizado aqui dentro)
        public string NoobSupremo => Path.Combine(BepInEx, AppConfig.PastaNoobSupremo);
        public string NoobLogDir => Path.Combine(NoobSupremo, AppConfig.PastaNoobLog);
        public string NoobPerformeDir => Path.Combine(NoobSupremo, AppConfig.PastaNoobPerforme);
        public string AdminDir => Path.Combine(NoobSupremo, AppConfig.PastaAdmin);

        // Arquivos gerenciados dentro de BepInEx\NoobSupremo
        public string PackManifestJson => Path.Combine(NoobSupremo, AppConfig.ArquivoPackManifest);
        public string ModsCatalogJson => Path.Combine(NoobSupremo, AppConfig.ArquivoCatalogoMods);
        public string DisabledModsTxt => Path.Combine(NoobSupremo, AppConfig.ArquivoModsDesativados);
        public string EstadoTxt => Path.Combine(NoobSupremo, AppConfig.ArquivoEstado);
        public string ManifestoTxt => Path.Combine(NoobSupremo, AppConfig.ArquivoManifesto);
        public string LargeManifestoTxt => Path.Combine(NoobSupremo, AppConfig.ArquivoManifestoGrandesLocal);
        public string ModpackLogTxt => Path.Combine(NoobSupremo, AppConfig.ArquivoLog);
        public string NetSyncDat => Path.Combine(NoobSupremo, AppConfig.ArquivoSyncAssinado);
        public string NetSyncDatLegado => Path.Combine(Cache, AppConfig.ArquivoSyncAssinado);
        public string NetRulesDat => Path.Combine(NoobSupremo, AppConfig.ArquivoNetRules);
        public string LogsConfigTxt => Path.Combine(NoobLogDir, AppConfig.ArquivoLogsConfig);
        public string NoobPerformeConfigTxt => Path.Combine(NoobPerformeDir, AppConfig.ArquivoNoobPerformeConfig);
        public string NoobPerformeConfigLegadoTxt => Path.Combine(NoobPerformeDir, AppConfig.ArquivoNoobPerformeConfigLegado);

        // Arquivos exclusivos do ADM dentro de BepInEx\NoobSupremo\Admin
        public string WhitelistHostCfg => Path.Combine(AdminDir, AppConfig.ArquivoWhitelistHost);
        public string WhitelistHostLegadoCfg => Path.Combine(BepInEx, AppConfig.PastaAdmin, AppConfig.ArquivoWhitelistHost);
        public string ListaPublicoTxt => Path.Combine(AdminDir, AppConfig.ArquivoListaPublico);

        // Gavetas na raiz do jogo
        public string GavetaOff => Path.Combine(Root, AppConfig.PastaNossoOff);
        public string GavetaOffLegado => Path.Combine(Root, AppConfig.PastaNossoOffLegado);
        public string BackupAmigo => Path.Combine(Root, AppConfig.PastaBackupAmigo);
        public string BackupEstavel => Path.Combine(Root, AppConfig.PastaBackupEstavel);
        public string BackupBeta => Path.Combine(Root, AppConfig.PastaBackupBeta);
        public string ModsPrivados => Path.Combine(Root, AppConfig.PastaModsPrivados);
        public string ModsPrivadosPlugins => Path.Combine(ModsPrivados, "plugins");
        public string ModsPrivadosPatchers => Path.Combine(ModsPrivados, "patchers");
        public string ModsDesativados => Path.Combine(Root, AppConfig.PastaModsDesativados);
        public string ModsDesativadosPlugins => Path.Combine(ModsDesativados, "plugins");
        public string ModsDesativadosPatchers => Path.Combine(ModsDesativados, "patchers");
        public string LargeFilesJson => Path.Combine(Root, AppConfig.ArquivoManifestoGrandes);

        // Legados (mantidos apenas ate a conclusao da Fase 2)
        public string DadosInternosLegado => Path.Combine(Root, AppConfig.PastaDadosInternos);
        public string AdminLegado => Path.Combine(BepInEx, AppConfig.PastaAdmin);
        public string CheckPublicPrivadoLegado => Path.Combine(AdminLegado, AppConfig.PastaCheckPublic, AppConfig.PastaCheckPublicPrivado);

        public string GraficoPerfilOrigem(string perfil) => Path.Combine(GraficoOrigem, perfil);

        public string ResolverNoobPerformeConfigTxt()
        {
            if (File.Exists(NoobPerformeConfigTxt))
                return NoobPerformeConfigTxt;
            if (File.Exists(NoobPerformeConfigLegadoTxt))
                return NoobPerformeConfigLegadoTxt;
            return NoobPerformeConfigTxt;
        }

        public string CombinarRelativo(string caminhoRelativoComBarras)
        {
            return Path.Combine(Root, (caminhoRelativoComBarras ?? "").Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
