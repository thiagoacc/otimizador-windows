# Módulo ViVeTool — Fonte de Verdade e Regras Invioláveis

> **Propósito desta pasta (`docs/vivetool/`):** Base canônica obrigatória de consulta para qualquer agente ou desenvolvedor antes de propor, alterar ou implementar qualquer código relacionado ao **ViVeTool / Windows FeatureManagement** no `Otimizador-Windows`.
>
> **Data da auditoria:** Dezembro de 2026 (cruzamento de histórico interno no Gemini + 3 scripts `.bat` locais + código-fonte oficial `thebookisclosed/ViVe v0.3.4` + documentação oficial Microsoft + projetos da comunidade `ViVeTool-GUI`, `ViVeUI`, `WinUtil`, `Winaero`, `Windhawk`, `XerifeTech-code` + radar de builds Win11 Dez/2026).

---

## Índice da Documentação

1. **[POSTMORTEM-HISTORICO.md](./POSTMORTEM-HISTORICO.md)** — Por que os scripts `.bat` antigos quebraram o Windows (rede, Win+V, Explorer e boot), vazamentos provados nas listas antigas, armadilhas descobertas no código-fonte do `ViVeTool.exe` e lições de devs autônomos (`ViVeTool-GUI`, `WinUtil`, `ViVeUI`, `Xerife Tech`).
2. **[CATALOGO-FLAGS-WIN11.md](./CATALOGO-FLAGS-WIN11.md)** — Radar real de builds (Dez/2026), veredito franco sobre desempenho vs. visual, recursos já nativos na 26H2 (`26300.10253`), política zero-manutenção (sem catálogo remoto no GitHub), referência estática multi-build e Blacklist blindada.
3. **[BLUEPRINT-IMPLEMENTACAO.md](./BLUEPRINT-IMPLEMENTACAO.md)** — Arquitetura exata de integração no `Otimizador-Windows` em **2 Pilares Zero-Manutenção** (Destrave Oficial Microsoft + Campo ID Manual Blindado via ViVeTool), mapa de não-duplicação, motor PS 5.1, segurança em 4 camadas, script de resgate offline WinRE, UI Liquid Glass WPF C# 5 e checklist de build.

---

## Arquitetura Aprovada — Zero Manutenção (2 Pilares)

Para que o `Otimizador-Windows` continue funcionando em **2026, 2029 e além** sem exigir que o autor mantenha catálogos no GitHub e sem jamais "adivinhar" flags futuras com risco de brick, o módulo opera em **2 pilares independentes**:

1. **Pilar 1 — Destrave Oficial da Microsoft (Padrão · Eterno · Zero ViVeTool · Zero Risco):**
   - Ativa as duas chaves nativas e oficiais da Microsoft para antecipar recursos já validados para a build instalada:
     - `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings` → `IsContinuousInnovationOptedIn = 1`
     - `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate` → `AllowTemporaryEnterpriseFeatureControl = 1`
   - Quem mantém, valida e libera os recursos novos no futuro é **100% a própria Microsoft**. Funciona offline para gravar, não depende de catálogo externo e tem reversão exata no `Desfazer`.
2. **Pilar 2 — Campo "ID Manual Blindado" via ViVeTool (Avançado · Opcional · Zero Manutenção):**
   - Permite colar 1 ou mais Feature IDs numéricos descobertos em qualquer ano (2026, 2029+) para testar em memória (`runtime`) ou persistir (`both`), ou resetar ao padrão (`/reset /priority:user`).
   - Todo ID digitado passa obrigatoriamente pela **Blacklist blindada hard-coded**, download oficial do `ViVeTool.exe` validado por **SHA-256**, **Defesa em 4 Camadas** (Ponto de Restauração, Backup exclusivo de `Overrides\8`, gerador do `RESGATE-WINRE-VIVE.bat` e ledger de `Desfazer`) e parser de `STDOUT`.
   - **Zero catálogo remoto no GitHub:** não há arquivo externo para manter ao longo dos anos; uma pequena lista estática opcional de referência (24H2–26H2) se auto-oculta automaticamente em builds futuras.

---

## As 12 Leis Invioláveis (LEIA ANTES DE CODAR)

Qualquer implementação que viole **uma única** regra abaixo deve ser rejeitada imediatamente:

| # | Regra | Motivo Técnico Comprovado |
|---|---|---|
| **1** | **PROIBIDO ativação em massa / "Modo Nuclear" / regex em `FeatureDictionary.pfs`** | `FeatureDictionary.pfs` (~17 mil linhas) mistura stubs, debug, telemetria, server/Azure e flags inversas (`Disable*`, `KillSwitch*`, `Fallback*`). Causa direta de colapso de rede (WFP/NDIS/Containers), tela preta, lock screen travada (`ViVe #133`) e bootloop (`ViVe #8`). |
| **2** | **PROIBIDO tocar em `Overrides\4` (`Service`), `Overrides\9` (`Security`/KIR), `14`/`15` ou `LastKnownGood`** | `Overrides\4` guarda o CFR oficial da Microsoft; apagá-lo faz recursos nativos sumirem (`ViVe #168/#169`). `Overrides\9` é o *Known Issue Rollback (KIR)* que protege o PC contra updates quebrados. Operar **exclusivamente na camada `8` (`User`)**. |
| **3** | **PROIBIDO escrever direto no Registro + `RtlSetSystemBootStatus(17)` na marra** | Em 24H2/25H2/26H2 há prioridades imutáveis no kernel; gravação crua + manipulação manual de `bootstat.dat` dessincroniza `LastKnownGood` e gera bootloop. Usar apenas `ViVeTool.exe v0.3.4+` oficial. |
| **4** | **PROIBIDO chamar `ViVeTool /fullreset` nu ou em processo não interativo** | Sem `/priority:user`, `/fullreset` apaga também `Service (4)` (`#168/#169`). Além disso, `/fullreset` e `/import /replace` chamam `Console.ReadKey()` em loop e **travam/quebram** em background (WPF/PS). Usar reversão cirúrgica `/reset /id:<ids> /priority:user`. |
| **5** | **PROIBIDO confiar em `$LASTEXITCODE` do `ViVeTool.exe`** | Auditado em `ViVeTool/Program.cs` e `ConsoleEx.cs`: o binário **sempre retorna exit code `0`** e imprime erros em **`STDOUT`** (nunca `STDERR`). O wrapper **deve** validar o texto de `STDOUT` (`Successfully set` / `Successfully reset`) por ID. |
| **6** | **PROIBIDO usar `/disable` para desfazer um recurso** | `/disable` grava override permanente que trava atualizações futuras. Para desfazer, usar **sempre `/reset /id:<id> /priority:user`** (devolve controle ao Windows). |
| **7** | **PROIBIDO confiar em `/query` ou varredura local para "adivinhar" flags futuras** | `vivetool /query /id:X` só consulta overrides existentes e o Windows não armazena metadados de segurança nos Feature IDs. Para autonomia eterna usar o **Pilar 1 (chaves oficiais Microsoft)**; no **Pilar 2 (ID manual)** exigir entrada explícita do usuário + Blacklist hard-coded + `runtime` como padrão de teste. |
| **8** | **PROIBIDO rodar ViVeTool no "Otimizar agora" ou no Windows 10** | Módulo 100% isolado e opcional (gaveta dedicada "Recursos Ocultos — Experimental"), bloqueado em `Build < 22000` (Win10), exigindo confirmação por **deslizar (`DeslizeConfirmar`)**. |
| **9** | **PROIBIDO tocar em `ucpd.sys`, tarefa `UCPD velocity` ou `ReconcileFeatures`** | Driver de proteção de kernel da Microsoft; desativar viola fronteira de segurança, é revertido no Patch Tuesday e provoca `ACCESS_DENIED` e falhas em CUs. |
| **10** | **PROIBIDO duplicar otimizações existentes ou incluir mitos** | `PowerThrottlingOff`, `SystemResponsiveness`, `MenuShowDelay`, `RepararRede` já existem no `Otimizador-Windows.ps1`. Mitos como `Win32PrioritySeparation`, `Tasks\Games`, `SvcHostSplitThresholdInKB`, `DisablePagingExecutive`, `CacheIsPowerProtected` e desligar Defender/Spectre/VBS/SmartAppControl continuam vetados. |
| **11** | **OBRIGATÓRIO tratar `DiagTrack` desligado + `BootStat.dat` + LKG** | Nosso próprio otimizador desativa `DiagTrack`; em instalações limpas sem `DiagTrack`, `\Windows\BootStat.dat` pode não existir e o Windows ignora overrides no boot (`ViVe #77`). Validar `/lkgstatus` e usar `ViVeTool v0.3.4+` (que chama `RtlCreateBootStatusDataFile` automaticamente). |
| **12** | **OBRIGATÓRIO defesa em 4 camadas (com resgate offline WinRE)** | Ponto de Restauração sozinho **não cobre BCD nem `bootstat.dat`** e costuma vir desligado no Win11. E **`ViVeTool /fullreset` NÃO funciona offline no WinRE**. Toda aplicação exige: (1) Ponto de Restauração + checagem VSS, (2) backup `Overrides\8` (`.reg` + ledger JSON), (3) geração de `C:\OtimizadorWin11\RESGATE-WINRE-VIVE.bat` (`reg load` / `reg delete ...\Overrides\8` / `reg unload`), (4) download oficial **apenas** de `github.com/thebookisclosed/ViVe/releases` com **SHA-256** (jamais `vivetool.com` — golpe reportado em `#131`). |

---

## Política por Canal do Windows 11 (Dezembro de 2026)

| Canal Detectado | Builds de Referência (Dez/2026) | Postura no `Otimizador-Windows` | Recomendação para Máquinas |
|---|---|---|---|
| **Windows 10** | `< 22000` | **Bloqueado** (módulo desabilitado) | Não aplicável |
| **Retail (GA)** | `22621`, `22631`, `26100.10253`, `26200.10253`, `26300.10253` | **Permitido (curado)** — marca automaticamente como *"Já nativo nesta build"* tudo que já veio de fábrica (K2, Taskbar position, Dark Mode legado, Explorer Preloading na 26H2). | **Recomendado** para PCs de escritório, clientes e uso geral |
| **Release Preview** | `26300.10185+` | **Permitido com aviso âmbar** + backup obrigatório | Aceitável em PC pessoal ou 1 máquina piloto |
| **Beta** | `26320.10269+` | **Aviso laranja** — bloqueia aplicação em lote; só 1 receita por vez com backup | **NÃO usar em PCs de escritório/contábeis** (`26320 > 26300` prende no Beta sem formatar até próximo GA; builds expiram; quebra sistemas fiscais/A1-A3/bancos) |
| **Experimental** *(ex-Dev/Canary)* | `28120.3816`, `29728.1002` | **Somente leitura e recuperação** (`/query`, backup, `/reset`); aplicação de novas flags bloqueada por padrão | Apenas laboratório descartável *(aviso: Jan/2027 exige UEFI obrigatório)* |

> **Regra de ouro:** o `Otimizador-Windows` **nunca** deve inscrever nenhuma máquina em canais Insider nem modificar `HKLM\SOFTWARE\Microsoft\WindowsSelfHost\Applicability`.
