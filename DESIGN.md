# Otimizador Windows — DESIGN.md

## Base Visual (Apple HIG + Liquid Glass + Impeccable)
- **Janela padrão:** `1140×700` (borderless, DWM Acrylic Win11 com fallback escuro `#0F1014`).
- **Regra cromática:** **quase zero laranja.**
  - Canvas base: `#0F1014` com 2–3 elipses radiais **neutras frias/pérola** (`Opacity 0.08–0.14`) em movimento lento (`18s–26s`) atrás dos cards.
  - Liquid Glass neutro: preenchimento `#1CFFFFFF → #0DFFFFFF → #06FFFFFF`, borda especular `#42FFFFFF → #18FFFFFF → #28FFFFFF`, reflexo superior `1px`.
  - Superfícies planas de leitura (anti glass-on-glass): `#E613151B` com divisórias `1px #14FFFFFF`.
  - Destaque primário: **pílula branca de alto contraste** (`#F5F7FF`, texto `#0B0C10`) para `Começar` / ações primárias.
  - Cor semântica **exclusiva para status/risco**: Verde `#34D399` (OK / seguro / ativo), Âmbar `#FBBF24` (aviso / avançado), Vermelho `#F87171` (erro / risco), Azul gelo `#7CC4FF` (ViVe / informativo).
- **Tipografia:** `Segoe UI Variable` / `Segoe UI`, títulos Bold `#F5F7FF`, subtítulos `#B6BCD3`, metadados `#8B93AA`.
- **Concentricidade:** Janela `20` · Card `22` · Interno `14` · Pílula/Botão `999`.

## Arquitetura da Tela Inicial (Zero Scroll)
- **Topbar minimalista (`56px`):** logo Liquid Glass Prisma + nome `Otimizador` + chip de SO (`Windows 11 Pro`) à esquerda; minimizar/fechar discretos à direita.
- **Coluna esquerda (`370px`):**
  - `CartaoPC`: resumo de CPU, GPU (VRAM 64-bit real, ex. `RTX 5070 · 12 GB VRAM`), RAM, Discos + barra de uso de RAM em tempo real. Clicar abre o painel expandido como subjanela.
  - Card hero `Otimizar`: CTA branco `Começar →` + status `Prévia segura`.
- **Coluna direita (`flex`):**
  - Barra de busca indexada em pílula (`Buscar função, app ou ajuste...` + atalho `Ctrl K`).
  - Grade `2×3` de menus compactos (sem corte de texto!): `Funções Novas`, `Controles`, `Apps`, `O que muda`, `Desfazer`, `Diagnóstico`.
- **Dock flutuante inferior (`pin_1030620696035992710`):**
  - Esquerda: botão circular (`OrbeBotaoMais` na entrada da abertura ou ícone de menu rápido) que abre o popover `MenuStatusFlutuante`.
  - Centro: pílula Liquid Glass com abas (`Início`, `Otimizar`, `Funções`, `Controles`, `Apps`).
  - Direita: botão circular `Desfazer` (sempre visível; visualmente atenuado quando não há alteração).

## Catálogo de Efeitos e Onde Cada Um Vive (`ControlesVidro.cs`)
| Efeito | Referência | Onde é usado |
|---|---|---|
| `OrbeBotaoMais` | `pin_638948265928629793` | Entrada do botão circular flutuante esquerdo do dock (sobe da base e contrai em esfera de vidro) e acionamento do menu rápido / busca `Ctrl K`. |
| `MenuStatusFlutuante` | `pin_1030620696035992710` | Dock inferior flutuante + popover vertical de status/perfil que sobe com mola (`BackEase`). |
| `VarreduraPrismaCartao` | `pin_145452262961470521` | Ao clicar em `Otimizar`, `Aplicar`, `Desfazer` ou switches/ações que alteram o sistema: varredura prismática translúcida + borda iridescente cruzando o card/botão e pílula de toast. |
| `SubjanelaVidro` | `pin_145452262961470540` | Transição card → sheet/subjanela de vidro escura subindo sobre fundo escurecido (`O que muda`, `Diagnóstico`, `Registro`, `Detalhes do PC`). |
| `OndaCliqueTela` | Sweep global | Onda radial neutra/prismática leve no clique de navegação/ação (nunca bloqueia clique nem atrasa troca de tela). |
| `DiscoPrisma` | `pin_145452262961470517` | Aro refratado fino em botões circulares (`Voltar`, expandir/recolher). |
| `SpinnerPrisma` | `pin_527836018845024790` | Anel de carregamento 100% transparente (escondido automaticamente ao terminar). |

## Contrato XAML Inviolável
- Preservar os `229` `x:Name` de `JanelaPrincipal.cs` e `48` `x:Name` de `JanelaPrincipal.ViVe.cs`.
- Preservar recursos `Acento`, `AcentoDesfazer`, `Laranja`, `Icones` e `Style` `Chip`.
- Preservar partes `Luz` e `Brilho` dos templates que o C# consulta.
