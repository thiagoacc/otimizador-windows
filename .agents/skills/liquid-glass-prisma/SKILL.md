---
name: liquid-glass-prisma
description: Sistema reutilizavel de Liquid Glass escuro (#0F1014 + vidro translucido neutro + cor apenas para status/risco) e efeitos opticos/animacoes (DiscoPrisma, VarreduraPrismaCartao, SubjanelaVidro, OndaCliqueTela, SpinnerPrisma transparente, MenuStatusFlutuante, OrbeBotaoMais, VidroVivo e DeslizeConfirmar) para WPF (.NET 4.8 / C# 5).
---

# Liquid Glass & Prisma — Skill Reutilizável (v3)

## 1. Regras de Ouro
1. **Paleta sóbria (quase zero laranja):** fundo grafite escuro `#0F1014`, vidro translúcido neutro (branco/prata + borda especular), destaque primário em **pílula branca `#F5F7FF` com texto `#0B0C10`**, e cor **exclusivamente** para status/risco (`#34D399` verde OK, `#FBBF24` âmbar aviso, `#F87171` vermelho risco).
2. **Contraste seguro:** ao usar `Acento` claro/platina, sempre inverter texto/ícones de `BotaoPrimario`, `Marca` e `Modal` para `#0B0C10`, e usar `Verde` nas trilhas de switch (`Chave`/`ChaveLeve`).
3. **Zero ghosting e zero bleed-through:** `Tinta` em `#F50F1014` para evitar vazamento de texto de janelas atrás; `IrPara()` colapsa `sai` após o fade-out.
4. **Concentricidade & Dock:** Janela `20` · Card `20–24` · Interno `12–14` · Pílula/Botão `999`. Navegação em dock flutuante inferior (`pin_1030620696035992710`) com `OrbeBotaoMais` + 5 abas únicas + `Buscar... Ctrl K`.

## 2. Catálogo de Efeitos (`fonte/app/ControlesVidro.cs`)
- **`OrbeBotaoMais` (`pin_638948265928629793`):** esfera de vidro neutro com halo prismático sutil subindo de baixo no `FecharAbertura()` e abrindo o menu rápido no dock esquerdo.
- **`VarreduraPrismaCartao` (`pin_145452262961470521`):** varredura prismática iridescente (ciano → violeta → verde suave) na borda e face do card/pílula ao clicar em `Otimizar` ou ativar controles.
- **`SubjanelaVidro` (`pin_145452262961470540`):** transição card → sheet de vidro escuro subindo com mola sobre fundo escurecido (`Ctrl K` busca indexada, subjanelas).
- **`OndaCliqueTela`:** onda radial neutra/prismática leve sem bloquear cliques nem atrasar troca de tela.
- **`DiscoPrisma` (`pin_145452262961470517`):** aro refratado prismático fino + lente preta nos botões `Voltar` e expandir/recolher.
- **`SpinnerPrisma` (`pin_527836018845024790`):** anel tracejado 100% transparente (`Opacity="0.18"` atrás do `%` para leitura nítida).
- **`MenuStatusFlutuante` (`pin_1030620696035992710`):** popover vertical com mola (`BackEase`).
