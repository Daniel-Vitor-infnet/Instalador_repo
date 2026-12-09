# RepoModManager — Builds Standalone (.exe) e Microsoft Store (MSIX)

Este projeto usa um único código-fonte para gerar duas versões do instalador:

- **Versão Original (.exe Standalone):** distribuída via GitHub, com auto-updater próprio e ferramentas locais de Git (ADM).
- **Versão Microsoft Store (.msix):** empacotada e assinada pela própria Microsoft para eliminar os bloqueios do navegador, SmartScreen e Smart App Control no Windows 10/11.

## Por que existe a regra `STORE_BUILD`?

A Microsoft Store proíbe que aplicativos publicados na loja:

- Baixem e substituam o próprio executável (`.exe`) fora da loja;
- Tentem gravar ou renomear arquivos dentro da pasta de instalação do aplicativo (`WindowsApps`, que é somente leitura);
- Executem ferramentas locais de desenvolvimento (como `git.exe` em caminhos fixos) sem necessidade para o usuário final.

Para respeitar essas regras sem duplicar o projeto, o código usa a diretiva de compilação condicional `#if STORE_BUILD`:

| Funcionalidade | Versão Original (`.exe`) | Versão Microsoft Store (`STORE_BUILD`) |
| :--- | :--- | :--- |
| Baixar / Atualizar mods direto do GitHub | Ativo | Ativo |
| Habilitar / Desabilitar mods e Modo Público (ADM) | Ativo | Ativo |
| Login ADM / Beta e troca Estável ↔ Beta | Ativo | Ativo |
| Perfil Gráfico Global (Batata / Desempenho / Original / Qualidade) | Ativo | Ativo |
| Print da janela do instalador direto para o Ctrl+V (Win 10/11) | Ativo | Ativo |
| Envio de Logs, Analisador de Logs e `estado.txt` | Ativo | Ativo |
| Atualizar Launcher (auto-update do `.exe`) | Ativo | Código removido do binário (botão exibe aviso `"Apenas versão original exe"`; updates vêm pela Store) |
| Promover Beta → Estável (Git local) | Ativo | Código removido do binário (botão exibe aviso `"Apenas versão original exe"`) |
| Ignorar trava do launcher (ADM) | Ativo | Desativado (não existe trava de launcher na Store) |

> **Importante:** Tudo o que está dentro de `#if !STORE_BUILD` é descartado pelo compilador antes de gerar o executável da Store. O visual da interface permanece idêntico nas duas versões.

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

Ao enviar o pacote `.msix` na Microsoft Store, informe nas **Notas para certificação**:

- O aplicativo é um gerenciador de mods para o jogo R.E.P.O. que sincroniza arquivos de mods e configurações escolhidos pelo usuário na pasta local do jogo (Steam).
- A permissão `runFullTrust` é necessária exclusivamente para ler e gravar arquivos na pasta de instalação do jogo selecionada pelo usuário.
- O aplicativo não realiza auto-atualização do próprio executável (todas as atualizações do app são distribuídas pela Microsoft Store).
