---
name: otimizador-windows-ui
description: Sistema de design, estrutura Apple HIG, tokens Liquid Glass v4.0, referencias visuais do Pinterest e catalogo de animacoes/deslizes WPF (.NET 4.8 / C# 5) do app Otimizador-Windows.
---

# Otimizador-Windows — Skill de UI, Liquid Glass & Animações

> **Base obrigatória:** WPF (`.NET Framework 4.8`, `C# 5` estrito) + `PowerShell 5.1`.
> Tudo visual fica em `fonte/app/Janela.xaml` + `fonte/app/Apoio.cs` (e bindings em `fonte/app/JanelaPrincipal.cs`).

---

## 1. Base Estrutural (Apple Human Interface Guidelines)
1. **Camadas (anti "glass on glass"):** Liquid Glass é reservado para a camada funcional flutuante (barra de título, sidebar/dock, botões, toggles, modais, toasts). O fundo de conteúdo e listas usam superfícies planas/opacas escuras com hairline sutil.
2. **Concentricidade:** elementos aninhados seguem o mesmo ritmo de raio (`outer_radius = inner_radius + padding`). Ex.: Card `24–28px`, painel interno `18px`, item/linha `14–16px`, botão/chip/trilho `999px` (cápsula).
3. **Hierarquia & Progressive Disclosure:** conteúdo principal limpo; detalhes avançados (logs técnicos, IDs, opções secundárias) ficam em expanders, drawers ou menus contextuais.
4. **Controles Desktop:**
   - Uma altura por linha: compacta `32px`, padrão `40px`, alta `48px` (CTAs principais pós-prévia: `56–58px`).
   - Espaço mínimo entre controles glass separados: `>= 8px`.
   - Toggles sempre com rótulo claro e diferenciação de estado além da cor (posição + ícone/preenchimento).
   - Ações destrutivas/reversões separadas da ação primária; botões só com ícone sempre com `ToolTip`.
5. **Regras invioláveis do Otimizador-Windows:**
   - Prévia de `Otimizar` sempre nítida e legível (sem blur atrás de overlay).
   - Preservar todos os `x:Name` lidos via `FindName` em `JanelaPrincipal.cs` (além de `"Luz"` e `"Brilho"` em templates).
   - Validar `Janela.xaml` via `XamlReader.Parse`, compilar com `fonte/app/Montar-Exe.ps1`, copiar para a Área de Trabalho (conferir SHA-256) e rodar os 7 smoke tests (`--simular` + `--cena=sistema|otimizar|controles|vive|apps|painel`).

---

## 2. Tokens & Físicas (Liquid Glass UI v4.0 + Tema Obsidian/Laranja)

### Paleta Unificada (Dark Obsidian + Laranja Quente)
| Token | Valor | Uso |
|---|---|---|
| Fundo principal | `#0B0C10` → `#121318` (over Acrylic Win11) | Canvas da janela |
| Superfície card plano | `#14161D` @ `88%` | Conteúdo, listas, progresso |
| Vidro escuro (overlay/modal) | `#282828` @ `62%` / `#333333` @ `70%` | Dialogs, popovers, toasts |
| Borda hairline | `#17FFFFFF` a `#26FFFFFF` (interna topo `#46FFFFFF`) | Separação fina sem ruído |
| Texto primário / secundário / mudo | `#F5F7FF` / `#B6BCD3` / `#9BA3BD` | Títulos (Bold branco), corpo, legendas |
| Acento principal (Laranja/Âmbar) | `#FF8A3D` / `#FF6B1A` → `#FFB24A` → `#FF5A3C` | CTAs, glow de horizonte, foco |
| Acento secundário (ViVe / Azul-Roxo) | `#3291FF` / `#4F9CFF` → `#7C5CFF` | Funções Novas (Win 11), links de foco |
| Status | Verde `#34D399` · Âmbar `#FBBF24` · Vermelho `#F87171` | OK, Aviso, Erro |

### Modos de Superfície (`surface`)
- **Hybrid (controles padrão):** corpo fosco + borda especular `1.5x` mais forte + spotlight que segue o ponteiro (`VidroVivo.ConectarSpotlight`).
- **Frosted (cards flutuantes/overlays):** blur `~10px`, tint escuro `62–70%`, borda fina clara + hairline externa escura.
- **Liquid (lentes/knobs ativos):** blur baixo (`~3px`), brilho especular forte no topo/laterais, sombra suave abaixo.
- **Tinted (CTAs sobre fundo liso):** gradiente sólido/semi-opaco da marca (`#FF9D4D` → `#FF5A3C`) + reflexo superior.

### Sombras (Camada Dupla Ambiente + Chave)
- Control: `Y=7, Blur=4–8, Alpha=0.08`
- Panel/Card: `Y=16, Blur=36, Alpha=0.18` + `Y=26, Blur=56, Alpha=0.14`
- Floating Dock/Toast: `Y=8, Blur=24, Alpha=0.24`

### Constantes de Movimento (Molas & Curvas)
- **Já existentes em `Apoio.cs` (`Animar`):**
  - `Chegada`: `Curva(0.16, 1, 0.3, 1)` — entradas decididas (`0.30–0.40s`, sobe `22px` + escala `0.96 → 1.0`).
  - `Enfase`: `Curva(0.2, 0, 0, 1)` — voos maiores (ex.: logo da abertura para a barra).
  - `Partida`: `Curva(0.4, 0, 1, 1)` — saídas rápidas (`0.14–0.18s`, recuo `-12px` + escala `0.975`).
  - `Animado`: interpolação quadro a quadro (`CompositionTarget.Rendering`, ease-out exponencial `1 - 2^(-10t)`).
  - `DeslizeConfirmar`: pílula `48px` arrastável (`86%` confirma), retorno com `ExponentialEase(EaseOut, 5)` em `0.28s`.
  - `Vidro`: DWM Windows 11 (`Dark=20`, `Round=33`, `Acrylic=38`, remove `WS_SYSMENU`).
  - `VidroVivo.ConectarSpotlight`: `RadialGradientBrush` de borda seguindo o mouse (zero re-rasterização do texto interno).
- **Novas da doc Liquid Glass v4.0 (para traduzir em WPF):**
  - **Press / Dialog:** mola `omega=16, zeta=0.6` (`scale 0.92 → 1.094 → 1.0` em `0.60s` na entrada; `1.0 → 0.97` em `0.15s` na saída).
  - **Hover wobble:** `omegaX=17, zetaX=0.42` / `omegaY=12, zetaY=0.34`, escala `1.04`.
  - **Quick fade/slide:** `KeySpline="0.23,1,0.32,1"` (`0.25s`).
  - **Toast Arrive:** `0.8 → 1.0` com mola `omega=16, zeta=0.6`, empilhado, auto-dismiss `5s`.
  - **Sweep (transição de onda):** onda curva com gradiente atravessando a tela (usar em transições marcantes como troca de tema/idioma ou conclusão).
  - **Sliding Lens (Tabs/Sidebar):** pílula ativa deslizante (`omega=14, zeta=0.75`).

---

## 3. Referências Visuais do Pinterest (`referencias/`)
Pasta local: `X:\CLAUDE IA\repos\otimizador-windows\referencias\` (**11 imagens originais**, **12 vídeos `.mp4`**, **12 pôsteres**, **12 grids `4×3` de frames** em `frames/`).

### O que aproveitar diretamente
1. **Ícones 3D / squircles (destaque do chefe):**
   - `pin_145452262961470524.png` — squircle obsidian matte 3D rebaixado (`>_` terminal).
   - `pin_145452262961470522.png` — squircle preto com lâminas de vidro cromado/translúcido em camadas.
   - `pin_145452262961470537.png` — sino 3D metálico com aro laranja luminoso + cards com brilho âmbar inferior.
   - `pin_145452262961470563_grid.jpg` — escudo 3D laranja/branco (perfeito para Defender / Segurança).
   - `pin_145452262961470556.png` — squircles 3D frosted suaves para ícones de categoria/apps.
2. **Cards e iluminação:**
   - `pin_145452262961470562.png` & `pin_145452262961470538.jpg` — obsidian profundo com **arco/horizonte laranja quente** (`#FF6B1A`/`#FF8A3D`) + botão pill branco/alto contraste.
   - `pin_145452262961470516.webp` — card de status limpo com orbe de plasma, pílulas de modo (`Listening/Thinking/Speaking/Idle`) e footer de 2 CTAs.
3. **Navegação & Micro-interações:**
   - `pin_145452262961470555.jpg` — rail/sidebar vertical escura expansível com recorte ativo em alto contraste (*cutout*).
   - `pin_145452262961470534_grid.jpg` — dock/botão glass que expande em menu completo com busca (`⌘K`).
   - `pin_145452262961470546_grid.jpg` — botões *gooey* (tooltip morpha do botão, popover de cores/opções nasce do gatilho).
   - `pin_145452262961470527_grid.jpg` & `pin_145452262961470517_grid.jpg` — aro prismático/iridescente giratório em botões circulares/pílulas de ação.
   - `pin_145452262961470543_grid.jpg` — `Particle Button` (glow animado percorrendo a borda do botão no hover/foco).
   - `pin_145452262961470521_grid.jpg` — toast pílula escuro com varredura luminosa azul/âmbar.
   - `pin_145452262961470519_grid.jpg` — anel neon giratório (perfeito para progresso/abertura).
   - `pin_145452262961470525.jpg` — barra de comando/busca em pílula com botão circular separado.

---

## 4. Reaproveitado de `mestre-layout-interacao` (`C:\Users\thcar\.claude\skills\mestre-layout-interacao`)
### Aprovado para levar ao WPF
- **Regras de ouro:** movimento tem função (nada atrasa leitura); respeito a `Reduzir`; gesto nunca é o único caminho; vidro forte só em navegação e controles.
- **Toque & Luz:** `PressScale` (`+5%` até `8px`, hover `60%`, entrada `100ms`, mola na soltura); `TouchLight` (radial `220px` + varredura diagonal `520ms` bezier `(.22,1,.36,1)`).
- **Anel Prisma (`SpinRing`):** `#7fd4ff, #4a63ff, #ff3d54, #ff9a1f, #ffe66b, #ffffff`, volta em `7s`, **miolo limpo** sem reflexo poluindo a borda.
- **Cometa na borda (`LightEdge`):** `1400ms` + pausa `3600ms`.
- **Fundo vivo (`LivingGlow`):** coral `.42` (`22s`), vinho `#6d261f .75` (`26s`), azul `#5b6eff .24` (`18s`), ida e volta suave.
- **Botão ocupado/feito:** troca de face `180ms` + check que pulsa `1 → 1.12 (110ms) → 1 (180ms)`.
- **Troca de conteúdo:** `Swap` (`x ±22 → 0`, `240ms out(cubic)`); `Reveal` (altura `220ms`, opacidade `180/120ms`, `y -4 → 0`); `Toast` (entra `220ms`, sai `160ms`, `4.5–5s`, pausa no hover/foco).
- **Chave (`Toggle`):** lente que abre no toque (`140ms`, escala até `1.34`), mola `225/21`, rótulo explícito `ON/OFF`.

### Descartado (não repetir no Otimizador-Windows)
- Refração WebGL pesada, selo com texto correndo, botão-gota decorativo, odômetro genérico, texto embaralhado, partículas pesadas, swipe entre abas, cascata pesada em listas longas e folha com passada além do ponto (deixa vão embaixo).

---

## 5. Checklist de Redesign (Pronto para Execução)
- [ ] Shell principal: manter `1060×690` (ou propor ajuste se aprovado), trocar orbes difusos por iluminação de horizonte sutil + superfícies obsidian limpas (sem vidro sobre vidro).
- [ ] Barra superior / navegação: avaliar sidebar/rail vertical slim concêntrica ou topbar flutuante com pílula deslizante.
- [ ] Ícones dos módulos (`Otimizar`, `Controles`, `ViVe`, `Apps`, `Segurança`, `Rede`, `Terminal`): migrar para **squircles 3D vetoriais em XAML** (estilo `pin_524`, `pin_522`, `pin_537`, `pin_563`) com bevel, reflexo superior e aro sutil.
- [ ] Botões principais: `BotaoPrimario` com glow de borda + reflexo especular + mola `omega=16, zeta=0.6` no clique; ações circulares com anel prismático sutil.
- [ ] Toasts e modais: toast em pílula com varredura de luz + modal com entrada `0.92 → 1.094 → 1.0`.
- [ ] Transições: manter `DeslizeConfirmar`, `VidroVivo.ConectarSpotlight` e adicionar opção de transição `Sweep` (varredura luminosa) entre páginas/temas.
