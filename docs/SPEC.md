# SPEC: BackBeat HUD

App para Windows que substitui o Razer Cortex apenas no que é usado: a barra de informações sobre o jogo, com o que está sendo reproduzido no PC.

## 1. Objetivo

Economizar RAM em relação ao Cortex, com as mesmas informações na tela. Ganho de FPS **não** é promessa do projeto.

### Referência medida (28/12/2026, Lenovo LOQ, 16 GB)

| Parte | RAM privada |
|---|---|
| Razer Central (app, serviço e 5 processos CefSharp) | 278 MB |
| Cortex (RazerCortex e CortexLauncherService) | 161 MB |
| **Total** | **439 MB** |

Medido sem administrador e fora de jogo: tratar como piso.

### Metas

| Métrica | Meta | Reprova |
|---|---|---|
| RAM privada, app + PresentMon, em jogo | até 100 MB | acima de 220 MB |
| CPU média, app + PresentMon, em jogo | até 1% | acima de 3% |

A meta de 100 MB é apertada para WPF. Medir já na etapa 1, antes de adicionar sensores.

## 2. Ambiente e stack

- Windows 11 Home 64-bit, i5-13450HX, RTX 3050 6 GB, Intel UHD integrada
- C#, .NET 10, WPF, x64, publicação dependente do framework
- Biblioteca `LibreHardwareMonitorLib` para sensores
- PresentMon de console como processo filho para FPS
- API de mídia do Windows (`GlobalSystemMediaTransportControlsSessionManager`) para a música
- **Proibido:** Electron, WebView, CEF ou qualquer navegador embutido

## 3. Escopo da v1

### 3.1 Barra

Itens, nesta ordem:

| Rótulo | Valor | Exemplo |
|---|---|---|
| FPS | quadros por segundo | `120` |
| Time | hora local | `21:16:28` |
| Playtime | tempo desde a detecção do jogo, HH:MM | `00:00` |
| CPU | uso e temperatura | `24% \| 55°C` |
| GPU 0 | uso e temperatura da GPU NVIDIA | `39% \| 45°C` |
| Hard Disk | temperatura | `54°C` |
| Media | artista e título do que está sendo reproduzido no PC, em qualquer app (Spotify, navegador, player) | `Artista - Música` |

- Rótulo cinza (`#9B9B9B`), valor em negrito na cor escolhida, divisor vertical discreto entre uso e temperatura
- Sensor indisponível: mostrar `--` no uso e ocultar a temperatura
- Música acima de 45 caracteres: cortar com reticências
- Nada em reprodução (pausado ou fechado): ocultar o item inteiro
- Atualização: 1 vez por segundo; disco a cada 10 segundos

### 3.2 Janela da barra

- Fundo preto translúcido (50%) atrás dos itens, resto transparente, sempre no topo
- O clique atravessa (`WS_EX_TRANSPARENT`), não recebe foco (`WS_EX_NOACTIVATE`) e não aparece no Alt+Tab (`WS_EX_TOOLWINDOW`)
- Aparece no monitor em que o jogo está
- Correta em escalas de 100%, 125% e 150%
- Suporta jogo em janela sem borda. Tela cheia exclusiva não é garantida
- Nenhuma injeção de código ou hook no jogo

### 3.3 Configuração

Tela escura, em duas seções, com moldura própria e os cortes do logo no lugar da moldura do Windows. Abre em **Jogos**.

**Jogos**

1. Último jogo do histórico: ícone, início, minutos, FPS médio e 1% low, com um gráfico das últimas 4 sessões do mesmo jogo e um botão que abre o CSV
2. Jogos adicionados e apps ignorados, com o ícone e o nome lidos do próprio executável

**Barra**

1. Pré-visualização com dados reais em uma tela com 6 áreas clicáveis, que definem a posição: em cima ou embaixo, à esquerda, no centro ou à direita
2. Itens: ligar e desligar cada um
3. Estilo: Simples (uma linha) ou Em camadas (um item por linha)
4. Fonte: tamanho de 8 a 32 px, de 1 em 1
5. Cor: `#F2F2F2`, `#E02020`, `#FF6A00`, `#6DD400`, `#44D62C`, `#32C5FF` (padrão)
6. Opção "Mostrar também fora dos jogos", desligada por padrão
7. Opção "Iniciar com o Windows", desligada por padrão. Abre direto na bandeja e fica no registro do usuário, não no JSON

Rodapé das duas seções: consumo atual de RAM e CPU do app.

Padrão: Simples, fonte de 11 px, azul, canto superior esquerdo. Mudanças valem na hora e são salvas em JSON em `%AppData%\BackBeatHUD`.

Fechar a configuração leva o app para a bandeja e libera a janela da memória. Menu da bandeja: Configurar, Mostrar/Ocultar, Sair.

### 3.4 Detecção do jogo

- Automática: janela em primeiro plano que cobre o monitor inteiro e não está na lista de exclusão (navegadores, Office, players, launchers)
- Listas editáveis de inclusão e exclusão por nome de executável
- Alt+Tab oculta a barra; voltar ao jogo a mostra de novo, sem zerar o Playtime
- O jogo termina quando o processo dele termina

### 3.5 FPS

- Iniciar o PresentMon ao detectar o jogo, apontado só para o PID dele
- Parâmetros: `--process_id`, `--output_stdout`, `--v2_metrics`, `--session_name BackBeatHUD`, `--stop_existing_session`, `--terminate_on_proc_exit`
- Localizar a coluna pelo nome: `MsBetweenPresents` ou, se ausente, `FrameTime`
- FPS = quantidade de frames ÷ soma dos intervalos na janela do último segundo
- Ao sair, encerrar a sessão de captura sem deixar processo órfão
- Sem permissão ou sem PresentMon: a barra continua, FPS mostra `--` e a configuração explica o motivo

### 3.6 Sensores

- Ligar na biblioteca somente CPU, GPU e disco
- O acesso à temperatura da CPU usa driver de baixo nível: incluir opção para desligar, por causa de anti-cheat
- Não consultar sensores com a barra oculta e a configuração fechada
- Falha em um sensor não derruba os demais

### 3.7 Histórico

Ao fechar o jogo, acrescentar uma linha em CSV (separador `;`, decimal com vírgula): início, jogo, minutos, FPS médio e 1% low. 1% low = FPS da média do 1% de frames mais lentos. Ignorar sessões com menos de 100 frames.

### 3.8 Nome e identidade

- Nome exibido: **BackBeat HUD**. Repositório: `backbeat-hud`. Executável: `BackBeatHUD.exe`. Namespace: `BackBeatHud`
- Conceito do símbolo: quatro tempos, com acento no 2 e no 4
- Cores: azul `#32C5FF` (base), magenta `#FF2E88` (acento), placa `#171B27`, fundo `#0B0D13`, texto `#EEF4FA`
- Tipografia da marca: Chakra Petch Bold, só no logo. Títulos e números da configuração usam Bahnschrift, que já vem no Windows; a barra usa Roboto ou Segoe UI
- `backbeat-hud.ico`: executável, janela e bandeja (16 a 256 px, todos com placa)
- `backbeat-hud.svg`: README e tela Sobre. `backbeat-hud-mono.svg`: versão branca para fundo escuro
- O logo não aparece na barra durante o jogo. A cor da barra segue a escolha do usuário

## 4. Fora da v1

- **Fase 2:** boost com plano de energia, prioridade do jogo e fechamento de apps escolhidos, restaurando tudo inclusive após travamento
- **Não fazer:** limpeza de RAM ou registro, clipes, biblioteca de jogos, loja, conta ou login, telemetria, nome ou logo da Razer

## 5. Ordem de implementação

Parar e medir a RAM ao fim de cada etapa.

1. Janela da barra com hora e dados fictícios. **Se passar de 80 MB, rever a stack antes de seguir**
2. Detecção do jogo e Playtime
3. FPS com PresentMon
4. CPU, GPU e disco
5. Mídia em reprodução no PC, de qualquer app
6. Configuração e bandeja
7. Histórico em CSV
8. Teste de aceite

## 6. Critérios de aceite

- [x] Todos os itens aparecem na ordem e no estilo da seção 3.1 (29/12/2026: nos estilos Simples e Em camadas, com a temperatura da CPU desligada)
- [x] Após 30 minutos de jogo, a RAM está na meta e não cresce continuamente (29/12/2026: medido por 21 minutos, não 30; média de 86 MB, máximo de 92 MB, estável após 8 minutos)
- [x] CPU dentro da meta em 5 minutos de jogo (29/12/2026: média de 0,10%, máximo de 0,28%, em 21 minutos)
- [x] FPS com diferença de até 3% da média do CSV do PresentMon no mesmo trecho (29/12/2026: até 0,2% em dois trechos, descontado o atraso de cerca de 2 segundos da barra)
- [x] Clique e teclado chegam ao jogo com a barra visível (29/12/2026: confirmado pelo usuário em partida)
- [x] Alt+Tab oculta e restaura sem zerar o Playtime (29/12/2026: confirmado pelo usuário em partida)
- [x] Troca de música aparece em até 2 segundos; pausa oculta o item (29/12/2026: confirmado pelo usuário em partida)
- [x] Sem administrador, o app abre e explica o que falta (29/12/2026: testado também com a permissão de captura removida)
- [x] Ícone correto no executável, na janela e na bandeja (29/12/2026: na bandeja, conferidos o registro e a imagem carregada; o ícone estava no menu de ícones ocultos)
- [x] Sair não deixa PresentMon nem sessão de captura ativos (29/12/2026: saída no meio de uma captura, com janela de teste)

## 7. Pontos em aberto

1. **Periférico Razer:** se o Synapse for necessário, o Razer Central pode continuar aberto e a economia cai de cerca de 340 MB para cerca de 60 MB
2. **Dyna Island:** verificar se a leitura de música que já existe nele pode ser reaproveitada antes de escrever outra
3. **Stack:** C# foi a recomendação adotada; confirmar antes da etapa 1
