# Comparação: categorização por regras × IA

Gerado em 08/12/2026 19:28 por `backend/tools/SextouIA.CategorizacaoBench` (`comparar`). Extrato fictício `docs/exemplos/demo/extrato_demo.ofx` (37 lançamentos), gabarito em `docs/exemplos/demo/gabarito.csv`.

IA: modelo `claude-haiku-5-5`, 3 rodada(s). A tabela mostra a rodada 1. "App" é o que o SextouIA faz: usa a IA quando a confiança é ≥ 0,6 e, senão, as regras.

## Resumo

| Abordagem | Certas | Erradas | Sem resposta (fica pendente) |
| --- | ---: | ---: | ---: |
| Só regras | 24 de 37 (65%) | 3 | 10 |
| Só IA, rodada 1 | 34 de 37 (92%) | 1 | 2 |
| App: IA + regras, rodada 1 | 34 de 37 (92%) | 1 | 2 |
| Só IA, rodada 2 | 34 de 37 (92%) | 2 | 1 |
| App: IA + regras, rodada 2 | 34 de 37 (92%) | 2 | 1 |
| Só IA, rodada 3 | 32 de 37 (86%) | 3 | 2 |
| App: IA + regras, rodada 3 | 32 de 37 (86%) | 3 | 2 |

"Sem resposta" = a abordagem não sugeriu nada (ou a IA ficou abaixo da confiança mínima); no app, o lançamento fica para a pessoa escolher.

## Onde a IA ajudou (11)

As regras erraram ou não acharam; com a IA, o app acertou.

- `BOLSA ESTAGIO CIEE`: regras → Outros; app → **Salário**
- `MERCADOLIVRE*FONEBLUETOOTH`: regras → Alimentação; app → **Outros**
- `CINE TORRES SHOPPING`: regras → sem resposta; app → **Lazer**
- `VET CLINICA AMIGO FIEL`: regras → Saúde; app → **Pets**
- `TARIFA PACOTE SERVICOS`: regras → sem resposta; app → **Outros**
- `SHOPEE*LOJADAMODA`: regras → sem resposta; app → **Vestuário**
- `PIX ENVIADO - DIARISTA ROSA`: regras → sem resposta; app → **Moradia**
- `AMAZON MKTPLACE PMTS`: regras → sem resposta; app → **Outros**
- `IOF COMPRA INTERNACIONAL`: regras → sem resposta; app → **Outros**
- `TABACARIA CENTRAL`: regras → sem resposta; app → **Outros**
- `BARBEARIA DO TIAO`: regras → sem resposta; app → **Outros**

## Onde a IA atrapalhou (1)

As regras acertavam, mas a IA respondeu outra categoria com confiança suficiente.

- `COBASI TORRES`: esperado Pets; app → **Transporte** (IA 0,90)

## Ainda precisaram de correção manual (3 de 37)

- `MP*BARDOZE`: esperado Alimentação; app → sem resposta
- `PIX ENVIADO - MARIA EDUARDA S`: esperado Outros; app → sem resposta
- `COBASI TORRES`: esperado Pets; app → Transporte

## Lançamento a lançamento

| # | Descrição | Tipo | Esperada | Regras | IA (confiança) | App | |
| ---: | --- | --- | --- | --- | --- | --- | :---: |
| 1 | `BOLSA ESTAGIO CIEE` | receita | Salário | ~~Outros~~ | Salário (0,90) | Salário | ✔ |
| 2 | `PIX ENVIADO - IMOBILIARIA LITORAL` | despesa | Moradia | Moradia | Moradia (0,85) | Moradia | ✔ |
| 3 | `ZAFFARI TORRES` | despesa | Alimentação | Alimentação | Alimentação (0,95) | Alimentação | ✔ |
| 4 | `UBER *TRIP` | despesa | Transporte | Transporte | Transporte (0,95) | Transporte | ✔ |
| 5 | `NETFLIX.COM` | despesa | Assinaturas | Assinaturas | Assinaturas (0,97) | Assinaturas | ✔ |
| 6 | `MERCADOLIVRE*FONEBLUETOOTH` | despesa | Outros | ~~Alimentação~~ | Outros (0,60) | Outros | ✔ |
| 7 | `CINE TORRES SHOPPING` | despesa | Lazer | — | Lazer (0,93) | Lazer | ✔ |
| 8 | `CEEE EQUATORIAL` | despesa | Moradia | Moradia | Moradia (0,92) | Moradia | ✔ |
| 9 | `PIX RECEBIDO - CLIENTE LOGO FREELA` | receita | Freelance | Freelance | Freelance (0,90) | Freelance | ✔ |
| 10 | `LANCHERIA DO GORDO` | despesa | Alimentação | Alimentação | Alimentação (0,90) | Alimentação | ✔ |
| 11 | `IFOOD *SUSHI DA PRAIA` | despesa | Alimentação | Alimentação | Alimentação (0,95) | Alimentação | ✔ |
| 12 | `VET CLINICA AMIGO FIEL` | despesa | Pets | ~~Saúde~~ | Pets (0,95) | Pets | ✔ |
| 13 | `ULBRA MENSALIDADE` | despesa | Educação | Educação | Educação (0,93) | Educação | ✔ |
| 14 | `SPOTIFY` | despesa | Assinaturas | Assinaturas | Assinaturas (0,97) | Assinaturas | ✔ |
| 15 | `MP*BARDOZE` | despesa | Alimentação | — | sem resposta | — | ✘ |
| 16 | `POSTO BR TORRES` | despesa | Transporte | Transporte | Transporte (0,90) | Transporte | ✔ |
| 17 | `PIX ENVIADO - MARIA EDUARDA S` | despesa | Outros | — | sem resposta | — | ✘ |
| 18 | `PAYPAL *STEAMGAMES` | despesa | Lazer | Lazer | Lazer (0,80) | Lazer | ✔ |
| 19 | `RENDIMENTO POUPANCA` | receita | Investimentos | Investimentos | Investimentos (0,97) | Investimentos | ✔ |
| 20 | `RAIA DROGASIL` | despesa | Saúde | Saúde | Saúde (0,90) | Saúde | ✔ |
| 21 | `TARIFA PACOTE SERVICOS` | despesa | Outros | — | Outros (0,60) | Outros | ✔ |
| 22 | `SHOPEE*LOJADAMODA` | despesa | Vestuário | — | Vestuário (0,80) | Vestuário | ✔ |
| 23 | `PADARIA PAO QUENTE` | despesa | Alimentação | Alimentação | Alimentação (0,92) | Alimentação | ✔ |
| 24 | `99 FOOD *ACAI DO PORTO` | despesa | Alimentação | Alimentação | Alimentação (0,93) | Alimentação | ✔ |
| 25 | `PIX ENVIADO - DIARISTA ROSA` | despesa | Moradia | — | Moradia (0,80) | Moradia | ✔ |
| 26 | `PG *ACADEMIA FORMA FIT` | despesa | Saúde | Saúde | Saúde (0,85) | Saúde | ✔ |
| 27 | `VIVO FIBRA` | despesa | Moradia | Moradia | Moradia (0,85) | Moradia | ✔ |
| 28 | `BUSER VIAGEM POA` | despesa | Transporte | Transporte | Transporte (0,92) | Transporte | ✔ |
| 29 | `AMAZON MKTPLACE PMTS` | despesa | Outros | — | Outros (0,60) | Outros | ✔ |
| 30 | `COBASI TORRES` | despesa | Pets | Pets | Transporte (0,90) | ~~Transporte~~ | ✘ |
| 31 | `IOF COMPRA INTERNACIONAL` | despesa | Outros | — | Outros (0,60) | Outros | ✔ |
| 32 | `APPLE.COM/BILL` | despesa | Assinaturas | Assinaturas | Assinaturas (0,80) | Assinaturas | ✔ |
| 33 | `PIX RECEBIDO - JOAO PEDRO S` | receita | Outros | Outros | Outros (0,90) | Outros | ✔ |
| 34 | `TABACARIA CENTRAL` | despesa | Outros | — | Outros (0,70) | Outros | ✔ |
| 35 | `BARBEARIA DO TIAO` | despesa | Outros | — | Outros (0,85) | Outros | ✔ |
| 36 | `SUPERMERCADO ITALO` | despesa | Alimentação | Alimentação | Alimentação (0,97) | Alimentação | ✔ |
| 37 | `ESTACIONAMENTO SHOPPING` | despesa | Transporte | Transporte | Transporte (0,85) | Transporte | ✔ |

O gabarito é o julgamento da autora; casos ambíguos (PIX para pessoas, marketplaces, tarifas) foram marcados como "Outros", porque as 13 categorias padrão não têm uma mais específica.

**Limite da medição:** o extrato foi montado de propósito com casos difíceis para as regras (cerca de 4 em cada 10), para mostrar a diferença na demonstração. Por isso, os percentuais não representam a taxa de acerto num extrato real, em que estabelecimentos conhecidos (iFood, Uber, mercados, farmácias) costumam ser a maioria.
