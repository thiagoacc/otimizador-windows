# Radar Dez/2026, Catálogo Curado Multi-Build e Blacklist Blindada

Base de referência para o catálogo de recursos do módulo ViVeTool no `Otimizador-Windows`, válida para múltiplas versões do Windows 11 (**22H2, 23H2, 24H2, 25H2 e 26H2**).

---

## 1. Radar Real das Builds do Windows 11 (Dezembro de 2026)

> **Mudança de nomenclatura Microsoft (Abril de 2026):** os canais **Dev** e **Canary** foram aposentados e unificados em **Experimental** (`26H1` e `Future Platforms`), mas os valores internos no Registro (`HKLM\SOFTWARE\Microsoft\WindowsSelfHost\Applicability\BranchName`) mantêm `ReleasePreview`, `Beta`, `Dev` e `CanaryChannel`.
> **Corte de firmware (Janeiro de 2027):** builds Insider Preview passarão a exigir **UEFI obrigatório** (Legacy BIOS / VMs Gen 1 não darão boot).

| Canal | Versão | Build Ativa (Dez/2026) | Atualização / Nota |
|---|---|---|---|
| **Retail (GA)** | **26H2** (GA 29/09/2026) | **`26300.10253`** | `KB5143899` OOB (11/12/2026) — mesma base de servicing que 24H2/25H2 |
| **Retail (GA)** | **25H2** | **`26200.10253`** | `KB5143899` OOB (Enablement Package) |
| **Retail (GA)** | **24H2** | **`26100.10253`** | `KB5143899` OOB |
| **Retail (OEM)** | **26H1** | **`28000.3779`** | Exclusiva de dispositivos OEM novos (não oferecida via upgrade) |
| **Release Preview** | 26H2 servicing | `26300.10185+` | Prévia de CUs mensais |
| **Beta** | Prévia 26H2+ | **`26320.10269`** | **Atenção:** `26320 > 26300` — não volta para Retail sem formatar até o próximo GA |
| **Experimental** | `26H1` / `Future Platforms` | `28120.3816` / `29728.1002` | Volátil; somente leitura/resgate no otimizador |

---

## 2. Veredito Franco: Desempenho via ViVeTool vs. Otimizador Nativo

- **95% das promessas de "FPS / ganho de GPU / tuning DWM via ViVeTool" são MITO.** ViVeTool liga/desliga *feature flags* de A/B testing da Microsoft — não otimiza kernel nem gera FPS em jogos. Mexer em flags internas de DWM/compositor causa micro-stuttering, quebra de overlays e crashes do Explorer.
- **Todo ganho real e consistente de desempenho** continua vindo do motor principal do `Otimizador-Windows` (Energia, Registro validado, Serviços, HAGS, Memória/SSD, Rede limpa).
- **Existem apenas 2 flags reais de responsividade no ecossistema ViVeTool** — e **ambas já são nativas na 26H2 Retail (`26300.10253`)**:
  1. **Low Latency Profile (Windows K2):** `58989092`, `60716524`, `61391826` — boost breve de CPU (1–3s) ao abrir apps/Iniciar/menus. **Já ativo por padrão** desde Jun/2026 (`KB5094126`) em 24H2/25H2/26H2 atualizados; só faz sentido em builds 24H2/25H2 pré-Jun/2026 presas em CFR.
  2. **File Explorer Preloading:** `58778013` — pré-carrega janela do Explorer em RAM (não recomendar em PCs com `<= 8 GB` RAM). **Já é checkbox nativo** na 26H2 em *Explorador > Opções > Modo de Exibição*.

---

## 3. O que Já Virou Nativo na 26H2 Retail (`26300.10253`)

Para evitar overrides zumbis que quebram updates cumulativos, o módulo ViVe deve exibir estes itens como **"Já nativo nesta build"** (bloqueando aplicação redundante) quando `Build >= 26300`:

- **Low Latency Profile (Windows K2)** (`58989092`, `60716524`, `61391826`) — nativo e ativo por padrão (`KB5094126+`).
- **Posição da Barra de Tarefas (Topo/Esquerda/Direita)** (`59213768`) — nativo em *Configurações > Personalização > Barra de tarefas > Comportamentos* desde `KB5120998` / 26H2.
- **Modo Escuro em diálogos legados principais** (Copiar/Mover/Excluir, Opções de Pasta, Executar) (`57857165`, `57994323`, `58383338`, `59203365`, `59270880`) — integrado ao SO estável.
- **Pré-carregamento do Explorador** (`58778013`) — nativo em *Opções de Pasta > Modo de Exibição*.
- **Legados 22H2/23H2 já nativos há anos:** Segundos no relógio (`41314201`), Nunca combinar botões (`29785186`), Explorer Moment 4 (`40729001`, `42105254`), RAM em MT/s (`38476224`, `48380607`), Recomendações de Energia (`39427030`, `41249924`), Snap Layouts (`40851068`).

---

## 4. Catálogo Curado Multi-Build (Receitas Atômicas Seguras)

Cada receita agrupa todos os IDs dependentes em uma unidade atômica, exige validação **`Build + UBR`** e usa **sempre `/reset /id:... /priority:user`** para desfazer.

| Receita (`id`) | Categoria | Feature IDs (exatos) | Pré-req. CFR | Faixa útil (`Build.UBR`) | Já nativo a partir de | Risco | Notas / Observações |
|---|---|---|---|---|---|---|---|
| **`start_26h2_custom`** | Visual — Menu Iniciar | `61754985`, `61225604`, `61596616`, `61596617`, `61596618`, `61596619` | Nenhum obrigatório *(jamais forçar master bundle `61161244` sem aviso)* | `26300.8553` – `26399.99999` | Quando liberado em *Personalização > Iniciar* | **Baixo–Médio** | Iniciar Pequeno/Grande/Auto, toggles Fixados/Recentes, ocultar foto. **Bloqueado abaixo de `26300.8553`.** |
| **`start_unificado_24h2`** | Visual — Menu Iniciar | `47205210`, `49221331`, `49402389`, `49820095`, `55495322` *(nota: `49381526` omitido por conflito histórico)* | `48433719` | `26100.6899` (KB5067036+) – `26200.8654` | `26200.8655+` (`KB5094126` aposentou IDs, ViVe `#165`) e `26300+` | **Baixo** | Novo Iniciar unificado (scroll único / categorias) para PCs em 24H2/25H2 pré-KB5094126. |
| **`taskbar_compacta`** | Visual — Barra de Tarefas | `61090762` | Nenhum | `26200.0` – `26399.99999` | Quando nativo em Configurações | **Baixo–Médio** | Botões menores na barra. Checar alinhamento em DPI > 100%. |
| **`taskbar_animacoes`** | Visual — Barra de Tarefas | `60511437` | Nenhum | `26200.0` – `26399.99999` | Quando nativo | **Baixo** | Novas animações suaves nas miniaturas da barra. |
| **`taskbar_bateria_pct`** | Visual — Barra de Tarefas | `56328729` *(ou `48822452` + `48433719` em 24H2)* | `48433719` (em 24H2) | `26100.0` – `26399.99999` | Quando toggle nativo já existir | **Baixo** | Só exibir se **notebook/UPS detectado** (`Win32_Battery`). |
| **`taskbar_posicao_legado`** | Visual — Barra de Tarefas | `59213768` | Nenhum | `26300.0` – `26300.9999` *(pré-KB5120998)* | `26300` pós-Ago/2026 (`KB5120998+`) | **Médio** | Relatos de flyouts desalinhados no ElevenForum; marcar como **Experimental** e ocultar se já nativo. |
| **`explorer_dark_extra`** | Visual — Explorer | `62261462`, `61372722` | Nenhum | `26300.9000` – `26399.99999` | Quando nativo | **Baixo** | Polimento Dark Mode de fim de 2026: "Criar nova tarefa" do Task Manager (`62261462`) + fix de flash branco em Abrir/Salvar (`61372722`). |
| **`explorer_dark_legado`** | Visual — Explorer | `57857165`, `57994323`, `58383338`, `59203365`, `59270880` | `48433719`, `49453572` | `26100.0` – `26200.9999` | **`26300.0+`** (já nativo na 26H2) | **Baixo** | Modo escuro em diálogos de cópia/exclusão/Executar/Opções de Pasta para 24H2/25H2 antigas. |
| **`explorer_propriedades_winui`** | Visual — Explorer | `61483244`, `60490208` | Nenhum | `26200.0` – `26399.99999` | Quando nativo | **Baixo–Médio** | Nova janela de Propriedades de Arquivo em WinUI (atenção: `61483244` NÃO é Preload!). |
| **`explorer_drag_tray`** | Visual — Explorer | `45624564`, `53397005` | `48433719` | `26100.0` – `26200.9999` | `26300.0+` | **Baixo** | Bandeja de compartilhamento no topo ao arrastar arquivos. |
| **`contexto_limpo_gerenciar`** | Visual — Menu de Contexto | `58423575`, `59764273` | Nenhum | `26200.0` – `26399.99999` | Quando nativo | **Baixo** | Agrupa itens secundários no flyout "Gerenciar" + ícones modernos em "Abrir com". |
| **`contexto_customizavel`** | Visual — Menu de Contexto | `60813048`, `61934903` | `49453572` | `26200.0` – `26399.99999` | Quando nativo em *Personalização > Menu de contexto* | **Médio** | **Atenção:** pode conflitar com hacks antigos de menu clássico CLSID `{86ca1aa0-...}`! Checar antes se a chave clássica existe. |
| **`resp_low_latency_k2`** | Responsividade | `58989092`, `60716524`, `61391826` | `48433719` | `26100.0` – `26200.8654` *(pré-KB5094126)* | **`26100/26200/26300` pós-Jun/2026 (`KB5094126+`)** | **Baixo–Médio** | Boost breve de CPU ao abrir apps/menus (não é FPS). Ocultar/marcar nativo em builds atualizadas. |
| **`resp_explorer_preload`** | Responsividade | `58778013` | Nenhum | `26100.0` – `26200.9999` | **`26300.0+`** (checkbox nativo) | **Baixo** | Exigir `RAM >= 12 GB` (aviso se `<= 8 GB`). |

> **Nota sobre Feature Bundles mensais (`57048216..57048237`, `58988972..58989177`, `61160789..61161304`):** **NÃO incluir no catálogo padrão.** Um bundle destrava dezenas de flags incompletas simultaneamente e reintroduz o risco de efeitos colaterais em lote.

---

## 5. Política Zero-Manutenção (Pilar 1 Oficial + Por que NÃO há Catálogo Remoto no GitHub)

Decisão arquitetural definitiva: o `Otimizador-Windows` **NÃO dependerá de nenhum `catalogo-vive.json` mantido no GitHub** nem de varreduras automáticas na internet. Motivos técnicos:

1. **O repositório oficial do `ViVeTool` (`thebookisclosed/ViVe`) não mantém catálogo de flags seguras** — ele entrega apenas o executável CLI (última release `v0.3.4`), e a Microsoft também não publica um feed estruturado de Feature IDs de *flighting*.
2. **Qualquer tentativa de descobrir e ativar IDs futuros automaticamente** lendo o Registro/APIs do Windows ou raspando a web recria o risco de brick do antigo "Modo Nuclear".
3. **Longevidade real sem manutenção humana (Pilar 1 — 100% Microsoft):**

| Chave Oficial Microsoft | Caminho no Registro (`HKLM`) | Tipo / Valor | Efeito Oficial (2026–2035+) |
|---|---|---|---|
| **`IsContinuousInnovationOptedIn`** | `SOFTWARE\Microsoft\WindowsUpdate\UX\Settings` | `REG_DWORD = 1` | Ativa a opção nativa *"Obtenha as atualizações mais recentes assim que estiverem disponíveis"* (CFR/Momentos). |
| **`AllowTemporaryEnterpriseFeatureControl`** | `SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate` | `REG_DWORD = 1` | Política oficial que destrava recursos embarcados ("dormentes") das atualizações mensais assim que liberados pela Microsoft. |

> **Atenção de integração com `TravarUpdate`:** o `Otimizador-Windows.ps1` usa `HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\DoNotConnectToWindowsUpdateInternetLocations = 1` quando o usuário trava o Windows Update. O diagnóstico deve sinalizar visualmente se o Update estiver travado, pois as chaves oficiais acima dependem do Windows Update ativo para receber novos pacotes CFR da Microsoft.

4. **Autonomia futura para usuários avançados (Pilar 2 — ID Manual Blindado):**
   - Qualquer ID descoberto no futuro (ex.: Windows 11 `29H2`) pode ser digitado no campo manual do app e executado sob toda a blindagem (Blacklist hard-coded, modo teste `runtime` ou persistente `both`, backup exclusivo de `Overrides\8`, Ponto de Restauração, `RESGATE-WINRE-VIVE.bat` e botão `Desfazer`).
   - As receitas da Seção 4 acima servem apenas como **referência estática embutida opcional** para builds `24H2–26H2` com teto rígido (`maxBuild`): em builds futuras (`27H2+`), elas simplesmente deixam de aparecer sem gerar erro nem exigir atualização do repositório.

---

## 6. Blacklist Blindada (IDs e Classes Estritamente Proibidos)

O motor deve manter uma **deny-list hard-coded** que rejeita qualquer execução mesmo que alguém edite o JSON manualmente:

| Classe Proibida | IDs Confirmados / Padrões | Motivo da Proibição |
|---|---|---|
| **UCPD (Driver de kernel)** | `44860385`, `46591190`, `47080059`, `47508383`, `47443885`, `48789334`, `50910371` | Conflita com `ucpd.sys` e tarefa `UCPD velocity`; gera `ACCESS_DENIED` e quebra atualizações. |
| **Barra de Tarefas quebrada** | `49124644`, `49559611` | Quebra área útil e auto-ocultar da barra em desktops. |
| **Bug conhecido do Explorer** | `51960011` (`FileExplorerTabLineFix`), `37634385` (`TIFE` — disable dá crash-loop, ViVe `#113`) | Menu `...` abrindo para cima na 24H2 / crash-loop ao abrir `Win+E`. |
| **Menu Iniciar morto permanente** | `29785184` (`ViVe #143`) | Relatado causando Menu Iniciar irrecuperável mesmo após `/fullreset`. |
| **Win+V / Clipboard / Calendário / Notificações / Shell** | Os 74 IDs de `$brokenShellAndClipboardIds` do histórico (incl. `49381526`, `49082522`, `48525682`, `46560374`, `42490626`, `39894504`, `43340570`, `52580348`, `54621264`, `54621188`, `57751666`, `57751687`, `52799658`) | Travam `TextInputHost` (`Win+V`), `ShellExperienceHost` (Calendário/Notificações) e `explorer.exe`. |
| **Rede / WFP / NDIS / Containers / Azure / Hyper-V** | Qualquer ID desses subsistemas | Causa direta da perda total de Wi-Fi/Ethernet/DNS no incidente anterior. |
| **Boot / Kernel / Armazenamento / NVMe / VBS / Debug / MSRC** | `735209102`, `1853569164`, `156965516` (NVMe nativo), `35681102`, `3800498`, `38016753`, `38029549`, `38042933`, `38042981`, `38043368`, qualquer `KillSwitch*`/`Telemetry*`/`Diagnostic*`/`Debug*` | Risco de `INACCESSIBLE_BOOT_DEVICE`, BSOD, bootloop e corrupção de boot store. |
| **Controles oficiais alternativos (sem ViVeTool)** | Preferir `IsContinuousInnovationOptedIn` (opt-in oficial CFR) quando o objetivo for receber novidades prontas mais cedo | Zero risco de forçar código incompleto. |
