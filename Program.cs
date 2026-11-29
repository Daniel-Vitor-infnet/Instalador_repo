using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace RepoModManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(args));
        }
    }

    internal static class AppConfig
    {
        // ============================================================
        // CONFIGURACAO DO REPOSITORIO GITHUB E ASSINATURA DO CHECKLIB
        // (A versao e lida automaticamente da tag Version no .csproj)
        // ============================================================
        public static readonly string VersaoApp = ObterVersaoDoProjeto();
        public const string GitHubUsuario = "Daniel-Vitor-infnet";
        public const string GitHubRepo = "repo_mods";
        public const string GitHubBranch = "main";
        public const string PastaInstaladorRepo = "Instalador";

        // Deve ser identica a SyncSecretKey dentro do CheckLib.dll
        public const string ChaveAssinaturaSync = "NS_R3P0_Ch3ckL1b_2026#9f4a2c8e";
        public const string ArquivoSyncAssinado = "net_sync.dat";
        public const string ArquivoWhitelistHost = "ModsPermitidos.cfg";
        // ============================================================

        public const string SteamAppId = "3241660";
        public const string PastaBepInEx = "BepInEx";
        public const string PastaAdmin = "Admin";
        public const string PastaCheckPublic = "Check Public";
        public const string PastaCheckPublicPrivado = "Privado";
        public const string ArquivoListaPrivado = "Privado.txt";

        public const string ArquivoMarcadorNosso = ".modpack_grupo";
        public const string ArquivoMarcadorBase = ".modpack_base_vazia";
        public const string PastaNossoOff = "_Modpack_Grupo_OFF";
        public const string PastaBackupAmigo = "_Mods_Amigo_Backup";
        public const string PastaDadosInternos = "_Modpack_Dados";
        public const string ArquivoManifesto = "manifest.txt";
        public const string PastaConfigBase = "ConfigBase";
        public const string ArquivoLog = "_Modpack_Log.txt";

        public const int LimiteArquivosDownloadIndividual = 25;

        public static readonly UTF8Encoding Utf8SemBom = new UTF8Encoding(false);

        // Validacao da senha ADM sem expor o texto puro no binario
        private static readonly byte[] AdminMask = { 0x5A, 0x3C, 0x71, 0x29, 0x4F, 0x66 };
        private static readonly byte[] AdminToken = { 0x34, 0x53, 0x1E, 0x4B, 0x7B, 0x55 };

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

        public static bool ValidarSenhaAdmin(string senhaDigitada)
        {
            if (string.IsNullOrEmpty(senhaDigitada))
                return false;

            byte[] bytes = Encoding.UTF8.GetBytes(senhaDigitada);
            if (bytes.Length != AdminToken.Length)
                return false;

            int diff = 0;
            for (int i = 0; i < bytes.Length; i++)
                diff |= (bytes[i] ^ AdminMask[i]) ^ AdminToken[i];

            return diff == 0;
        }

        // Sessao persistente de ADM (sobrevive a fechamentos e auto-updates do .exe)
        public static void SalvarSessaoAdmin()
        {
            try
            {
                Directory.CreateDirectory(PastaDadosAppLocal);
                File.WriteAllText(CaminhoSessaoAdmin, GerarTokenSessaoAdmin(), Utf8SemBom);
            }
            catch { }
        }

        public static bool VerificarSessaoAdminSalva()
        {
            try
            {
                if (!File.Exists(CaminhoSessaoAdmin))
                    return false;

                string salvo = File.ReadAllText(CaminhoSessaoAdmin, Encoding.UTF8).Trim();
                string esperado = GerarTokenSessaoAdmin();
                return string.Equals(salvo, esperado, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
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

        private static string GerarTokenSessaoAdmin()
        {
            string payload = "ADM_SESSION_V1|" + Environment.MachineName + "|" + Environment.UserName;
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

        // Plugins mantidos quando "Desabilitar so ModPack" deixa o BepInEx limpo
        public static readonly string[] PluginsMantidosNaBase =
        {
            "REPOConfig",
            "MenuLib"
        };

        // Unicos arquivos na raiz gerenciados pelo sistema de mods
        // (REPO.exe, REPO_Data, D3D12, UnityPlayer.dll etc. NUNCA sao tocados)
        public static readonly string[] ArquivosRaizMod =
        {
            "winhttp.dll",
            "doorstop_config.ini",
            ".doorstop_version"
        };

        public static readonly HashSet<string> ArquivosIgnoradosRepo = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".gitignore", ".gitattributes", "README.md", "LICENSE"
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