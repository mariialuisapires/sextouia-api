# Comparação: categorização por regras × IA

Gerado em 24/11/2026 10:57 por `backend/tools/SextouIA.CategorizacaoBench` (`comparar`). Extrato fictício `docs/exemplos/demo/extrato_demo.ofx` (37 lançamentos), gabarito em `docs/exemplos/demo/gabarito.csv`.

**IA não configurada** (sem `AI:ApiKey` no user-secrets): só as regras foram medidas.

## Resumo

| Abordagem | Certas | Erradas | Sem resposta (fica pendente) |
| --- | ---: | ---: | ---: |
| Só regras | 23 de 37 (62%) | 2 | 12 |

"Sem resposta" = a abordagem não sugeriu nada (ou a IA ficou abaixo da confiança mínima); no app, o lançamento fica para a pessoa escolher.

## Ainda precisaram de correção manual (14 de 37)

- `BOLSA ESTAGIO CIEE`: esperado Salário; app → sem resposta
- `MERCADOLIVRE*FONEBLUETOOTH`: esperado Outros; app → Alimentação
- `CINE TORRES SHOPPING`: esperado Lazer; app → sem resposta
- `VET CLINICA AMIGO FIEL`: esperado Pets; app → Saúde
- `MP*BARDOZE`: esperado Alimentação; app → sem resposta
- `PIX ENVIADO - MARIA EDUARDA S`: esperado Outros; app → sem resposta
- `TARIFA PACOTE SERVICOS`: esperado Outros; app → sem resposta
- `SHOPEE*LOJADAMODA`: esperado Vestuário; app → sem resposta
- `PIX ENVIADO - DIARISTA ROSA`: esperado Moradia; app → sem resposta
- `AMAZON MKTPLACE PMTS`: esperado Outros; app → sem resposta
- `IOF COMPRA INTERNACIONAL`: esperado Outros; app → sem resposta
- `PIX RECEBIDO - JOAO PEDRO S`: esperado Outros; app → sem resposta
- `TABACARIA CENTRAL`: esperado Outros; app → sem resposta
- `BARBEARIA DO TIAO`: esperado Outros; app → sem resposta

## Lançamento a lançamento

| # | Descrição | Tipo | Esperada | Regras | IA (confiança) | App | |
| ---: | --- | --- | --- | --- | --- | --- | :---: |
| 1 | `BOLSA ESTAGIO CIEE` | receita | Salário | — | — | — | ✘ |
| 2 | `PIX ENVIADO - IMOBILIARIA LITORAL` | despesa | Moradia | Moradia | — | Moradia | ✔ |
| 3 | `ZAFFARI TORRES` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 4 | `UBER *TRIP` | despesa | Transporte | Transporte | — | Transporte | ✔ |
| 5 | `NETFLIX.COM` | despesa | Assinaturas | Assinaturas | — | Assinaturas | ✔ |
| 6 | `MERCADOLIVRE*FONEBLUETOOTH` | despesa | Outros | ~~Alimentação~~ | — | ~~Alimentação~~ | ✘ |
| 7 | `CINE TORRES SHOPPING` | despesa | Lazer | — | — | — | ✘ |
| 8 | `CEEE EQUATORIAL` | despesa | Moradia | Moradia | — | Moradia | ✔ |
| 9 | `PIX RECEBIDO - CLIENTE LOGO FREELA` | receita | Freelance | Freelance | — | Freelance | ✔ |
| 10 | `LANCHERIA DO GORDO` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 11 | `IFOOD *SUSHI DA PRAIA` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 12 | `VET CLINICA AMIGO FIEL` | despesa | Pets | ~~Saúde~~ | — | ~~Saúde~~ | ✘ |
| 13 | `ULBRA MENSALIDADE` | despesa | Educação | Educação | — | Educação | ✔ |
| 14 | `SPOTIFY` | despesa | Assinaturas | Assinaturas | — | Assinaturas | ✔ |
| 15 | `MP*BARDOZE` | despesa | Alimentação | — | — | — | ✘ |
| 16 | `POSTO BR TORRES` | despesa | Transporte | Transporte | — | Transporte | ✔ |
| 17 | `PIX ENVIADO - MARIA EDUARDA S` | despesa | Outros | — | — | — | ✘ |
| 18 | `PAYPAL *STEAMGAMES` | despesa | Lazer | Lazer | — | Lazer | ✔ |
| 19 | `RENDIMENTO POUPANCA` | receita | Investimentos | Investimentos | — | Investimentos | ✔ |
| 20 | `RAIA DROGASIL` | despesa | Saúde | Saúde | — | Saúde | ✔ |
| 21 | `TARIFA PACOTE SERVICOS` | despesa | Outros | — | — | — | ✘ |
| 22 | `SHOPEE*LOJADAMODA` | despesa | Vestuário | — | — | — | ✘ |
| 23 | `PADARIA PAO QUENTE` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 24 | `99 FOOD *ACAI DO PORTO` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 25 | `PIX ENVIADO - DIARISTA ROSA` | despesa | Moradia | — | — | — | ✘ |
| 26 | `PG *ACADEMIA FORMA FIT` | despesa | Saúde | Saúde | — | Saúde | ✔ |
| 27 | `VIVO FIBRA` | despesa | Moradia | Moradia | — | Moradia | ✔ |
| 28 | `BUSER VIAGEM POA` | despesa | Transporte | Transporte | — | Transporte | ✔ |
| 29 | `AMAZON MKTPLACE PMTS` | despesa | Outros | — | — | — | ✘ |
| 30 | `COBASI TORRES` | despesa | Pets | Pets | — | Pets | ✔ |
| 31 | `IOF COMPRA INTERNACIONAL` | despesa | Outros | — | — | — | ✘ |
| 32 | `APPLE.COM/BILL` | despesa | Assinaturas | Assinaturas | — | Assinaturas | ✔ |
| 33 | `PIX RECEBIDO - JOAO PEDRO S` | receita | Outros | — | — | — | ✘ |
| 34 | `TABACARIA CENTRAL` | despesa | Outros | — | — | — | ✘ |
| 35 | `BARBEARIA DO TIAO` | despesa | Outros | — | — | — | ✘ |
| 36 | `SUPERMERCADO ITALO` | despesa | Alimentação | Alimentação | — | Alimentação | ✔ |
| 37 | `ESTACIONAMENTO SHOPPING` | despesa | Transporte | Transporte | — | Transporte | ✔ |

O gabarito é o julgamento da autora; casos ambíguos (PIX para pessoas, marketplaces, tarifas) foram marcados como "Outros", porque as 13 categorias padrão não têm uma mais específica.

**Limite da medição:** o extrato foi montado de propósito com casos difíceis para as regras (cerca de 4 em cada 10), para mostrar a diferença na demonstração. Por isso, os percentuais não representam a taxa de acerto num extrato real, em que estabelecimentos conhecidos (iFood, Uber, mercados, farmácias) costumam ser a maioria.
