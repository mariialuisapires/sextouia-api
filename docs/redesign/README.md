# Handoff: SextouIA — Redesign das 16 telas

## Overview
SextouIA é um planner financeiro semanal com IA. A renda semanal vira o orçamento da semana (segunda a domingo). Este pacote descreve o redesign visual das 16 telas do app. A estrutura, o fluxo e os textos continuam os mesmos do protótipo original. Mudam a paleta, a tipografia, a hierarquia, os componentes e alguns padrões de layout.

Direção escolhida: **Noite**. Fundo grafite, acento verde-limão, tipografia Space Grotesk (display) + Manrope (texto). Use tokens semânticos (ver "Design Tokens") para facilitar uma versão clara no futuro.

## About the Design Files
Os arquivos deste pacote são **referências de design feitas em HTML**: protótipos que mostram a aparência e o comportamento esperados. Não são código de produção para copiar. A tarefa é **recriar esses designs no ambiente do codebase do app** (React Native, Flutter, React, etc.) usando os padrões e bibliotecas que o projeto já adota. Se ainda não houver ambiente, escolha o framework mais adequado para um app mobile (sugestão: React Native + Expo).

## Fidelity
**Alta fidelidade (hi-fi).** Cores, tipografia, espaçamentos, raios e interações são finais. Recrie pixel a pixel com as bibliotecas do codebase. Base: frame de 390×844 pt (iPhone 14/15).

---

## Plano de ação (ordem sugerida para o Claude Code)

1. **Ler o codebase.** Encontrar onde ficam tema, cores, fontes, navegação, tab bar e componentes compartilhados (botão, input, card, chip). Não reescrever a lógica de negócio, só a camada visual.
2. **Criar os tokens de tema** (`theme.ts` ou equivalente) com as chaves semânticas da tabela "Design Tokens". Expor via contexto/provider.
3. **Carregar as fontes** (Google Fonts): Space Grotesk 500/600/700 e Manrope 400–800. Criar dois papéis: `fontDisplay` (títulos, valores) e `fontBody` (resto).
4. **Construir os componentes base** (ver "Componentes compartilhados"): ScreenHeader com voltar, PrimaryButton, SecondaryButton, AiButton, TextField, MoneyField (valor grande), Chip, SegmentedControl, Card, ListRow de transação, ProgressBar, Badge, Toggle, FloatingTabBar com FAB, Toast.
5. **Trocar a tab bar** pela tab bar flutuante com botão “+” central.
6. **Refazer as telas na ordem do fluxo:** Login → Cadastro → Início → Transações → Nova transação → Importar extrato → Categorização → Sugestão da IA → Metas → Nova meta → Detalhe da meta → Perfil → Renda semanal → Categorias → Conquistas → Histórico de semanas.
7. **Ligar interações e estados** (ver "Interactions & Behavior"): toasts, estado de carregamento da importação/IA, validações.
8. **QA visual**: comparar cada tela com `SextouIA Redesign.dc.html`; checar contraste, áreas de toque ≥ 44pt e textos longos (ellipsis em nomes de transação).

---

## Design Tokens

### Cores (chaves semânticas)
| Token | Uso | Valor |
|---|---|---|
| `bg` | fundo do app | `#0C0C0E` |
| `sf` | superfície (cards, tab bar) | `#161619` |
| `sf2` | superfície 2 (inputs, tiles, trilhas) | `#212126` |
| `ink` | texto principal | `#F5F4EF` |
| `mut` | texto secundário | `#9D9CA6` |
| `ln` | bordas/divisores | `#2A2A31` |
| `ac` | acento (botão primário, FAB, barras de meta) | `#D4FF3A` |
| `acInk` | texto sobre acento | `#0C0C0E` |
| `acTx` | acento usado como texto/link | `#D4FF3A` |
| `hero` | fundo do card de destaque (saldo, meta, conquistas) | `#D4FF3A` |
| `heroInk` | texto no hero | `#0C0C0E` |
| `heroMut` | texto secundário no hero | `rgba(12,12,14,.62)` |
| `heroBar` | preenchimento da barra no hero | `#0C0C0E` |
| `heroTrack` | trilha da barra no hero | `rgba(12,12,14,.13)` |
| `pos` | receitas, sucesso | `#5BE49B` |
| `neg` | erro, estourou, apagar | `#FF7A66` |
| `ai` | cor da IA (texto, card da análise) | `#B9A2FF` |
| `aiInk` | texto sobre `ai` | `#0C0C0E` |
| `aiBg` | fundo suave da IA | `rgba(185,162,255,.13)` |
| `warn` | pendências, alertas | `#FFB547` |
| `warnBg` | fundo de alerta | `rgba(255,181,71,.12)` |

**Cores de categoria** (o fundo do ícone usa a cor com alfa 18%, `#RRGGBB2E`):
Alimentação `#FF7A59` · Transporte `#F5B83D` · Moradia `#5B8CFF` · Saúde `#3CCB8F` · Educação `#9B7BFF` · Lazer `#FF5FA2` · Vestuário `#FF9F43` · Assinaturas `#7C83FF` · Pets `#C07CFF` · Investimentos `#2FBF8F` · Salário `#3BA6FF` · Freelance `#8F7BFF` · Outros `#9AA0A6`. Sem categoria: fundo `sf2`, emoji ❔, texto em `warn`.

**Regra de valores:** despesas em `ink` (não vermelho), receitas em `pos` com “+”. Vermelho (`neg`) só para erro/estouro/ação destrutiva.

### Tipografia
- `fontDisplay`: Space Grotesk, peso 700, letter-spacing −0.035em
- `fontBody`: Manrope

Escala:
- Wordmark login “Sextou”: display 78/0.9
- Saldo (Início): display 60/1 inteiro, “R$” 22, centavos 26 (ex.: `R$ 247,50`, separados em três spans alinhados na baseline)
- Valor em input grande (Nova transação): display 56; (Renda/Cadastro): display 40–48
- Título de tela principal (tabs): display 38/1
- Título de subtela (com voltar): display 26
- Título de seção: display 22
- Percentual de meta: display 24–30
- Corpo: body 15/600 (nomes), 14 (texto), 13 (labels, `mut`, 600), 12 (meta), 11 (datas)
- Overline de seção: body 11/800, letter-spacing .12em, caixa alta, `mut` (ex.: ATIVAS, CONCLUÍDAS)
- Valores monetários: `font-variant-numeric: tabular-nums`

### Raios
- `r` (cards): 22. Hero cards: 28
- Inputs: 16 · Tiles de ícone: 14 (44px), 16 (52px), 20 (60px) · Botões, chips, tab bar: pílula (999)
- Frame do app no mock: 44

### Espaçamento
- Padding lateral das telas: 20 (login 28)
- Gap vertical entre blocos: 16–18
- Padding de card: 16–18; hero: 22
- Linhas de lista: 10–12 vertical, gap 12–14 entre ícone e texto

### Sombras
- Tab bar flutuante: `0 14px 34px rgba(0,0,0,.22)`
- Toast: `0 10px 28px rgba(0,0,0,.25)`
- Sem sombras em cards (só borda 1px `ln`)

---

## Componentes compartilhados
- **ScreenHeader (subtela):** botão circular 44×44 (`sf`, borda 1px `ln`, “←”) + título display 26, gap 12.
- **PrimaryButton:** altura 58, largura total, pílula, `ac` / `acInk`, body 16/800. Active: scale .98.
- **SecondaryButton:** altura 50–54, pílula, transparente, borda 1.5px `ln`, body 14–15/700. Versão destrutiva: texto `neg`.
- **AiButton:** altura 52–54, pílula, fundo `aiBg`, texto `ai` 14/800, prefixo “✦”.
- **TextField:** label acima (13/600 `mut`, gap 8), campo 54 de altura, raio 16, fundo `sf2`, borda 1.5px transparente; focus: borda `ink`.
- **MoneyField:** “R$” em display `mut` + input sem borda em display grande.
- **Chip:** altura 38, padding 0 14–16, pílula. Off: transparente, borda 1.5px `ln`, texto `ink`. On: fundo `ink`, texto `bg`.
- **SegmentedControl:** container `sf2` pílula com padding 4; opção ativa fundo `ink` / texto `bg`; inativa texto `mut`.
- **TransactionRow:** tile 44 (raio 14, cor da categoria a 18%, emoji 20) · nome 15/600 com ellipsis · categoria 12 `mut` · à direita valor 15/700 + data 11 `mut`. Agrupadas num Card com padding 6×14, sem divisores.
- **ProgressBar:** altura 6–12, pílula, trilha `sf2` (ou `heroTrack`), preenchimento `ac` (ou `heroBar`).
- **Badge:** pílula, fundo `sf2`, 10–11/800, cor semântica (IA = `ai`, REGRA = `mut`, VOCÊ = `acTx`, PENDENTE = `warn`).
- **Toggle:** 52×32, pílula, off `sf2`, on `ac`; knob 26 branco.
- **FloatingTabBar:** posição absoluta, left/right 16, bottom 22, altura 68, pílula, `sf` + borda `ln` + sombra. Grid `1fr 1fr 70px 1fr 1fr`: Início, Transações, FAB “+” (54, `ac`), Metas, Perfil. Item: label 12; ativo `ink`/800 com ponto 5px `acTx` acima; inativo `mut`/600. Só aparece nas 4 telas de tab. Conteúdo dessas telas tem padding-bottom 120.
- **Toast:** topo (58 do topo), centralizado, pílula, fundo `ink`, texto `bg` 13/700, some após 2,2s.

**Ícones:** a UI usa glifos tipográficos simples (“+”, “↓”, “✦”, “◎”, “←”, “›”, “✓”, “↑”). Se o codebase tiver uma biblioteca de ícones (ex.: Lucide, Phosphor), substitua por ícones equivalentes de traço fino. Emojis ficam só como conteúdo: categorias, metas, conquistas e itens do perfil.

---

## Screens / Views

### 01 Login
- Topo: faixa da semana (7 barrinhas 6px, gap 6; a 5ª, SEX, em `ac`, as outras `ln`) com rótulos SEG…DOM 10/700 (SEX em `acTx`). É o motivo visual da marca.
- Wordmark “Sextou” (display 78) + selo “IA” (fundo `ac`, texto `acInk`, 18/800, raio 10). Tagline 17 `mut`, max 250px: “Seu planner financeiro semanal com IA”.
- Form ancorado embaixo: E-mail, Senha, PrimaryButton “Entrar”, linha “Não tem conta? **Criar conta**”, link “Esqueceu sua senha?”.
- Entrar → Início. Criar conta → Cadastro. Esqueceu → toast “Enviamos um link para seu e-mail”.

### 02 Cadastro
- Voltar · overline “PASSO 1 DE 1” (`acTx`) · título display 40 “Criar Conta”.
- Campos: Nome completo, E-mail, Senha. Card com MoneyField “Renda semanal (R$)” + nota “A renda semanal vira o orçamento de cada semana, de segunda a domingo.”
- “Criar minha conta” → Início.

### 03 Início (tab)
1. Linha: “Olá, Maria” (14 `mut`) + título display 30 “Semana 07 — 13 Dez”; avatar 44 “MS” à direita (→ Perfil).
2. **Faixa da semana:** grid de 7 tiles 58px de altura, raio 16, rótulo 9/800 + dia 16/700. Dias passados: `sf2`/`mut`. Hoje: fundo `ink`, texto `bg`. Sexta: borda 1.5px `acTx`, texto `acTx`. Futuros: borda `ln`.
3. **Hero de saldo** (`hero`): “Saldo disponível” + “50,5% usado” · valor grande · “de R$ 500,00 planejados” · barra 10px · “Gasto: R$ 252,50” / “Até domingo”.
4. **Ações rápidas** (grid 4): tiles 60×60 raio 20 + label 12/600. Adicionar (fundo `ac`, “+”) → Nova transação; Importar (“↓”) → Importar; Dica IA (fundo `aiBg`, “✦”) → Sugestão; Metas (“◎”) → Metas.
5. **Card da IA** (`aiBg`, raio `r`, padding 18): overline “✦ SUGESTÃO DA IA” em `ai` · “Você pode economizar R$ 45 nesta semana” 17/700 · “Os pedidos de delivery já somam R$ 78,80. Toque para ver as dicas.” → Sugestão.
6. “Transações recentes” + “Ver todas →” (`acTx`) · card com 3 TransactionRows.
7. “Metas ativas” + “Ver todas →” · grid 2 colunas de cards de meta (emoji 26, % display 24, nome 14/700, barra 6, “R$ 350 de R$ 1.200”).

### 04 Transações (tab)
- Título display 38 · navegador de semana (pílula `sf`, botões ‹ › 40px em `sf2`; › desabilitado com opacidade .35 na semana atual).
- Dois cards resumo: Entradas (valor `pos`) / Saídas, valores em display 24.
- Chips com scroll horizontal: Todas, Despesas, Receitas, Sem categoria.
- Card com a lista filtrada. Estado vazio: “Nenhuma transação neste filtro.”
- AiButton “✦ Revisar e categorizar com a IA →” → Categorização. Dica 12 `mut`: “Toque para editar · toque e segure para excluir.”

### 05 Nova transação
- SegmentedControl Despesa / Receita.
- MoneyField central grande (label “Valor (R$)”, placeholder “0,00”).
- Descrição, Data, “Categoria (opcional)” em chips com wrap (13 categorias), Observações (textarea 3 linhas).
- “Salvar Transação”: valida valor > 0 (senão toast “Informe o valor da transação”); salva, volta para Início e mostra toast “Transação salva”. Despesa soma no gasto da semana.

### 06 Importar extrato
- Área de upload: card `sf`, borda 1.5px tracejada `mut`, círculo 56 `ac` com “↑”, “Toque para selecionar arquivo”, “Formatos aceitos: OFX ou CSV”. Enquanto processa: “Processando extrato…” e, ao terminar, toast “Extrato processado”.
- Card com Toggle: “É fatura de cartão de crédito (CSV)” + explicação.
- Card de resultado: check `pos` + “extrato_nubank.csv” + “23 transações importadas · 01/12 a 07/12”; lista com pontos coloridos (20 categorizadas `pos`, 3 sem categoria `warn`, 2 ignoradas `mut`).
- Card de alerta (`warnBg`): “4 linhas do arquivo não foram importadas” + linhas em monoespaçada 10.5.
- Botões lado a lado: Ver transações (primário) / Revisar categorias (secundário).
- “Como funciona?” com 4 passos numerados em círculos 28 + nota final.

### 07 Categorização
- Banner `aiBg`: “✦ CATEGORIZADO POR IA” + “20 transações categorizadas automaticamente. Revise e confirme.”
- Lista: descrição do banco 13/700 em caixa alta · linha com emoji+categoria e Badge de origem (IA / REGRA / VOCÊ / PENDENTE) · valor à direita. Pendente: “Não identificado — toque para categorizar” em `warn`.
- Tocar numa linha abre chips de categoria logo abaixo; escolher define categoria com origem VOCÊ.
- “Confirmar Categorias” → Transações + toast. AiButton “✦ Categorizar pendentes (n)” (desabilitado quando n = 0) → IA atribui “Outros”.

### 08 Sugestão da IA
- Hero em `ai`/`aiInk`: “✦ Análise da sua semana” + badge contornado “Confiança: 85%” · “Baseada nos seus gastos de 07/12 a 13/12” · manchete display 34 “Dá para economizar R$ 45 até domingo” · texto de apoio.
- Card “INSIGHT PRINCIPAL” com valor em negrito.
- “Dicas para esta semana”: 3 itens com número em círculo 32 `ac`.
- Feedback: 👍 Foi útil / 👎 Não foi útil → substitui pelos textos de agradecimento originais.
- AiButton “↻ Gerar nova análise”: mostra “Analisando seus gastos…” com skeleton (~1,4s) e reseta o feedback.

### 09 Metas (tab)
- Título “Metas” + “Acompanhe seus objetivos”.
- Overline ATIVAS: cards de meta (tile 52 com emoji, nome 16/700, “R$ 350 / R$ 1.200 · até Mar/2027”, % display 30, barra 8 em `ac`). Toque → Detalhe.
- Overline CONCLUÍDAS: Fone Bluetooth com check 32 em `pos`.
- Botão tracejado “+ Criar nova meta” → Nova meta.

### 10 Nova meta
- Card de emoji no topo: preview 84×84 (fundo `ac`, raio 26) + grade de 8 emojis (selecionado: fundo `sf2` + borda `ink`).
- Campos: Qual é a meta?, Valor alvo (R$), “Até quando…” (botão tracejado “Definir data” que vira input de data), nota, Descrição.
- “Criar Meta” → adiciona e vai para Metas com toast “Meta criada”.

### 11 Detalhe da meta
- Hero: tile do emoji + nome display 26 + descrição · “R$ 350,00” display 48 · “de R$ 1.200,00” · barra 12 · “29% guardado” / “Faltam R$ 850,00”.
- Card do plano: “Para chegar até 28/03/2027, guarde” + “R$ 53,13 por semana” (display 30, `acTx`) + “(16 semanas, contando esta).” Cálculo: (alvo − guardado) / semanas restantes. Sem data: “Defina uma data para ver quanto guardar por semana.”
- “Quanto você quer guardar agora? (R$)” + “Guardar dinheiro” (soma na meta, desconta do saldo da semana, toast). Nota 12.
- Editar meta (secundário) / Apagar meta (secundário com texto `neg`, volta para Metas).

### 12 Perfil (tab)
- Título · avatar 76 (fundo `ac`, iniciais display 28) + nome display 26 + e-mail.
- Card de menu: tiles 40 com emoji, label 15/600, valor à direita, “›”. Itens “Em breve” com opacidade .55 e toast “Disponível em breve”.
- “Sair da conta” (secundário, texto `neg`) → Login. Rodapé “SextouIA v1.0 — TCC ADS ULBRA Torres”.

### 13 Renda semanal
- Nome · card com MoneyField display 48 · texto explicativo original · “Salvar” → volta + toast “Renda semanal atualizada”.

### 14 Categorias
- Card “Nova categoria”: preview (tile com emoji e cor escolhidos) · Nome · grade de 16 emojis (8 colunas) · 8 swatches de cor 30px (selecionado: anel duplo `sf` + `ink`) · “Criar categoria” (valida nome).
- SUAS CATEGORIAS: lista com tile e ponto de cor.
- PADRÃO DO SEXTOUIA: chips estáticos das 13 categorias.

### 15 Conquistas
- Hero: “4” display 64 + “de 12” + “desbloqueadas” + barra segmentada em 12 partes.
- DESBLOQUEADAS: grid 2 colunas (medalha 48 em `ac`, nome, descrição).
- BLOQUEADAS: lista com emoji em grayscale/opacidade .6, nome, progresso em texto à direita, descrição, barra 5 em `ink`.

### 16 Histórico de semanas
- Card resumo: “4” display 52 + “de 5” + “semanas encerradas dentro do orçamento”.
- Gráfico de barras das 6 semanas (mais antiga → atual), altura 140, escala até R$ 600, linha tracejada no orçamento (R$ 500). Barra atual `ac`, estourada `neg`, dentro do orçamento `ink`. Rótulos “02 Nov”… embaixo.
- Lista: período 15/700 + badge (Esta semana `acTx` / No controle `pos` / Estourou `neg`) + linha “R$ 420,00 de R$ 500,00 · sobrou R$ 80,00”.

---

## Interactions & Behavior
- **Navegação:** pilha com voltar; trocar de tab reseta a pilha. FAB “+” abre Nova transação.
- **Toasts** (2,2s): salvar transação, criar meta, guardar dinheiro, apagar meta, importar, categorizar, salvar renda, criar categoria, itens “Em breve”, recuperar senha.
- **Validações:** valor obrigatório em Nova transação e Guardar; nome obrigatório em Nova categoria.
- **Carregamento:** importação (~1,2s) e nova análise da IA (~1,4s, skeleton).
- **Feedback de toque:** botões primários com scale .98 no active; inputs com borda `ink` no focus.
- **Transições sugeridas:** push/pop padrão da plataforma entre telas; barras de progresso animando largura em 300ms ease-out.

## State Management
- Semana atual: renda (500), gasto (252,50 + lançamentos), saldo = renda − gasto, % usado.
- Transações: lista, filtro (todas/despesas/receitas/sem categoria), semana exibida.
- Metas: lista {emoji, nome, descrição, guardado, alvo, data?, semanas?}, meta selecionada.
- Categorização: linhas importadas {descrição, categoria?, origem}, linha aberta.
- Sugestão: feedback (útil/não útil), carregando.
- Categorias do usuário.

## Assets
Sem imagens. Fontes do Google Fonts (Space Grotesk, Manrope). Emojis nativos do sistema para conteúdo. Glifos tipográficos como ícones de UI (trocar por ícones da biblioteca do codebase, se houver).

## Files
- `SextouIA Redesign.dc.html`: board com as 16 telas. Todas são clicáveis.
- `SextouIA Prototipo.dc.html`: protótipo em tela cheia.
- `SextouApp.dc.html`: fonte de todas as telas. Tokens em `static T`, dados de exemplo em `state`, markup de cada tela em blocos `<sc-if value="{{ is.<tela> }}">`.

Abra os `.dc.html` no navegador para ver e interagir.
