---
name: liquid-glass-prisma
description: Sistema reutilizavel de Liquid Glass escuro (#0F1014 + vidro translucido sobre luz fluida + acento unico) e efeitos opticos/animacoes (DiscoPrisma, OndaCliqueTela, SpinnerPrisma transparente, MenuStatusFlutuante, OrbeBotaoMais, VidroVivo spotlight e DeslizeConfirmar) para WPF (.NET 4.8 / C# 5) e adaptavel a web.
---

# Liquid Glass & Prisma — Skill Reutilizável

## 1. Regras de Ouro (Apple HIG + Impeccable Craft Floor)
1. **Regra das 3 cores:** fundo grafite escuro (`#0F1014`), **Liquid Glass neutro** (branco translúcido + borda especular + reflexo superior) e **1 cor de acento** (ex.: laranja `#FFB24A → #FF8A3D → #FF6A1F`). Evite misturar azul/violeta sem pedido explícito.
2. **Vidro real precisa de luz atrás:** posicione 2–3 elipses radiais suaves (`Opacity 0.20–0.38`) em movimento lento (`17s–26s`, `AutoReverse=True`, `SineEase EaseInOut`) atrás dos cards (`VidroFundo: #22FFFFFF → #10FFFFFF → #0AFFFFFF`, `VidroBorda: #6EFFFFFF → #22FFFFFF → #14FFFFFF → #3CFFFFFF`).
3. **Anti glass-on-glass:** use vidro flutuante em controles, sidebars, popovers e no palco principal. Para listas e agrupamentos de opções, use um container plano escuro opaco (`#E014161D`) com divisórias `1px` (`#12FFFFFF`).
4. **Estado ativo sem barrinha lateral:** use cápsula inteira arredondada (`CornerRadius="14"`) com preenchimento sutil (`#29FF8A3D`), borda completa (`#88FF8A3D`) e ícone/texto acesos (`#FFB24A` / `#FFFFFF`).
5. **Concentricidade:** `outer_radius = inner_radius + padding` (`Shell 20`, `Card 22–24`, `Inner 12–14`, `Pill 999`).

## 2. Catálogo de Efeitos (Implementação WPF C# 5 em `ControlesVidro.cs` + `Apoio.cs` + `Janela.xaml`)
1. **`DiscoPrisma` (aro refratado em lente preta):**
   - Duas camadas `Ellipse` preenchidas com `AnelPrisma` (`#0D0E12`, arcos brancos com ombros laranja `#FF7A2F`/`#FFB24A`) e `AnelPrismaEco`, girando em velocidades/sentidos opostos (`6.5s` / `-11s`), cobertas por um `Border` interno (`Margin="2"`, `CornerRadius="99"`) com gradiente `LentePreta` (`#2D2D32 → #111114 → #020203`).
   - Aplicar em botões `Voltar`, `Começar`, `Aplicar`, `Escolher apps`, `Otimizar agora` e Expandir/Recolher.
2. **`OndaCliqueTela` (Liquid Glass Sweep no clique):**
   - Camada overlay `Grid x:Name="CamadaOndaClique" IsHitTestVisible="False" Panel.ZIndex="999" ClipToBounds="True"`.
   - Expande uma `Ellipse` radial (`0.03 → 1.05` em `0.52s`, `ExponentialEase Out 4.2`) partindo do centro do botão clicado até cobrir toda a janela, com fade-out `0.92 → 0` (`0.56s`) e remoção automática do DOM. **Zero atraso na troca da página abaixo.**
3. **`SpinnerPrisma` (carregamento transparente):**
   - Dois anéis tracejados (`StrokeDashArray`) com gradientes laranja/branco em contra-rotação (`1.8s` / `-2.6s`) e **`Background="Transparent"`** para flutuar limpo sobre qualquer aba ou centro de anel de progresso.
4. **`MenuStatusFlutuante`:**
   - Barra inferior com botão circular + pílula larga; ao clicar, um popover flutuante sobe com mola (`BackEase Out`, `scale 0.88 → 1.0`, `Y 18 → 0`) exibindo status com bolinhas coloridas que atualizam o badge da pílula ao selecionar.
5. **`OrbeBotaoMais`:**
   - Esfera de vidro escuro com halo radial subindo de baixo (`scale 1.85 → 1.0`, `0.76s`), com propriedade `Icone` trocável para qualquer símbolo.
6. **`VidroVivo.ConectarSpotlight`:**
   - `RadialGradientBrush` **só na borda** (`BorderBrush`) acompanhando o cursor sem re-rasterizar o conteúdo interno (zero flicker).
7. **`DeslizeConfirmar`:**
   - Pílula arrastável (`48px`), confirma em `>= 86%` e retorna com `ExponentialEase Out 5` em `0.28s`.

## 3. Checklist de Qualidade Antes de Entregar
- Validar XAML (`XamlReader.Parse`), compilar, confirmar SHA-256 idêntico no destino.
- Rodar smoke tests em todas as cenas + capturar screenshots reais e inspecionar visualmente (sem confiar apenas em código).
- Confirmar ausência de cores fora da paleta, zero cortes/truncamentos e sincronia de estado ativo na navegação.
