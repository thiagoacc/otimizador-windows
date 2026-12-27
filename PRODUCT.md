# Otimizador Windows — PRODUCT.md

## Propósito
Aplicativo desktop leve e seguro para Windows 11/10 (WPF `.NET Framework 4.8` / `C# 5 estrito` + `PowerShell 5.1`) que analisa, exibe prévia transparente, aplica e desfaz otimizações de sistema, controles avançados (Update, Defender, Edge, Rede), recursos extras (ViVeTool) e remoção de apps.

## Princípios do Produto
1. **Segurança e transparência primeiro:** nada é alterado sem prévia legível e botão de `Desfazer` sempre acessível.
2. **Início sem rolagem (1140×700):** a tela inicial mostra apenas o resumo essencial do PC à esquerda, o botão principal `Otimizar` em destaque, busca indexada (`Ctrl K`) e menus compactos à direita. Rolagem fica restrita a subpáginas de lista/detalhe.
3. **Navegação flutuante:** barra inferior Liquid Glass flutuante (pílula de abas + botão circular de menu rápido + botão `Desfazer`) inspirada em `pin_1030620696035992710`.
4. **Identidade sóbria (sem poluição de cor):** base escura `#0F1014`, vidro translúcido neutro com luz lenta ao fundo; cor **apenas** para status e risco (verde OK, âmbar aviso, vermelho risco).
5. **Motion com propósito:** resposta rápida com efeito óptico de vidro/prisma (`DiscoPrisma`, `VarreduraPrismaCartao`, `OndaCliqueTela`, `SubjanelaVidro`, `OrbeBotaoMais`, `SpinnerPrisma`), respeitando preferência de movimento reduzido.
