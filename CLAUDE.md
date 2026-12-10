# SextouIA

App mobile de planejamento financeiro com ciclo semanal e IA. É o TCC de Análise e Desenvolvimento de Sistemas (ULBRA Torres) da Maria Pires. Público: jovens de 18 a 30 anos.

## Como trabalhar neste projeto

- Responda sempre em português do Brasil.
- Antes de criar ou alterar arquivos, explique em poucas linhas o que vai produzir e por quê.
- Trabalhe uma sprint por vez (lista no fim). Ao concluir um item: rode `dotnet build` / `dotnet test` ou o app, mostre como testar e sugira a mensagem de commit. Não faça commit sem a Maria pedir.
- O script `database/01_sextouia_database.sql` é a fonte da verdade do banco. Não crie migrations do EF Core. Se o schema precisar mudar, altere o SQL e avise que é preciso recriar o volume.
- Nunca coloque segredos em arquivos versionados.

## Stack

- Backend: C# / ASP.NET Core (.NET 10), Clean Architecture, EF Core com Npgsql, JWT, BCrypt.
- Banco: PostgreSQL 16 via Docker Compose.
- Mobile: React Native + Expo (TypeScript, Expo Router).
- IA: Claude (SDK oficial `Anthropic` para C#, modelo `claude-haiku-5-5`, configurável em `AI:Model`) atrás da interface `IAIService` (`LLMService`), com fallback por regras de palavras-chave.

## Estrutura

Dois repositórios no GitHub (perfil `mariialuisapires`, públicos), em pastas irmãs no Mac:

- `~/Downloads/sextouia` → `github.com/mariialuisapires/sextouia-api` (backend, banco, Docker, Render, docs, este CLAUDE.md)
- `~/Downloads/sextouia-app` → `github.com/mariialuisapires/sextouia-app` (app Expo, na raiz do repositório)

O `gh` do TCC usa um perfil separado: `GH_CONFIG_DIR=$HOME/.gh-pessoal` (conta `mariialuisapires`). O Keychain do Mac tem outra credencial do GitHub que não deve ser usada; por isso cada repositório tem um `credential.helper` local apontando para esse perfil.

```
sextouia/                            (repo sextouia-api)
├── CLAUDE.md
├── docker-compose.yml
├── database/01_sextouia_database.sql
├── docs/                            referências (protótipo HTML, documento AP2)
├── backend/
│   ├── SextouIA.slnx
│   ├── src/
│   │   ├── SextouIA.Domain/          entidades e enums, sem dependências
│   │   ├── SextouIA.Application/     interfaces, casos de uso, DTOs
│   │   ├── SextouIA.Infrastructure/  EF Core, repositórios, BCrypt, JWT, LLM, parsers OFX/CSV
│   │   └── SextouIA.API/             controllers, DI, autenticação, Program.cs
│   ├── tests/SextouIA.Tests/         xUnit (unitários, sem banco)
│   ├── tests/SextouIA.IntegrationTests/  xUnit + Testcontainers (PostgreSQL real; precisa do Docker)
│   └── tools/SextouIA.CategorizacaoBench/  defesa: gera o extrato fictício e compara IA × regras

sextouia-app/                        (repo sextouia-app) app Expo
└── src/app/                          telas (Expo Router, padrão do Expo SDK 58)
    src/services/, src/components/, src/constants/
```

Dependências entre camadas: Application → Domain; Infrastructure → Application + Domain; API → Application + Infrastructure. O Domain não referencia nada.

## Banco de dados

- Subir: `docker compose up -d`. O script roda sozinho só quando o volume está vazio. Para recriar: `docker compose down -v && docker compose up -d` (apaga os dados).
- Connection string local: `Host=localhost;Port=5433;Database=sextouia;Username=sextouia;Password=sextouia_dev`
- Tabelas: `users`, `categories`, `weekly_budgets`, `transactions`, `goals`, `achievements`, `ai_suggestions`.
- ENUMs: `transaction_type` (income, expense), `transaction_source` (manual, ofx, csv), `budget_status` (active, closed), `goal_status` (active, completed, cancelled), `achievement_type` (streak, saving, goal, milestone), `suggestion_type` (tip, alert, insight, weekly_summary).

Mapeamento no EF Core (tabelas já existem):

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"), npgsql =>
    {
        npgsql.MapEnum<TransactionType>("transaction_type");
        npgsql.MapEnum<TransactionSource>("transaction_source");
        npgsql.MapEnum<BudgetStatus>("budget_status");
        npgsql.MapEnum<GoalStatus>("goal_status");
        npgsql.MapEnum<AchievementType>("achievement_type");
        npgsql.MapEnum<SuggestionType>("suggestion_type");
    })
    .UseSnakeCaseNamingConvention());
```

- `DbSet`s no plural, iguais às tabelas: `Users`, `Categories`, `WeeklyBudgets`, `Transactions`, `Goals`, `Achievements`, `AiSuggestions` (escrito `Ai`, para gerar `ai_suggestions`).
- Membros dos enums em PascalCase (`Income`, `WeeklySummary`); o Npgsql converte para snake_case.

Regras do banco que o código precisa respeitar:

- `weekly_budgets.total_spent` é mantido pelo trigger `fn_update_budget_spent` em INSERT, UPDATE (valor, tipo ou semana) e DELETE de despesas. Não some no código; releia o orçamento depois de salvar.
- "Hoje" e a semana atual usam o fuso `App:TimeZone` (`America/Sao_Paulo`), não o do servidor.
- Importação (`ImportService`): OFX 1.x/2.x e CSV com colunas reconhecidas pelo nome (Nubank, Inter, débito/crédito); texto em UTF-8 ou Windows-1252. Datas futuras são ignoradas e reimportar o mesmo arquivo não duplica (compara data, valor, tipo e descrição). Linhas com data ou valor ilegível, ou valor zerado, não entram, mas voltam em `ImportResult.Skipped`/`SkippedLines` (linha do CSV ou ordem do lançamento no OFX, motivo e trecho) para o app avisar. `creditCard=true` inverte os sinais de CSV de fatura de cartão. Cada transação vai para o orçamento da semana da sua data.
- Categorização: `ICategorizer` = `AiCategorizer` (Claude com saída estruturada; aceita confiança ≥ 0,6 e só categorias da lista) e, para o resto ou se a IA falhar, `RuleBasedCategorizer` (palavras-chave, ordem importa: "uber eats" antes de "uber"; receitas só usam as regras de receita). Receita só cai numa das 4 origens (`IncomeOrigins`: Salário, Freelance, Investimentos, Outros) e, sem pista, vira Outros; despesa nunca é Salário nem Freelance. A IA segue a mesma regra (prompt e filtro na resposta).
- Motivo da categoria: `transactions.category_source` (`ai`/`rules`, NULL = a pessoa escolheu ou sem categoria) e `category_reason` (até 200 caracteres: a IA devolve `reason` em até ~12 palavras, sem CPF/CNPJ; a regra grava `Contém “trecho”`, e receita sem pista grava "Entrada sem pista de origem"). Gravados pelo `CategorizationService`; trocar a categoria pelo `PUT /api/transactions/{id}` apaga os dois (editar outro campo mantém). Banco existente: rodar a seção 6.2 do script (idempotente) antes de publicar a API.
- Sugestões: `SuggestionService` monta o `WeeklySnapshot` (aportes em metas ficam fora do gasto por categoria) e grava um lote em `ai_suggestions` (1 destaque `weekly_summary`/`alert`, 1 `insight`, 3 `tip`, mesmo `created_at`). Sem IA, `RuleBasedAdvice`. O feedback vale para o lote.
- Toda falha da IA vira `AIUnavailableException` e cai nas regras; o app nunca quebra por causa da IA.
- Conquistas: catálogo e regras em `AchievementRules` (função pura, as 12 do protótipo; "Velocista" virou "Tudo em ordem" porque o tempo de categorização não é medido). Só existe linha em `achievements` depois de desbloquear; o título é a identidade. Desbloqueada não se perde.
- Renda semanal nova (`PUT /api/users/me`) vale para o orçamento da semana atual; semanas encerradas não mudam.
- Categorias personalizadas guardam o emoji em `icon` (as padrão guardam o nome do ícone; o app converte).
- Semana = segunda a domingo (`week_end - week_start = 6`), uma por usuário (`UNIQUE (user_id, week_start)`).
- `total_budget > 0`: exigir `weekly_income > 0` no cadastro.
- `categories.user_id NULL` = 13 categorias padrão do sistema; categorias com `user_id` são personalizadas.
- `goals.current_amount <= target_amount`; ao atingir o alvo, `status = completed` e `completed_at` preenchido (regra em `Goal.Deposit`). Aporte maior do que o que falta é recusado.
- `goals.emoji` (VARCHAR(16), padrão 🎯) guarda o emoji escolhido na tela Nova Meta.
- Aporte em meta desconta da semana: `POST /api/goals/{id}/deposit` cria uma despesa (categoria Investimentos) com `transactions.goal_id` preenchido, no mesmo SaveChanges da meta. Essa despesa não pode ser editada; excluí-la desfaz o aporte (`Goal.RevertDeposit`). Aporte, troca de alvo, exclusão da meta e exclusão da despesa de aporte bloqueiam a linha da meta (`IGoalRepository.GetForUpdateAsync`, `SELECT ... FOR UPDATE` dentro de `IUnitOfWork.InTransactionAsync`); o orçamento da semana é obtido antes de abrir a transação. Testado com PostgreSQL real em `tests/SextouIA.IntegrationTests` (Testcontainers, precisa do Docker).
- `ai_suggestions.confidence` entre 0 e 1.

## Backend

Pacotes:

- Infrastructure: `Npgsql.EntityFrameworkCore.PostgreSQL`, `EFCore.NamingConventions`, `BCrypt.Net-Next`, `System.IdentityModel.Tokens.Jwt`, `CsvHelper`
- API: `Microsoft.AspNetCore.Authentication.JwtBearer`, `Scalar.AspNetCore`

Segredos via user-secrets no projeto da API: `Jwt:Key` e `AI:ApiKey` (chave pessoal da Anthropic, nunca a da empresa). Sem `AI:ApiKey`, categorização e sugestões usam só as regras. As descrições das transações (que podem ter nomes de pessoas, em PIX) são enviadas à Anthropic: mencionar no TCC (LGPD).

Rodar (aceitando conexões do celular na rede): `dotnet watch --project backend/src/SextouIA.API --urls http://0.0.0.0:5080`. Documentação interativa em `http://localhost:5080/scalar` (`app.MapOpenApi()` + `app.MapScalarApiReference()`).

Endpoints (todos exceto auth exigem JWT):

| Método | Rota | Uso |
| --- | --- | --- |
| POST | /api/auth/register | Cadastro |
| POST | /api/auth/login | Login, devolve JWT |
| GET, PUT | /api/users/me | Perfil e renda semanal |
| GET, PUT, DELETE | /api/users/me/photo | Foto de perfil: data URL JPEG ou PNG de até 300 KB (a API confere a assinatura do arquivo) em `users.profile_photo`, fora do `UserDto` |
| GET, POST | /api/categories | Padrão + personalizadas |
| GET | /api/budgets/current | Orçamento da semana; cria se não existir |
| GET | /api/budgets | Histórico de semanas |
| GET | /api/transactions | Filtros `type`, `uncategorized` |
| POST, PUT, DELETE | /api/transactions | CRUD; vincula ao orçamento da semana da data |
| POST | /api/transactions/import | Upload OFX (blocos `<STMTTRN>`) ou CSV; salva com `is_categorized = false` |
| POST | /api/transactions/categorize | Categoriza pendentes (LLM com fallback de regras) |
| GET, POST, PUT, DELETE | /api/goals | Metas (DELETE apaga junto os aportes, ou `?keepTransactions=true` para mantê-los como gastos) |
| POST | /api/goals/{id}/deposit | Aporte na meta |
| GET | /api/achievements | Conquistas (avalia as regras e grava as novas; `newlyUnlocked` para o aviso) |
| GET | /api/suggestions/current | Sugestões da semana |
| POST | /api/suggestions/generate | Gera sugestões com a IA |
| PATCH | /api/suggestions/{id}/feedback | Útil / não útil (vale para o lote) |
| POST | /api/suggestions/{id}/read | Marca a análise como lida (conquista Conselheiro) |
| GET | /api/admin/me, /api/admin/users | Painel admin: confere o acesso e lista contas com resumo de uso (só `Admin:Emails`) |
| PUT, PATCH, DELETE | /api/admin/users/{id} (+ `/password`, `/active`) | Editar nome/e-mail/renda, trocar senha, desativar/reativar, excluir |

Painel admin: página estática em `backend/src/SextouIA.API/wwwroot/admin` servida em `/admin` (HTML/CSS/JS puros, visual Noite). Admin = e-mail do token presente em `Admin:Emails` (user-secrets `Admin:Emails:0` no Mac, `Admin__Emails__0` no Render; nunca no `appsettings.json`, o repositório é público), conferido a cada requisição (`AdminAuthorizationHandler`). Regras em `AdminService`: ninguém exclui nem desativa a própria conta; e-mail único; renda nova vale para a semana atual. Excluir usa o `ON DELETE CASCADE` do banco. O `OnTokenValidated` do JWT recusa token de conta inexistente ou desativada (o app já desloga no 401); troca de senha não invalida tokens já emitidos.

## Mobile (repo `sextouia-app`, pasta `~/Downloads/sextouia-app`)

- Criado com `npx create-expo-app@latest mobile` (depois separado em repositório próprio). Libs: `axios`, `@tanstack/react-query`, `expo-secure-store` (token), `expo-document-picker` (extratos), `expo-image-picker` e `expo-image-manipulator` (foto de perfil).
- Rodar o app: `cd ~/Downloads/sextouia-app && npm start` (não `npx expo start` direto). Os scripts chamam `scripts/expo.mjs`, que define `__UNSAFE_EXPO_HOME_DIRECTORY` como `<home>/.expo-pessoal` (funciona também no Windows), um perfil Expo separado da conta da empresa que está logada no `~/.expo` do Mac. Para logar a conta pessoal nesse perfil: `npm run expo:login`.
- URL da API em `sextouia-app/.env`: `EXPO_PUBLIC_API_URL=http://<IP do Mac>:5080/api` (descobrir com `ipconfig getifaddr en0`; `localhost` não funciona no celular). Variáveis `EXPO_PUBLIC_` vão dentro do app: nunca coloque segredos nelas.
- Telas (do protótipo): `src/app/(auth)/login.tsx`, `src/app/(auth)/cadastro.tsx`, `src/app/(tabs)/index.tsx` (Dashboard), `src/app/(tabs)/transacoes.tsx`, `src/app/(tabs)/metas.tsx`, `src/app/(tabs)/perfil.tsx`, `src/app/transacao/nova.tsx`, `src/app/meta/nova.tsx`, `src/app/meta/[id].tsx` (detalhe e aportes), `src/app/importar.tsx`, `src/app/categorizacao.tsx`, `src/app/sugestao.tsx`, `src/app/conquistas.tsx`, `src/app/renda.tsx`, `src/app/categorias.tsx`, `src/app/historico.tsx`, `src/app/boas-vindas.tsx` (só depois do cadastro; o card "Primeiros passos" do Início usa flags locais por usuário).
- Descrição do extrato resumida (`src/utils/statement-text.ts`): "Transferência enviada pelo Pix - NOME - doc - banco" vira título NOME + "Pix enviado · categoria" (Pix, transferência, débito, NuPay, boleto do Nubank; outro texto fica como veio). Na Categorização, tocar a linha mostra "Por que essa categoria?" (selo IA/REGRA + motivo) e o texto inteiro do extrato (`CategoryReason`); a tela Editar Transação mostra o mesmo card.
- Tab bar com 5 itens: Início, Transações, + (abre Nova Transação), Metas, Perfil.
- Foto de perfil: no Perfil, tocar no avatar abre Escolher da galeria, Tirar foto ou Remover foto (na web vai direto à galeria). `src/utils/pick-photo.ts` recorta em quadrado e reduz para JPEG 256×256 (uns 20 KB em base64) antes do `PUT /api/users/me/photo`. O app lê a foto com React Query (`['users','me','photo']`), fora do usuário guardado no SecureStore, no componente `Avatar` (Perfil e Início; sem foto, as iniciais). Os textos de permissão ficam no plugin `expo-image-picker` do `app.json` e só valem em build nativo (APK); o Expo Go usa os dele. Os itens Notificações e Alterar senha ("em breve") saíram do Perfil; a senha só é trocada pelo painel admin.
- Nova Transação no modo Receita não mostra as categorias de despesa: são 4 origens (Salário, Freela ou bico, Rendimentos, Outra entrada) que apontam para as categorias padrão Salário, Freelance, Investimentos e Outros. Receitas não mudam o saldo (ele vem da renda semanal). O card "Primeiros passos" oculto volta por Perfil → Mostrar primeiros passos. Ao concluir os 5 passos, o Início toca uma vez a comemoração "Sextou" (`src/components/onboarding-celebration.tsx`, Reanimated, sem libs novas; handoff em `docs/redesign/parabens-onboarding.md`) no lugar do antigo card "Parabéns!"; a flag `closed` é gravada antes da animação e "Reduzir movimento" mostra só a tela final com fade.
- Visual: redesign "Noite" (dez/2026). Referência: `docs/redesign/README.md` (especificação) e `docs/redesign/SextouIA Redesign.dc.html` (as 16 telas, abrir no navegador). O protótipo antigo (`docs/prototipo_sextouia.html`) fica só como histórico. Tokens: fundo `#0C0C0E`, superfície `#161619` / `#212126`, texto `#F5F4EF`, texto secundário `#9D9CA6`, borda `#2A2A31`, acento verde-limão `#D4FF3A` (texto escuro por cima), positivo `#5BE49B`, negativo `#FF7A66`, IA `#B9A2FF`, alerta `#FFB547`; raio 22 (cards), 28 (destaque), 16 (inputs), pílula em botões e chips; fontes Space Grotesk 700 (títulos e valores) e Manrope (texto). Despesas em texto normal, não em vermelho. Tema claro "Dia" com as mesmas chaves (`lightTheme` em `src/constants/theme.ts`): fundo `#F6F5F0`, superfície `#FFFFFF`, texto `#0C0C0E`/`#5F5E68`, e o lima como texto vira `#4A6600`. A escolha fica em Perfil → Aparência (Sistema, Claro ou Escuro), e o padrão é seguir o celular. As cores das categorias padrão vêm do app (mapa pelo nome do ícone), não do banco. "Esqueceu sua senha?" só mostra um aviso: não há envio de e-mail. Logo "Faísca" ("sextou" + "ia", o pingo do i é uma faísca lilás): `src/components/logo.tsx` com PNGs 1x/2x/3x em `assets/images/logo-dark|light*.png`, gerados com a Sora 800 do handoff (o app não carrega a Sora); usado no Login.

## Plano de sprints (uma semana cada)

1. **Ambiente:** banco no Docker com 13 categorias; solution com as 4 camadas compilando; `GET /api/categories` respondendo; app Expo abrindo no celular.
2. **Autenticação:** cadastro e login com JWT; telas Login e Cadastro; token no SecureStore. Marco: login de ponta a ponta no celular.
3. **Orçamento:** orçamento da semana atual; CRUD de transações; telas Dashboard e Transações.
4. **Metas:** CRUD de metas e aportes; telas Metas e Nova Meta; Nova Transação pelo botão +. Marco: uma semana inteira registrada no app.
5. **Importação:** OFX e CSV; `RuleBasedCategorizer`; tela Importar Extrato.
6. **IA:** `LLMService` com fallback para as regras; sugestões semanais e feedback; telas Categorização e Sugestão. Marco: extrato real categorizado pela IA.
7. **Conquistas:** regras de conquistas; telas Conquistas e Perfil; ajustes visuais.
8. **Entrega:** testes xUnit (semana segunda–domingo, categorizador, conclusão de metas); deploy no Render + Neon; questionário de usabilidade.

Deploy: `render.yaml` (Blueprint) + `backend/Dockerfile` (instala `tzdata` para o fuso de Brasília). No Render, configurações viram variáveis com `__` (`ConnectionStrings__DefaultConnection` no formato Npgsql com `SSL Mode=Require`, `Jwt__Key` gerada pelo Render, `AI__ApiKey` só quando a IA for ligada); a API escuta a porta de `PORT` e expõe `/health`. No Neon, roda-se o mesmo script SQL (validado num banco vazio). Passo a passo no README.
- IA: desligada no Render e no APK (sem `AI__ApiKey`); tudo lá funciona por regras. Decisão de 2026-11-24: ligada **só no Mac** (user-secrets `AI:ApiKey`) para a comparação IA × regras e a demo da defesa (`docs/demo/roteiro_defesa.md`); remover a chave depois da defesa.
