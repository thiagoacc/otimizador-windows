# Otimizador Windows

Otimizador portátil para Windows 11 (interface WPF, acento laranja sobre vidro escuro). Pensado para rodar em várias máquinas, sem instalação.

## O que faz

- **Otimização completa** — aplica ajustes seguros de privacidade, serviços e desempenho, com **prévia antes** e **desfazer depois** (ponto de restauração + ledger).
- **Controles individuais** (independentes da otimização e entre si, cada um com seu próprio reverter):
  - **Windows Update** — travar / destravar.
  - **Windows Defender** — desligar / religar.
  - **Microsoft Edge** — desinstalar / reinstalar.
  - **Modo de teste** — mostra o que cada controle faria sem mexer no PC.
- **Limpar apps** — remove na hora só os apps da Microsoft que você marcar (lista fixa e curada; nunca toca no que você instalou nem no núcleo do Windows). Independente da otimização.

## Como usar

Abra `Otimizador-Win11-26H2.exe` (pede elevação — precisa de administrador). Também há o `Otimizador-Win11-26H2.bat`, que embute o script PowerShell para rodar sem a interface.

## Estrutura

- `fonte/Otimizador-Win11-26H2.ps1` — o script PowerShell (motor de tudo).
- `fonte/Montar-Bat.ps1` — gera o `.bat` embutindo o script.
- `fonte/app/` — a interface WPF (C#, XAML carregado em tempo de execução) e `Montar-Exe.ps1`, que compila o `.exe`.
- `capturas/` — telas do app.

## Segurança

Ações destrutivas sempre pedem confirmação. Remover o Defender deixa o PC sem antivírus até religar. Apps removidos voltam pela Microsoft Store.
