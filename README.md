<img src="assets/backbeat-hud.svg" width="96" alt="Logo do BackBeat HUD">

# BackBeat HUD

Barra para Windows que mostra, por cima do jogo, o FPS, o uso do PC e a música que está tocando. Substitui a barra do Razer Cortex, sem o restante do programa.

![Seção Barra da tela de configuração](docs/tela-barra.png)

## Baixar e instalar

1. Instale o [Runtime do .NET 10 para desktop](https://dotnet.microsoft.com/download/dotnet/10.0), versão x64, se ainda não tiver.
2. Baixe o zip da [versão mais recente](https://github.com/caiomvborges/backbeat-hud/releases/latest) e extraia a pasta inteira.
3. Abra `BackBeatHUD.exe`. Para ver o FPS, abra como administrador ou entre no grupo Usuários de Log de Desempenho do Windows.

O programa não tem assinatura digital, então o Windows pode mostrar um aviso na primeira vez.

## O que a barra mostra

| Item | Valor |
|---|---|
| FPS | Quadros por segundo do jogo |
| Time | Hora local |
| Playtime | Tempo desde que o jogo foi detectado |
| CPU | Uso e, se você ligar, temperatura |
| GPU 0 | Uso e temperatura da placa NVIDIA |
| Hard Disk | Temperatura do disco |
| Media | Artista e título do que está tocando, em qualquer app |

Cada item pode ser desligado. Posição, estilo, tamanho da fonte e cor também são ajustáveis.

## Como funciona

- A barra aparece quando um jogo em tela cheia, ou que você adicionou, está na frente. No Alt+Tab, ela some.
- Os cliques atravessam a barra e chegam ao jogo.
- O app não injeta código, não instala hooks no jogo e não acessa a internet.
- Ao fechar o jogo, a sessão vai para um histórico em CSV, com minutos, FPS médio e 1% low.

## Requisitos

- Windows 11 de 64 bits. O app aceita o Windows 10 a partir da versão 2004, mas não foi testado nele
- [Runtime do .NET 10 para desktop](https://dotnet.microsoft.com/download/dotnet/10.0) para usar, ou o SDK do .NET 10 para compilar
- Para o FPS: abrir o app como administrador ou estar no grupo Usuários de Log de Desempenho do Windows
- Para os dados da GPU: placa NVIDIA com o driver instalado
- Para a temperatura da CPU, desligada por padrão: driver [PawnIO](https://pawnio.eu) e app aberto como administrador. Pode incomodar o anti-cheat de alguns jogos

## Compilar e abrir

Na pasta do projeto:

```powershell
dotnet publish src\BackBeatHUD.csproj -c Release -o publish
```

```powershell
.\publish\BackBeatHUD.exe
```

Com `--tray`, o app abre direto na bandeja, sem a tela de configuração.

## Usar

1. Abra o app e ajuste a barra na seção **Barra**.
2. Jogos em tela cheia são reconhecidos sozinhos. Adicione os outros em **Jogos**.
3. Para abrir o app junto com o PC, marque **Iniciar com o Windows**. Ele abre direto na bandeja.
4. Feche a janela. O app continua na bandeja, com as opções de configurar, mostrar ou ocultar a barra e sair.

A configuração e o histórico ficam em `%AppData%\BackBeatHUD`, nos arquivos `settings.json` e `historico.csv`.

## Consumo

Medido em 29/12/2026, durante 21 minutos de League of Legends, somando o app e o PresentMon:

| | Média | Máximo |
|---|---|---|
| RAM privada | 86 MB | 92 MB |
| CPU | 0,10% | 0,28% |

## Limitações

- Tela cheia exclusiva não é garantida. Prefira janela sem borda.
- O FPS da barra tem cerca de 2 segundos de atraso.
- Escalas do Windows em 125% e 150% e uso com segundo monitor ainda não foram testados.

## Componentes de terceiros

- [PresentMon](https://github.com/GameTechDev/PresentMon) 2.6.1, licença MIT, incluído em `tools`
- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6, licença MPL 2.0

A especificação completa está em [docs/SPEC.md](docs/SPEC.md) e as regras visuais, em [docs/DESIGN.md](docs/DESIGN.md).
