# Blueprint de Implementação — Módulo Recursos Win 11 & ViVeTool (Zero Manutenção)

Especificação técnica pronta para execução cirúrgica após aprovação. Implementa a arquitetura aprovada de **2 Pilares Zero-Manutenção** (**Pilar 1: Destrave Oficial da Microsoft** + **Pilar 2: Campo ID Manual Blindado via ViVeTool**), sem nenhum catálogo remoto no GitHub para manter. Respeita todas as 12 Leis Invioláveis em [README.md](./README.md), o padrão Liquid Glass WPF (zero `DropShadowEffect` animado), **C# 5 estrito** (`csc.exe` .NET 4.8) e **PowerShell 5.1 estrito**.

---

## 1. Mapa de Não-Duplicação (Fronteira com o Motor Atual)

O módulo ViVeTool atua **exclusivamente em Feature Flags (`Control\FeatureManagement\Overrides\8`)** e reparo de Shell/Resgate. Nenhum tweak genérico abaixo será replicado:

| Ajuste antigo (`VIVETOOLS_Super_5em1`) | Situação atual no `Otimizador-Windows` | Localização exata | Decisão |
|---|---|---|---|
| `PowerThrottlingOff = 1` | Já aplicado na etapa `[6]` | `fonte/Otimizador-Windows.ps1:735` | **Não duplicar** |
| `SystemResponsiveness = 10`, `NetworkThrottlingIndex = -1` | Já aplicado na etapa `[8]` | `fonte/Otimizador-Windows.ps1:783-785` | **Não duplicar** |
| `MenuShowDelay = '0'`, `WaitToKill* = '2000'` | Já aplicado na etapa `[11]` | `fonte/Otimizador-Windows.ps1:847-850` | **Não duplicar** |
| `RepararRede` (Winsock, IP, rotas, DNS, EEE, RSC) | Já existe como `-Acao RepararRede` + etapa `[10]` | `fonte/Otimizador-Windows.ps1:508-528, 820-841` | **Não duplicar** |
| `EnableClipboardHistory = 1` / `cbdhsvc` | Já preservado/ativado na etapa `[11]` | `fonte/Otimizador-Windows.ps1:858-872` | **Apenas restaurar no `RepararShellViVe` se quebrado** |
| `Win32PrioritySeparation` / `Tasks\Games` | Vetados como mitos | `ANALISE.md:162-163, 182` | **Proibido** |

---

## 2. Arquitetura do Motor (`fonte/Otimizador-Windows.ps1`)

### 2.1. Novas Ações em `[ValidateSet]`
```powershell
[ValidateSet(
    '','Estado','TravarUpdate','DestravarUpdate','DesativarDefender','AtivarDefender',
    'RemoverEdge','InstalarEdge','LimparApps','RepararRede',
    'DiagnosticarViVe','AplicarCfrOficial','AplicarViVe','ResetarViVe','RepararShellViVe'
)]
[string]$Acao = ''
```
- **Sem poluir `run_*`:** `$RunDir = if ($Acao -in @('Estado','DiagnosticarViVe')) { Join-Path $BaseDir 'estado' } else { Join-Path $BaseDir "run_$Stamp" }`.
- **Pilar 1 (`-Acao AplicarCfrOficial`):** 100% offline, sem ViVeTool, sem download e risco zero de brick. Lê de `-Config` (`%LOCALAPPDATA%\OtimizadorWin11App\vive-op.json`):
  ```json
  {
    "CfrOficial": {
      "ContinuousInnovation": true,
      "TempEnterpriseControl": true
    }
  }
  ```
  - Grava estado anterior no `undo-ledger.json` (reversível pelo botão **Desfazer** principal) e aplica:
    - `HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings` → `IsContinuousInnovationOptedIn` (`1` ou `0`)
    - `HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate` → `AllowTemporaryEnterpriseFeatureControl` (`1` ou remove valor se `false` e ausente antes)
  - Nunca altera `DoNotConnectToWindowsUpdateInternetLocations` (respeita `TravarUpdate`, apenas emite aviso se o Update estiver travado).
- **Pilar 2 (`-Acao AplicarViVe` — Campo "ID Manual Blindado"):** lê de `-Config`:
  ```json
  {
    "ViVe": {
      "Action": "enable",
      "Ids": [62261462, 61372722],
      "Store": "runtime",
      "ResetMode": "ledger"
    }
  }
  ```
  - `Action` aceita apenas `"enable"` ou `"reset"` (jamais `"disable"` em massa; para desfazer um ID usa-se sempre `/reset /priority:user`).
  - `Store` aceita `"runtime"` (**padrão seguro de teste em memória**, some ao reiniciar) ou `"both"` (persistente no boot).
  - Limite por execução: máximo **10 IDs** em Retail/Release Preview e máximo **3 IDs** em Beta (`26320+`), rejeitando qualquer ID fora da faixa numérica válida (`100000..4294967295`) ou presente na **Blacklist blindada hard-coded**.

### 2.2. Detecção Completa de Ambiente (Build + UBR + Canal + CFR + Hardware)
Lida somente em modo read-only no `DiagnosticarViVe` e validada de novo no `AplicarViVe` (defesa em profundidade):
- `HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion` → `CurrentBuild` (`[int]`), `UBR` (`[int]`), `DisplayVersion`, `BuildBranch`.
- `HKLM:\SOFTWARE\Microsoft\WindowsSelfHost\Applicability` → `EnablePreviewBuilds`, `BranchName` (`ReleasePreview` / `Beta` / `Dev` / `CanaryChannel`).
- Estado atual do **Pilar 1 (CFR Oficial Microsoft):**
  - `IsContinuousInnovationOptedIn` (`0`/`1`/`ausente`)
  - `AllowTemporaryEnterpriseFeatureControl` (`0`/`1`/`ausente`)
  - `WindowsUpdateTravado` (`DoNotConnectToWindowsUpdateInternetLocations -eq 1`)
- Heurística de canal: `26320` → `Beta`; `28020+` / `29xxx` → `Experimental`; `26100/26200/26300` sem `EnablePreviewBuilds=1` → `Retail`.
- Hardware auxiliar: presença de bateria (`Win32_Battery`), RAM total em GB, existência da chave de menu clássico `{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}`, e se `DiagTrack` está desativado + se `\Windows\BootStat.dat` existe.
- Contagem de overrides **somente leitura** no caminho **EXATO**:
  - `HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8` (camada `User`)
  - *(Leitura diagnóstica opcional de `...\Overrides\4` apenas para telemetria — **JAMAIS** escrita/deleção!)*
- **Trava dura Win10 (`Build < 22000`) e Experimental (`Dev`/`CanaryChannel`/`28020+`/`29xxx`):** `AplicarViVe` aborta com `ERRO` e `exit 2` antes de baixar ou gravar qualquer coisa. (`AplicarCfrOficial` também exige `Build >= 22000`.)
- **Validação obrigatória contra Blacklist hard-coded:** qualquer ID da lista proibida (`ucpd.sys`, Taskbar quebrada, bug Explorer, 74 IDs de Shell/Win+V/Notificações, NVMe/boot/rede) é bloqueado no backend com mensagem clara indicando o motivo, mesmo em modo manual.

### 2.3. Download Seguro e Execução Blindada do `ViVeTool.exe`
- **Diretório persistente (preservado ao limpar `run_*`):** `C:\OtimizadorWin11\tools\vivetool\`.
- **Consentimento explícito:** exige `-ConfirmarDownload` (mesmo padrão do `defendnot`), nunca baixa silenciosamente em `DiagnosticarViVe`.
- **TLS 1.2 obrigatório:** `[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12`.
- **Fonte oficial única + integridade:**
  1. Baixar exclusivamente de `https://github.com/thebookisclosed/ViVe/releases/download/v0.3.4/...` (ou release validada no host `github.com` / `objects.githubusercontent.com` — **nunca** `vivetool.com`).
  2. Arquitetura: `AMD64/x64` → `ViVeTool-v0.3.4-IntelAmd.zip`; `ARM64` → `ViVeTool-v0.3.4-SnapdragonArm64.zip`; `x86` → bloqueado.
  3. Validar **SHA-256** (`Get-FileHash -Algorithm SHA256`) contra o hash pinado antes de extrair, e validar arquitetura PE de `ViVeTool.exe` com `Get-PeArq` já existente no script.
  4. Fallback offline claro se `ViVeTool.exe` já existir na pasta ou mensagem orientando colocação manual caso sem internet.
- **Helper `Invoke-ViVeTool` (correção crítica de exit code e STDOUT):**
  - Executa `Start-Process` oculto com `RedirectStandardInput/Output/Error`, timeout de 20 s e `taskkill /T /F` se travar.
  - **NUNCA** invoca `/fullreset` nem `/import /replace` (evita travamento em `Console.ReadKey()`).
  - **NUNCA** confia apenas em `$p.ExitCode` (que é sempre `0` no `ViVeTool.exe`): valida sucesso exigindo padrão positivo em `STDOUT` (`Successfully set feature configuration` / `Successfully reset`) e falha explícita se `STDOUT` contiver `Error`, `Access is denied`, `Failed` ou `parameter is incorrect`.
  - Sempre passa **`/priority:user`** explicitamente em toda operação de escrita/reset (`/enable /id:<id> /priority:user /store:<both|runtime>` e `/reset /id:<id> /priority:user /store:both`).
  - **Pré-checagem LKG / `BootStat.dat`:** roda `ViVeTool.exe /lkgstatus` antes da primeira escrita; se acusar estado `RollbackPending` ou corrompido, aborta e alerta o usuário (sem forçar escrita sobre store corrompido).

### 2.4. Defesa Obrigatória em 4 Camadas (antes de qualquer gravação em `AplicarViVe`)

Se a **Camada 2** ou **Camada 3** falhar, `AplicarViVe` **aborta antes de tocar em qualquer flag**:

1. **Camada 1 — Ponto de Restauração + Checagem VSS:**
   - Habilita Proteção do Sistema em `C:\`, lê e salva o valor anterior de `SystemRestorePointCreationFrequency`, seta temporariamente `0`, chama `Checkpoint-Computer -Description "Antes_ViVe_$Stamp" -RestorePointType 'MODIFY_SETTINGS'` e restaura o valor original da chave.
   - Se o Windows recusar (ex.: VSS com falha), registra `AVISO` explícito no log (lembrando que System Restore não cobre BCD/`bootstat.dat`, mas as camadas 2 e 3 cobrem o rollback do Feature Store).
2. **Camada 2 — Backup Duplo em `C:\OtimizadorWin11\vive-backup\<Stamp>\`:**
   - `reg.exe export "HKLM\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8" "...\Overrides8.reg" /y` (ou marcador `Overrides8.empty` se não existir).
   - `ViVeTool.exe /export /store:both /priority:user /filename:"...\vive-user-backup.bin"` (se suportado pela versão; `.reg` + ledger JSON continuam como fonte primária auditável).
   - Primeira execução copia snapshot imutável para `C:\OtimizadorWin11\vive-backup\ORIGINAL\`.
3. **Camada 3 — Gerador Automático do Script de Resgate Offline WinRE (`C:\OtimizadorWin11\RESGATE-WINRE-VIVE.bat`):**
   - Gravado em ASCII puro / CRLF (100% compatível com `cmd.exe` do WinRE, sem BOM e sem conter `::=====INICIO-DO-PS1=====`):
   ```bat
   @echo off
   echo ==========================================================
   echo   RESGATE OFFLINE WINRE - OTIMIZADOR WINDOWS (VIVETOOL)
   echo   Remove APENAS Overrides\8 (User), preservando Overrides\4
   echo ==========================================================
   set "WINDRV="
   for %%D in (C D E F G H I J) do (
       if exist "%%D:\Windows\System32\config\SYSTEM" set "WINDRV=%%D:"
   )
   if "%WINDRV%"=="" (
       echo [ERRO] Nao foi possivel localizar \Windows\System32\config\SYSTEM.
       echo Use "diskpart" -> "list volume" para verificar a letra do disco.
       pause
       exit /b 1
   )
   echo [*] Windows encontrado em %WINDRV%\Windows
   reg load HKLM\OFFLINE_VIVE "%WINDRV%\Windows\System32\config\SYSTEM"
   if errorlevel 1 (
       echo [ERRO] Falha ao carregar hive SYSTEM offline.
       pause
       exit /b 1
   )
   echo [*] Limpando APENAS a camada 8 (User) nos ControlSets...
   reg delete "HKLM\OFFLINE_VIVE\ControlSet001\Control\FeatureManagement\Overrides\8" /f >nul 2>&1
   reg delete "HKLM\OFFLINE_VIVE\ControlSet002\Control\FeatureManagement\Overrides\8" /f >nul 2>&1
   reg unload HKLM\OFFLINE_VIVE
   if errorlevel 1 (
       echo [AVISO] Falha ao descarregar hive; tente "reg unload HKLM\OFFLINE_VIVE" antes de reiniciar.
       pause
       exit /b 1
   )
   echo [OK] Overrides\8 limpo com seguranca! Overrides\4 e LastKnownGood preservados.
   echo Digite "wpeutil reboot" ou feche e reinicie o PC.
   pause
   ```
4. **Camada 4 — Ledger Cirúrgico (`undo-ledger.json`) + Reversão Limpa:**
   - Antes de alterar cada ID, grava `{ "Tipo": "vive", "Chave": "vive:<id>", "FeatureId": <id>, "EstadoAntigo": "default|enabled|disabled" }` no `undo-ledger.json`.
   - No `-Modo Desfazer` geral e em `-Acao ResetarViVe` (`ResetMode = "ledger"`): reverte **apenas** os IDs do ledger via `/reset /id:<id> /priority:user /store:both` (ou estado anterior).
   - No `-Acao ResetarViVe` (`ResetMode = "user_all"` — Reset de Emergência): lê todas as subchaves existentes em `Control\FeatureManagement\Overrides\8`, decodifica/ou limpa via `/reset /id:... /priority:user` e, como fallback seguro sem tocar `Overrides\4`, remove apenas a subchave `Overrides\8` + recria vazia — **jamais** chama `/fullreset` sem `/priority:user` e **jamais** toca em `Overrides\4` ou `LastKnownGood`.
   - No `-Acao RepararShellViVe`: restaura políticas/serviços de Win+V (`EnableClipboardHistory=1`, `cbdhsvc`), Notificações/Calendário (`WpnService`, `TextInputManagementService`) e reinicia `TextInputHost`, `ShellExperienceHost`, `StartMenuExperienceHost` e `explorer.exe` de forma limpa.

---

## 3. Arquitetura da UI (WPF Liquid Glass — `Janela.xaml`, `Apoio.cs`, `JanelaPrincipal.cs`)

### 3.1. Pontos de Entrada (Isolados da Tela Inicial)
- **Card na `GavetaControles`** (abaixo de *Reparo profundo de rede*): ícone + título *"Recursos ocultos (Win 11 / ViVe)"* + chip de status (`"Win 11 26300 · Retail · N overrides"` ou `"Indisponível no Windows 10"`) + botão `BotaoAbrirViVe`.
- **Atalho no `MenuMais`:** `ItemViVe` logo após `ItemApps`.
- **Nunca** incluído no botão *"Otimizar agora"*.

### 3.2. `GavetaViVe` (Zero `DropShadowEffect` Animado — 2 Pilares Zero-Manutenção)
- Posicionada em `CamadaViVe` logo após `CamadaApps` e **antes** de `CamadaModal` e `Aviso` (garante `DeslizeConfirmar` e toasts sempre por cima).
- Largura `560`, `Background="{StaticResource FundoFolha}"`, `BorderBrush="{StaticResource VidroBorda}"`, `CornerRadius="26"`, `<TranslateTransform/>`.
- Criar estilo **`ChaveLeve`** (sem `<DropShadowEffect>` na bolinha, ao contrário do estilo `Chave` atual) para rolagem a 60 fps.
- **Cabeçalho (`Row 0`):**
  - Chips de estado: **Build + Canal** (`Retail` verde, `Release Preview` âmbar, `Beta` laranja, `Experimental/Win10` vermelho), **Status ViVeTool** (`Pronto v0.3.4` / `Sob demanda`) e **Overrides `8`** (contador real).
  - Aviso contextual automático se `Beta` (*"Canal Beta: máximo 3 IDs por vez"*), `Experimental` (*"Somente consulta/resgate"*), `Windows 10` (*"Módulo exclusivo do Windows 11"*) ou se o **Windows Update estiver travado** (aviso para o Pilar 1).
- **Corpo com rolagem suave (`Row 1`) em 3 blocos claros:**
  1. **Pilar 1 — Destrave Oficial da Microsoft (Recomendado · Eterno · Zero Risco):**
     - Cartão de destaque no topo com 2 switches `ChaveLeve`:
       - *Antecipar novidades oficiais da Microsoft* (`IsContinuousInnovationOptedIn`)
       - *Liberar recursos embarcados da build atual* (`AllowTemporaryEnterpriseFeatureControl`)
     - Botão direto `BotaoAplicarCfrOficial` (*Salvar preferências oficiais* — rápido, 100% offline, sem baixar ViVeTool e registrado no `Desfazer`).
  2. **Pilar 2 — Campo "ID Manual Blindado" (ViVeTool · Avançado):**
     - `TextBox` (`EntradaIdsViVe`) para digitar/colar 1 ou mais IDs separados por vírgula, espaço ou quebra de linha (ex.: `62261462, 61372722`), com validação visual em tempo real (indica quantidade válida e acusa na hora se algum ID bateu na **Blacklist proibida**).
     - Seletor de modo: **Teste em memória (`runtime` — desfaz ao reiniciar)** [selecionado por padrão] vs. **Persistente (`both` — sobrevive ao boot)**.
     - Seletor de ação: **Ativar ID(s)** vs. **Resetar ID(s) ao padrão** (`/reset /priority:user`).
     - **Sem botão "Ativar tudo" / "Modo Nuclear".**
  3. **Atalhos de Referência Estática (Expander recolhido por padrão — opcional):**
     - Exibe apenas receitas estáticas verificadas que ainda **não** são nativas na build atual (ex.: 24H2/25H2 antigas ou extras da 26H2), clicáveis apenas para preencher o campo `EntradaIdsViVe`. Em builds futuras (27H2/29H2), exibe aviso discreto de que não há atalhos fixos necessários e direciona para o Pilar 1 ou campo manual — **zero manutenção no GitHub**.
- **Rodapé (`Row 2`):**
  - Esquerda: `BotaoRepararShellViVe` (*Reparar Shell*) + `BotaoResetViVe` (*Reset Seguro ViVe*, em vermelho — limpa apenas `Overrides\8`).
  - Direita: `BotaoAplicarViVe` (*Executar IDs (N)* — sempre abre modal **`DeslizeConfirmar`** listando os IDs exatos, modo `runtime`/`both`, download único do GitHub se necessário, backup automático de `Overrides\8`, caminho do `RESGATE-WINRE-VIVE.bat` e aviso explícito de responsabilidade em IDs manuais).
- **Internacionalização:** 100% integrado ao seletor **`PT | ES | EN`** do cabeçalho (com atualização instantânea ao trocar idioma com a gaveta aberta).

---

## 4. Restrições de Build e Plano de Execução por Fases (Após OK)

- **C# 5 estrito (`csc.exe` .NET 4.8):** zero `$"..."`, `?.`, `=>`, `out var`. Parsear `VIVE_ESTADO` via Regex leve (sem novas DLLs).
- **Zero arquivos remotos de catálogo:** tudo autossuficiente dentro do `.exe`/`.bat`; internet usada **somente** para baixar o `ViVeTool.exe` oficial do GitHub sob demanda (se o usuário acionar o Pilar 2).
- **Tamanho estimado:** `.exe` passa de ~457 KB para ~495 KB (sem embutir `ViVeTool.exe`); `.bat` de ~64 KB para ~80 KB.
- **Timeouts:** `SaidaDe("-Acao DiagnosticarViVe", 45000)`, `SaidaCodigo("-Acao AplicarCfrOficial ...", 30000)` e `SaidaCodigo("-Acao AplicarViVe ...", 240000)`.
- **Limpar logs (`ConfirmarLimparLogs`):** preserva `C:\OtimizadorWin11\tools\`, `C:\OtimizadorWin11\vive-backup\` e `C:\OtimizadorWin11\RESGATE-WINRE-VIVE.bat` (fora de `run_*`).
- **Validação obrigatória a cada fase:**
  1. `Parser::ParseFile` no `Otimizador-Windows.ps1` (0 erros PS 5.1).
  2. `XamlReader.Parse` (STA) no `Janela.xaml` (`XAML Load: OK`).
  3. `Montar-Bat.ps1` + `Montar-Exe.ps1` + teste visual em modo simulação (`Otimizador-Windows.exe --simular --cena=vive`).
  4. Teste real controlado do Pilar 1 (`AplicarCfrOficial` + `Desfazer`) e do Pilar 2 em modo `runtime` + verificação do `RESGATE-WINRE-VIVE.bat` + rollback via `ResetarViVe`.

### Fases de Implementação (só iniciar após aprovação expressa)
1. **Fase 1 — Motor PS 5.1 (Zero Manutenção):** ações `DiagnosticarViVe`, `AplicarCfrOficial` (Pilar 1), `AplicarViVe` (Pilar 2 com Blacklist hard-coded + `Invoke-ViVeTool` validando `STDOUT` + 4 camadas de segurança + `RESGATE-WINRE-VIVE.bat`), `ResetarViVe`, `RepararShellViVe` e reversão no `Desfazer`.
2. **Fase 2 — UI Liquid Glass WPF (`Apoio.cs`, `Janela.xaml`, `JanelaPrincipal.cs`):** `ChaveLeve`, card em `GavetaControles`, `GavetaViVe` (Pilar 1 no topo + Campo ID Manual Blindado com validação em tempo real + Expander estático recolhido), modais `DeslizeConfirmar`, tradução `PT | ES | EN`, cena `--cena=vive`.
3. **Fase 3 — Compilação, QA e Verificação:** `Parser::ParseFile`, `XamlReader.Parse`, build `.bat`/`.exe` e auditoria final antes de commit/push.
