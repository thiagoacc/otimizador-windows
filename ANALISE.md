# Otimizador do Windows 11 26H2 — análise dos scripts brutos e da pesquisa

Data: 27/11/2026. Fonte dos scripts: `D:\Claud IA\script bruto` (73 arquivos, 4 duplicados).

## Como ler este documento

Cada ajuste recebe um veredito:

- **Entra**: tem efeito real no 26H2 e não quebra nada do que você quer manter.
- **Opcional**: efeito real, mas com um custo que depende da máquina ou do uso. Vira pergunta.
- **Fora (mito)**: o Windows atual ignora o valor, ou o ganho nunca foi medido.
- **Fora (quebra)**: tem chance concreta de quebrar algo.
- **Limpeza / Reparo**: funciona, mas pertence aos outros dois scripts.

Os vereditos de "mito" vêm do meu conhecimento do Windows e do que os projetos de referência fazem hoje. Antes de escrever o script final, cada item que entrar será conferido contra o código atual do Win11Debloat, WinUtil e Sophia Script, e testado.

O que eu **não** fiz: assistir aos vídeos. Listei os títulos de cada canal, li os sites e os repositórios ligados a eles. O conteúdo falado dos vídeos ainda não foi transcrito (ver seção 5).

---

## 1. O que cada arquivo é

### 1.1 Seus scripts de 2026 (base do projeto)

| Arquivo | O que é | Estado |
|---|---|---|
| `Otimizar_Supremo_26H2.bat` | O mais completo: 12 etapas, backup, log, IA, Defender, debloat, energia, MSI, rede, serviços | Roda. Tem 5 problemas sérios (seção 3) |
| `Protocolo_Omega_26H2.bat` | Mesma ideia com menu (otimizar, limpar RAM, reparar, reverter) | **Não roda**: o texto está corrompido (`\vert{}` no lugar de `\|`, espaços faltando em `-Path$BackupRoot`, duas instruções na mesma linha) |
| `Máximo do Máximo.bat` | "V3 visual nativo", 13 etapas | Roda, mas é o mais perigoso: zera a rede a cada execução e desliga serviços que você usa |
| `Otimizar_26H2.bat` | Versão curta, 9 etapas | Roda. Lista de apps a manter incompleta |
| `Thiago_Ultimate_26H2_SAFE.ps1` | Modo Audit/Apply/Full, backup por chave, gera ROLLBACK.ps1 | Melhor estrutura de todos. Conteúdo cheio de ajustes-mito |
| `Thiago_Ultimate_V3_FINAL.ps1` + `Rodar_Thiago_V3.bat` | O SAFE compactado, mais limpeza de navegadores | Igual ao SAFE no que importa |
| `Otimizacao_Windows_Automatica.ps1` | Detecta RAM, disco, notebook; pede confirmação | Boa detecção de hardware. Escreve HAGS na chave errada |
| `Tweeks script V3.bat` | Seu roteiro manual virado em .bat | Mistura reparo (sfc, dism, chkdsk), cria a regra de firewall que bloqueia o Google |
| `Melhorar windows REGEDIT.txt` / `COMANDOS CMD.txt` | Suas anotações originais | Origem de quase tudo acima |

Os quatro pares `nome.bat` / `nome(1).bat` são idênticos byte a byte.

### 1.2 Scripts antigos pequenos (2018 a 2023)

| Arquivo | Veredito |
|---|---|
| `Ativar Maximo Desempenho.bat`, `Ultimate Performance mode.ps1` | Entra (plano Desempenho Máximo), já coberto |
| `Desativar PowerThrottling.reg` | Opcional (só desktop) |
| `Diminuir Processos.reg` | Opcional (SvcHostSplitThreshold), valor fixo de 64 GB, precisa ser calculado |
| `Diminuir Tempo de Resposta.cmd` | Fora (mito): timers do bcdedit |
| `Otimizações Basicas do Registro.reg` | Metade entra (tempos de encerramento), metade é mito (MMCSS Games) |
| `Otimização.reg` | Entra: atalho "Otimizar Unidades" no clique direito |
| `W10-11 Disable Background Apps.reg` | Entra |
| `W10-11 Enable Seconds on Taskbar Clock.reg` | Gosto pessoal, não é otimização |
| `Disable Services.ps1` | Parte entra. Tem erro: `fxssvc.exe` e `Remote Registry` não são nomes de serviço. Desliga `StiSvc` (scanner) |
| `Disable-searchUI.bat`, `Disable-ShellExperienceHost.bat` | **Fora (quebra)**: renomeiam pastas do sistema, quebram o Menu Iniciar |
| `Disable_UAC.reg` | **Fora (quebra)**: `EnableLUA=0` |
| `Otimizar Memoria ram.bat` | Fora (mito) quase inteiro: valores da era Windows 2000/XP, pagefile "0 0" |
| `Melhor Ping.reg` | Fora (mito e quebra): ~120 valores de TCP do Windows XP, fixa MTU e tamanho de janela, tem chaves com erro de digitação (`ADF`, `SControl`) |
| `Windows 11 Debloat - com loja.bat` | **Fora (quebra)**: remove todo app que não tem "Store" no nome, apaga serviços com `sc delete` |
| `Remove default apps (*).ps1`, `Reinstall all built-in apps.ps1`, `Update Store apps.ps1` | Utilitários do ThisIsWin11 (2021). O de reinstalar serve como plano B |
| `Remove OneDrive.ps1` | Entra a ideia. Este arquivo depende de módulos que não estão na pasta |
| `Remove telemetry of third-party apps.ps1` | Opcional: telemetria de Office, VS, NVIDIA, CCleaner |
| `Bypass Edge...ps1`, `Run MSEdgeRedirect.ps1` | Fora: baixam um .exe de 2022 |
| `Enable apps dark mode.ps1` | Gosto pessoal |
| `Install apps.ps1` | Fora do escopo (instalação de programas) |
| `Reset-regedit-windows.reg` | Inofensivo, sem relação |

### 1.3 Ferramentas de terceiros copiadas

| Arquivo | O que é | Uso |
|---|---|---|
| `Chris Titus - +winutil.ps1` | WinUtil, cópia de 30/09/2025 (795 KB) | Desatualizado. A referência é o repositório vivo |
| `Winhance.ps1` | Winhance, cópia de 02/2025 | Desatualizado: o projeto virou aplicativo em C# |
| `UWScript.ps1` | Script de menu (apps, privacidade, serviços, energia), 02/2025 | Referência para listas de serviços e tarefas |
| `WIMUtil.ps1` | Ferramenta de imagem de instalação | Fora do escopo |
| `Restore_All_Windows_Services_to_Default.bat` | Restaura serviços ao padrão | Referência para o desfazer |

### 1.4 Limpeza e reparo (ficam para os outros dois scripts)

- **Limpeza**: `Limpeza Total de Cache.bat` (Xerife Tech 2022), `Limpeza Windows.bat` (Baboo 2020), `Clean up Windows.ps1`, `CleanupUserProfile.ps1`, `RemoveOldDuplicateDrivers.ps1`.
- **Reparo**: `Reparo completo do Windows.bat`, `Reparo Dism Windows.bat`, `Reset Windows Update.bat`, `RstWinUpd.ps1`, `FixInternetConnect.cmd`, `RESET Policy.bat`.

### 1.5 Sem relação com o projeto

Administração de rede corporativa (Active Directory, Exchange, Azure, Teams, RD Gateway, quiosque): `ADHealthCheck`, `AD_Computers_Check_Windows_Activation_Status`, `CheckMaxTokenSize`, `CreateBranchOUs`, `Download-AppxPackage`, `Enable-multi-app-kiosk-mode`, `Export_messages_teams_chat`, `Get-DNSDebugLog`, `Get-MessageReadStatusReport`, `GetAzureMFAUsersReport`, `ImportRDGateway_Cert_From_IIS`, `RemoteSendToasNotification`.

`AIO Activator.bat` e `Licença Office 365.bat` são ativadores KMS. Não entram no projeto.

---

## 2. Veredito por ajuste

### 2.1 Segurança da execução

| Ajuste | Veredito |
|---|---|
| Ponto de restauração antes de tudo | Entra |
| Backup `.reg` de cada chave alterada + export do BCD | Entra (o SAFE faz por chave, que é o certo) |
| Log de cada alteração | Entra |
| Modo "só mostrar" (Audit) | Entra |
| Desfazer | Entra, mas refeito: hoje o Omega restaura só 5 chaves e não devolve serviços nem apps |
| `$ErrorActionPreference = 'SilentlyContinue'` no script inteiro | Fora: esconde toda falha. O script diz "sucesso" mesmo quando nada foi gravado |

### 2.2 IA do Windows

| Ajuste | Veredito |
|---|---|
| Remover o recurso Recall (`Disable-WindowsOptionalFeature`) | Entra |
| Políticas `WindowsAI` (análise de dados, Click to Do, Recall) | Entra. Conferir os nomes: `DisableRecall` e `TurnOffSavingSnapshots` são nomes antigos; `DisableSettingsAgent` e `ConfigureAgentConnectors` eu ainda não confirmei |
| Copilot: política, botão e remoção do app | Entra |
| IA no Paint e no Bloco de Notas | Entra |
| Serviço `WSAIFabricSvc` (novo, vem do script do 1155 do ET) | Entra |

### 2.3 Defender e segurança

| Ajuste | Veredito |
|---|---|
| `DisableAntiSpyware`, `DisableAntiVirus` (política) | Fora (mito): o Windows ignora desde 2020 |
| `Set-MpPreference -DisableRealtimeMonitoring` | Só funciona com a Proteção contra Violação desligada à mão antes |
| Excluir `C:\` inteiro da verificação | Funciona, mas é gambiarra |
| Serviços `WinDefend`, `WdFilter` etc. com `Start=4` | O registro recusa a gravação com o sistema ligado normalmente |
| SmartScreen desligado | Opcional |
| Smart App Control desligado | Opcional. Depois de desligado só volta reinstalando o Windows |
| VBS / Integridade de Memória desligados | Opcional. Ganho real em jogos |
| `bcdedit /set hypervisorlaunchtype off` | Opcional. Desliga também WSL2, Docker, Sandbox e emuladores Android |
| `RunAsPPL=0` (proteção do LSA) | Fora: perda de segurança sem nenhum ganho de desempenho |
| Mitigações Spectre/Meltdown (`FeatureSettingsOverride=3`) | Opcional. Ganho em CPU antiga, quase nada em CPU nova. `FeatureSettings=1` não é um valor documentado. O Supremo aplica e o Omega remove: os dois scripts se contradizem |
| UAC sem aviso (`ConsentPromptBehaviorAdmin=0`) mantendo `EnableLUA=1` | Opcional |
| Impedir criptografia automática (`PreventDeviceEncryption`) | Entra |

Desligar o Defender de verdade no 24H2 em diante tem três caminhos, e nenhum dos seus scripts usa um deles: (a) desligar a Proteção contra Violação à mão e então aplicar as políticas; (b) remover os componentes, como faz o `windows-defender-remover`; (c) registrar um antivírus falso, como faz o `defendnot`. É uma decisão sua (seção 6).

### 2.4 Remoção de apps

| Ajuste | Veredito |
|---|---|
| Lista explícita do que remover (Omega) | Entra |
| "Remover tudo que não está na lista de manter" (Supremo, Otimizar_26H2) | **Fora (quebra)** |
| Edge: sem inicialização antecipada, sem segundo plano, sem barra lateral | Entra |
| OneDrive: desinstalar e bloquear | Opcional |
| Remoção por política oficial da Microsoft (`RemoveDefaultMicrosoftStorePackages`) | Não se aplica: só funciona no Enterprise e Education, e a sua máquina é Home |

O modo "remover tudo que não está na lista" do Supremo apagaria, entre outros: Paint, Painel de Controle da NVIDIA, Realtek Audio Console, Intel Graphics Command Center, software da AMD, e os apps de impressora dos fabricantes (HP Smart, Canon, Epson). Você pediu para não tocar em impressão.

### 2.5 Energia

| Ajuste | Veredito |
|---|---|
| Plano Desempenho Máximo sem criar cópias repetidas | Entra (desktop). O Máximo do Máximo cria uma cópia nova a cada execução |
| Hibernação desligada | Opcional (em notebook não) |
| Suspensão seletiva de USB desligada, ASPM do PCIe desligado | Entra em desktop |
| Núcleos sem estacionamento, CPU mínima 100% | Opcional: mais calor e consumo parado |
| `PowerThrottlingOff` | Opcional (desktop) |
| `MSPower_DeviceEnable = false` em tudo | Opcional (desktop) |
| `CsEnabled=0` | Fora (mito): ignorado desde 2020 |
| Perfil de Baixa Latência (novo de 2026) | Já vem ligado pelo Windows a partir da atualização de junho de 2026. O script não deve mexer |

### 2.6 Processador, memória e timers

| Ajuste | Veredito |
|---|---|
| `SecondLevelDataCache`, `ThirdLevelDataCache` | Fora (mito) |
| `IoPageLockLimit`, `SystemPages`, `LargeSystemCache`, `DisablePagingExecutive` | Fora (mito) |
| `AdditionalCriticalWorkerThreads`, `AdditionalDelayedWorkerThreads` | Fora (mito) |
| `Win32PrioritySeparation = 38` (0x26) | Fora (mito): é o mesmo comportamento do padrão |
| `Win32PrioritySeparation = 26` decimal (SAFE, V3_FINAL, Automatica) | **Erro**: a anotação queria dizer 26 em hexadecimal. 26 decimal muda para fatia longa e fixa, o oposto do pretendido |
| `SvcHostSplitThresholdInKB` | Opcional. Diminui a contagem de processos; não acelera. Um serviço que trava derruba os vizinhos |
| Compressão de memória desligada | Opcional, só com 32 GB ou mais |
| SysMain desligado em SSD com 16 GB ou mais | Opcional |
| `EnablePrefetcher=0` | Fora: deixa boot e abertura de programas mais lentos |
| `bcdedit disabledynamictick yes`, `useplatformtick yes` | Fora (mito). O correto é remover esses valores |
| `bcdedit /deletevalue useplatformclock` | Entra como limpeza de ajuste antigo |
| MSI Mode forçado em vídeo, rede e **controladoras de disco** | **Fora (quebra)**: forçar em controladora que não suporta impede o Windows de iniciar |
| `MaintenanceDisabled=1` | Fora: desliga junto o TRIM agendado do SSD |

### 2.7 Vídeo e jogos

| Ajuste | Veredito |
|---|---|
| HAGS (`HwSchMode=2`) | Entra. O Tweeks V3 e o Automatica gravam em `GraphicsDriver` (sem o "s"): não faz nada |
| Modo Jogo ligado | Entra |
| Manter Game Bar, desligar só a gravação em segundo plano | Entra (o Supremo acerta) |
| Otimizações para jogos em janela | Entra. O Supremo grava no lugar errado; o Omega grava no lugar certo |
| Desligar otimização de tela inteira (FSO) globalmente | Opcional. No Windows 11 costuma ser melhor deixar ligada |
| MMCSS `Tasks\Games` (GPU Priority 8, Priority 6) | Fora (mito): quase nenhum jogo se registra nessa tarefa. Inofensivo |
| `SystemResponsiveness=0`, `NetworkThrottlingIndex=ffffffff` | Opcional de baixo ganho |
| `VsyncIdleTimeout`, `TdrLevel=3`, `Avalon.Graphics`, `Intel\GMM DedicatedSegmentSize` | Fora (mito ou padrão) |
| ULPS da AMD desligado | Entra se a chave existir |

### 2.8 Rede

| Ajuste | Veredito |
|---|---|
| Otimização de Entrega (P2P) desligada | Entra |
| Sem reinício automático com usuário logado | Entra |
| `TcpAckFrequency=1`, `TCPNoDelay=1` por placa | Opcional: só afeta jogos que usam TCP |
| Economia de energia da placa de rede desligada | Entra em desktop |
| `autotuninglevel=normal`, `rss=enabled` | Entra como correção de ajuste antigo |
| `DefaultTTL`, `TcpTimedWaitDelay`, `MaxUserPort`, `Tcp1323Opts`, `SackOpts`, AFD, DNS cache, NetBT | Fora (mito) |
| `IRPStackSize`, `SizReqBuf` | Fora: só para servidor de arquivos |
| `TCPNoDelay` em `MSMQ` | Fora (mito): o MSMQ nem está instalado |
| Regra de firewall "StopThrottling" | **Fora (quebra)**. O script novo deve apagar a regra se existir |
| `Ndu Start=4` | Fora: quebra a medição de uso de dados |
| `EnableActiveProbing=0` | **Fora (quebra)**: o Windows passa a achar que está sem internet |
| `netsh winsock reset`, `int ip reset` a cada execução | Reparo. Apaga IP fixo e configuração de VPN |

### 2.9 Interface

| Ajuste | Veredito |
|---|---|
| `MenuShowDelay`, `StartupDelayInMSec=0` | Entra |
| `WaitToKillServiceTimeout=2000`, `WaitToKillAppTimeout=2000` | Entra |
| `AutoEndTasks=1` + `HungAppTimeout=1000` | Opcional: ao desligar, fecha à força programa com trabalho não salvo |
| Aceleração do mouse desligada | Gosto pessoal |
| Atalhos de acessibilidade (5x Shift) desligados | Entra |
| Widgets, sugestões do Iniciar, anúncios, Bing na pesquisa | Entra |
| Extensões visíveis, abrir em "Este Computador", sem Visão de Tarefas | Gosto pessoal |
| Menu de contexto clássico, remover Início e Galeria do Explorer | Gosto pessoal (vem do 1155 do ET e do WinUtil) |

### 2.10 Serviços e tarefas

| Serviço | Veredito |
|---|---|
| `DiagTrack`, `dmwappushservice`, `diagnosticshub...`, `diagsvc`, `RetailDemo`, `RemoteRegistry`, `Fax`, `wisvc`, `WMPNetworkSvc`, `MapsBroker` | Entra |
| `WerSvc`, `PcaSvc` | Opcional |
| `lfsvc` (localização) | Opcional: quebra fuso automático e "Encontrar meu dispositivo" |
| `XblAuthManager`, `XblGameSave`, `XboxNetApiSvc`, `XboxGipSvc` | Opcional: quebra o login do app Xbox e do Game Pass. A gravação pela Game Bar continua |
| `DPS`, `WdiServiceHost`, `WdiSystemHost` | Fora: quebra os solucionadores de problemas |
| `CDPSvc`, `CDPUserSvc`, `OneSyncSvc`, `UserDataSvc`, `UnistoreSvc`, `PimIndexMaintenanceSvc` | Fora (quebra): usados por Configurações, luz noturna e contas |
| `StiSvc` | Fora: é o serviço de scanner |
| `Spooler`, `PrintNotify`, `WSearch`, `wuauserv`, `UsoSvc`, `BITS`, `AppXSvc`, `ClipSVC` | Nunca tocar |
| Tarefas de telemetria (Compatibility Appraiser, CEIP, etc.) | Entra |

O WinUtil põe os serviços em **Manual** em vez de Desativado. É mais seguro: o serviço sobe sozinho se algo precisar dele.

---

## 3. Os cinco problemas sérios do `Otimizar_Supremo_26H2.bat`

É o melhor ponto de partida, e estes são os motivos para não usá-lo como está:

1. **MSI Mode forçado nas controladoras de disco.** Pode impedir o boot. É o item mais perigoso de toda a pasta.
2. **Debloat por lista de manter.** Remove Paint, painéis de driver e apps de impressora.
3. **Falhas escondidas.** Com `SilentlyContinue` global, o Defender protegido recusa as gravações e o script imprime "neutralizado".
4. **Limpa a pasta Prefetch e desliga o Prefetch a cada execução.** O sistema fica mais lento para abrir programas até reconstruir.
5. **Desfazer incompleto.** O backup cobre 8 chaves; serviços, apps removidos, plano de energia e políticas não voltam.

Ajustes menores: grava "otimizações para jogos em janela" no lugar errado, desliga `RunAsPPL`, aplica `FeatureSettings=1`.

---

## 4. Repositórios e skills

Dados da API do GitHub em 27/11/2026.

### 4.1 Fontes para os ajustes

| Repositório | Estrelas | Atualizado | Para que serve aqui |
|---|---|---|---|
| ChrisTitusTech/winutil | 66,8 mil | 23/11/2026 | Cada ajuste tem o valor original para desfazer. Serviços em Manual |
| Raphire/Win11Debloat | 63,8 mil | 15/11/2026 | Lista de apps por nome e arquivos `.reg` com par de desfazer |
| Atlas-OS/Atlas | 22,3 mil | 27/11/2026 | Nível extremo: remoção do Defender, serviços. Feito para instalação limpa |
| hellzerg/optimizer | 18,4 mil | 24/11/2026 | Usado pelo HSR |
| memstechtips/Winhance | 15,2 mil | 24/11/2026 | Catálogo de ajustes, reaplica depois de atualização do Windows |
| farag2/Sophia-Script-for-Windows | 10 mil | 26/11/2026 | O mais rigoroso: toda função tem o par ligar/desligar. Modelo de qualidade |
| ionuttbara/windows-defender-remover | 8,8 mil | 11/11/2026 | Remoção real do Defender |
| undergroundwires/privacy.sexy | 6,2 mil | 13/02/2026 | Cada ajuste documentado com reversão |
| es3n1n/defendnot | 3,8 mil | 14/11/2026 | Desliga o Defender registrando um antivírus falso |
| flick9000/winscript | 3,1 mil | 21/11/2026 | Recomendado pelo Xerife Tech |
| meetrevision/playbook | 2,1 mil | 23/11/2026 | ReviOS, alternativa ao Atlas |
| valleyofdoom/PC-Tuning | 856 | 29/09/2026 | Guia baseado em medição. Serve para separar mito de ajuste real |
| 1155dosilicon/otimizador-windows | 0 | 25/11/2026 | Script do canal 1155 do ET. 19 ajustes, backup de serviços em CSV |

### 4.2 Ferramentas para escrever sem quebrar

| Ferramenta | Para que serve |
|---|---|
| PowerShell/PSScriptAnalyzer (2,2 mil) | Aponta erros no código antes de rodar. Teria pego o Omega corrompido |
| pester/Pester (3,4 mil) | Testes automáticos. Sua máquina tem a versão 3.4.0, antiga; a atual é a 5 |
| Máquina virtual com 26H2 | Único jeito de testar o nível extremo sem risco. O Windows Home não tem Sandbox nem Hyper-V; precisa de VirtualBox ou VMware (grátis). Hoje não há nenhum instalado |

### 4.3 Skills

| Skill | Situação |
|---|---|
| `powershell-windows` (davila7/claude-code-templates, 34 mil) | Já está na sua biblioteca local, inativa. Armadilhas e padrões de PowerShell no Windows |
| `grilling` (mattpocock/skills, 334 mil) | Já ativa. É a que estou usando |
| `tdd`, `verify`, `code-review` (oh-my-claudecode) | Já ativas |
| obra/superpowers (328 mil) | Método de desenvolvimento com teste antes do código e depuração sistemática. Sobrepõe o que você já tem |

Não achei skill oficial da Microsoft ou da Anthropic para PowerShell. As demais que aparecem em buscas são de terceiros pouco conhecidos.

---

## 5. Canais

| Canal | O que encontrei | Material aproveitável |
|---|---|---|
| 1155 do ET (o primeiro link) | Vídeo "SÓ CONSIGO USAR O WINDOWS 11 ASSIM!" (2,4 milhões de views) | Script próprio no GitHub, lido inteiro |
| Xerife Tech | Mais de 20 vídeos de otimização, um do 26H2 há 1 mês. Site xerifetech.com | Recomenda WinUtil + Win11Debloat, WinScript, HST Windows Utility, WinTools. Vídeos de "17 serviços" |
| HSRoficial | Mais de 20 vídeos: regedit, FSO, RAM, "RISE 2.0", Optimizer, UWT | Listas de regedit, a conferir contra a seção 2 |
| Tito Tech Media | Tutoriais de formatar e otimizar, dois com 26H2 (há 1 mês e há 2 dias) | Roteiro de configurações manuais |
| Pureinfotech | Site e canal sobre builds do 26H2 | Perfil de Baixa Latência, remoção do Recall, Tiny11 Builder, política de debloat |
| William Azarado | Canal de técnico. Pós-instalação, "Otimizadores funcionam?" | Visão de bancada, vídeos mais antigos |
| T-Rocha Hard Tec | Hardware, BIOS, painel NVIDIA e AMD. Um vídeo de instalar e otimizar | Configuração de driver de vídeo, fora do script |
| Prudêncio Dev | Canal pequeno. "Pacote completo de otimização CMD + Windows 2026" | A conferir |
| Faster Benchmarker | Benchmarks, DLSS, overclock | Nada de otimização do Windows |
| OverFPS | DLSS e mods de jogos | Nada de otimização do Windows |

### 5.2 O que as transcrições revelaram (27/11/2026)

Transcrevi ~37 vídeos (os ~10 de cada canal que se encaixam na proposta; Faster e OverFPS ficaram de fora por não terem nada de otimização). Legendas e extração em `scratchpad/vtt` e `scratchpad/transcripts_extract.txt`. **Conclusão: nenhum script, comando ou arquivo novo para incluir.** Os canais ensinam os mesmos ajustes que já estão na seção 2 (muitos deles mitos: BCDedit timers, fsutil "pool de RAM", SvcHost, FSO, "atributos=2" da frequência da CPU) e apontam para ferramentas que já estão no quadro 4.1.

Confirmações úteis:

- **Recall (Pureinfotech, oficial):** o jeito certo é `DISM /online /disable-feature /featurename:Recall` ou `Disable-WindowsOptionalFeature -Online -FeatureName Recall` — remove os componentes. Já é o que os seus scripts fazem.
- **Windows Home não tem editor de política de grupo (gpedit):** os métodos por GPO que os vídeos mostram não servem na sua máquina; vale escrever direto no registro. Isso vale para Recall, Defender e afins.
- **Perfil de Baixa Latência (Pureinfotech):** ligado por ViVeTool nos vídeos, mas já vem ativo pela atualização de junho/2026. O script não mexe.
- **Ferramentas citadas como "o bom de verdade":** WinUtil (Chris Titus), Win11Debloat (Raphire), PC Manager (otimizador oficial da Microsoft), ReviOS/Playbook e Atlas (para instalação limpa), ViVeTool (recursos ocultos). Todas já no quadro 4.1.
- **1155 do ET (campeão, 2,4 mi):** debloat na **instalação** pelo gerador autounattend do Schneegans, não script pós. Referência de o-que-tirar, não de como.

Ou seja: a base do script continua sendo os seus arquivos de 2026 + Win11Debloat + WinUtil + Sophia + PC-Tuning, filtrados pela seção 2. Os vídeos não acrescentam ajuste; servem de confirmação.

---

## 5.1 Decisões da rodada 1 (27/11/2026)

1. **Um script só, sem perfis e sem detectar notebook/desktop.** Faz tudo: telemetria, bootloader, energia, Defender, IA, bloatware. Vai ser usado no PC do Thiago e nos de cliente, sem distinção. (A detecção de RAM e SSD/HD continua, só para escolher valores certos, não para mudar o que é aplicado.)
2. **Defender:** desligar de forma que não volte. Entra uma pergunta no script, "remover o Defender? sim/não". Método a definir com o usuário (seção 6.1); ele deixou a escolha comigo.
3. **Virtualização ligada:** mexer só em VBS e Integridade de Memória pelo registro; não tocar no hypervisor (preserva WSL2, Docker, emuladores).
4. **Xbox 100% funcionando:** serviços `Xbl*` ficam no padrão, nada de quebrar login do Game Pass.
5. **Mitos:** remover todos, e apagar os restos quando encontrados (ex.: regra "StopThrottling").
6. **Aparência:** desligar aceleração do mouse; manter o menu de contexto NOVO do 11 (não voltar ao clássico); Explorer abre em "Este Computador"; sem Visão de Tarefas.
7. **Formato:** `.bat` que chama um `.ps1` (ele já tinha feito assim antes), três modos — Mostrar, Aplicar, Desfazer.
8. **Ferramentas:** instalar VirtualBox + VM do 26H2, PSScriptAnalyzer, Pester 5, ativar skill `powershell-windows`.
9. **Vídeos:** de cada canal, achar ~10 vídeos que se encaixem na proposta (não os mais vistos — os mais pertinentes), transcrever e procurar comandos, scripts ou arquivos para analisar e incluir.

### 6.1 Defender — método a confirmar

O usuário quer que não volte, e não sabe qual caminho é melhor. Os três reais continuam valendo (seção 2.3). Recomendação: método de remoção de componentes já consagrado em projeto open-source, rodado só quando ele responde "sim" à pergunta do script, com aviso claro e registro no log. Detalhe técnico fica para a fase de escrita, não aqui.

## 6. Fatos desta máquina

Gigabyte A520M K V2, Ryzen 5 5600GT com vídeo integrado, 16 GB, SSD SATA Kingston de 480 GB + HD Toshiba de 1 TB, Windows 11 Home 26H2 build 26300.10075, desktop.

- VBS já está desligado. BitLocker desligado.
- O módulo do Defender não respondeu à consulta (parece já desativado).
- Vídeo integrado usa a RAM do sistema: desligar a compressão de memória aqui é má ideia.
- SSD SATA em controladora AHCI: é o caso em que forçar MSI Mode dá problema.
- Sem programa de máquina virtual. WSL presente.
