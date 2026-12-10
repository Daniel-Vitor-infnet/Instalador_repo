using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RepoModManager
{
    internal enum SeveridadeAuditoria
    {
        Erro,
        Aviso,
        Ok
    }

    internal sealed class ItemAuditoriaPack
    {
        public SeveridadeAuditoria Severidade { get; set; }
        public string Categoria { get; set; } = "";
        public string Arquivo { get; set; } = "";
        public string Mensagem { get; set; } = "";
    }

    internal sealed class RelatorioAuditoriaPack
    {
        public string Alvo { get; set; } = "";
        public List<ItemAuditoriaPack> Itens { get; } = new List<ItemAuditoriaPack>();

        public int TotalErros => Itens.Count(i => i.Severidade == SeveridadeAuditoria.Erro);
        public int TotalAvisos => Itens.Count(i => i.Severidade == SeveridadeAuditoria.Aviso);
        public int TotalOk => Itens.Count(i => i.Severidade == SeveridadeAuditoria.Ok);

        public void Add(SeveridadeAuditoria sev, string cat, string arq, string msg)
        {
            Itens.Add(new ItemAuditoriaPack
            {
                Severidade = sev,
                Categoria = cat,
                Arquivo = arq,
                Mensagem = msg
            });
        }

        public string GerarTextoResumo()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== AUDITORIA DO MODPACK (RepoModManager v" + AppConfig.VersaoApp + ") ===");
            sb.AppendLine("Alvo: " + Alvo);
            sb.AppendLine($"Resumo: {TotalErros} erro(s) | {TotalAvisos} aviso(s) | {TotalOk} verificação(ões) OK");
            sb.AppendLine();

            foreach (var it in Itens)
            {
                string tag = it.Severidade == SeveridadeAuditoria.Erro ? "[ERRO]"
                    : (it.Severidade == SeveridadeAuditoria.Aviso ? "[AVISO]" : "[OK]");
                string arq = string.IsNullOrEmpty(it.Arquivo) ? "" : (" (" + it.Arquivo + ")");
                sb.AppendLine($"{tag} [{it.Categoria}]{arq} {it.Mensagem}");
            }

            return sb.ToString();
        }
    }

    internal static class PackIntegrityAuditor
    {
        public static RelatorioAuditoriaPack AuditarPasta(string pastaBase, bool incluirListasAdmin)
        {
            var rel = new RelatorioAuditoriaPack { Alvo = pastaBase ?? "" };
            if (string.IsNullOrEmpty(pastaBase) || !Directory.Exists(pastaBase))
            {
                rel.Add(SeveridadeAuditoria.Erro, "PASTA", "", "Pasta alvo não encontrada.");
                return rel;
            }

            var p = RepoPaths.De(pastaBase);
            if (!Directory.Exists(p.BepInEx))
            {
                rel.Add(SeveridadeAuditoria.Erro, "ESTRUTURA", "BepInEx", "Pasta BepInEx não existe neste local.");
                return rel;
            }

            // 1. Contrato pack_manifest.json
            PackManifest manifest = AuditarPackManifest(p, rel);

            // 2. Regras de LogsConfig.txt e NoobPerformeConfig.txt contra BepInEx\config
            AuditarArquivoRegrasCfg(p, p.LogsConfigTxt, "LOGS", "LogsConfig.txt", obrigatorio: false, rel);

            string perfPath = p.ResolverNoobPerformeConfigTxt();
            if (File.Exists(p.NoobPerformeConfigLegadoTxt) && !File.Exists(p.NoobPerformeConfigTxt))
            {
                rel.Add(SeveridadeAuditoria.Aviso, "PERFORME", AppConfig.ArquivoNoobPerformeConfigLegado,
                    "Ainda usando o nome antigo com erro de digitação ('NoobPerfomeConfig.txt'). Renomeie para 'NoobPerformeConfig.txt'.");
            }
            AuditarArquivoRegrasCfg(p, perfPath, "PERFORME", Path.GetFileName(perfPath), obrigatorio: false, rel);

            // 3. Perfis Gráficos (BepInEx\grafico\*)
            AuditarPerfisGraficos(p, manifest, rel);

            // 4. large_files.json (duplicidade ou JSON quebrado)
            AuditarLargeFilesJson(p, rel);

            // 5. Plugins base limpa (baseCleanPlugins)
            AuditarPluginsBaseLimpa(p, manifest, rel);

            // 6. Listas exclusivas do ADM (Publico.txt e net_rules.dat)
            if (incluirListasAdmin)
            {
                AuditarListaPublico(p, rel);
                AuditarConfigsTravadasAdm(p, rel);
            }

            return rel;
        }

        private static PackManifest AuditarPackManifest(RepoPaths p, RelatorioAuditoriaPack rel)
        {
            if (!File.Exists(p.PackManifestJson))
            {
                rel.Add(SeveridadeAuditoria.Aviso, "MANIFEST", PackManifestService.RelativoPackManifest,
                    "Arquivo pack_manifest.json não encontrado (usando regras padrão embutidas).");
                return PackManifestService.CriarPadrao();
            }

            var m = PackManifestService.TentarParseArquivo(p.PackManifestJson, out string erro);
            if (m == null)
            {
                rel.Add(SeveridadeAuditoria.Erro, "MANIFEST", PackManifestService.RelativoPackManifest,
                    "JSON inválido em pack_manifest.json: " + erro);
                return PackManifestService.CriarPadrao();
            }

            int faltando = 0;
            foreach (string f in m.ManagedNoobFiles)
            {
                if (f.EndsWith(AppConfig.ArquivoNoobPerformeConfigLegado, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(p.NoobPerformeConfigTxt))
                    continue;

                string disco = p.CombinarRelativo(f);
                if (!File.Exists(disco))
                {
                    faltando++;
                    rel.Add(SeveridadeAuditoria.Erro, "MANIFEST", f,
                        "Arquivo listado em managedNoobFiles não existe no disco.");
                }
            }

            if (faltando == 0)
                rel.Add(SeveridadeAuditoria.Ok, "MANIFEST", PackManifestService.RelativoPackManifest,
                    $"pack_manifest.json válido ({m.ManagedNoobFiles.Count} arquivo(s) gerenciados, {m.GraphicProfiles.Count} perfil(is) gráficos).");

            return m;
        }

        private static void AuditarArquivoRegrasCfg(
            RepoPaths p,
            string caminhoTxt,
            string categoria,
            string nomeExibicao,
            bool obrigatorio,
            RelatorioAuditoriaPack rel)
        {
            if (!File.Exists(caminhoTxt))
            {
                if (obrigatorio)
                    rel.Add(SeveridadeAuditoria.Erro, categoria, nomeExibicao, "Arquivo obrigatório não encontrado.");
                else
                    rel.Add(SeveridadeAuditoria.Aviso, categoria, nomeExibicao, "Arquivo não encontrado em BepInEx\\NoobSupremo.");
                return;
            }

            var regras = LogConfigManager.LoadRules(caminhoTxt);
            if (regras.Count == 0)
            {
                rel.Add(SeveridadeAuditoria.Aviso, categoria, nomeExibicao, "Nenhuma regra válida encontrada no arquivo.");
                return;
            }

            bool ehRepoGit = Directory.Exists(Path.Combine(p.Root, ".git"));
            bool ehCategoriaLogs = string.Equals(categoria, "LOGS", StringComparison.OrdinalIgnoreCase);
            int problemas = 0;
            int ausentesGeradosPeloJogo = 0;
            var cacheLinhas = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in regras)
            {
                string cfgPath = ResolverCfgParaAuditoria(p.Config, r.FileName);
                if (string.IsNullOrEmpty(cfgPath) || !File.Exists(cfgPath))
                {
                    string normRef = (r.FileName ?? "").Trim().Replace('/', '\\');
                    bool ehRuntimeNoob = normRef.StartsWith(@"..\NoobSupremo\", StringComparison.OrdinalIgnoreCase);

                    // No repositorio Git, apenas configs customizados sao commitados; os demais o proprio jogo gera ao abrir.
                    if (ehRuntimeNoob || (ehRepoGit && ehCategoriaLogs))
                    {
                        ausentesGeradosPeloJogo++;
                        continue;
                    }

                    problemas++;
                    var sevAusente = ehCategoriaLogs ? SeveridadeAuditoria.Aviso : SeveridadeAuditoria.Erro;
                    rel.Add(sevAusente, categoria, nomeExibicao,
                        $"Referência ausente: '{r.FileName}' ainda não existe em BepInEx\\config (chave '{r.Key}').");
                    continue;
                }

                if (!cacheLinhas.TryGetValue(cfgPath, out string[] linhas))
                {
                    try { linhas = File.ReadAllLines(cfgPath, Encoding.UTF8); }
                    catch { linhas = new string[0]; }
                    cacheLinhas[cfgPath] = linhas;
                }

                bool achou = ExisteChaveNoCfg(linhas, r.Section, r.Key, out bool achouSecao);
                if (!achou)
                {
                    problemas++;
                    string secTxt = string.IsNullOrEmpty(r.Section) ? "(qualquer seção)" : $"[{r.Section}]";
                    string motivo = (!string.IsNullOrEmpty(r.Section) && !achouSecao)
                        ? $"seção {secTxt} não encontrada"
                        : $"chave '{r.Key}' não encontrada em {secTxt}";
                    rel.Add(SeveridadeAuditoria.Aviso, categoria, r.FileName,
                        $"{nomeExibicao}: {motivo} (pode ter sido renomeada no mod).");
                }
            }

            if (problemas == 0)
            {
                int validadas = Math.Max(0, regras.Count - ausentesGeradosPeloJogo);
                string msgOk = ausentesGeradosPeloJogo > 0
                    ? $"OK: {validadas} regra(s) validadas no disco; {ausentesGeradosPeloJogo} pulada(s) (configs criadas pelo jogo/runtime)."
                    : $"Todas as {regras.Count} regra(s) bateram com arquivos e chaves reais em BepInEx\\config.";
                rel.Add(SeveridadeAuditoria.Ok, categoria, nomeExibicao, msgOk);
            }
        }

        private static void AuditarPerfisGraficos(RepoPaths p, PackManifest manifest, RelatorioAuditoriaPack rel)
        {
            if (!Directory.Exists(p.GraficoOrigem))
            {
                rel.Add(SeveridadeAuditoria.Aviso, "GRÁFICO", "BepInEx/grafico", "Pasta BepInEx\\grafico não encontrada.");
                return;
            }

            int problemas = 0;
            foreach (var kv in manifest.GraphicProfiles)
            {
                foreach (string pasta in kv.Value.Pastas)
                {
                    string dir = p.GraficoPerfilOrigem(pasta);
                    bool temArq = Directory.Exists(dir) && Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories).Length > 0;

                    // Batata pode operar apenas com Desempenho + NoobPerformeConfig.txt
                    if (!temArq && string.Equals(pasta, GraficoService.PerfilBatata, StringComparison.OrdinalIgnoreCase) &&
                        File.Exists(p.ResolverNoobPerformeConfigTxt()))
                    {
                        continue;
                    }

                    if (!temArq)
                    {
                        problemas++;
                        rel.Add(SeveridadeAuditoria.Aviso, "GRÁFICO", "BepInEx/grafico/" + pasta,
                            $"Perfil '{kv.Key}' referencia pasta vazia ou ausente: '{pasta}'.");
                    }
                }
            }

            if (problemas == 0)
                rel.Add(SeveridadeAuditoria.Ok, "GRÁFICO", "BepInEx/grafico",
                    $"Todos os {manifest.GraphicProfiles.Count} perfis gráficos declarados estão íntegros.");
        }

        private static void AuditarLargeFilesJson(RepoPaths p, RelatorioAuditoriaPack rel)
        {
            if (!File.Exists(p.LargeFilesJson))
                return;

            try
            {
                string json = File.ReadAllText(p.LargeFilesJson, Encoding.UTF8);
                if (!string.IsNullOrEmpty(json) && json[0] == '\uFEFF') json = json.Substring(1);
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("files"))
                {
                    rel.Add(SeveridadeAuditoria.Erro, "GRANDES", AppConfig.ArquivoManifestoGrandes,
                        "JSON válido, mas sem a propriedade 'files'.");
                    return;
                }

                int qtd = 0;
                int duplicadosNoRepo = 0;
                bool ehRepoGit = Directory.Exists(Path.Combine(p.Root, ".git"));

                var itens = root["files"] as System.Collections.IEnumerable;
                if (itens != null)
                {
                    foreach (object o in itens)
                    {
                        var d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        qtd++;

                        string path = d.TryGetValue("path", out object po) && po != null ? po.ToString().Trim() : "";
                        string url = d.TryGetValue("url", out object uo) && uo != null ? uo.ToString().Trim() : "";

                        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(url))
                        {
                            rel.Add(SeveridadeAuditoria.Erro, "GRANDES", AppConfig.ArquivoManifestoGrandes,
                                "Entrada incompleta em large_files.json (path ou url vazio).");
                            continue;
                        }

                        if (ehRepoGit && File.Exists(p.CombinarRelativo(path)))
                        {
                            duplicadosNoRepo++;
                            rel.Add(SeveridadeAuditoria.Aviso, "GRANDES", path,
                                "Arquivo está no large_files.json E também commitado dentro do repositório Git.");
                        }
                    }
                }

                if (duplicadosNoRepo == 0)
                    rel.Add(SeveridadeAuditoria.Ok, "GRANDES", AppConfig.ArquivoManifestoGrandes,
                        $"{qtd} arquivo(s) grande(s) validado(s) sem duplicidade.");
            }
            catch (Exception ex)
            {
                rel.Add(SeveridadeAuditoria.Erro, "GRANDES", AppConfig.ArquivoManifestoGrandes,
                    "Erro de sintaxe em large_files.json: " + ex.Message);
            }
        }

        private static void AuditarPluginsBaseLimpa(RepoPaths p, PackManifest manifest, RelatorioAuditoriaPack rel)
        {
            var arquivosPlugins = ColetarRelativosPluginsEPrivados(p);
            if (arquivosPlugins.Count == 0) return;

            int faltando = 0;
            foreach (string termo in manifest.BaseCleanPlugins)
            {
                bool existe = arquivosPlugins.Any(a => a.IndexOf(termo, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!existe)
                {
                    faltando++;
                    rel.Add(SeveridadeAuditoria.Aviso, "BASE LIMPA", termo,
                        $"Plugin '{termo}' listado em baseCleanPlugins não foi encontrado em plugins.");
                }
            }

            if (faltando == 0)
                rel.Add(SeveridadeAuditoria.Ok, "BASE LIMPA", "plugins",
                    $"Plugins da base limpa verificados ({string.Join(", ", manifest.BaseCleanPlugins)}).");
        }

        private static void AuditarListaPublico(RepoPaths p, RelatorioAuditoriaPack rel)
        {
            if (!File.Exists(p.ListaPublicoTxt)) return;

            var entradas = SyncConfigService.LerEntradasListaPublico(p.Root);
            if (entradas.Count == 0)
            {
                rel.Add(SeveridadeAuditoria.Aviso, "ADM", AppConfig.ArquivoListaPublico, "Publico.txt está vazio.");
                return;
            }

            var todos = ColetarRelativosPluginsEPrivados(p);
            int fantasmas = 0;

            foreach (string ent in entradas)
            {
                var unica = new List<string> { ent };
                bool casou = todos.Any(f => SyncConfigService.ArquivoConfirmadoParaPublico(f, unica));
                if (!casou)
                {
                    fantasmas++;
                    rel.Add(SeveridadeAuditoria.Aviso, "ADM", AppConfig.ArquivoListaPublico,
                        $"Entrada fantasma '{ent}': não bate com nenhum arquivo/pasta em plugins ou _Mods_Privados.");
                }
            }

            if (fantasmas == 0)
                rel.Add(SeveridadeAuditoria.Ok, "ADM", AppConfig.ArquivoListaPublico,
                    $"Todas as {entradas.Count} entrada(s) de Publico.txt existem no disco.");
        }

        private static void AuditarConfigsTravadasAdm(RepoPaths p, RelatorioAuditoriaPack rel)
        {
            if (!File.Exists(p.NetRulesDat)) return;

            if (!ConfigLocksAdminService.TentarCarregarRegras(p.Root, out var regras))
            {
                rel.Add(SeveridadeAuditoria.Erro, "ADM", AppConfig.ArquivoNetRules,
                    "Assinatura HMAC inválida ou arquivo corrompido em net_rules.dat.");
                return;
            }

            if (regras.Count == 0) return;

            int fantasmas = 0;
            foreach (var r in regras)
            {
                string cfgPath = ResolverCfgParaAuditoria(p.Config, r.CfgFile);
                if (string.IsNullOrEmpty(cfgPath) || !File.Exists(cfgPath))
                {
                    fantasmas++;
                    rel.Add(SeveridadeAuditoria.Aviso, "ADM", AppConfig.ArquivoNetRules,
                        $"Config travada '{r.CfgFile}' não existe em BepInEx\\config.");
                }
            }

            if (fantasmas == 0)
                rel.Add(SeveridadeAuditoria.Ok, "ADM", AppConfig.ArquivoNetRules,
                    $"Todas as {regras.Count} regra(s) de net_rules.dat são válidas (HMAC OK).");
        }

        private static List<string> ColetarRelativosPluginsEPrivados(RepoPaths p)
        {
            var lista = new List<string>();
            if (Directory.Exists(p.Plugins))
            {
                foreach (string f in Directory.GetFiles(p.Plugins, "*.*", SearchOption.AllDirectories))
                    lista.Add(GameStorageService.ObterCaminhoRelativo(p.Plugins, f));
            }
            if (Directory.Exists(p.ModsPrivados))
            {
                foreach (string f in Directory.GetFiles(p.ModsPrivados, "*.*", SearchOption.AllDirectories))
                    lista.Add(GameStorageService.ObterCaminhoRelativo(p.ModsPrivados, f));
            }
            return lista;
        }

        private static string ResolverCfgParaAuditoria(string configDir, string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(configDir))
                return null;

            string norm = fileName.Trim().Replace('/', '\\').TrimStart('\\');
            const string pref = @"BepInEx\config\";
            if (norm.StartsWith(pref, StringComparison.OrdinalIgnoreCase))
                norm = norm.Substring(pref.Length);

            return Path.Combine(configDir, norm);
        }

        private static bool ExisteChaveNoCfg(string[] lines, string targetSection, string targetKey, out bool achouSecao)
        {
            achouSecao = string.IsNullOrEmpty(targetSection);
            string currentSection = "";
            bool filtrarSecao = !string.IsNullOrEmpty(targetSection);

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";"))
                    continue;

                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    if (filtrarSecao && string.Equals(currentSection, targetSection, StringComparison.OrdinalIgnoreCase))
                        achouSecao = true;
                    continue;
                }

                if (filtrarSecao && !string.Equals(currentSection, targetSection, StringComparison.OrdinalIgnoreCase))
                    continue;

                int eq = trimmed.IndexOf('=');
                if (eq <= 0) continue;

                string keyName = trimmed.Substring(0, eq).Trim();
                if (string.Equals(keyName, targetKey, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }

    internal sealed class FormAuditoriaPack : Form
    {
        private readonly RelatorioAuditoriaPack _relatorio;
        private readonly bool _modoPreFlight;
        private RichTextBox rtb;
        private ComboBox cmbFiltro;

        public FormAuditoriaPack(RelatorioAuditoriaPack relatorio, bool modoPreFlight = false)
        {
            _relatorio = relatorio;
            _modoPreFlight = modoPreFlight;
            MontarUi();
            RenderizarFiltro();
        }

        private void MontarUi()
        {
            Text = _modoPreFlight
                ? "Fiscal Pré-Promoção — Problemas Detectados Antes do Git Push"
                : "Auditoria do ModPack (Fiscal de Integridade)";
            ClientSize = new Size(780, 500);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(14, 17, 22);
            ForeColor = Color.FromArgb(242, 244, 248);
            Font = new Font("Segoe UI", 9F);

            var lblResumo = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(540, 22),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = _relatorio.TotalErros > 0
                    ? Color.FromArgb(248, 113, 113)
                    : (_relatorio.TotalAvisos > 0 ? Color.FromArgb(251, 191, 36) : Color.FromArgb(74, 222, 128)),
                Text = $"Erros: {_relatorio.TotalErros}   |   Avisos: {_relatorio.TotalAvisos}   |   OK: {_relatorio.TotalOk}"
            };

            cmbFiltro = new ComboBox
            {
                Location = new Point(574, 11),
                Size = new Size(192, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(22, 26, 35),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            cmbFiltro.Items.AddRange(new object[] { "Erros + Avisos", "Todos os itens", "Somente Erros" });
            cmbFiltro.SelectedIndex = (_relatorio.TotalErros + _relatorio.TotalAvisos > 0) ? 0 : 1;
            cmbFiltro.SelectedIndexChanged += (s, e) => RenderizarFiltro();

            var lblAlvo = new Label
            {
                Location = new Point(14, 38),
                Size = new Size(752, 18),
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true,
                Text = "Alvo auditado: " + _relatorio.Alvo
            };

            rtb = new RichTextBox
            {
                Location = new Point(14, 62),
                Size = new Size(752, 378),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(11, 13, 18),
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Consolas", 8.75F)
            };

            var btnCopiar = CriarBtn("Copiar Relatório", new Point(14, 452), new Size(146, 34), Color.FromArgb(30, 44, 72));
            btnCopiar.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_relatorio.GerarTextoResumo());
                    MessageBox.Show(this, "Relatório copiado para o Ctrl+V!", "Copiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch { }
            };

            if (_modoPreFlight)
            {
                var btnContinuar = CriarBtn("Continuar Push Mesmo Assim", new Point(426, 452), new Size(212, 34), Color.FromArgb(180, 83, 9));
                btnContinuar.DialogResult = DialogResult.OK;

                var btnAbortar = CriarBtn("Cancelar Push", new Point(646, 452), new Size(120, 34), Color.FromArgb(190, 24, 60));
                btnAbortar.DialogResult = DialogResult.Cancel;

                Controls.AddRange(new Control[] { lblResumo, cmbFiltro, lblAlvo, rtb, btnCopiar, btnContinuar, btnAbortar });
                CancelButton = btnAbortar;
            }
            else
            {
                var btnFechar = CriarBtn("Fechar", new Point(656, 452), new Size(110, 34), Color.FromArgb(44, 50, 62));
                btnFechar.DialogResult = DialogResult.OK;

                Controls.AddRange(new Control[] { lblResumo, cmbFiltro, lblAlvo, rtb, btnCopiar, btnFechar });
                AcceptButton = btnFechar;
            }
        }

        private void RenderizarFiltro()
        {
            rtb.Clear();
            int f = cmbFiltro.SelectedIndex;
            int mostrados = 0;

            foreach (var it in _relatorio.Itens)
            {
                if (f == 0 && it.Severidade == SeveridadeAuditoria.Ok) continue;
                if (f == 2 && it.Severidade != SeveridadeAuditoria.Erro) continue;

                Color cor = it.Severidade == SeveridadeAuditoria.Erro
                    ? Color.FromArgb(248, 113, 113)
                    : (it.Severidade == SeveridadeAuditoria.Aviso ? Color.FromArgb(251, 191, 36) : Color.FromArgb(74, 222, 128));

                string tag = it.Severidade == SeveridadeAuditoria.Erro ? "[ERRO] "
                    : (it.Severidade == SeveridadeAuditoria.Aviso ? "[AVISO] " : "[OK] ");

                Escrever(tag + "[" + it.Categoria + "] ", cor);
                if (!string.IsNullOrEmpty(it.Arquivo))
                    Escrever(it.Arquivo + " -> ", Color.FromArgb(56, 189, 248));
                Escrever(it.Mensagem + Environment.NewLine, Color.FromArgb(226, 232, 240));
                mostrados++;
            }

            if (mostrados == 0)
                Escrever("Nenhum erro ou aviso encontrado! O modpack está 100% consistente." + Environment.NewLine, Color.FromArgb(74, 222, 128));
        }

        private void Escrever(string txt, Color cor)
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionColor = cor;
            rtb.AppendText(txt);
        }

        private static Button CriarBtn(string txt, Point loc, Size sz, Color back)
        {
            var b = new Button
            {
                Text = txt,
                Location = loc,
                Size = sz,
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 80, 98);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }
    }
}
