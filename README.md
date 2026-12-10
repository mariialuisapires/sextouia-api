# SextouIA

Aplicativo mobile de planejamento financeiro com **ciclo semanal** e **IA**, para jovens de 18 a 30 anos.
TCC de Análise e Desenvolvimento de Sistemas (ULBRA Torres), de Maria Pires.

O projeto tem dois repositórios:

- **[sextouia-api](https://github.com/mariialuisapires/sextouia-api)** (este): API em .NET, banco de dados, deploy e documentação.
- **[sextouia-app](https://github.com/mariialuisapires/sextouia-app)**: aplicativo em React Native + Expo.

A pessoa informa a renda semanal; cada semana (segunda a domingo) vira um orçamento. Ela registra gastos à mão ou importa o extrato do banco (OFX/CSV), o app categoriza as transações, sugere onde economizar, acompanha metas com aportes e premia a constância com conquistas.

## Funcionalidades

| Área | O que faz |
| --- | --- |
| Conta | Cadastro e login com JWT; sessão guardada no SecureStore |
| Orçamento semanal | Saldo disponível, gasto e % da semana; histórico de semanas |
| Transações | Despesas e receitas, edição, exclusão, filtros e navegação por semana |
| Importação | Extratos OFX (1.x e 2.x) e CSV (Nubank, Inter, débito/crédito), sem duplicar ao reimportar |
| Categorização | Claude (IA) com reserva por regras de palavras-chave; revisão na tela Categorização |
| Sugestões | Análise semanal com destaque, insight e 3 dicas; feedback útil / não útil |
| Metas | Metas com emoji e prazo, plano "quanto guardar por semana", aportes que descontam da semana |
| Conquistas | 12 conquistas (sequência de semanas, economia, metas, marcos) |
| Perfil | Renda semanal, categorias personalizadas, histórico, conquistas |
| Painel admin | Página web em `/admin` para listar contas, editar dados, trocar senha, desativar e excluir |

## Stack e arquitetura

- **Backend:** C# / ASP.NET Core (.NET 10), Clean Architecture, EF Core + Npgsql, JWT, BCrypt, CsvHelper, SDK oficial da Anthropic.
- **Banco:** PostgreSQL 16. O script [`database/01_sextouia_database.sql`](database/01_sextouia_database.sql) é a fonte da verdade (sem migrations do EF). O `total_spent` de cada semana é mantido por trigger.
- **Mobile:** React Native + Expo SDK 58 (TypeScript, Expo Router, React Query).
- **IA:** Claude Haiku 5.5 atrás da interface `IAIService`. Sem chave configurada, tudo funciona por regras.

```
backend/src/
├── SextouIA.Domain/          entidades, enums e regras puras (Week, Goal)
├── SextouIA.Application/     casos de uso, DTOs, interfaces (AuthService, BudgetService, ...)
├── SextouIA.Infrastructure/  EF Core, repositórios, JWT, BCrypt, leitores OFX/CSV, LLMService
└── SextouIA.API/             controllers, DI, autenticação, Program.cs
backend/tests/SextouIA.Tests/ xUnit
```

No repositório do app: `src/app/` (telas, Expo Router), `src/services/` (chamadas à API), `src/components/`.

Dependências: Application → Domain; Infrastructure → Application + Domain; API → Application + Infrastructure.

## Rodar localmente

Pré-requisitos: Docker, .NET 10 SDK, Node 20+, app **Expo Go** no celular (mesmo Wi-Fi do computador).

```bash
# 1) Banco (o script roda sozinho na primeira vez). Porta 5433 no computador.
docker compose up -d

# 2) API (http://localhost:5080, documentação em /scalar)
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project backend/src/SextouIA.API
dotnet watch --project backend/src/SextouIA.API --urls http://0.0.0.0:5080

# 3) App (outro repositório, na pasta ao lado)
cd ..
git clone https://github.com/mariialuisapires/sextouia-app.git
cd sextouia-app
cp .env.example .env          # e troque pelo IP do computador: ipconfig getifaddr en0
npm install
npm start                     # escaneie o QR code com o Expo Go
```

Para recriar o banco do zero (apaga os dados): `docker compose down -v && docker compose up -d`.

Extratos fictícios para testar a importação: [`docs/exemplos/`](docs/exemplos/).

### IA (opcional)

Sem chave, categorização e sugestões usam regras. Para ligar o Claude, crie uma chave em console.anthropic.com e rode (a chave não aparece na tela nem no histórico):

```bash
read -s "KEY?Chave da Anthropic: " && dotnet user-secrets set "AI:ApiKey" "$KEY" --project backend/src/SextouIA.API && unset KEY
```

As descrições das transações (que podem conter nomes de pessoas, em PIX) são enviadas à Anthropic para categorização.

### Painel admin (opcional)

Página web servida pela própria API em `http://localhost:5080/admin` (no Render, `https://<seu-servico>.onrender.com/admin`). Entra-se com uma conta normal do app, mas só os e-mails listados em `Admin:Emails` têm acesso; sem nenhum e-mail configurado, o painel fica desligado.

```bash
dotnet user-secrets set "Admin:Emails:0" "seu-email@exemplo.com" --project backend/src/SextouIA.API
```

Lista as contas com um resumo de uso (cadastro, transações, metas, última atividade) e permite editar nome, e-mail e renda, trocar a senha, desativar/reativar e excluir. Ninguém exclui nem desativa a própria conta pelo painel. Conta desativada ou excluída perde o acesso na hora (o token deixa de valer); a troca de senha não derruba quem já está logado, que continua até o acesso vencer (7 dias). Cada alteração fica registrada no log da API.

## Testes

```bash
cd backend
dotnet test                                   # tudo: 169 unitários + 5 de integração (precisa do Docker aberto)
dotnet test tests/SextouIA.Tests              # só os unitários, sem Docker
dotnet test --collect:"XPlat Code Coverage"   # com cobertura
```

Os testes de integração (`tests/SextouIA.IntegrationTests`) sobem um PostgreSQL 16 descartável com Testcontainers, rodam o `database/01_sextouia_database.sql` (com os triggers) e disparam aportes simultâneos na mesma meta. Eles conferem que o valor guardado na meta bate com a soma das despesas de aporte e com o gasto da semana. Sem o bloqueio da linha da meta (`SELECT ... FOR UPDATE` em `GoalRepository.GetForUpdateAsync`), 10 aportes simultâneos de R$ 5 descontavam R$ 50 da semana, mas a meta ficava com R$ 15. Também conferem que excluir uma conta pelo painel admin apaga todos os dados dela em cascata e mantém as outras contas.

Cobertura de linhas (testes unitários): Domain ~94%, Application ~93%. Entre os testes: semana de segunda a domingo (`WeekTests`), categorizador (`RuleBasedCategorizerTests`, `AiCategorizerTests`), conclusão de metas (`GoalTests`), leitores OFX/CSV, importação sem duplicar, sugestões e regras das conquistas. A Infrastructure tem cobertura menor porque os repositórios foram testados contra o PostgreSQL real e o `LLMService` chama a API da Anthropic.

## Deploy (Render + Neon)

Use contas **pessoais** nos dois serviços. Custos: planos gratuitos.

### 1. Banco no Neon

1. Em neon.tech, crie um projeto na região **AWS US East (N. Virginia)** (perto do Render).
2. No **SQL Editor** do Neon, cole e rode o conteúdo de [`database/01_sextouia_database.sql`](database/01_sextouia_database.sql).
   Ou, pelo terminal, com Docker: `docker run --rm -v "$PWD/database:/sql" postgres:16 psql "<URL do Neon>" -f /sql/01_sextouia_database.sql`
3. Em **Connect**, copie os dados de conexão (use o endpoint **sem** "-pooler") e monte a connection string no formato do Npgsql:
   ```
   Host=ep-xxxx.us-east-1.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=...;SSL Mode=Require
   ```

**Banco que já existe (sem apagar dados):** colunas novas entram por seções idempotentes do script. Rode no SQL Editor do Neon **antes** do push da API (o Render publica sozinho, e a API nova já lê as colunas):

```sql
-- 6.2 Motivo da categoria (IA ou regras)
ALTER TABLE transactions ADD COLUMN IF NOT EXISTS category_source VARCHAR(10) NULL;
ALTER TABLE transactions ADD COLUMN IF NOT EXISTS category_reason VARCHAR(200) NULL;
ALTER TABLE transactions DROP CONSTRAINT IF EXISTS ck_transactions_category_source;
ALTER TABLE transactions ADD CONSTRAINT ck_transactions_category_source
    CHECK (category_source IS NULL OR category_source IN ('ai', 'rules'));
```

### 2. API no Render

1. Suba o repositório para o GitHub (conta pessoal).
2. No Render: **New → Blueprint**, escolha o repositório. O [`render.yaml`](render.yaml) cria o serviço `sextouia-api` a partir do [`backend/Dockerfile`](backend/Dockerfile).
3. Preencha `ConnectionStrings__DefaultConnection` com a string do passo anterior. A `Jwt__Key` é gerada pelo Render.
4. Ao terminar, teste `https://<seu-servico>.onrender.com/health` → `{"status":"ok"}`.
5. (Opcional) IA: adicione `AI__ApiKey` nas variáveis do serviço.
6. (Opcional) Painel admin: adicione `Admin__Emails__0` com o seu e-mail e acesse `/admin`.

No plano gratuito, o serviço "dorme" após 15 minutos sem uso e leva até ~1 minuto para acordar. O app chama `/health` ao abrir para acordá-lo e espera até 60 segundos.

### 3. App apontando para o Render

No `.env` do [sextouia-app](https://github.com/mariialuisapires/sextouia-app): `EXPO_PUBLIC_API_URL=https://<seu-servico>.onrender.com/api` e reinicie com `npm start -- --clear`.

## Documentação

- [`docs/prototipo_sextouia.html`](docs/prototipo_sextouia.html): protótipo das telas (referência visual).
- [`docs/questionario_usabilidade.md`](docs/questionario_usabilidade.md): roteiro de tarefas e questionário (SUS) para o teste com usuários.
- [`docs/demo/roteiro_defesa.md`](docs/demo/roteiro_defesa.md): roteiro da demonstração na defesa (importação, revisão das categorias, aporte).
- [`docs/demo/comparacao_ia_regras.md`](docs/demo/comparacao_ia_regras.md): comparação da categorização por regras × IA no extrato fictício `docs/exemplos/demo/extrato_demo.ofx` (gerada por `backend/tools/SextouIA.CategorizacaoBench`).
- [`CLAUDE.md`](CLAUDE.md): regras do projeto, endpoints e decisões de implementação.
