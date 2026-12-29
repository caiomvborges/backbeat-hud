# Design do BackBeat HUD

Regras visuais do app, como estão em uso. O que o app faz está em [SPEC.md](SPEC.md).

Os valores da tela de configuração vivem em [`src/Theme/Theme.xaml`](../src/Theme/Theme.xaml). Ao mudar um deles, atualize este arquivo.

## Conceito

O símbolo são quatro tempos de uma música, com acento no 2 e no 4. Dele saem os três traços do visual:

- **Corte:** canto superior direito e canto inferior esquerdo cortados a 45°, como na placa do logo.
- **Azul e rosa:** azul é a base, rosa é o acento.
- **Ponta inclinada:** o topo das barras rosas, repetido no gráfico de sessões.

A barra durante o jogo é o oposto: neutra e sem marca, para não disputar atenção com o jogo.

## Cores

| Nome | Valor | Uso |
|---|---|---|
| `Surface` | `#0B0D13` | Fundo da janela; texto sobre rosa |
| `Plate` | `#171B27` | Blocos, campos e botões |
| `PlateHover` | `#2B3347` | Controle sob o mouse, contorno da janela, botão sobre um bloco |
| `Scene` | `#33475F` | Faz as vezes do jogo na prévia da barra |
| `Line` | `#66738F` | Contorno de campo, tracejado e barra de rolagem |
| `Ink` | `#EEF4FA` | Texto principal e foco do teclado |
| `InkMuted` | `#9AA5B8` | Rótulo, nota e opção não escolhida |
| `Accent` | `#32C5FF` | Opção escolhida; 1% low no gráfico |
| `AccentPlate` | `#12384A` | Fundo da opção escolhida |
| `Beat` | `#FF2E88` | Seção aberta; FPS médio no gráfico |
| `Warning` | `#FFB45C` | Aviso que pede ação |

- Azul e rosa sempre significam algo. Fora do logo e dos dois cortes da moldura, não use como enfeite.
- Rosa marca só a seção aberta entre os controles. Uma opção escolhida é azul.
- Nada de cor fixa nas telas: use o nome do tema.

Contraste do texto, com mínimo de 4,5:1:

| Texto | Fundo | Contraste |
|---|---|---|
| `Ink` | `Surface` | 17,5:1 |
| `Ink` | `Plate` | 15,5:1 |
| `Ink` | `AccentPlate` | 11,2:1 |
| `InkMuted` | `Surface` | 7,8:1 |
| `InkMuted` | `Plate` | 6,9:1 |
| `Surface` | `Beat` | 5,5:1 |
| `Warning` | `Surface` | 11,0:1 |

## Tipografia

| Uso | Fonte | Tamanho |
|---|---|---|
| Nota e nome sob o bloco | Segoe UI | 12 |
| Texto, rótulo e controle | Segoe UI | 14 |
| Aba e título menor | Bahnschrift SemiBold | 16 |
| Título de seção | Bahnschrift SemiBold | 20 |
| Nome do app | Bahnschrift Bold | 20 |
| Número em destaque | Bahnschrift SemiBold | 32 |
| Nome do último jogo | Bahnschrift Bold | 40 |

- Segoe UI e Bahnschrift já vêm no Windows. O app não baixa nem instala fontes.
- Chakra Petch Bold é a fonte da marca, só para o logo.
- Nome de jogo longo diminui no destaque e recebe reticências nos blocos.

## Espaços e cortes

- **Espaços:** 4, 8, 12, 16, 24 e 32.
- **Controles:** 36 de altura. O botão de remover tem 28.

| Corte | Uso |
|---|---|
| 6 | Caixa de seleção, amostra de cor e botões só com desenho |
| 10 | Botões, abas, campos e opções |
| 14 | Blocos de jogo e prévia da barra |
| 28 | Janela e destaque do último jogo |

Use `CutBorder` para qualquer forma com corte. Não há cantos arredondados nem sombras.

## Janelas

- Moldura própria, com linha rosa no corte de cima e azul no de baixo. O estilo é `Frame`, para janelas do tipo `BrandWindow`.
- Arraste pelos 64 px do topo.
- A configuração tem 900 de largura. A altura é a mesma em Jogos e Barra, para nada saltar na troca.
- Ao abrir a janela de adicionar jogo, a de trás cai para 40% de opacidade.

## Componentes

| Componente | Estilo | Observação |
|---|---|---|
| Aba | `Section` | Rosa quando aberta |
| Escolha única | `Choice` | Azul quando escolhida |
| Item da barra | `Chip` | Tem caixa de marcar: vários podem ficar ligados. Sem caixa, é escolha única |
| Cor da barra | `Swatch` | Contorno claro na escolhida |
| Posição da barra | `Spot` | Área clicável sobre a prévia |
| Mais e menos | `Step` | Repete ao manter pressionado |
| Fechar, minimizar e remover | `Glyph`, `Remove` | Só desenho, sempre com dica e nome para leitor de tela |

**Estados**

- **Mouse:** o fundo clareia ou o contorno aparece.
- **Teclado:** contorno `Ink` de 2 px, a 4 px do controle. Nas posições da barra e nos campos, o contorno do próprio elemento muda.
- **Desligado:** o sinal cai para 35% de opacidade.

**Blocos de jogo**

- Têm 96 x 112, com o nome embaixo.
- Ícone com fundo próprio preenche o bloco. Ícone solto fica com 72 px, sobre uma mistura das cores dele.
- Sem ícone, mostra a inicial do nome.
- A dica traz o nome inteiro e o executável.
- O último bloco, tracejado, adiciona um jogo.

**Gráfico de sessões**

- Até 4 sessões do mesmo jogo, da mais antiga para a mais recente.
- Azul vai até o 1% low. A ponta rosa vai daí até o FPS médio.
- A maior média define a altura total.
- O rótulo é a data ou, se ela se repetir, a hora. A dica mostra as duas.

## Barra durante o jogo

| Parte | Valor |
|---|---|
| Fundo | Preto a 50% |
| Rótulo | `#9B9B9B` |
| Valor | Negrito, na cor escolhida pelo usuário |
| Divisor entre uso e temperatura | 1 px, `#9B9B9B` a 50% |
| Fonte | Roboto ou, se não houver, Segoe UI |
| Tamanho | 11 px por padrão, de 8 a 32 |

- Cores oferecidas: `#F2F2F2`, `#E02020`, `#FF6A00`, `#6DD400`, `#44D62C` e `#32C5FF`, que é o padrão.
- Sem logo, cortes ou animação.
- Limite conhecido: sobre cenas muito claras, os rótulos ficam difíceis de ler com o fundo a 50%.

## Logo e ícone

- `assets/backbeat-hud.svg`: versão principal, com a placa.
- `assets/backbeat-hud-mono.svg`: versão branca, para fundo escuro.
- `assets/backbeat-hud.ico`: executável, janela e bandeja, de 16 a 256 px, sempre com a placa.
- As pontas rosas continuam inclinadas em todos os tamanhos, inclusive no ícone de 16 px.

## Textos

- Português do Brasil, frases curtas e sem jargão.
- O botão diz a ação: "Abrir histórico", "Ignorar um app".
- O aviso diz o que falta e o que fazer: "Falta permissão. Abra o app como administrador ou entre no grupo Usuários de Log de Desempenho do Windows."
- Números com vírgula decimal. Datas como 29/12/2026.
- Na barra, os rótulos seguem a spec: FPS, Time, Playtime, CPU, GPU 0, Hard Disk e Media.
