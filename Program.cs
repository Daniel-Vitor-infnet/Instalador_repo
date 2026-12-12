using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RepoModManager
{
    internal static class Program
    {
        private const string MutexInstanciaUnica = "Local\\RepoModManager_NoobSupremo_SingleInstance";
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [STAThread]
        private static void Main(string[] args)
        {
            bool ehPosUpdate = args != null && Array.Exists(
                args,
                a => string.Equals(a, "--limpar-antigo", StringComparison.OrdinalIgnoreCase));

            using (var mutex = new Mutex(false, MutexInstanciaUnica))
            {
                bool adquiriu = false;
                try
                {
                    // No reinício pós auto-update espera até 4,5s o .exe antigo encerrar
                    adquiriu = mutex.WaitOne(ehPosUpdate ? 4500 : 0, false);
                }
                catch (AbandonedMutexException)
                {
                    adquiriu = true;
                }

                if (!adquiriu)
                {
                    AtivarJanelaExistente();
                    return;
                }

                try
                {
                    SettingsMigration.MigrateIfNeeded();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);

                    using (var controller = new ModManagerController(args))
                    {
                        Application.Run(new UiModernoSidebarForm(controller));
                    }
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
            }
        }

        private static void AtivarJanelaExistente()
        {
            try
            {
                using (Process atual = Process.GetCurrentProcess())
                {
                    foreach (Process p in Process.GetProcessesByName(atual.ProcessName))
                    {
                        try
                        {
                            if (p.Id == atual.Id) continue;
                            IntPtr hWnd = p.MainWindowHandle;
                            if (hWnd != IntPtr.Zero)
                            {
                                if (IsIconic(hWnd))
                                    ShowWindow(hWnd, SW_RESTORE);
                                SetForegroundWindow(hWnd);
                                return;
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
            }
            catch { }
        }
    }

    public enum TipoAcesso
    {
        Nenhum,
        Beta,
        Admin
    }

    internal static class AppConfig
    {
        // ============================================================
        // CONFIGURAÇÃO DOS REPOSITÓRIOS GITHUB E ASSINATURA DO CHECKLIB
        // (A versão é lida automaticamente da tag Version no .csproj)
        // ============================================================
        public static readonly string VersaoApp = ObterVersaoDoProjeto();
        public const string GitHubUsuario = "Daniel-Vitor-infnet";
        public const string GitHubRepo = "repo_mods";
        public const string GitHubBranch = "main";
        public const string GitHubRepoBeta = "repo_mods_git_beta";
        public const string GitHubBranchBeta = "main";
        public const string PastaInstaladorRepo = "Instalador";

        // Deve ser idêntica à SyncSecretKey dentro do CheckLib.dll
        public const string ChaveAssinaturaSync = "NS_R3P0_Ch3ckL1b_2026#9f4a2c8e";
        public const string ArquivoSyncAssinado = "net_sync.dat";
        public const string ArquivoWhitelistHost = "ModsPermitidos.cfg";
        // ============================================================

        public const string SteamAppId = "3241660";
        public const string PastaBepInEx = "BepInEx";
        public const string PastaNoobSupremo = "NoobSupremo";
        public const string PastaNoobLog = "NoobLog";
        public const string ArquivoNoobLog = "NoobLog.log";
        public const string ArquivoLogsConfig = "LogsConfig.txt";
        public const string ArquivoPackManifest = "pack_manifest.json";
        public const string PastaNoobPerforme = "NoobPerforme";
        public const string ArquivoNoobPerformeConfig = "NoobPerformeConfig.txt";
        public const string ArquivoNoobPerformeConfigLegado = "NoobPerfomeConfig.txt";
        public const string PastaAdmin = "Admin";
        public const string PastaCheckPublic = "Check Public";
        public const string PastaCheckPublicPrivado = "Privado"; // Legado (mantido só para migração segura)
        public const string PastaModsPrivados = "_Mods_Privados";
        public const string ArquivoListaPublico = "Publico.txt";
        public const string PastaModsDesativados = "_Mods_Desativados";
        public const string ArquivoCatalogoMods = "mods_catalog.json";
        public const string ArquivoModsDesativados = "disabled_mods.txt";
        public const string ArquivoNetRules = "net_rules.dat";
        public const string ArquivoConfigPreservadaReset = "camerin.REPOLAST.cfg";
        public const string ArquivoEstado = "estado.txt";

        public const string ArquivoMarcadorNosso = ".modpack_grupo";
        public const string ArquivoMarcadorBeta = ".modpack_beta";
        public const string ArquivoMarcadorBase = ".modpack_base_vazia";
        public const string PastaNossoOff = "_Modpack_NoobSupremo_OFF";
        public const string PastaNossoOffLegado = "_Modpack_Grupo_OFF";
        public const string PastaBackupAmigo = "_Mods_Amigo_Backup";
        public const string PastaBackupEstavel = "_Modpack_Estavel_Backup";
        public const string PastaBackupBeta = "_Modpack_Beta_Backup";
        public const string PastaDadosInternos = "_Modpack_Dados";
        public const string ArquivoManifesto = "manifest.txt";
        public const string PastaArquivosGrandesRepo = "ArquivosGrandes";
        public const string ArquivoManifestoGrandes = "large_files.json";
        public const string ArquivoManifestoGrandesLocal = "large_manifest.txt";
        public const string ArquivoLog = "_Modpack_Log.txt";

        public const int LimiteArquivosDownloadIndividual = 25;

        public static readonly UTF8Encoding Utf8SemBom = new UTF8Encoding(false);

        // Validação das senhas ADM e Beta sem expor texto puro no binário
        private static readonly byte[] AdminMask = { 0x5A, 0x3C, 0x71, 0x29, 0x4F, 0x66 };
        private static readonly byte[] AdminToken = { 0x34, 0x53, 0x1E, 0x4B, 0x7B, 0x55 };

        private static readonly byte[] BetaMask = { 0x3D, 0x4E, 0x22, 0x7A, 0x19, 0x57, 0x61, 0x2F };
        private static readonly byte[] BetaToken = { 0x5F, 0x2B, 0x56, 0x1B, 0x6D, 0x32, 0x12, 0x5B };

        public static readonly string PastaDadosAppLocal = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RepoModManager"
        );

        public static readonly string CaminhoConfigLocal = Path.Combine(
            PastaDadosAppLocal,
            "caminho_jogo.txt"
        );

        public static readonly string CaminhoSessaoAdmin = Path.Combine(
            PastaDadosAppLocal,
            "admin_session.dat"
        );

        public static readonly string CaminhoSessaoBeta = Path.Combine(
            PastaDadosAppLocal,
            "beta_session.dat"
        );

#if !STORE_BUILD
        public static readonly string CaminhoConfigRepoEstavelLocal = Path.Combine(
            PastaDadosAppLocal,
            "caminho_repo_estavel.txt"
        );
#endif

        public static readonly string CaminhoModoGraficoGlobal = Path.Combine(
            PastaDadosAppLocal,
            "modo_grafico.txt"
        );

        public static readonly string CaminhoLogsGlobal = Path.Combine(
            PastaDadosAppLocal,
            "logs_diagnostico.txt"
        );

        public static readonly string CaminhoReset1Global = Path.Combine(
            PastaDadosAppLocal,
            "reset_1.txt"
        );

        public static readonly string CaminhoNetRulesGlobal = Path.Combine(
            PastaDadosAppLocal,
            "net_rules.dat"
        );

        public static readonly string CaminhoCatalogoModsCache = Path.Combine(
            PastaDadosAppLocal,
            "mods_catalog_cache.json"
        );

#if !STORE_BUILD
        public static readonly string CaminhoConfigRepoBetaLocal = Path.Combine(
            PastaDadosAppLocal,
            "caminho_repo_beta.txt"
        );
        public static readonly string CaminhoMigracaoIrrelevantes = Path.Combine(
            PastaDadosAppLocal,
            "migracao_irrelevantes.txt"
        );
        public const string PastaRepoBetaPadrao = @"D:\Drive\Backup_PC\Games\REPO\repo_mods_git_beta";
        public const string PastaRepoEstavelPadrao = @"D:\Drive\Backup_PC\Games\REPO\repo_mods_git";
#endif

        public static bool ValidarSenhaAdmin(string senhaDigitada)
        {
            return ValidarTokenXor(senhaDigitada, AdminMask, AdminToken);
        }

        public static bool ValidarSenhaBeta(string senhaDigitada)
        {
            return ValidarTokenXor(senhaDigitada, BetaMask, BetaToken);
        }

        private static bool ValidarTokenXor(string senhaDigitada, byte[] mask, byte[] token)
        {
            if (string.IsNullOrEmpty(senhaDigitada))
                return false;

            byte[] bytes = Encoding.UTF8.GetBytes(senhaDigitada);
            if (bytes.Length != token.Length)
                return false;

            int diff = 0;
            for (int i = 0; i < bytes.Length; i++)
                diff |= (bytes[i] ^ mask[i]) ^ token[i];

            return diff == 0;
        }

        // Sessões persistentes de ADM e Beta (sobrevivem a fechamentos e auto-updates do .exe)
        public static void SalvarSessaoAdmin()
        {
            try
            {
                Directory.CreateDirectory(PastaDadosAppLocal);
                File.WriteAllText(CaminhoSessaoAdmin, GerarTokenSessao("ADM_SESSION_V1"), Utf8SemBom);
                RemoverSessaoBeta();
            }
            catch { }
        }

        public static void SalvarSessaoBeta()
        {
            try
            {
                Directory.CreateDirectory(PastaDadosAppLocal);
                File.WriteAllText(CaminhoSessaoBeta, GerarTokenSessao("BETA_SESSION_V1"), Utf8SemBom);
                RemoverSessaoAdmin();
            }
            catch { }
        }

        public static bool VerificarSessaoAdminSalva()
        {
            return VerificarArquivoSessao(CaminhoSessaoAdmin, "ADM_SESSION_V1");
        }

        public static bool VerificarSessaoBetaSalva()
        {
            return VerificarArquivoSessao(CaminhoSessaoBeta, "BETA_SESSION_V1");
        }

        public static TipoAcesso ObterSessaoSalva()
        {
#if !STORE_BUILD
            if (VerificarSessaoAdminSalva())
                return TipoAcesso.Admin;
#endif
            if (VerificarSessaoBetaSalva())
                return TipoAcesso.Beta;
            return TipoAcesso.Nenhum;
        }

        public static void RemoverSessaoAdmin()
        {
            try
            {
                if (File.Exists(CaminhoSessaoAdmin))
                    File.Delete(CaminhoSessaoAdmin);
            }
            catch { }
        }

        public static void RemoverSessaoBeta()
        {
            try
            {
                if (File.Exists(CaminhoSessaoBeta))
                    File.Delete(CaminhoSessaoBeta);
            }
            catch { }
        }

        public static void RemoverTodasSessoes()
        {
            RemoverSessaoAdmin();
            RemoverSessaoBeta();
        }

        private static bool VerificarArquivoSessao(string caminho, string prefixo)
        {
            try
            {
                if (!File.Exists(caminho))
                    return false;

                string salvo = File.ReadAllText(caminho, Encoding.UTF8).Trim();
                string esperado = GerarTokenSessao(prefixo);
                return string.Equals(salvo, esperado, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static string GerarTokenSessao(string prefixo)
        {
            string payload = prefixo + "|" + Environment.MachineName + "|" + Environment.UserName;
            byte[] keyBytes = Utf8SemBom.GetBytes(ChaveAssinaturaSync);
            byte[] dataBytes = Utf8SemBom.GetBytes(payload);

            using (var hmac = new HMACSHA256(keyBytes))
            {
                byte[] hash = hmac.ComputeHash(dataBytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        // Plugins mantidos quando "Desabilitar só ModPack" deixa o BepInEx limpo
        public static readonly string[] PluginsMantidosNaBase =
        {
            "REPOConfig",
            "MenuLib"
        };

        // Únicos arquivos na raiz gerenciados pelo sistema de mods
        // (REPO.exe, REPO_Data, D3D12, UnityPlayer.dll etc. NUNCA são tocados)
        public static readonly string[] ArquivosRaizMod =
        {
            "winhttp.dll",
            "doorstop_config.ini",
            ".doorstop_version"
        };

        public static readonly HashSet<string> ArquivosIgnoradosRepo = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".gitignore", ".gitattributes", "README.md", "LICENSE", "PRIVACIDADE.md", ArquivoManifestoGrandes
        };

        private static string ObterVersaoDoProjeto()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return "1.0.0";
            return v.Revision > 0
                ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
                : $"{v.Major}.{v.Minor}.{(v.Build >= 0 ? v.Build : 0)}";
        }
    }
}