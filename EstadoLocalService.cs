using System;
using System.IO;
using System.Text;

namespace RepoModManager
{
    internal sealed class EstadoLocal
    {
        public string VersaoModpack { get; set; } = "Estavel";       // Estavel | Beta
        public string PackVersao { get; set; } = "";                 // YYYY.MM.DD-HHmm (commit7)
        public string PackHash { get; set; } = "";                   // PackHash do net_sync.dat
        public string PerfilGrafico { get; set; } = "Original";      // Original | Batata | Desempenho | Qualidade
        public string EstadoInstalacao { get; set; } = "Vanilla";    // Modpack | SomenteMenu | Pessoais | Vanilla
        public string ModoLobbyAdm { get; set; } = "Completo";       // Completo | Publico (somente ADM)
        public bool GravarModoLobbyAdm { get; set; }
        public bool LogsDiagnostico { get; set; }
        public bool TemChaveLogsDiagnostico { get; set; }
        public bool Reset1 { get; set; }
        public bool TemChaveReset1 { get; set; }

        public bool EhBeta => string.Equals(VersaoModpack, "Beta", StringComparison.OrdinalIgnoreCase);
        public bool EhPublico => string.Equals(ModoLobbyAdm, "Publico", StringComparison.OrdinalIgnoreCase);

        // Propriedades de compatibilidade com chamadas existentes
        public string Canal { get => VersaoModpack; set => VersaoModpack = value; }
        public string Grafico { get => PerfilGrafico; set => PerfilGrafico = value; }
        public string ModoServidor
        {
            get => EhPublico ? "Publico" : "Privado";
            set
            {
                ModoLobbyAdm = string.Equals(value, "Publico", StringComparison.OrdinalIgnoreCase) ? "Publico" : "Completo";
                GravarModoLobbyAdm = true;
            }
        }
        public bool ModpackAtivo
        {
            get => string.Equals(EstadoInstalacao, "Modpack", StringComparison.OrdinalIgnoreCase);
            set
            {
                if (value) EstadoInstalacao = "Modpack";
                else if (string.Equals(EstadoInstalacao, "Modpack", StringComparison.OrdinalIgnoreCase)) EstadoInstalacao = "Vanilla";
            }
        }
        public bool BaseVazia
        {
            get => string.Equals(EstadoInstalacao, "SomenteMenu", StringComparison.OrdinalIgnoreCase);
            set
            {
                if (value) EstadoInstalacao = "SomenteMenu";
                else if (string.Equals(EstadoInstalacao, "SomenteMenu", StringComparison.OrdinalIgnoreCase)) EstadoInstalacao = "Vanilla";
            }
        }
        public bool LogsCompletos { get => LogsDiagnostico; set => LogsDiagnostico = value; }
        public bool TemChaveLogsCompletos { get => TemChaveLogsDiagnostico; set => TemChaveLogsDiagnostico = value; }

        public ModoGrafico ObterModoGraficoEnum()
        {
            if (string.Equals(PerfilGrafico, GraficoService.PerfilBatata, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Batata;
            if (string.Equals(PerfilGrafico, GraficoService.PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Desempenho;
            if (string.Equals(PerfilGrafico, GraficoService.PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Qualidade;
            return ModoGrafico.Original;
        }
    }

    internal static class EstadoLocalService
    {
        public static string CaminhoEstado(string pastaBase)
        {
            return RepoPaths.De(pastaBase).EstadoTxt;
        }

        public static bool ExisteEstado(string pastaBase)
        {
            return !string.IsNullOrEmpty(pastaBase) && File.Exists(CaminhoEstado(pastaBase));
        }

        public static bool ObterReset1Global()
        {
            try { return File.Exists(AppConfig.CaminhoReset1Global) && File.ReadAllText(AppConfig.CaminhoReset1Global, Encoding.UTF8).Trim().Equals("True", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static void SalvarReset1Global(bool valor)
        {
            try { Directory.CreateDirectory(AppConfig.PastaDadosAppLocal); File.WriteAllText(AppConfig.CaminhoReset1Global, valor ? "True" : "False", AppConfig.Utf8SemBom); }
            catch { }
        }

        public static bool? ObterLogsGlobal()
        {
            try
            {
                if (!File.Exists(AppConfig.CaminhoLogsGlobal)) return null;
                return File.ReadAllText(AppConfig.CaminhoLogsGlobal, Encoding.UTF8).Trim().Equals("True", StringComparison.OrdinalIgnoreCase);
            }
            catch { return null; }
        }

        public static void SalvarLogsGlobal(bool valor)
        {
            try { Directory.CreateDirectory(AppConfig.PastaDadosAppLocal); File.WriteAllText(AppConfig.CaminhoLogsGlobal, valor ? "True" : "False", AppConfig.Utf8SemBom); }
            catch { }
        }

        public static EstadoLocal Ler(string pastaBase)
        {
            var estado = new EstadoLocal();
            if (string.IsNullOrEmpty(pastaBase) || !Directory.Exists(pastaBase))
                return estado;

            string caminho = CaminhoEstado(pastaBase);
            if (!File.Exists(caminho))
                return InferirDoLegado(pastaBase);

            bool leuEstadoInstalacaoNovo = false;
            bool legadoModpackAtivo = false;
            bool legadoBaseVazia = false;

            try
            {
                foreach (string raw in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    string linha = raw.Trim();
                    if (linha.Length == 0 || linha.StartsWith("#") || linha.StartsWith(";"))
                        continue;

                    int eq = linha.IndexOf('=');
                    if (eq <= 0) continue;

                    string chave = linha.Substring(0, eq).Trim();
                    string valor = linha.Substring(eq + 1).Trim();

                    if (chave.Equals("VersaoModpack", StringComparison.OrdinalIgnoreCase) ||
                        chave.Equals("Canal", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.VersaoModpack = valor.Equals("Beta", StringComparison.OrdinalIgnoreCase) ? "Beta" : "Estavel";
                    }
                    else if (chave.Equals("PerfilGrafico", StringComparison.OrdinalIgnoreCase) ||
                             chave.Equals("Grafico", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.PerfilGrafico = NormalizarGrafico(valor);
                    }
                    else if (chave.Equals("EstadoInstalacao", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.EstadoInstalacao = NormalizarEstadoInstalacao(valor);
                        leuEstadoInstalacaoNovo = true;
                    }
                    else if (chave.Equals("ModoLobbyAdm", StringComparison.OrdinalIgnoreCase) ||
                             chave.Equals("ModoServidor", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.ModoLobbyAdm = valor.Equals("Publico", StringComparison.OrdinalIgnoreCase) ? "Publico" : "Completo";
                        if (chave.Equals("ModoLobbyAdm", StringComparison.OrdinalIgnoreCase))
                            estado.GravarModoLobbyAdm = true;
                    }
                    else if (chave.Equals("ModpackAtivo", StringComparison.OrdinalIgnoreCase))
                    {
                        legadoModpackAtivo = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (chave.Equals("BaseVazia", StringComparison.OrdinalIgnoreCase))
                    {
                        legadoBaseVazia = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (chave.Equals("LogsDiagnostico", StringComparison.OrdinalIgnoreCase) ||
                             chave.Equals("LogsCompletos", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.LogsDiagnostico = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                        estado.TemChaveLogsDiagnostico = true;
                    }
                    else if (chave.Equals("PackVersao", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.PackVersao = valor;
                    }
                    else if (chave.Equals("PackHash", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.PackHash = valor;
                    }
                    else if (chave.Equals("reset_1", StringComparison.OrdinalIgnoreCase))
                    {
                        estado.Reset1 = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                        estado.TemChaveReset1 = true;
                    }
                }

                if (!estado.Reset1 && ObterReset1Global())
                    estado.Reset1 = true;

                if (!leuEstadoInstalacaoNovo)
                {
                    if (legadoModpackAtivo) estado.EstadoInstalacao = "Modpack";
                    else if (legadoBaseVazia) estado.EstadoInstalacao = "SomenteMenu";
                    else estado.EstadoInstalacao = "Vanilla";
                }
            }
            catch { }

            return estado;
        }

        public static void Salvar(string pastaBase, EstadoLocal estado, bool incluirCamposAdmin = false)
        {
            if (string.IsNullOrEmpty(pastaBase) || estado == null)
                return;

            string caminho = CaminhoEstado(pastaBase);
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            bool ehPcAdmin = incluirCamposAdmin ||
                             estado.GravarModoLobbyAdm ||
                             File.Exists(RepoPaths.De(pastaBase).WhitelistHostCfg) ||
                             File.Exists(RepoPaths.De(pastaBase).ListaPublicoTxt);

            bool reset1Final = estado.Reset1 || ehPcAdmin || ObterReset1Global();
            if (reset1Final) SalvarReset1Global(true);

            var sb = new StringBuilder();
            sb.AppendLine("# Estado do ModPack (gerenciado pelo RepoModManager v" + AppConfig.VersaoApp + ")");
            sb.AppendLine("VersaoModpack=" + (estado.EhBeta ? "Beta" : "Estavel"));
            if (!string.IsNullOrWhiteSpace(estado.PackVersao))
                sb.AppendLine("PackVersao=" + estado.PackVersao);
            if (!string.IsNullOrWhiteSpace(estado.PackHash))
                sb.AppendLine("PackHash=" + estado.PackHash);
            sb.AppendLine("PerfilGrafico=" + NormalizarGrafico(estado.PerfilGrafico));
            sb.AppendLine("EstadoInstalacao=" + NormalizarEstadoInstalacao(estado.EstadoInstalacao));
            if (estado.TemChaveLogsDiagnostico)
                sb.AppendLine("LogsDiagnostico=" + (estado.LogsDiagnostico ? "True" : "False"));
            sb.AppendLine("reset_1=" + (reset1Final ? "True" : "False"));

            if (ehPcAdmin)
                sb.AppendLine("ModoLobbyAdm=" + (estado.EhPublico ? "Publico" : "Completo"));

            GameStorageService.EscreverTextoSeguro(caminho, sb.ToString());
        }

        public static EstadoLocal Atualizar(string pastaBase, Action<EstadoLocal> alterar, bool incluirCamposAdmin = false)
        {
            EstadoLocal estado = Ler(pastaBase);
            alterar?.Invoke(estado);
            Salvar(pastaBase, estado, incluirCamposAdmin);
            return estado;
        }

        public static void MigrarSeNecessario(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string pastaBep = RepoPaths.De(pastaJogo).BepInEx;
            if (!Directory.Exists(pastaBep))
                return;

            if (!ExisteEstado(pastaJogo))
            {
                EstadoLocal inferido = InferirDoLegado(pastaJogo);
                Salvar(pastaJogo, inferido);
                aoLog?.Invoke("INFO", $"estado.txt criado (Versão={inferido.VersaoModpack}, Gráfico={inferido.PerfilGrafico}, Estado={inferido.EstadoInstalacao}).");
            }

            LimparMarcadoresOcultosAntigos(pastaJogo);
        }

        public static void LimparMarcadoresOcultosAntigos(string pastaBase)
        {
            string[] antigos =
            {
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorNosso),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBeta),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo, AppConfig.ArquivoMarcadorNosso),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo, AppConfig.ArquivoMarcadorBeta),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo, AppConfig.ArquivoMarcadorBase),
                Path.Combine(pastaBase, AppConfig.PastaBepInEx, "plugins", GraficoService.PastaGrafico, ".modo_grafico")
            };

            foreach (string arq in antigos)
            {
                if (File.Exists(arq))
                {
                    try { GameStorageService.ExcluirArquivoSeguro(arq); } catch { }
                }
            }
        }

        private static EstadoLocal InferirDoLegado(string pastaBase)
        {
            var e = new EstadoLocal();
            string bep = Path.Combine(pastaBase, AppConfig.PastaBepInEx);
            string ns = Path.Combine(bep, AppConfig.PastaNoobSupremo);

            bool temBeta = File.Exists(Path.Combine(ns, AppConfig.ArquivoMarcadorBeta)) ||
                           File.Exists(Path.Combine(bep, AppConfig.ArquivoMarcadorBeta));
            bool temNosso = File.Exists(Path.Combine(ns, AppConfig.ArquivoMarcadorNosso)) ||
                            File.Exists(Path.Combine(bep, AppConfig.ArquivoMarcadorNosso));
            bool temBase = File.Exists(Path.Combine(ns, AppConfig.ArquivoMarcadorBase)) ||
                           File.Exists(Path.Combine(bep, AppConfig.ArquivoMarcadorBase));

            e.VersaoModpack = temBeta ? "Beta" : "Estavel";
            e.EstadoInstalacao = temNosso ? "Modpack" : (temBase ? "SomenteMenu" : "Vanilla");

            string marcadorGraf = Path.Combine(bep, "plugins", GraficoService.PastaGrafico, ".modo_grafico");
            if (File.Exists(marcadorGraf))
            {
                try { e.PerfilGrafico = NormalizarGrafico(File.ReadAllText(marcadorGraf).Trim()); } catch { }
            }
            else if (Directory.Exists(Path.Combine(bep, "plugins", GraficoService.PerfilBatata)))
                e.PerfilGrafico = GraficoService.PerfilBatata;
            else if (Directory.Exists(Path.Combine(bep, "plugins", GraficoService.PerfilDesempenho)))
                e.PerfilGrafico = GraficoService.PerfilDesempenho;
            else if (Directory.Exists(Path.Combine(bep, "plugins", GraficoService.PerfilQualidade)))
                e.PerfilGrafico = GraficoService.PerfilQualidade;

            string priv = Path.Combine(pastaBase, AppConfig.PastaModsPrivados);
            if (Directory.Exists(priv))
            {
                try
                {
                    if (Directory.GetFiles(priv, "*.*", SearchOption.AllDirectories).Length > 0)
                    {
                        e.ModoLobbyAdm = "Publico";
                        e.GravarModoLobbyAdm = true;
                    }
                }
                catch { }
            }

            return e;
        }

        public static string NormalizarEstadoInstalacao(string valor)
        {
            if (string.Equals(valor, "Modpack", StringComparison.OrdinalIgnoreCase)) return "Modpack";
            if (string.Equals(valor, "SomenteMenu", StringComparison.OrdinalIgnoreCase)) return "SomenteMenu";
            if (string.Equals(valor, "Pessoais", StringComparison.OrdinalIgnoreCase)) return "Pessoais";
            return "Vanilla";
        }

        private static string NormalizarGrafico(string valor)
        {
            if (string.Equals(valor, GraficoService.PerfilBatata, StringComparison.OrdinalIgnoreCase))
                return GraficoService.PerfilBatata;
            if (string.Equals(valor, GraficoService.PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return GraficoService.PerfilDesempenho;
            if (string.Equals(valor, GraficoService.PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return GraficoService.PerfilQualidade;
            return "Original";
        }
    }
}
