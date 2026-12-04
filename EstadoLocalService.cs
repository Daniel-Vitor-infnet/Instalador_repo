using System;
using System.IO;
using System.Text;

namespace RepoModManager
{
    internal sealed class EstadoLocal
    {
        public string Canal { get; set; } = "Estavel";       // Estavel | Beta
        public string Grafico { get; set; } = "Original";    // Original | Desempenho | Qualidade
        public string ModoServidor { get; set; } = "Privado"; // Privado | Publico
        public bool ModpackAtivo { get; set; }
        public bool BaseVazia { get; set; }

        public bool EhBeta => string.Equals(Canal, "Beta", StringComparison.OrdinalIgnoreCase);
        public bool EhPublico => string.Equals(ModoServidor, "Publico", StringComparison.OrdinalIgnoreCase);

        public ModoGrafico ObterModoGraficoEnum()
        {
            if (string.Equals(Grafico, GraficoService.PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Desempenho;
            if (string.Equals(Grafico, GraficoService.PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return ModoGrafico.Qualidade;
            return ModoGrafico.Original;
        }
    }

    internal static class EstadoLocalService
    {
        public static string CaminhoEstado(string pastaBase)
        {
            return Path.Combine(pastaBase, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo, AppConfig.ArquivoEstado);
        }

        public static bool ExisteEstado(string pastaBase)
        {
            return !string.IsNullOrEmpty(pastaBase) && File.Exists(CaminhoEstado(pastaBase));
        }

        // Lê o estado.txt da raiz ou de qualquer gaveta de backup.
        // Se ainda não existir, infere dos marcadores antigos sem precisar varrer tudo toda hora.
        public static EstadoLocal Ler(string pastaBase)
        {
            var estado = new EstadoLocal();
            if (string.IsNullOrEmpty(pastaBase) || !Directory.Exists(pastaBase))
                return estado;

            string caminho = CaminhoEstado(pastaBase);
            if (!File.Exists(caminho))
                return InferirDoLegado(pastaBase);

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

                    if (chave.Equals("Canal", StringComparison.OrdinalIgnoreCase))
                        estado.Canal = valor.Equals("Beta", StringComparison.OrdinalIgnoreCase) ? "Beta" : "Estavel";
                    else if (chave.Equals("Grafico", StringComparison.OrdinalIgnoreCase))
                        estado.Grafico = NormalizarGrafico(valor);
                    else if (chave.Equals("ModoServidor", StringComparison.OrdinalIgnoreCase))
                        estado.ModoServidor = valor.Equals("Publico", StringComparison.OrdinalIgnoreCase) ? "Publico" : "Privado";
                    else if (chave.Equals("ModpackAtivo", StringComparison.OrdinalIgnoreCase))
                        estado.ModpackAtivo = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                    else if (chave.Equals("BaseVazia", StringComparison.OrdinalIgnoreCase))
                        estado.BaseVazia = valor.Equals("True", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }

            return estado;
        }

        public static void Salvar(string pastaBase, EstadoLocal estado)
        {
            if (string.IsNullOrEmpty(pastaBase) || estado == null)
                return;

            string caminho = CaminhoEstado(pastaBase);
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var sb = new StringBuilder();
            sb.AppendLine("# Estado atual do ModPack (gerenciado pelo RepoModManager)");
            sb.AppendLine("Canal=" + (estado.EhBeta ? "Beta" : "Estavel"));
            sb.AppendLine("Grafico=" + NormalizarGrafico(estado.Grafico));
            sb.AppendLine("ModoServidor=" + (estado.EhPublico ? "Publico" : "Privado"));
            sb.AppendLine("ModpackAtivo=" + (estado.ModpackAtivo ? "True" : "False"));
            sb.AppendLine("BaseVazia=" + (estado.BaseVazia ? "True" : "False"));

            GameStorageService.EscreverTextoSeguro(caminho, sb.ToString());
        }

        public static EstadoLocal Atualizar(string pastaBase, Action<EstadoLocal> alterar)
        {
            EstadoLocal estado = Ler(pastaBase);
            alterar?.Invoke(estado);
            Salvar(pastaBase, estado);
            return estado;
        }

        // Migra marcadores ocultos antigos (.modpack_beta, .modpack_grupo, .modpack_base_vazia, .modo_grafico)
        // para dentro de estado.txt e apaga os arquivos antigos para nunca mais gerar estado fantasma.
        public static void MigrarSeNecessario(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            if (!Directory.Exists(pastaBep))
                return;

            if (!ExisteEstado(pastaJogo))
            {
                EstadoLocal inferido = InferirDoLegado(pastaJogo);
                Salvar(pastaJogo, inferido);
                aoLog?.Invoke("INFO", $"Arquivo estado.txt criado (Canal={inferido.Canal}, Grafico={inferido.Grafico}, Servidor={inferido.ModoServidor}).");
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

            e.Canal = temBeta ? "Beta" : "Estavel";
            e.ModpackAtivo = temNosso;
            e.BaseVazia = temBase;

            // Infere gráfico antigo
            string marcadorGraf = Path.Combine(bep, "plugins", GraficoService.PastaGrafico, ".modo_grafico");
            if (File.Exists(marcadorGraf))
            {
                try { e.Grafico = NormalizarGrafico(File.ReadAllText(marcadorGraf).Trim()); } catch { }
            }
            else if (Directory.Exists(Path.Combine(bep, "plugins", GraficoService.PerfilDesempenho)))
                e.Grafico = GraficoService.PerfilDesempenho;
            else if (Directory.Exists(Path.Combine(bep, "plugins", GraficoService.PerfilQualidade)))
                e.Grafico = GraficoService.PerfilQualidade;

            // Infere Modo Público
            string priv = Path.Combine(pastaBase, AppConfig.PastaModsPrivados);
            if (Directory.Exists(priv))
            {
                try
                {
                    if (Directory.GetFiles(priv, "*.*", SearchOption.AllDirectories).Length > 0)
                        e.ModoServidor = "Publico";
                }
                catch { }
            }

            return e;
        }

        private static string NormalizarGrafico(string valor)
        {
            if (string.Equals(valor, GraficoService.PerfilDesempenho, StringComparison.OrdinalIgnoreCase))
                return GraficoService.PerfilDesempenho;
            if (string.Equals(valor, GraficoService.PerfilQualidade, StringComparison.OrdinalIgnoreCase))
                return GraficoService.PerfilQualidade;
            return "Original";
        }
    }
}
