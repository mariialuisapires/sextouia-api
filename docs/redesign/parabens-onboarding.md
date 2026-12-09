# Handoff: Animação de parabéns pós-onboarding — Conceito B "Sextou"

## Overview
Substitui o card estático "Parabéns! 🎉" que aparece na Home do SextouIA depois que o usuário conclui o passo a passo de onboarding. No lugar dele entra uma animação de tela cheia: os dias da semana acendem em sequência, a pílula da sexta (SEX) se expande como um círculo lime que cobre a tela, aparece uma tipografia cinética com confete, e ao tocar no CTA tudo se recolhe para dentro do botão "+" da tab bar. Depois disso, o card antigo não aparece mais.

## Sobre os arquivos de design
Os arquivos deste pacote são **referências de design feitas em HTML**: protótipos que mostram a aparência e o comportamento esperados. Não são código de produção para copiar. A tarefa é **recriar a animação no ambiente do app** (React Native, Flutter, SwiftUI etc.), seguindo os padrões e as bibliotecas que o projeto já usa. Exemplos: Reanimated + Skia em RN, `AnimationController` + `CustomPainter` em Flutter.

Para ver o protótipo, abra `Parabens Onboarding.dc.html` no navegador (precisa do `support.js` na mesma pasta) e selecione o conceito **B · Sextou**. O botão "Repetir animação" toca de novo. Os conceitos A e C também estão no arquivo, mas **não fazem parte deste escopo**.

## Fidelity
**High-fidelity.** Cores, tipografia, timings e easings são finais. A Home ao fundo foi reconstruída a partir de um print do app e serve só de contexto: use os componentes reais do app e não recrie a Home.

---

## Gatilho e regras de exibição
- Toca **uma única vez**, logo que a Home abre pela primeira vez depois do onboarding concluído.
- Persista uma flag (ex.: `hasSeenOnboardingCelebration = true`) **ao iniciar** a animação, não ao terminar. Assim, se o app for fechado no meio, ela não repete.
- Remova o card "Parabéns!" atual (título + texto + link "Fechar").
- Enquanto a animação roda, a Home embaixo não recebe toques.
- O CTA só aceita toque a partir de ~2000ms (no protótipo: `t ≥ READY − 300`, com `READY = 2300ms`).
- Acessibilidade: com **Reduzir movimento** ativo, pule as etapas 1–3 e 5. Mostre a tela lime já aberta, com fade de 200ms, sem confete e sem faixas em movimento. O CTA fecha com fade.

---

## Timeline (ms, velocidade 1×)

`t` = tempo desde o início da intro. `d` = tempo desde o toque no CTA (fase de saída).

### Fase 1: onda nos dias da semana (0–1400)
- As 7 pílulas da semana (SEG…DOM) acendem uma a uma.
- Pílula `i` (0 = SEG): progresso `e = clamp((t − (100 + i·90)) / 280)`.
- Quando `e > 0`: fundo `#D7FF3C`, borda `#D7FF3C`, texto `#0B0B0D`.
- Escala: `1 + 0.2 · sin(π · e)`, um "pulo" que volta a 1.
- A partir de t = 1400 as pílulas voltam ao estilo normal. Isso fica escondido sob o takeover e aparece de novo na saída.

### Fase 2: takeover lime saindo da SEX (850–1350)
- Camada full-screen, fundo `#D7FF3C`, recortada por `clip-path: circle(R at cx cy)`.
- Centro: o centro da pílula **SEX** (meça a posição real em runtime).
- `R = 1000 · easeInOutCubic(clamp((t − 850) / 500))`. 1000px cobre qualquer tela; em telas maiores, use a diagonal.
- Quando `R > 260`, a status bar troca para conteúdo escuro (`#0B0B0D`).

### Fase 3: tipografia cinética (1250–2210)
Quatro linhas empilhadas, em Sora 800, 60px, line-height 0.98, letter-spacing −0.045em, cor `#0B0B0D`. Posição: left 24, top 178.

| i | texto | entra de | início | fim |
|---|---|---|---|---|
| 0 | Primeiros | esquerda | 1250 | 1850 |
| 1 | passos | direita | 1370 | 1970 |
| 2 | dados, | esquerda | 1490 | 2090 |
| 3 | Maria! | direita | 1610 | 2210 |

- `translateX = (i ímpar ? +1 : −1) · 440 · (1 − easeOutExpo(p))`.
- "Maria" vem do primeiro nome do usuário. Se o nome for longo demais para 60px, reduza a fonte só dessa linha até caber na largura (tela − 48).

### Fase 4: subtítulo e CTA
- **Subtítulo** (1800–2200): fade de 0→1 e translateY de 14→0, com easeOutCubic.
  - Texto: "Você deu os primeiros passos no SextouIA. Agora é manter a semana no controle."
  - Manrope 600, 16px, line-height 1.45, cor `#1E2408`. Posição: left 24, right 40, top 434.
- **CTA** (2100–2500): fade de 0→1 e translateY de 20→0, com easeOutCubic.
  - Texto: "Começar a semana →"
  - Altura 58, raio 29, fundo `#0B0B0D`, texto `#D7FF3C` em Sora 700 16px.
  - Posição: left/right 24, top 690 (ou ancorado a ~96px do fundo, acima da safe area).

### Faixas em movimento (visíveis durante todo o takeover)
Duas faixas inclinadas que passam de borda a borda (left/right −40px), cada uma com 46px de altura e texto em Sora 700 16px, letter-spacing 0.02em:
1. **Faixa 1**: top 96, `rotate(−5°)`, fundo `#0B0B0D`, texto `#D7FF3C`.
   - Texto: "SEXTOU IA ✦ TUDO CONFIGURADO ✦", repetido.
   - Rola para a esquerda a 60 px/s: `translateX = −((t·0.06) mod 380)`, com unidade de 380px.
2. **Faixa 2**: top 560, `rotate(3°)`, fundo `#B69CFF`, texto `#0B0B0D`.
   - Texto: "PARABÉNS, MARIA ✦ PRIMEIROS PASSOS ✦", repetido.
   - Rola para a direita: `translateX = −400 + ((t·0.06) mod 400)`, com unidade de 400px.
- A unidade de repetição precisa ter largura fixa (ou medida) para o loop ficar contínuo, sem salto.

### Fase 5: confete (cue em t = 1400)
Dois "canhões" disparando a partir dos cantos inferiores:
- **Esquerdo**: origem (−10, H+16), ângulo −0.36π rad (para cima e para a direita).
- **Direito**: origem (W+10, H+16), ângulo −0.64π rad.
- Cada canhão: 90 partículas, spread de ±0.275 rad, velocidade inicial entre 1100 e 1900 px/s.
- Cores, em sorteio uniforme: `#0B0B0D`, `#B69CFF`, `#F4F4EF`. Não use lime, porque some no fundo.

Formas:
- 60% retângulos de 7–13 × 3.5–7 px
- 28% círculos com raio ≈ 3–6 px
- 12% losangos

Física de cada partícula (por frame, com `dt` em segundos):
```
vy += 1150·dt
vx *= exp(−3.6·dt); vy *= exp(−3.6·dt)        // drag: velocidade terminal ~320px/s
x  += (vx + sin(phase)·40)·dt                  // balanço lateral
y  += vy·dt
rot += vr·dt          (vr ∈ ±7 rad/s)
phase += vph·dt       (vph ∈ 5–14 rad/s)
retângulos/losangos: scaleY = cos(phase)       // efeito de "girar" no ar
```
- Opacidade: cai de 1→0 entre 3.6s e 4.5s de vida.
- Remova a partícula quando `y > H + 56` ou quando a vida passar de 4.5s.
- Desenhe em uma camada de canvas acima de tudo (Skia/Canvas), sem receber toques.

### Fase 6: saída para o "+" (toque no CTA, d = 0 → 1080)
- **d 0–200**: todo o conteúdo lime (faixas, texto, CTA) faz fade para 0, de forma linear.
- **d 150–800**: o círculo encolhe até o **centro do FAB "+"** da tab bar.
  - `R = 1000 · (1 − easeInOutCubic(clamp((d − 150)/650)))`.
  - O centro do clip **pula para o FAB** assim que a saída começa. Com R grande isso não aparece.
- **d 780–1060**: o FAB dá um "pulso" de `scale = 1 + 0.22 · sin(π · p)`.
- **d ≥ 1080**: a camada sai da árvore de componentes. A status bar volta ao tema escuro e a Home fica livre para toques.

---

## Easings
```
easeOutCubic(x)   = 1 − (1 − x)^3
easeInOutCubic(x) = x < .5 ? 4x³ : 1 − (−2x + 2)³ / 2
easeOutExpo(x)    = x === 1 ? 1 : 1 − 2^(−10x)
clamp(x)          = min(1, max(0, x))
```
Toda a animação é **derivada de um único relógio** (`t` e depois `d`), em vez de várias animações independentes. Assim o comportamento fica determinístico e fácil de ajustar. Em RN, isso funciona bem com um `useSharedValue` por fase e `interpolate` em cada elemento.

---

## Estado
```
phase: 'idle' | 'intro' | 'outro' | 'done'
t: number        // ms desde o início
d: number        // ms desde o toque no CTA (−1 = sem saída)
geo: { sex: {x,y}, fab: {x,y} }   // medidos no início, em coordenadas da tela
particles: Particle[]             // fora do estado de render, direto no canvas
```
- `intro → outro`: toque no CTA, aceito só quando `t ≥ 2000`.
- `outro → done`: quando `d > 1080`. Nesse momento, desmonte a camada.
- A flag persistida (`hasSeenOnboardingCelebration`) é gravada na entrada em `intro`.

## Haptics (sugestão, não está no protótipo)
- Leve (`impactLight`) em cada pílula da onda, ou só na SEX.
- Médio no disparo do confete (t = 1400).
- Leve no toque do CTA. Sucesso (`notificationSuccess`) no pulso do FAB.

---

## Design tokens
| Token | Hex | Uso |
|---|---|---|
| lime | `#D7FF3C` | takeover, pílula SEX, FAB, texto da faixa 1 |
| ink | `#0B0B0D` | texto sobre lime, faixa 1, CTA, fundo do app |
| purple | `#B69CFF` | faixa 2, confete (acento IA) |
| bone | `#F4F4EF` | confete, texto claro |
| subtitle-ink | `#1E2408` | subtítulo sobre lime |
| pill-border | `#2C2C30` | pílulas inativas |

Tipografia: **Sora** (títulos e números) e **Manrope** (corpo). Se o app já usa outras fontes de marca, use as do app. Os tamanhos e pesos acima valem como referência.

## Assets
Nenhum asset externo. O confete é desenhado proceduralmente e o "✦" é um glifo de texto.

## Arquivos
- `Parabens Onboarding.dc.html`: protótipo interativo (selecione o conceito B). A lógica da animação fica na classe `Component`: `renderVals()` → bloco `b`, `cues()` e `physics()`.
- `support.js`: runtime necessário para abrir o HTML localmente.
