using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    public enum ModOrigem
    {
        Oficial,
        Extra
    }

    public enum ModTipo
    {
        Plugin,
        Patcher
    }

    public enum ModoPublicoMod
    {
        Privado = 0,
        Publico = 1,
        SomentePublico = 2
    }

    public sealed class ModCatalogEntry
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Autor { get; set; } = "";
        public string Guid { get; set; } = "";
        public string Versao { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string UrlThunderstore { get; set; } = "";
        public string UrlIcone { get; set; } = "";
        public List<string> Dependencias { get; set; } = new List<string>();
        public int Downloads { get; set; }
        public string DataAtualizacao { get; set; } = "";
        public string Categorias { get; set; } = "";
    }

    public sealed class ModItemInfo
    {
        public string ChaveId { get; set; } = "";
        public string EntradaDisco { get; set; } = "";
        public string Extensao { get; set; } = "";
        public string PastaPaiNome { get; set; } = "";
        public string CaminhoRelativoSecao { get; set; } = "";
        public string CaminhoCompletoAtual { get; set; } = "";
        public ModTipo Tipo { get; set; } = ModTipo.Plugin;
        public ModOrigem Origem { get; set; } = ModOrigem.Extra;
        public bool Ativo { get; set; } = true;
        public bool EmPrivados { get; set; }
        public ModoPublicoMod ModoPublico { get; set; } = ModoPublicoMod.Privado;
        public bool MarcadoPublico => ModoPublico != ModoPublicoMod.Privado;
        public bool EhProtegidoNoob { get; set; }
        public bool EhBundle => !string.Equals(Extensao, ".dll", StringComparison.OrdinalIgnoreCase);

        public string NomeExibicao { get; set; } = "";
        public string Autor { get; set; } = "";
        public string Versao { get; set; } = "";
        public string Guid { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string UrlThunderstore { get; set; } = "";
        public string UrlIcone { get; set; } = "";
        public string CaminhoIconeLocal { get; set; } = "";
        public List<string> Dependencias { get; set; } = new List<string>();
        public int Downloads { get; set; }
        public string DataAtualizacao { get; set; } = "";
        public string Categorias { get; set; } = "";
        public long TamanhoBytes { get; set; }

        public string SecaoTexto => Tipo == ModTipo.Patcher ? "Patchers" : "Plugins";
        public string RotuloTipoArquivo => string.IsNullOrEmpty(Extensao) ? "ARQ" : Extensao.TrimStart('.').ToUpperInvariant();
    }

    public sealed class ResultadoAtualizarCatalogo
    {
        public bool Sucesso { get; set; }
        public bool UsouCacheSemRede { get; set; }
        public int TotalEscaneados { get; set; }
        public int TotalEncontradosThunderstore { get; set; }
        public int TotalNoobExclusivos { get; set; }
        public bool SalvouNoGitBeta { get; set; }
        public string Erro { get; set; } = "";
    }

    internal static class ModCatalogService
    {
        private const string UrlThunderstoreRepoPackages = "https://thunderstore.io/c/repo/api/v1/package/";
        private const string UrlThunderstoreSinglePackageFmt = "https://thunderstore.io/api/experimental/package/{0}/{1}/";

        private static readonly string PastaCacheIcones = Path.Combine(AppConfig.PastaDadosAppLocal, "mod_icons");

        private static readonly Dictionary<string, ModCatalogEntry> CatalogoNoobEmbutido =
            new Dictionary<string, ModCatalogEntry>(StringComparer.OrdinalIgnoreCase)
            {
                ["NoobCheck"] = new ModCatalogEntry
                {
                    Nome = "NoobCheck",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobcheck",
                    Descricao = "Verificador oficial do ModPack NoobSupremo. Garante sincronia de versões, valida assinatura net_sync.dat e protege configurações travadas (Imutável / Admin) durante a sessão.",
                    Categorias = "Essencial, Rede, Segurança"
                },
                ["CheckLib"] = new ModCatalogEntry
                {
                    Nome = "CheckLib (NoobCheck)",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.checklib",
                    Descricao = "Biblioteca central de validação e sincronização do ModPack NoobSupremo.",
                    Categorias = "Essencial, Rede, Segurança"
                },
                ["NoobShop"] = new ModCatalogEntry
                {
                    Nome = "NoobShop",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobshop",
                    Descricao = "Gerenciamento avançado da loja do R.E.P.O. com regras de spawn, variedade de itens e personalização de prateleiras.",
                    Categorias = "Essencial, Loja, Gameplay"
                },
                ["NoobMapEdit"] = new ModCatalogEntry
                {
                    Nome = "NoobMapEdit",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobmapedit",
                    Descricao = "Editor e carregador de customizações de mapas e layouts de loja do ModPack NoobSupremo.",
                    Categorias = "Essencial, Mapas"
                },
                ["NoobLog"] = new ModCatalogEntry
                {
                    Nome = "NoobLog",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.nooblog",
                    Descricao = "Sistema inteligente de registros do jogo com compactação de spam e suporte a diagnóstico rápido pelo instalador.",
                    Categorias = "Essencial, Diagnóstico"
                },
                ["NoobPerforme"] = new ModCatalogEntry
                {
                    Nome = "NoobPerforme",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobperforme",
                    Descricao = "Otimizador de desempenho do ModPack NoobSupremo integrado aos perfis gráficos Batata e Desempenho.",
                    Categorias = "Essencial, Desempenho"
                },
                ["NoobFix"] = new ModCatalogEntry
                {
                    Nome = "NoobFix",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobfix",
                    Descricao = "Correções de compatibilidade e estabilidade específicas para o ModPack NoobSupremo.",
                    Categorias = "Essencial, Correções"
                },
                ["NoobSkipPassword"] = new ModCatalogEntry
                {
                    Nome = "NoobSkipPassword",
                    Autor = "NoobSupremo",
                    Guid = "com.noobsupremo.noobskippassword",
                    Descricao = "Facilita a entrada em salas do grupo sem atrito desnecessário de senha.",
                    Categorias = "Essencial, Qualidade de Vida"
                }
            };

        public static bool EhModProtegidoNoob(string nomeOuCaminho, string guid = "")
        {
            string nome = Path.GetFileNameWithoutExtension((nomeOuCaminho ?? "").Trim().Replace('\\', '/').TrimEnd('/'));
            string normNome = (nome ?? "").Trim();
            string normGuid = (guid ?? "").Trim();

            if (normNome.StartsWith("Noob", StringComparison.OrdinalIgnoreCase)) return true;
            if (normNome.Equals("CheckLib", StringComparison.OrdinalIgnoreCase)) return true;
            if (normGuid.IndexOf("noobsupremo", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (normGuid.StartsWith("Noob", StringComparison.OrdinalIgnoreCase)) return true;

            return false;
        }

        public static Dictionary<string, ModCatalogEntry> LerCatalogoLocal(string pastaJogo)
        {
            var mapa = new Dictionary<string, ModCatalogEntry>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(pastaJogo))
                MesclarArquivoCatalogoNoMapa(RepoPaths.De(pastaJogo).ModsCatalogJson, mapa);

            MesclarArquivoCatalogoNoMapa(AppConfig.CaminhoCatalogoModsCache, mapa);

            return mapa;
        }

        private static void MesclarArquivoCatalogoNoMapa(string caminho, Dictionary<string, ModCatalogEntry> mapa)
        {
            if (string.IsNullOrEmpty(caminho) || !File.Exists(caminho)) return;

            try
            {
                string json = File.ReadAllText(caminho, Encoding.UTF8);
                if (!string.IsNullOrEmpty(json) && json[0] == '\uFEFF') json = json.Substring(1);

                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.TryGetValue("mods", out object modsObj) || !(modsObj is IEnumerable lista))
                    return;

                foreach (object obj in lista)
                {
                    var d = obj as Dictionary<string, object>;
                    if (d == null) continue;

                    var e = new ModCatalogEntry
                    {
                        Id = Str(d, "id"),
                        Nome = Str(d, "name"),
                        Autor = Str(d, "author"),
                        Guid = Str(d, "guid"),
                        Versao = Str(d, "version"),
                        Descricao = Str(d, "description"),
                        UrlThunderstore = Str(d, "url"),
                        UrlIcone = Str(d, "icon"),
                        Downloads = Int(d, "downloads"),
                        DataAtualizacao = Str(d, "updated"),
                        Categorias = Str(d, "categories"),
                        Dependencias = StrList(d, "dependencies")
                    };

                    if (!string.IsNullOrEmpty(e.Id))
                        mapa[e.Id] = e;
                    if (!string.IsNullOrEmpty(e.Nome) && !mapa.ContainsKey(e.Nome))
                        mapa[e.Nome] = e;
                }
            }
            catch { }
        }

        /// <summary>
        /// Escaneia exclusivamente arquivos carregaveis (.dll, .repobundle, .hhh) — pastas nunca entram como mods.
        /// Itens movidos para _Mods_Privados aparecem corretamente com Ativo = false e EmPrivados = true.
        /// </summary>
        public static List<ModItemInfo> EscanearTodosMods(string pastaJogo, bool modoAdmin)
        {
            var resultado = new List<ModItemInfo>();
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return resultado;

            var p = RepoPaths.De(pastaJogo);
            var catalogo = LerCatalogoLocal(pastaJogo);
            var manifestoOficial = SyncConfigService.LerManifestoLocal(pastaJogo);
            var grandesOficiais = LargeFilesService.LerManifestoLocal(pastaJogo);
            var extensoes = PackManifestService.ObterExtensoesModsCarregaveis(pastaJogo);

            List<string> pubPlugins = new List<string>();
            List<string> pubPatchers = new List<string>();
            List<string> somentePub = new List<string>();
#if !STORE_BUILD
            if (modoAdmin)
            {
                var sec = PublicoAdminService.LerSecoes(pastaJogo);
                pubPlugins = sec.Plugins;
                pubPatchers = sec.Patchers;
                somentePub = sec.SomentePublico;
            }
#endif

            var porChave = new Dictionary<string, ModItemInfo>(StringComparer.OrdinalIgnoreCase);

            EscanearSecaoArquivos(
                porChave, ModTipo.Plugin, p.Plugins, ativo: true, emPrivados: false,
                extensoes, manifestoOficial, grandesOficiais, pubPlugins, somentePub, ignorarSubpastaGrafico: true);

            EscanearSecaoArquivos(
                porChave, ModTipo.Plugin, p.ModsPrivadosPlugins, ativo: false, emPrivados: true,
                extensoes, manifestoOficial, grandesOficiais, pubPlugins, somentePub, ignorarSubpastaGrafico: true);

            EscanearSecaoArquivos(
                porChave, ModTipo.Plugin, p.ModsDesativadosPlugins, ativo: false, emPrivados: false,
                extensoes, manifestoOficial, grandesOficiais, pubPlugins, somentePub, ignorarSubpastaGrafico: true);

            EscanearSecaoArquivos(
                porChave, ModTipo.Patcher, p.Patchers, ativo: true, emPrivados: false,
                extensoes, manifestoOficial, grandesOficiais, pubPatchers, somentePub, ignorarSubpastaGrafico: false);

            EscanearSecaoArquivos(
                porChave, ModTipo.Patcher, p.ModsPrivadosPatchers, ativo: false, emPrivados: true,
                extensoes, manifestoOficial, grandesOficiais, pubPatchers, somentePub, ignorarSubpastaGrafico: false);

            EscanearSecaoArquivos(
                porChave, ModTipo.Patcher, p.ModsDesativadosPatchers, ativo: false, emPrivados: false,
                extensoes, manifestoOficial, grandesOficiais, pubPatchers, somentePub, ignorarSubpastaGrafico: false);

            foreach (var item in porChave.Values)
            {
                EnriquecerComMetadados(item, catalogo);
                resultado.Add(item);
            }

            return resultado
                .OrderBy(m => m.Origem == ModOrigem.Oficial ? 0 : 1)
                .ThenBy(m => m.EhProtegidoNoob ? 0 : 1)
                .ThenByDescending(m => m.Ativo)
                .ThenBy(m => m.NomeExibicao, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void EscanearSecaoArquivos(
            Dictionary<string, ModItemInfo> destino,
            ModTipo tipo,
            string dirRaiz,
            bool ativo,
            bool emPrivados,
            HashSet<string> extensoes,
            Dictionary<string, string> manifestoOficial,
            Dictionary<string, RegistroArquivoGrandeLocal> grandesOficiais,
            List<string> listaPublico,
            List<string> listaSomentePublico,
            bool ignorarSubpastaGrafico)
        {
            if (string.IsNullOrEmpty(dirRaiz) || !Directory.Exists(dirRaiz))
                return;

            string secPref = tipo == ModTipo.Patcher ? "patchers/" : "plugins/";
            string prefRepo = AppConfig.PastaBepInEx + "/" + secPref;
            string prefGraf = GraficoService.PastaGrafico + "/";

            foreach (string arq in Directory.GetFiles(dirRaiz, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(arq);
                if (string.IsNullOrEmpty(ext) || !extensoes.Contains(ext))
                    continue;

                string relSecao = GameStorageService.ObterCaminhoRelativo(dirRaiz, arq).Replace('\\', '/');
                if (ignorarSubpastaGrafico && relSecao.StartsWith(prefGraf, StringComparison.OrdinalIgnoreCase))
                    continue;

                string chave = secPref + relSecao;
                if (destino.ContainsKey(chave))
                    continue;

                string nomeArq = Path.GetFileName(arq);
                string relRepo = prefRepo + relSecao;
                bool ehOficial = manifestoOficial.ContainsKey(relRepo) || grandesOficiais.ContainsKey(relRepo);
                bool ehNoob = string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase) && EhModProtegidoNoob(nomeArq);

                long bytes = 0;
                try { bytes = new FileInfo(arq).Length; } catch { }

                string pastaPaiNome = "";
                int barra = relSecao.IndexOf('/');
                if (barra > 0)
                    pastaPaiNome = relSecao.Substring(0, barra);

                ModoPublicoMod modoPub = ModoPublicoMod.Privado;
                if (SyncConfigService.ArquivoConfirmadoParaPublico(relSecao, listaSomentePublico))
                    modoPub = ModoPublicoMod.SomentePublico;
                else if (SyncConfigService.ArquivoConfirmadoParaPublico(relSecao, listaPublico))
                    modoPub = ModoPublicoMod.Publico;

                destino[chave] = new ModItemInfo
                {
                    ChaveId = chave,
                    EntradaDisco = nomeArq,
                    Extensao = ext.ToLowerInvariant(),
                    PastaPaiNome = pastaPaiNome,
                    CaminhoRelativoSecao = relSecao,
                    CaminhoCompletoAtual = arq,
                    Tipo = tipo,
                    Origem = (ehOficial || (manifestoOficial.Count == 0 && ehNoob)) ? ModOrigem.Oficial : ModOrigem.Extra,
                    Ativo = ativo,
                    EmPrivados = emPrivados,
                    ModoPublico = modoPub,
                    EhProtegidoNoob = ehNoob,
                    TamanhoBytes = bytes
                };
            }
        }

        private static string EncontrarArquivoNaArvorePai(string caminhoArquivo, string nomeProcurar)
        {
            try
            {
                string dir = Path.GetDirectoryName(caminhoArquivo);
                for (int nivel = 0; nivel < 2 && !string.IsNullOrEmpty(dir); nivel++)
                {
                    string nomeDir = Path.GetFileName(dir);
                    if (nomeDir.Equals("plugins", StringComparison.OrdinalIgnoreCase) ||
                        nomeDir.Equals("patchers", StringComparison.OrdinalIgnoreCase) ||
                        nomeDir.Equals(AppConfig.PastaBepInEx, StringComparison.OrdinalIgnoreCase))
                        break;

                    string cand = Path.Combine(dir, nomeProcurar);
                    if (File.Exists(cand))
                        return cand;

                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch { }
            return null;
        }

        private static void EnriquecerComMetadados(ModItemInfo item, Dictionary<string, ModCatalogEntry> catalogo)
        {
            string nomeBase = Path.GetFileNameWithoutExtension(item.EntradaDisco);
            item.NomeExibicao = nomeBase;

            // 1. Leitura de manifest.json e icon.png da pasta pai (somente visual, sem listar a pasta como mod)
            string manifestPath = EncontrarArquivoNaArvorePai(item.CaminhoCompletoAtual, "manifest.json");
            if (!string.IsNullOrEmpty(manifestPath))
            {
                try
                {
                    string json = File.ReadAllText(manifestPath, Encoding.UTF8);
                    if (!string.IsNullOrEmpty(json) && json[0] == '\uFEFF') json = json.Substring(1);
                    var ser = new JavaScriptSerializer();
                    var d = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (d != null)
                    {
                        string v = Str(d, "version_number");
                        string desc = Str(d, "description");
                        string url = Str(d, "website_url");
                        if (!string.IsNullOrEmpty(v)) item.Versao = v;
                        if (!string.IsNullOrEmpty(desc)) item.Descricao = desc;
                        if (!string.IsNullOrEmpty(url) && url.IndexOf("thunderstore.io", StringComparison.OrdinalIgnoreCase) >= 0)
                            item.UrlThunderstore = url;
                        var deps = StrList(d, "dependencies");
                        if (deps.Count > 0) item.Dependencias = deps;
                    }
                }
                catch { }
            }

            string iconLocal = EncontrarArquivoNaArvorePai(item.CaminhoCompletoAtual, "icon.png");
            if (!string.IsNullOrEmpty(iconLocal))
                item.CaminhoIconeLocal = iconLocal;

            // 2. Versao e autor via FileVersionInfo (apenas .dll)
            if (!item.EhBundle && File.Exists(item.CaminhoCompletoAtual))
            {
                try
                {
                    var fvi = FileVersionInfo.GetVersionInfo(item.CaminhoCompletoAtual);
                    if (string.IsNullOrEmpty(item.Versao))
                    {
                        string fv = (fvi.ProductVersion ?? fvi.FileVersion ?? "").Trim();
                        if (!string.IsNullOrEmpty(fv) && fv != "0.0.0.0")
                        {
                            int plus = fv.IndexOf('+');
                            if (plus > 0) fv = fv.Substring(0, plus);
                            item.Versao = fv;
                        }
                    }
                    if (string.IsNullOrEmpty(item.Autor) && !string.IsNullOrEmpty(fvi.CompanyName))
                        item.Autor = fvi.CompanyName.Trim();
                    if (string.IsNullOrEmpty(item.Descricao) && !string.IsNullOrEmpty(fvi.FileDescription) &&
                        !string.Equals(fvi.FileDescription.Trim(), nomeBase, StringComparison.OrdinalIgnoreCase))
                        item.Descricao = fvi.FileDescription.Trim();
                }
                catch { }
            }

            // 3. Deduz Autor da pasta pai no padrao Thunderstore (Author-ModName)
            if (string.IsNullOrEmpty(item.Autor) && !string.IsNullOrEmpty(item.PastaPaiNome) && item.PastaPaiNome.Contains("-"))
            {
                int h = item.PastaPaiNome.IndexOf('-');
                if (h > 1 && h < item.PastaPaiNome.Length - 2)
                {
                    string possivelAutor = item.PastaPaiNome.Substring(0, h).Trim();
                    if (!possivelAutor.Equals("BepInEx", StringComparison.OrdinalIgnoreCase))
                        item.Autor = possivelAutor;
                }
            }

            // 4. Metadados embutidos dos mods exclusivos NoobSupremo
            if (CatalogoNoobEmbutido.TryGetValue(nomeBase, out var noobInfo))
            {
                AplicarEntradaCatalogo(item, noobInfo, substituirNome: true);
            }
            else if (item.EhProtegidoNoob)
            {
                if (string.IsNullOrEmpty(item.Autor)) item.Autor = "NoobSupremo";
                if (string.IsNullOrEmpty(item.Descricao))
                    item.Descricao = "Mod exclusivo do ModPack NoobSupremo (protegido contra desativação).";
                if (string.IsNullOrEmpty(item.Categorias)) item.Categorias = "Essencial, NoobSupremo";
            }

            // 5. Metadados do mods_catalog.json / cache local Thunderstore
            if (catalogo != null && catalogo.Count > 0)
            {
                if (catalogo.TryGetValue(item.ChaveId, out var catExact) ||
                    catalogo.TryGetValue(item.EntradaDisco, out catExact) ||
                    catalogo.TryGetValue(nomeBase, out catExact) ||
                    (!string.IsNullOrEmpty(item.PastaPaiNome) && catalogo.TryGetValue(item.PastaPaiNome, out catExact)))
                {
                    AplicarEntradaCatalogo(item, catExact, substituirNome: false);
                }
            }

            if (string.IsNullOrEmpty(item.Autor))
                item.Autor = item.EhProtegidoNoob ? "NoobSupremo" : "Comunidade R.E.P.O.";
            if (string.IsNullOrEmpty(item.Versao))
                item.Versao = item.EhBundle ? "Bundle" : "—";
            if (string.IsNullOrEmpty(item.Descricao))
                item.Descricao = item.EhBundle
                    ? $"Pacote de recursos ({item.Extensao}) carregado pelo R.E.P.O. / REPOLib."
                    : (item.Origem == ModOrigem.Oficial
                        ? "Mod integrante do ModPack oficial. Clique em '↻ Atualizar' para buscar dados no Thunderstore."
                        : "Mod extra / pessoal instalado fora do ModPack oficial.");
        }

        private static void AplicarEntradaCatalogo(ModItemInfo item, ModCatalogEntry cat, bool substituirNome)
        {
            if (cat == null) return;
            if (substituirNome && !string.IsNullOrEmpty(cat.Nome)) item.NomeExibicao = cat.Nome;
            if (!string.IsNullOrEmpty(cat.Autor)) item.Autor = cat.Autor;
            if (!string.IsNullOrEmpty(cat.Guid)) item.Guid = cat.Guid;
            if (!string.IsNullOrEmpty(cat.Versao) && (string.IsNullOrEmpty(item.Versao) || item.Versao == "—"))
                item.Versao = cat.Versao;
            if (!string.IsNullOrEmpty(cat.Descricao)) item.Descricao = cat.Descricao;
            if (!string.IsNullOrEmpty(cat.UrlThunderstore)) item.UrlThunderstore = cat.UrlThunderstore;
            if (!string.IsNullOrEmpty(cat.UrlIcone)) item.UrlIcone = cat.UrlIcone;
            if (cat.Downloads > 0) item.Downloads = cat.Downloads;
            if (!string.IsNullOrEmpty(cat.DataAtualizacao)) item.DataAtualizacao = cat.DataAtualizacao;
            if (!string.IsNullOrEmpty(cat.Categorias)) item.Categorias = cat.Categorias;
            if (cat.Dependencias != null && cat.Dependencias.Count > 0)
                item.Dependencias = new List<string>(cat.Dependencias);
        }

        /// <summary>
        /// Move APENAS o arquivo carregavel (.dll/.repobundle/.hhh), preservando a subpasta relativa.
        /// Nunca apaga pastas irmas nem .repobundle adjacentes.
        /// </summary>
        public static bool AlternarModAtivo(
            string pastaJogo,
            ModItemInfo item,
            bool ativar,
            bool modoAdmin,
            Action<string, string> aoLog,
            out string erro)
        {
            erro = null;
            if (string.IsNullOrEmpty(pastaJogo) || item == null)
            {
                erro = "Mod inválido.";
                return false;
            }

            if (!ativar && item.EhProtegidoNoob)
            {
                erro = $"O mod '{item.NomeExibicao}' faz parte do núcleo NoobSupremo e não pode ser desativado.";
                return false;
            }

            if (item.Ativo == ativar && !item.EmPrivados)
                return true;

            var p = RepoPaths.De(pastaJogo);
            string sub = item.Tipo == ModTipo.Patcher ? "patchers" : "plugins";
            string relWin = item.CaminhoRelativoSecao.Replace('/', Path.DirectorySeparatorChar);

            string destino = !ativar
                ? Path.Combine(p.ModsDesativados, sub, relWin)
                : Path.Combine(p.BepInEx, sub, relWin);

            try
            {
                GameStorageService.EncerrarProcessosAuxiliaresDoJogo(pastaJogo);

                if (!File.Exists(item.CaminhoCompletoAtual))
                {
                    erro = "Arquivo do mod não encontrado no disco: " + item.CaminhoCompletoAtual;
                    return false;
                }

                GameStorageService.MoverArquivoSeguro(item.CaminhoCompletoAtual, destino);
                DiskHashCache.InvalidarArquivo(item.CaminhoCompletoAtual);
                DiskHashCache.InvalidarArquivo(destino);

                GameStorageService.LimparPastasVazias(p.ModsDesativados);
                GameStorageService.RemoverPastaSeVazia(p.ModsDesativados);
                GameStorageService.LimparPastasVazias(p.ModsPrivados);
                GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);

                item.Ativo = ativar;
                item.EmPrivados = false;
                item.CaminhoCompletoAtual = destino;

                aoLog?.Invoke(ativar ? "MOD-ON" : "MOD-OFF",
                    ativar
                        ? $"Arquivo REATIVADO: {item.EntradaDisco} ({item.CaminhoRelativoSecao})"
                        : $"Arquivo DESATIVADO (movido p/ {AppConfig.PastaModsDesativados}): {item.EntradaDisco}");

                return true;
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return false;
            }
        }

        // ============================================================
        // #21: SINCRONIZADOR HIBRIDO THUNDERSTORE (POR MOD/VERSAO)
        // ============================================================
        public static async Task<ResultadoAtualizarCatalogo> AtualizarCatalogoThunderstoreAsync(
            string pastaJogo,
            bool modoAdmin,
            Action<string> aoStatus,
            bool forcar = false,
            CancellationToken ct = default(CancellationToken))
        {
            var res = new ResultadoAtualizarCatalogo();
            try
            {
                var modsLocais = await Task.Run(() => EscanearTodosMods(pastaJogo, modoAdmin), ct).ConfigureAwait(false);
                res.TotalEscaneados = modsLocais.Count;

                var settings = AppSettingsStore.Load();
                var knownVersions = settings.KnownModVersions ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var catalogoAtual = LerCatalogoLocal(pastaJogo);

                var pendentes = new List<ModItemInfo>();
                foreach (var m in modsLocais)
                {
                    if (m.EhProtegidoNoob)
                    {
                        res.TotalNoobExclusivos++;
                        continue;
                    }

                    bool temNoCatalogo = catalogoAtual.ContainsKey(m.ChaveId);
                    bool mesmaVersao = knownVersions.TryGetValue(m.ChaveId, out string vAnt) &&
                                       string.Equals(vAnt ?? "", m.Versao ?? "", StringComparison.OrdinalIgnoreCase);

                    if (forcar || !temNoCatalogo || !mesmaVersao)
                        pendentes.Add(m);
                }

                // Se nenhum mod mudou ou entrou e nao foi forcado -> 0 requisicoes HTTP!
                if (!forcar && pendentes.Count == 0)
                {
                    res.Sucesso = true;
                    res.UsouCacheSemRede = true;
                    res.TotalEncontradosThunderstore = modsLocais.Count(m => !m.EhProtegidoNoob && !string.IsNullOrEmpty(m.UrlThunderstore));
                    return res;
                }

                // 1) Tenta consulta individual (~2 KB cada) para mods com autor+pacote conhecidos
                var aindaPendentes = new List<ModItemInfo>();
                if (!forcar && pendentes.Count <= 12)
                {
                    aoStatus?.Invoke($"Consultando {pendentes.Count} mod(s) novo(s) no Thunderstore...");
                    foreach (var m in pendentes)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (TentarExtrairOwnerEPacote(m, out string owner, out string pkgName))
                        {
                            var single = await ConsultarPacoteIndividualAsync(owner, pkgName, ct).ConfigureAwait(false);
                            if (single != null)
                            {
                                single.Id = m.ChaveId;
                                catalogoAtual[m.ChaveId] = single;
                                continue;
                            }
                        }
                        aindaPendentes.Add(m);
                    }
                }
                else
                {
                    aindaPendentes.AddRange(pendentes);
                }

                // 2) Somente baixa o catalogo geral se forcado ou se restarem mods sem autor identificavel
                if (forcar || aindaPendentes.Count > 0)
                {
                    aoStatus?.Invoke("Consultando catálogo Thunderstore...");
                    string json = await HttpDownloadService.GetStringAsync(
                        UrlThunderstoreRepoPackages,
                        timeoutSeconds: 40,
                        maxRetries: 2,
                        cancellationToken: ct).ConfigureAwait(false);

                    if (string.IsNullOrWhiteSpace(json))
                    {
                        res.Erro = "O Thunderstore retornou resposta vazia.";
                        return res;
                    }

                    aoStatus?.Invoke("Cruzando mods locais com Thunderstore...");
                    await Task.Run(() =>
                    {
                        var pacotes = ParsePacotesThunderstore(json);
                        foreach (var mod in aindaPendentes)
                        {
                            var matched = EncontrarMelhorPacoteThunderstore(mod, pacotes);
                            if (matched != null)
                            {
                                matched.Id = mod.ChaveId;
                                catalogoAtual[mod.ChaveId] = matched;
                            }
                        }
                    }, ct).ConfigureAwait(false);
                }

                // 3) Monta e persiste o JSON atualizado + versoes conhecidas no settings.json
                await Task.Run(() =>
                {
                    var entradasFinais = new List<Dictionary<string, object>>();
                    var novasVersoes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var mod in modsLocais)
                    {
                        novasVersoes[mod.ChaveId] = mod.Versao ?? "";
                        ModCatalogEntry matched = null;

                        if (mod.EhProtegidoNoob)
                        {
                            string baseNome = Path.GetFileNameWithoutExtension(mod.EntradaDisco);
                            CatalogoNoobEmbutido.TryGetValue(baseNome, out matched);
                            if (matched == null)
                            {
                                matched = new ModCatalogEntry
                                {
                                    Nome = mod.NomeExibicao,
                                    Autor = "NoobSupremo",
                                    Guid = mod.Guid,
                                    Versao = mod.Versao == "—" ? "" : mod.Versao,
                                    Descricao = mod.Descricao,
                                    Categorias = "Essencial, NoobSupremo"
                                };
                            }
                        }
                        else if (catalogoAtual.TryGetValue(mod.ChaveId, out matched))
                        {
                            res.TotalEncontradosThunderstore++;
                        }

                        if (matched == null) continue;

                        entradasFinais.Add(new Dictionary<string, object>
                        {
                            ["id"] = mod.ChaveId,
                            ["name"] = !string.IsNullOrEmpty(matched.Nome) ? matched.Nome : mod.NomeExibicao,
                            ["author"] = matched.Autor ?? "",
                            ["guid"] = !string.IsNullOrEmpty(matched.Guid) ? matched.Guid : (mod.Guid ?? ""),
                            ["version"] = !string.IsNullOrEmpty(matched.Versao) ? matched.Versao : (mod.Versao == "—" ? "" : mod.Versao),
                            ["description"] = matched.Descricao ?? "",
                            ["url"] = matched.UrlThunderstore ?? "",
                            ["icon"] = matched.UrlIcone ?? "",
                            ["downloads"] = matched.Downloads,
                            ["updated"] = matched.DataAtualizacao ?? "",
                            ["categories"] = matched.Categorias ?? "",
                            ["dependencies"] = matched.Dependencias ?? new List<string>()
                        });
                    }

                    var payload = new Dictionary<string, object>
                    {
                        ["schemaVersion"] = 2,
                        ["generatedAt"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
                        ["mods"] = entradasFinais
                    };

                    var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    string saidaJson = ser.Serialize(payload);

                    try
                    {
                        Directory.CreateDirectory(AppConfig.PastaDadosAppLocal);
                        GameStorageService.EscreverTextoSeguro(AppConfig.CaminhoCatalogoModsCache, saidaJson);
                    }
                    catch { }

                    AppSettingsStore.Update(s =>
                    {
                        s.KnownModVersions = novasVersoes;
                        s.LastThunderstoreSyncUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                    });

                    if (modoAdmin)
                    {
                        try
                        {
                            GameStorageService.EscreverTextoSeguro(RepoPaths.De(pastaJogo).ModsCatalogJson, saidaJson);
                        }
                        catch { }

#if !STORE_BUILD
                        string pastaBeta = ConfigLocksAdminService.ObterPastaRepoBetaSalvaOuPadrao();
                        if (!string.IsNullOrEmpty(pastaBeta) && Directory.Exists(Path.Combine(pastaBeta, ".git")))
                        {
                            GameStorageService.EscreverTextoSeguro(RepoPaths.De(pastaBeta).ModsCatalogJson, saidaJson);
                            res.SalvouNoGitBeta = true;
                        }
#endif
                    }
                }, ct).ConfigureAwait(false);

                res.Sucesso = true;
                return res;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                res.Erro = ex.Message;
                return res;
            }
        }

        private static bool TentarExtrairOwnerEPacote(ModItemInfo mod, out string owner, out string pkgName)
        {
            owner = "";
            pkgName = "";

            if (!string.IsNullOrEmpty(mod.PastaPaiNome) && mod.PastaPaiNome.Contains("-"))
            {
                int h = mod.PastaPaiNome.IndexOf('-');
                if (h > 1 && h < mod.PastaPaiNome.Length - 2)
                {
                    string o = mod.PastaPaiNome.Substring(0, h).Trim();
                    string p = mod.PastaPaiNome.Substring(h + 1).Trim();
                    if (!o.Equals("BepInEx", StringComparison.OrdinalIgnoreCase) && !p.Contains("/"))
                    {
                        owner = o;
                        pkgName = p;
                        return true;
                    }
                }
            }
            return false;
        }

        private static async Task<ModCatalogEntry> ConsultarPacoteIndividualAsync(string owner, string pkgName, CancellationToken ct)
        {
            try
            {
                string url = string.Format(UrlThunderstoreSinglePackageFmt, Uri.EscapeDataString(owner), Uri.EscapeDataString(pkgName));
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 12, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var d = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (d == null) return null;

                var latest = d.TryGetValue("latest", out object lo) ? lo as Dictionary<string, object> : null;
                string dataUpd = "";
                string rawDate = latest != null ? Str(latest, "date_created") : Str(d, "date_updated");
                if (!string.IsNullOrEmpty(rawDate) &&
                    DateTimeOffset.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    dataUpd = dto.ToLocalTime().ToString("dd/MM/yyyy");

                return new ModCatalogEntry
                {
                    Nome = Str(d, "name"),
                    Autor = Str(d, "owner"),
                    Versao = latest != null ? Str(latest, "version_number") : "",
                    Descricao = latest != null ? Str(latest, "description") : "",
                    UrlThunderstore = Str(d, "package_url"),
                    UrlIcone = latest != null ? Str(latest, "icon") : "",
                    Downloads = latest != null ? Int(latest, "downloads") : 0,
                    DataAtualizacao = dataUpd,
                    Dependencias = latest != null ? StrList(latest, "dependencies") : new List<string>()
                };
            }
            catch
            {
                return null;
            }
        }

        private sealed class PacoteTs
        {
            public string Name;
            public string Owner;
            public string FullName;
            public string Url;
            public string Categories;
            public string Version;
            public string Description;
            public string Icon;
            public int Downloads;
            public string Updated;
            public List<string> Dependencies;
            public string NormName;
            public string NormFull;
        }

        private static List<PacoteTs> ParsePacotesThunderstore(string json)
        {
            var lista = new List<PacoteTs>();
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var arr = ser.DeserializeObject(json) as object[];
            if (arr == null) return lista;

            foreach (object o in arr)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;

                string name = Str(d, "name");
                string owner = Str(d, "owner");
                string full = Str(d, "full_name");
                string url = Str(d, "package_url");
                var cats = StrList(d, "categories");

                var versions = d.TryGetValue("versions", out object vo) ? vo as object[] : null;
                var latest = (versions != null && versions.Length > 0) ? versions[0] as Dictionary<string, object> : null;

                int totalDl = 0;
                if (versions != null)
                {
                    foreach (object vObj in versions)
                        if (vObj is Dictionary<string, object> vd) totalDl += Int(vd, "downloads");
                }

                string dataUpd = "";
                string rawDate = latest != null ? Str(latest, "date_created") : Str(d, "date_updated");
                if (!string.IsNullOrEmpty(rawDate) &&
                    DateTimeOffset.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                {
                    dataUpd = dto.ToLocalTime().ToString("dd/MM/yyyy");
                }

                lista.Add(new PacoteTs
                {
                    Name = name,
                    Owner = owner,
                    FullName = full,
                    Url = url,
                    Categories = string.Join(", ", cats),
                    Version = latest != null ? Str(latest, "version_number") : "",
                    Description = latest != null ? Str(latest, "description") : "",
                    Icon = latest != null ? Str(latest, "icon") : "",
                    Downloads = totalDl,
                    Updated = dataUpd,
                    Dependencies = latest != null ? StrList(latest, "dependencies") : new List<string>(),
                    NormName = Norm(name),
                    NormFull = Norm(full)
                });
            }

            return lista;
        }

        private static ModCatalogEntry EncontrarMelhorPacoteThunderstore(ModItemInfo mod, List<PacoteTs> pacotes)
        {
            string normArq = Norm(Path.GetFileNameWithoutExtension(mod.EntradaDisco));
            string normPasta = Norm(mod.PastaPaiNome);
            string normAutor = Norm(mod.Autor);

            PacoteTs melhor = null;
            int melhorScore = 0;

            foreach (var p in pacotes)
            {
                if (string.IsNullOrEmpty(p.NormName)) continue;

                int score = 0;
                if (!string.IsNullOrEmpty(normPasta) && normPasta == p.NormFull && normPasta.Length >= 4) score += 150;
                if (normArq == p.NormName && normArq.Length >= 3) score += 115;
                if (!string.IsNullOrEmpty(normPasta) && normPasta == p.NormName && normPasta.Length >= 3) score += 105;
                if (!string.IsNullOrEmpty(normAutor) && Norm(p.Owner) == normAutor &&
                    (normArq == p.NormName || p.NormName.Contains(normArq) || normArq.Contains(p.NormName)))
                    score += 55;

                if (score == 0 && normArq.Length >= 5 && p.NormName.Length >= 5 &&
                    (normArq.Contains(p.NormName) || p.NormName.Contains(normArq)))
                {
                    score = 50;
                }

                if (score > melhorScore || (score == melhorScore && score > 0 && melhor != null && p.Downloads > melhor.Downloads))
                {
                    melhorScore = score;
                    melhor = p;
                }
            }

            if (melhor == null || melhorScore < 50)
                return null;

            return new ModCatalogEntry
            {
                Nome = melhor.Name,
                Autor = melhor.Owner,
                Versao = melhor.Version,
                Descricao = melhor.Description,
                UrlThunderstore = melhor.Url,
                UrlIcone = melhor.Icon,
                Downloads = melhor.Downloads,
                DataAtualizacao = melhor.Updated,
                Categorias = melhor.Categories,
                Dependencias = melhor.Dependencies
            };
        }

        public static async Task<Image> CarregarIconeAsync(ModItemInfo item)
        {
            if (item == null) return null;

            try
            {
                if (!string.IsNullOrEmpty(item.CaminhoIconeLocal) && File.Exists(item.CaminhoIconeLocal))
                    return await Task.Run(() => CarregarBitmapSeguro(item.CaminhoIconeLocal)).ConfigureAwait(false);

                if (!string.IsNullOrEmpty(item.UrlIcone) && item.UrlIcone.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    string cachePath = ObterCaminhoCacheIcone(item.UrlIcone);
                    if (!File.Exists(cachePath))
                    {
                        Directory.CreateDirectory(PastaCacheIcones);
                        byte[] bytes = await HttpDownloadService.GetBytesAsync(item.UrlIcone, timeoutSeconds: 15, maxRetries: 1).ConfigureAwait(false);
                        if (bytes != null && bytes.Length > 64)
                            File.WriteAllBytes(cachePath, bytes);
                    }

                    if (File.Exists(cachePath))
                        return await Task.Run(() => CarregarBitmapSeguro(cachePath)).ConfigureAwait(false);
                }
            }
            catch { }

            return await Task.Run(() => GerarIconePlaceholder(item)).ConfigureAwait(false);
        }

        private static Bitmap CarregarBitmapSeguro(string caminho)
        {
            byte[] bytes = File.ReadAllBytes(caminho);
            using (var ms = new MemoryStream(bytes))
            using (var img = Image.FromStream(ms))
            {
                var bmp = new Bitmap(64, 64);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawImage(img, 0, 0, 64, 64);
                }
                return bmp;
            }
        }

        private static Bitmap GerarIconePlaceholder(ModItemInfo item)
        {
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = item.EhProtegidoNoob
                    ? Color.FromArgb(18, 52, 34)
                    : (item.EhBundle ? Color.FromArgb(32, 26, 52) : (item.Origem == ModOrigem.Oficial ? Color.FromArgb(20, 38, 56) : Color.FromArgb(36, 30, 48)));
                Color border = item.EhProtegidoNoob
                    ? Color.FromArgb(34, 197, 94)
                    : (item.EhBundle ? Color.FromArgb(192, 132, 252) : (item.Origem == ModOrigem.Oficial ? Color.FromArgb(56, 189, 248) : Color.FromArgb(168, 85, 247)));

                using (var br = new SolidBrush(bg))
                using (var pen = new Pen(border, 2f))
                {
                    g.FillRectangle(br, 1, 1, 62, 62);
                    g.DrawRectangle(pen, 1, 1, 61, 61);
                }

                string iniciais = ObterIniciais(item.NomeExibicao);
                using (var f = new Font("Consolas", 18F, FontStyle.Bold))
                using (var tb = new SolidBrush(Color.FromArgb(240, 244, 248)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(iniciais, f, tb, new RectangleF(0, 0, 64, 64), sf);
                }
            }
            return bmp;
        }

        private static string ObterIniciais(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return "MD";
            var letras = Regex.Matches(nome, @"[A-Z0-9]").Cast<Match>().Select(m => m.Value).ToList();
            if (letras.Count >= 2) return letras[0] + letras[1];
            string limpo = Regex.Replace(nome, @"[^a-zA-Z0-9]", "").ToUpperInvariant();
            if (limpo.Length >= 2) return limpo.Substring(0, 2);
            return limpo.Length == 1 ? limpo : "MD";
        }

        private static string ObterCaminhoCacheIcone(string url)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(url));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return Path.Combine(PastaCacheIcones, sb + ".png");
            }
        }

        public static string FormatarTamanho(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString("F1", CultureInfo.InvariantCulture) + " KB";
            return (kb / 1024.0).ToString("F2", CultureInfo.InvariantCulture) + " MB";
        }

        private static string Norm(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), @"[^a-z0-9]", "");

        private static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out object v) && v != null ? v.ToString().Trim() : "";

        private static int Int(Dictionary<string, object> d, string k)
        {
            if (d != null && d.TryGetValue(k, out object v) && v != null)
            {
                try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { }
            }
            return 0;
        }

        private static List<string> StrList(Dictionary<string, object> d, string k)
        {
            var res = new List<string>();
            if (d != null && d.TryGetValue(k, out object v) && v is IEnumerable en && !(v is string))
            {
                foreach (object item in en)
                    if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                        res.Add(item.ToString().Trim());
            }
            return res;
        }
    }
}
