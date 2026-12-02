using System;
using System.Collections.Generic;
using System.IO;

namespace RepoModManager
{
    // Modos gráficos do jogo:
    //   Original   -> nenhuma pasta gráfica em BepInEx\plugins (as duas ficam guardadas em BepInEx\grafico)
    //   Desempenho -> BepInEx\grafico\Desempenho é movida para BepInEx\plugins\Desempenho
    //   Qualidade  -> BepInEx\grafico\Qualidade  é movida para BepInEx\plugins\Qualidade
    public enum ModoGrafico
    {
        Original,
        Desempenho,
        Qualidade,
        Misto // as duas ao mesmo tempo em plugins (estado inconsistente, corrigido ao escolher um modo)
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

        public static string CaminhoPastaGrafico(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, PastaGrafico);
        }

        public static string CaminhoPastaPlugins(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
        }

        public static string CaminhoPerfilGuardado(string pastaJogo, string perfil)
        {
            return Path.Combine(CaminhoPastaGrafico(pastaJogo), perfil);
        }

        public static string CaminhoPerfilAtivo(string pastaJogo, string perfil)
        {
            return Path.Combine(CaminhoPastaPlugins(pastaJogo), perfil);
        }

        public static string NomePerfil(ModoGrafico modo)
        {
            switch (modo)
            {
                case ModoGrafico.Desempenho: return PerfilDesempenho;
                case ModoGrafico.Qualidade: return PerfilQualidade;
                default: return null;
            }
        }

        public static string RotuloModo(ModoGrafico modo)
        {
            switch (modo)
            {
                case ModoGrafico.Desempenho: return "DESEMPENHO";
                case ModoGrafico.Qualidade: return "QUALIDADE";
                case ModoGrafico.Misto: return "MISTO (INCONSISTENTE)";
                default: return "ORIGINAL";
            }
        }

        public static bool PastaPluginsExiste(string pastaJogo)
        {
            return !string.IsNullOrEmpty(pastaJogo) && Directory.Exists(CaminhoPastaPlugins(pastaJogo));
        }

        public static bool PerfilEstaAtivo(string pastaJogo, string perfil)
        {
            return !string.IsNullOrEmpty(pastaJogo) && Directory.Exists(CaminhoPerfilAtivo(pastaJogo, perfil));
        }

        public static bool PerfilEstaGuardado(string pastaJogo, string perfil)
        {
            return !string.IsNullOrEmpty(pastaJogo) && Directory.Exists(CaminhoPerfilGuardado(pastaJogo, perfil));
        }

        // Um perfil só pode ser escolhido se a pasta dele existir em plugins (já ativo) ou em grafico (guardado)
        public static bool PerfilDisponivel(string pastaJogo, string perfil)
        {
            return PerfilEstaAtivo(pastaJogo, perfil) || PerfilEstaGuardado(pastaJogo, perfil);
        }

        // O estado é SEMPRE lido do disco, então a tela nunca fica desatualizada
        // (mesmo que o usuário mova as pastas manualmente pelo Explorer).
        public static ModoGrafico ObterModo(string pastaJogo)
        {
            bool desempenho = PerfilEstaAtivo(pastaJogo, PerfilDesempenho);
            bool qualidade = PerfilEstaAtivo(pastaJogo, PerfilQualidade);

            if (desempenho && qualidade) return ModoGrafico.Misto;
            if (desempenho) return ModoGrafico.Desempenho;
            if (qualidade) return ModoGrafico.Qualidade;
            return ModoGrafico.Original;
        }

        // Aplica o modo escolhido: guarda de volta em BepInEx\grafico tudo que não for o modo alvo
        // e leva a pasta do modo alvo para BepInEx\plugins.
        public static ResultadoGrafico Aplicar(string pastaJogo, ModoGrafico alvo, Action<string> aoLog)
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

                string perfilAlvo = NomePerfil(alvo);

                if (perfilAlvo != null && !PerfilDisponivel(pastaJogo, perfilAlvo))
                {
                    resultado.Erro = "A pasta BepInEx\\" + PastaGrafico + "\\" + perfilAlvo +
                                     " não foi encontrada. Clique em 'Baixar / Atualizar' para recebê-la.";
                    resultado.ModoFinal = ObterModo(pastaJogo);
                    return resultado;
                }

                // 1) Devolve para BepInEx\grafico todo perfil ativo que NÃO é o alvo
                foreach (string perfil in Perfis)
                {
                    if (string.Equals(perfil, perfilAlvo, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!PerfilEstaAtivo(pastaJogo, perfil))
                        continue;

                    Directory.CreateDirectory(CaminhoPastaGrafico(pastaJogo));
                    GameStorageService.MoverDiretorioSeguro(
                        CaminhoPerfilAtivo(pastaJogo, perfil),
                        CaminhoPerfilGuardado(pastaJogo, perfil));
                    aoLog?.Invoke("Guardado: BepInEx\\plugins\\" + perfil + "  ->  BepInEx\\" + PastaGrafico + "\\" + perfil);
                }

                // 2) Leva o perfil alvo para BepInEx\plugins (se já estiver lá, não faz nada)
                if (perfilAlvo != null && !PerfilEstaAtivo(pastaJogo, perfilAlvo))
                {
                    GameStorageService.MoverDiretorioSeguro(
                        CaminhoPerfilGuardado(pastaJogo, perfilAlvo),
                        CaminhoPerfilAtivo(pastaJogo, perfilAlvo));
                    aoLog?.Invoke("Ativado: BepInEx\\" + PastaGrafico + "\\" + perfilAlvo + "  ->  BepInEx\\plugins\\" + perfilAlvo);
                }

                resultado.ModoFinal = ObterModo(pastaJogo);
                resultado.Sucesso = resultado.ModoFinal == alvo;
                if (!resultado.Sucesso)
                    resultado.Erro = "O estado final no disco (" + RotuloModo(resultado.ModoFinal) + ") não corresponde ao modo pedido.";
            }
            catch (Exception ex)
            {
                resultado.Erro = ex.Message;
                try { resultado.ModoFinal = ObterModo(pastaJogo); } catch { resultado.ModoFinal = ModoGrafico.Original; }
            }

            return resultado;
        }

        // Usado pelo sync (CombinarCaminhoRelativo): os arquivos do repositório ficam sempre em
        // BepInEx/grafico/<Perfil>/..., mas se o perfil estiver ativo (pasta movida para plugins),
        // o destino real no disco é BepInEx\plugins\<Perfil>\... — assim o update atualiza a pasta
        // onde ela está e NÃO cria uma cópia duplicada em BepInEx\grafico.
        public static string CombinarCaminhoRelativoComModoGrafico(string baseDir, string caminhoRelativoComBarras)
        {
            string normalizado = caminhoRelativoComBarras.Replace('\\', '/');
            string prefixo = AppConfig.PastaBepInEx + "/" + PastaGrafico + "/";

            if (normalizado.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
            {
                string resto = normalizado.Substring(prefixo.Length);
                int barra = resto.IndexOf('/');
                if (barra > 0)
                {
                    string perfil = resto.Substring(0, barra);
                    string dentroDoPerfil = resto.Substring(barra + 1);

                    foreach (string conhecido in Perfis)
                    {
                        if (string.Equals(conhecido, perfil, StringComparison.OrdinalIgnoreCase) &&
                            Directory.Exists(CaminhoPerfilAtivo(baseDir, conhecido)))
                        {
                            return Path.Combine(
                                CaminhoPerfilAtivo(baseDir, conhecido),
                                dentroDoPerfil.Replace('/', Path.DirectorySeparatorChar));
                        }
                    }
                }
            }

            return Path.Combine(baseDir, caminhoRelativoComBarras.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
