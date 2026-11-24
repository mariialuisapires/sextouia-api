# Roteiro da demonstração (defesa)

Fluxo no celular, com um extrato fictício: **importação → revisão das categorias → aporte em uma meta**. Depois, a comparação entre a IA e as regras no mesmo extrato.

A IA fica ligada **só no Mac**, pelo user-secrets. O Render e o APK dos testadores continuam só com regras.

## Na véspera

1. **Banco:** abra o Docker e rode `docker compose up -d` na pasta `sextouia`.
2. **Chave da IA** (pessoal, da Anthropic). Copie a chave no console da Anthropic e rode:
   ```bash
   cd ~/Downloads/sextouia/backend/src/SextouIA.API
   dotnet user-secrets set "AI:ApiKey" "$(pbpaste)" && printf '' | pbcopy
   ```
   A chave vai do clipboard direto para o user-secrets, sem aparecer na tela e sem ficar no histórico; depois o clipboard é limpo. Nunca cole a chave em arquivo do repositório nem no chat.
3. **Extrato com as datas certas:** as datas são relativas à semana atual, então gere de novo perto da defesa:
   ```bash
   cd ~/Downloads/sextouia
   dotnet run --project backend/tools/SextouIA.CategorizacaoBench -- gerar-ofx
   ```
4. **Comparação IA × regras** (3 rodadas, porque a IA não responde sempre igual; custo de centavos):
   ```bash
   dotnet run --project backend/tools/SextouIA.CategorizacaoBench -- comparar --rodadas 3
   ```
   O resultado sai em `docs/demo/comparacao_ia_regras.md`. A tabela de resumo vira slide e vai para o artigo (seção de resultados).
5. **Extrato no celular:** mande `docs/exemplos/demo/extrato_demo.ofx` e `docs/exemplos/demo/extrato_com_linha_invalida.csv` para você mesma (e-mail ou Google Drive) e baixe os dois no celular. O seletor de arquivos do app abre Downloads e Drive.
6. **Conta de demonstração**, criada antes para não perder tempo na banca:
   - Cadastro "Demo Defesa", renda semanal **R$ 700**.
   - Meta "Viagem de formatura" 🎓, alvo R$ 500.
   - Nenhuma transação.

## No dia, antes de começar

1. **Rede:** o Wi-Fi da faculdade pode bloquear a conexão entre aparelhos. O mais seguro é ligar o **roteador do celular** e conectar o Mac nele.
2. **IP do Mac:** `ipconfig getifaddr en0`. Coloque em `~/Downloads/sextouia-app/.env` → `EXPO_PUBLIC_API_URL=http://<IP>:5080/api`.
3. **API:** `cd ~/Downloads/sextouia && dotnet watch --project backend/src/SextouIA.API --urls http://0.0.0.0:5080`.
4. **App:** `cd ~/Downloads/sextouia-app && npm start -- --clear` e abra no Expo Go. Entre na conta "Demo Defesa".
5. Ensaie uma vez numa conta de teste, para o Render e o Haiku já estarem "acordados".

## Demonstração (cerca de 5 minutos)

1. **Início:** semana com R$ 700 de orçamento e nada gasto.
2. **Importar extrato** → `extrato_demo.ofx`. O resumo mostra 37 transações importadas, quantas a categorização automática resolveu e quantas ficaram sem categoria.
3. **Revisar categorias:** cada lançamento mostra quem escolheu a categoria: 🤖 IA, 🏷️ regra ou ✋ você.
   - Mostre um caso em que a IA acertou e a regra não (veja "Onde a IA ajudou" no relatório; por exemplo `VET CLINICA AMIGO FIEL`, que a regra põe em Saúde por causa de "clinica").
   - Corrija à mão um caso que ainda ficou errado (veja "Ainda precisaram de correção manual"). O selo muda para ✋ você.
4. **Aporte na meta:** Metas → Viagem de formatura → aporte de R$ 50. Volte ao Início: o aporte saiu do saldo da semana, e a meta mostra R$ 50 de R$ 500.
5. **Linha inválida** (o ponto levantado na revisão): importe `extrato_com_linha_invalida.csv`. O resumo mostra 2 importadas e o aviso laranja "1 linha do arquivo não foi importada · Linha 3 · valor inválido ('12.3x') · …".

## Comparação IA × regras

- **Slide:** a tabela de resumo de `comparacao_ia_regras.md` (só regras × só IA × app), mais as listas "Onde a IA ajudou", "Onde a IA atrapalhou" e "Ainda precisaram de correção manual".
- **Ao vivo (opcional):** reinicie a API sem a IA, sem apagar a chave:
  ```bash
  AI__ApiKey= dotnet watch --project backend/src/SextouIA.API --urls http://0.0.0.0:5080
  ```
  Importe o mesmo extrato numa segunda conta. Ficam mais lançamentos sem categoria, e todos com o selo 🏷️ regra.
- **Limite a dizer na banca:** o extrato foi montado com casos difíceis de propósito. Os percentuais mostram onde a IA ajuda, não a taxa de acerto num extrato real. As descrições enviadas à IA podem ter nomes de pessoas (PIX); por isso, em produção, a IA ficou desligada e esse ponto é tratado na seção de LGPD.

## Se algo der errado

- **IA fora do ar ou sem internet:** o app não quebra; a categorização cai nas regras (selo 🏷️ regra). Dá para mostrar isso como parte do projeto: `AIUnavailableException` → regras.
- **Mac fora da rede do celular:** use o APK instalado no celular, que aponta para o Render (só regras). A primeira requisição pode levar uns 30 s, enquanto o servidor gratuito acorda.

## Depois da defesa

Desligue a IA de novo: `cd ~/Downloads/sextouia/backend/src/SextouIA.API && dotnet user-secrets remove "AI:ApiKey"`.
