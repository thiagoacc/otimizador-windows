<div align="center">

<img src="capturas/inicio.png" alt="Tela inicial do Otimizador" width="880">

# Otimizador

### Seu Windows, mais leve — com prévia antes e desfazer depois.

![Windows](https://img.shields.io/badge/Windows-11-ff7a2f)
![Portátil](https://img.shields.io/badge/instalação-não_precisa-ff7a2f)
![Versão](https://img.shields.io/badge/versão-1.5.0-ff7a2f)

**[Baixar](#-download)** · **[O que faz](#-o-que-faz)** · **[Impacto](#-impacto-no-windows)** · **[Telas](#-telas)** · **[Segurança](#%EF%B8%8F-segurança-e-limites)**

</div>

---

## 💡 A ideia

O Windows chega com apps que muita gente não usa, coleta de dados ligada, sugestões, recursos de IA e programas rodando em segundo plano. O Otimizador reúne a limpeza desses pontos numa janela só, sem instalação, mostrando antes o que vai mudar e guardando o valor antigo para voltar atrás.

## 🧩 O que faz

```mermaid
flowchart LR
    A([Abrir o app]) --> B[Otimização completa]
    A --> C[Controles individuais]
    A --> D[Escolher apps]
    B --> B1[Prévia] --> B2[Otimizar] --> B3[Desfazer]
    C --> C1[Windows Update]
    C --> C2[Defender]
    C --> C3[Edge]
    D --> D1[Remover agora]
```

As três frentes são **independentes**: dá para só limpar apps, só travar o Update ou só otimizar.

### Otimização completa, em 14 etapas

| # | Etapa | O que acontece |
|--:|---|---|
| 1 | Ponto de restauração | Cria o ponto e salva cópia da configuração de boot e dos serviços |
| 2 | Ajustes antigos | Apaga restos de outros otimizadores que atrapalham |
| 3 | IA do Windows | Remove o Recall e desliga Click to Do, Copilot e a IA do Paint e do Bloco de Notas |
| 4 | Telemetria e propaganda | Telemetria no mínimo, sem ID de propaganda, pesquisa sem Bing, tarefas de coleta paradas |
| 5 | Serviços | Telemetria, mapas, demonstração, registro remoto e fax passam para Manual |
| 6 | Energia | Plano Desempenho Máximo; em desktop, hibernação e inicialização rápida desligam |
| 7 | VBS e Integridade de Memória | Desligadas (ver o custo em [Segurança](#%EF%B8%8F-segurança-e-limites)) |
| 8 | GPU e jogos | Agendamento de GPU por hardware, Modo de Jogo, sem gravação passiva |
| 9 | Memória e SSD | Menos processos `svchost`, TRIM garantido; SysMain conforme o hardware |
| 10 | Rede | Janela TCP automática, RSS ligado, EEE/economia de energia da placa off, limpeza de sobras e DNS |
| 11 | Interface | Menus sem atraso, extensões visíveis, mouse sem aceleração |
| 12 | Edge | Continua instalado, mas para de rodar escondido |
| 13 | OneDrive | Desinstala sem apagar suas pastas; impede criptografia automática do disco |
| 14 | Bloatware | Remove os apps marcados e os Widgets |

### Controles individuais

| Controle | Ligar | Voltar |
|---|---|---|
| Windows Update | Trava o download e a instalação automáticos | Destrava |
| Windows Defender | Desliga o antivírus (via [defendnot](https://github.com/es3n1n/defendnot)) | Religa |
| Microsoft Edge | Desinstala | Baixa e instala de novo |
| Reparo profundo de rede | Reseta Winsock, TCP/IP, rotas e renova IP/DNS (preserva Firewall e IP fixo) | — |

O **Modo de teste** mostra o que cada controle faria, sem mexer no PC.

### Limpeza de apps

Lista fixa de 59 apps que vêm no Windows, com busca sem acentos; você marca o que sai e toca em **Remover agora**. O app não examina o PC: programas que você instalou não aparecem. Store, Instalador de Apps, codecs, impressão e o núcleo do Windows são protegidos.

## 📊 Impacto no Windows

### Mudanças registradas num PC real

Números do registro de desfazer de um desktop com Windows 11 Home (build 26300), acumulado das execuções de teste:

```mermaid
pie showData title 160 itens guardados para desfazer
    "Valores do Registro" : 107
    "Apps removidos" : 21
    "Serviços" : 20
    "Tarefas agendadas" : 11
    "Defender" : 1
```

Na execução mais recente registrada (07/12/2026): **133 ações concluídas, 8 avisos e 0 erros**.

### O que alivia

| Área | O que você ganha | O que custa |
|---|---|---|
| Segundo plano | Menos serviços, tarefas e apps iniciando sozinhos | Algum recurso pouco usado pode demorar mais a abrir |
| Privacidade | Menos dados enviados e menos propaganda | Sugestões personalizadas deixam de aparecer |
| Espaço e organização | Menu Iniciar sem apps que você não usa | App removido volta só pela Microsoft Store |
| Jogos | Menos peso de virtualização e gravação passiva | Menos proteção contra malware avançado |
| Energia | Processador e USB sem economia | Mais consumo, principalmente em notebook |

> **Sobre desempenho:** ainda não há medição de antes e depois (tempo de boot, RAM em uso, FPS). Esta página não promete porcentagem de ganho. O efeito depende da máquina.

## 🖼 Telas

As telas foram geradas em modo de demonstração: os registros e contadores nelas são simulados.

| Otimizar | O que muda |
|---|---|
| ![Otimizar](capturas/otimizar.png) | ![O que muda](capturas/painel.png) |

| Controles individuais | Escolher apps |
|---|---|
| ![Controles](capturas/controles.png) | ![Apps](capturas/apps.png) |

| Em execução | Concluído |
|---|---|
| ![Execução](capturas/execucao.png) | ![Final](capturas/final.png) |

## ⬇ Download

**[➡ Baixar a versão mais recente](../../releases/latest)**

| Arquivo | Para quem |
|---|---|
| `Otimizador-Windows.exe` | Uso normal, com interface |
| `Otimizador-Windows.bat` | Sem interface, pelo terminal |

1. Baixe o `.exe` e abra.
2. Aceite o pedido de administrador.
3. Comece pela **Prévia**: nada é alterado.

O executável não tem assinatura digital, então o SmartScreen pode avisar na primeira vez. O repositório é privado: só quem tem acesso consegue baixar.

## 🛡️ Segurança e limites

- Antes de otimizar, o app cria um ponto de restauração e um registro de desfazer.
- **Etapa 7 reduz a segurança:** desliga VBS e Integridade de Memória.
- **Desligar o Defender deixa o PC sem antivírus.** Usa um programa de terceiros baixado do GitHub e não funciona em toda máquina.
- O **Desfazer** reverte registro (incluindo `HKCR:`), serviços, tarefas (respeitando o estado original) e compressão de memória. Não reinstala apps removidos, não restaura automaticamente `BCD`/`powercfg`/`netsh` e não mexe nos controles individuais (cada um tem o seu botão).
- **Testado em:** um desktop com Windows 11 Home, build 26300. Outras versões e notebooks ainda não foram testados.
- A limpeza avulsa de apps e as ações reais dos três controles ainda aguardam teste.

## 🔧 Para desenvolver

| Caminho | Conteúdo |
|---|---|
| `fonte/Otimizador-Windows.ps1` | Motor em PowerShell 5.1 |
| `fonte/app/` | Interface WPF em C# |
| `fonte/app/Montar-Exe.ps1` | Compila o `.exe` com o .NET Framework |
| `fonte/Montar-Bat.ps1` | Gera o `.bat` |
| `ANALISE.md` | Por que cada ajuste entrou ou ficou de fora |

## 🗺 Próximos passos

- [x] Medir antes e depois (RAM, processos e serviços ativos — via menu `...` → Diagnóstico)
- [ ] Testar em outras versões do Windows e em notebook
- [ ] Atualizar capturas de tela da gaveta de apps e dos controles
- [x] Nome e identidade definitivos (`Otimizador Windows`)
