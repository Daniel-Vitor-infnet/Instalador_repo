# RepoModManager v20 — Builds Standalone (.exe) e Microsoft Store (MSIX)

Este projeto usa uma única base de código (`.NET Framework 4.8` + WinForms, sem dependências externas) para gerar duas distribuições:

- **Versão Original (`.exe` Standalone):** distribuída via GitHub, com auto-updater próprio e o painel completo de Administração (Host + Git local).
- **Versão Microsoft Store (`.msix`):** empacotada e assinada pela própria Microsoft para eliminar alertas do navegador, SmartScreen e Smart App Control no Windows 10/11.

## Por que existe a diretiva `STORE_BUILD`?

A Microsoft Store proíbe que aplicativos publicados na loja:

- Baixem e substituam o próprio executável (`.exe`) fora da loja;
- Gravem ou renomeiem arquivos dentro da pasta de instalação do aplicativo (`WindowsApps`, somente leitura);
- Exponham ou executem fluxos locais de desenvolvimento/administração (como `git.exe` em repositórios locais) desnecessários para o jogador final.

Para cumprir integralmente essas regras sem duplicar o projeto, o `.csproj` define `STORE_BUILD` e exclui da compilação da Store os serviços exclusivos de Administração (`RepoPromotionService.cs`, `ChannelMigrationService.cs`, `PublicoAdminService.cs` e `PackIntegrityAuditor.cs`).

## Matriz de Funcionalidades (v20.0.0)

| Funcionalidade | Versão Original (`.exe`) | Versão Microsoft Store (`STORE_BUILD`) |
| :--- | :--- | :--- |
| Baixar / Atualizar mods do GitHub (motor paralelo `SyncEngine` + Preview "O que mudou" + Cancelar) | Ativo | Ativo |
| Aba *Todos os Mods* por arquivo carregável (`.dll`, `.repobundle`, `.hhh`) + catálogo híbrido Thunderstore | Ativo | Ativo |
| Card de Versões no Início (Local + Git Estável + Git Beta) + Tirar Print (Ctrl+V) | Ativo | Ativo |
| Diagnóstico e Reparo Rápido (1 clique) | Ativo | Ativo |
| Login Beta Tester e troca Estável ↔ Beta (com retorno inteligente ao Estável) | Ativo | Ativo |
| Perfil Gráfico Global (`Batata` / `Desempenho` / `Original` / `Qualidade`) | Ativo | Ativo |
| Envio manual de logs (`NoobLog`, Log do App, `estado.txt`) e toggle de Logs de Diagnóstico | Ativo | Ativo |
| Atualizar Launcher (auto-update do `.exe`) | Ativo | Removido do binário (botão abre atualizações da Microsoft Store) |
| Login Administrador (ADM / Host), aba *Administração* e *Analisador de Logs* | Ativo | Removido / bloqueado (exclusivo do `.exe` standalone) |
| Modo Público (`Publico.txt` / `[SomentePublico]`), Travas de Config (`net_rules.dat`), Whitelist do Host, Migração 3 Etapas, Auditoria de Pack e Promoção Beta → Estável (Git) | Ativo | Excluídos da compilação no `.csproj` |

> **Importante:** Tudo o que está protegido por `#if !STORE_BUILD` ou excluído via `<Compile Remove=... Condition="'$(StoreBuild)' == 'true'" />` nem sequer entra no executável da Microsoft Store.

## Como compilar as duas versões

### 1. Compilar a versão Original (`.exe` para GitHub)

```powershell
dotnet build RepoModManager.csproj -c Release
```

### 2. Compilar a versão Microsoft Store (`STORE_BUILD`)

```powershell
dotnet build RepoModManager.csproj -c Release -p:StoreBuild=true
```

### 3. Gerar o pacote `.msix` e `.msixupload` (Partner Center)

Na pasta irmã `..\RepoModManager.Package`, execute:

```powershell
powershell -ExecutionPolicy Bypass -File ..\RepoModManager.Package\gerar_msix.ps1
```

Isso compila a build `STORE_BUILD` em uma pasta isolada (sem sobrescrever o `.exe` standalone) e gera o `.msix` e o `.msixupload` prontos para envio em `..\RepoModManager.Package\dist\`.

> Para regenerar os ícones PNG da Store caso troque o `icone.ico`, rode `..\RepoModManager.Package\gerar_assets.ps1`.

## Notas para Certificação (Partner Center)

Ao enviar o pacote `.msixupload` na Microsoft Store, informe nas **Notas para certificação**:

- O aplicativo é um gerenciador de mods gratuito para o jogo *R.E.P.O.* (Steam) que sincroniza mods e configurações públicos a partir dos repositórios do projeto no GitHub e exibe informações públicas dos mods consultando a API somente-leitura do Thunderstore (`thunderstore.io`).
- A permissão `runFullTrust` é necessária exclusivamente para localizar a instalação do jogo na Steam e gerenciar arquivos de mods/configurações dentro da pasta do jogo selecionada pelo usuário.
- O aplicativo não realiza auto-atualização do próprio executável (todas as atualizações do app são distribuídas pela Microsoft Store) e não inclui ferramentas administrativas ou chamadas ao `git.exe` na build da loja.
