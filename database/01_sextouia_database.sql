-- ============================================================
--  SextouIA — Modelagem de Dados (PostgreSQL 15+)
--  Planner Financeiro Semanal com IA
--  TCC — Análise e Desenvolvimento de Sistemas — ULBRA Torres
--  Autora: Maria Pires
--  Data: Setembro/2026
-- ============================================================

-- Limpar tipos e tabelas existentes (ordem reversa de dependência)
DROP TABLE IF EXISTS ai_suggestions CASCADE;
DROP TABLE IF EXISTS achievements CASCADE;
DROP TABLE IF EXISTS goals CASCADE;
DROP TABLE IF EXISTS transactions CASCADE;
DROP TABLE IF EXISTS categories CASCADE;
DROP TABLE IF EXISTS weekly_budgets CASCADE;
DROP TABLE IF EXISTS users CASCADE;

DROP TYPE IF EXISTS transaction_type CASCADE;
DROP TYPE IF EXISTS transaction_source CASCADE;
DROP TYPE IF EXISTS budget_status CASCADE;
DROP TYPE IF EXISTS goal_status CASCADE;
DROP TYPE IF EXISTS achievement_type CASCADE;
DROP TYPE IF EXISTS suggestion_type CASCADE;

-- ============================================================
--  1. TIPOS ENUMERADOS (ENUMs)
-- ============================================================

CREATE TYPE transaction_type AS ENUM ('income', 'expense');
COMMENT ON TYPE transaction_type IS 'Tipo de transação: receita ou despesa';

CREATE TYPE transaction_source AS ENUM ('manual', 'ofx', 'csv');
COMMENT ON TYPE transaction_source IS 'Origem da transação: digitação manual, importação OFX ou CSV';

CREATE TYPE budget_status AS ENUM ('active', 'closed');
COMMENT ON TYPE budget_status IS 'Status do orçamento semanal: ativo na semana corrente ou encerrado';

CREATE TYPE goal_status AS ENUM ('active', 'completed', 'cancelled');
COMMENT ON TYPE goal_status IS 'Status da meta financeira do usuário';

CREATE TYPE achievement_type AS ENUM ('streak', 'saving', 'goal', 'milestone');
COMMENT ON TYPE achievement_type IS 'Tipo de conquista de gamificação';

CREATE TYPE suggestion_type AS ENUM ('tip', 'alert', 'insight', 'weekly_summary');
COMMENT ON TYPE suggestion_type IS 'Tipo de sugestão gerada pela IA';


-- ============================================================
--  2. TABELA: users
--  Armazena dados de autenticação e perfil do usuário
-- ============================================================

CREATE TABLE users (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    name            VARCHAR(100)    NOT NULL,
    email           VARCHAR(255)    NOT NULL,
    password_hash   VARCHAR(255)    NOT NULL,
    weekly_income   DECIMAL(10,2)   DEFAULT 0.00,
    profile_photo   TEXT            NULL,
    is_active       BOOLEAN         NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Constraints
    CONSTRAINT uq_users_email       UNIQUE (email),
    CONSTRAINT ck_users_email_format CHECK (email ~* '^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$'),
    CONSTRAINT ck_users_weekly_income CHECK (weekly_income >= 0)
);

COMMENT ON TABLE users IS 'Usuários cadastrados no SextouIA';
COMMENT ON COLUMN users.weekly_income IS 'Renda semanal informada pelo usuário para cálculo do orçamento';
COMMENT ON COLUMN users.password_hash IS 'Hash bcrypt da senha do usuário';

-- Índices
CREATE INDEX idx_users_email ON users (email);
CREATE INDEX idx_users_created_at ON users (created_at DESC);


-- ============================================================
--  3. TABELA: categories
--  Categorias de gastos (padrão do sistema + personalizadas)
-- ============================================================

CREATE TABLE categories (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID            NULL,
    name            VARCHAR(50)     NOT NULL,
    icon            VARCHAR(30)     NOT NULL DEFAULT 'tag',
    color           VARCHAR(7)      NOT NULL DEFAULT '#6B7280',
    is_default      BOOLEAN         NOT NULL DEFAULT FALSE,
    is_active       BOOLEAN         NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Foreign Keys
    CONSTRAINT fk_categories_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,

    -- Constraints
    CONSTRAINT ck_categories_color_hex CHECK (color ~* '^#[0-9A-Fa-f]{6}$'),
    CONSTRAINT uq_categories_name_user UNIQUE (user_id, name)
);

COMMENT ON TABLE categories IS 'Categorias de transações — as padrão têm user_id NULL';
COMMENT ON COLUMN categories.user_id IS 'NULL = categoria padrão do sistema; UUID = categoria personalizada do usuário';
COMMENT ON COLUMN categories.is_default IS 'TRUE para categorias pré-definidas (Alimentação, Transporte, Lazer, etc.)';

-- Índices
CREATE INDEX idx_categories_user ON categories (user_id);
CREATE INDEX idx_categories_default ON categories (is_default) WHERE is_default = TRUE;


-- ============================================================
--  4. TABELA: weekly_budgets
--  Orçamento semanal — núcleo do ciclo semanal do app
-- ============================================================

CREATE TABLE weekly_budgets (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID            NOT NULL,
    week_start      DATE            NOT NULL,
    week_end        DATE            NOT NULL,
    total_budget    DECIMAL(10,2)   NOT NULL,
    total_spent     DECIMAL(10,2)   NOT NULL DEFAULT 0.00,
    status          budget_status   NOT NULL DEFAULT 'active',
    created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    closed_at       TIMESTAMP       NULL,

    -- Foreign Keys
    CONSTRAINT fk_weekly_budgets_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,

    -- Constraints
    CONSTRAINT ck_weekly_budgets_dates CHECK (week_end > week_start),
    CONSTRAINT ck_weekly_budgets_budget CHECK (total_budget > 0),
    CONSTRAINT ck_weekly_budgets_spent CHECK (total_spent >= 0),
    CONSTRAINT ck_weekly_budgets_week_length
        CHECK (week_end - week_start = 6),
    CONSTRAINT uq_weekly_budgets_user_week UNIQUE (user_id, week_start)
);

COMMENT ON TABLE weekly_budgets IS 'Orçamento semanal do usuário — cada semana = um ciclo de planejamento';
COMMENT ON COLUMN weekly_budgets.week_start IS 'Segunda-feira de início da semana';
COMMENT ON COLUMN weekly_budgets.week_end IS 'Domingo de encerramento da semana';
COMMENT ON COLUMN weekly_budgets.total_budget IS 'Valor total disponível para a semana (baseado na renda semanal)';
COMMENT ON COLUMN weekly_budgets.total_spent IS 'Soma dos gastos da semana (atualizado a cada nova transação)';

-- Índices
CREATE INDEX idx_weekly_budgets_user ON weekly_budgets (user_id);
CREATE INDEX idx_weekly_budgets_user_status ON weekly_budgets (user_id, status);
CREATE INDEX idx_weekly_budgets_dates ON weekly_budgets (week_start, week_end);


-- ============================================================
--  5. TABELA: transactions
--  Transações financeiras (manuais ou importadas)
-- ============================================================

CREATE TABLE transactions (
    id                  UUID                PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id             UUID                NOT NULL,
    category_id         UUID                NULL,
    weekly_budget_id    UUID                NULL,
    description         VARCHAR(255)        NOT NULL,
    amount              DECIMAL(10,2)       NOT NULL,
    date                DATE                NOT NULL,
    type                transaction_type    NOT NULL,
    source              transaction_source  NOT NULL DEFAULT 'manual',
    is_categorized      BOOLEAN             NOT NULL DEFAULT FALSE,
    notes               TEXT                NULL,
    created_at          TIMESTAMP           NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at          TIMESTAMP           NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Foreign Keys
    CONSTRAINT fk_transactions_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,
    CONSTRAINT fk_transactions_category
        FOREIGN KEY (category_id) REFERENCES categories(id)
        ON DELETE SET NULL,
    CONSTRAINT fk_transactions_budget
        FOREIGN KEY (weekly_budget_id) REFERENCES weekly_budgets(id)
        ON DELETE SET NULL,

    -- Constraints
    CONSTRAINT ck_transactions_amount CHECK (amount > 0)
);

COMMENT ON TABLE transactions IS 'Transações financeiras do usuário — receitas e despesas';
COMMENT ON COLUMN transactions.source IS 'Origem: manual (digitada), ofx (importada OFX) ou csv (importada CSV)';
COMMENT ON COLUMN transactions.is_categorized IS 'TRUE quando a categoria foi definida (por IA ou manualmente)';
COMMENT ON COLUMN transactions.weekly_budget_id IS 'Vincula a transação ao orçamento da semana correspondente';

-- Índices
CREATE INDEX idx_transactions_user ON transactions (user_id);
CREATE INDEX idx_transactions_user_date ON transactions (user_id, date DESC);
CREATE INDEX idx_transactions_budget ON transactions (weekly_budget_id);
CREATE INDEX idx_transactions_category ON transactions (category_id);
CREATE INDEX idx_transactions_uncategorized ON transactions (user_id)
    WHERE is_categorized = FALSE;
CREATE INDEX idx_transactions_type ON transactions (user_id, type);


-- ============================================================
--  6. TABELA: goals
--  Metas financeiras do usuário
-- ============================================================

CREATE TABLE goals (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID            NOT NULL,
    title           VARCHAR(100)    NOT NULL,
    description     TEXT            NULL,
    target_amount   DECIMAL(10,2)   NOT NULL,
    current_amount  DECIMAL(10,2)   NOT NULL DEFAULT 0.00,
    deadline        DATE            NULL,
    emoji           VARCHAR(16)     NOT NULL DEFAULT '🎯',
    status          goal_status     NOT NULL DEFAULT 'active',
    created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    completed_at    TIMESTAMP       NULL,

    -- Foreign Keys
    CONSTRAINT fk_goals_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,

    -- Constraints
    CONSTRAINT ck_goals_target CHECK (target_amount > 0),
    CONSTRAINT ck_goals_current CHECK (current_amount >= 0),
    CONSTRAINT ck_goals_progress CHECK (current_amount <= target_amount)
);

COMMENT ON TABLE goals IS 'Metas financeiras de economia do usuário';
COMMENT ON COLUMN goals.target_amount IS 'Valor alvo que o usuário deseja alcançar';
COMMENT ON COLUMN goals.current_amount IS 'Valor já acumulado em direção à meta';
COMMENT ON COLUMN goals.deadline IS 'Data limite opcional para atingir a meta';
COMMENT ON COLUMN goals.emoji IS 'Emoji escolhido pelo usuário para representar a meta (ex.: ✈️, 💻)';

-- Índices
CREATE INDEX idx_goals_user ON goals (user_id);
CREATE INDEX idx_goals_user_status ON goals (user_id, status);
CREATE INDEX idx_goals_active ON goals (user_id)
    WHERE status = 'active';


-- ============================================================
--  6.1 VÍNCULO: transactions.goal_id
--  Um aporte em meta vira uma despesa na semana (desconta do saldo).
--  A coluna fica aqui porque goals é criada depois de transactions.
-- ============================================================

ALTER TABLE transactions ADD COLUMN IF NOT EXISTS goal_id UUID NULL;

ALTER TABLE transactions DROP CONSTRAINT IF EXISTS fk_transactions_goal;
ALTER TABLE transactions ADD CONSTRAINT fk_transactions_goal
    FOREIGN KEY (goal_id) REFERENCES goals(id)
    ON DELETE SET NULL;

COMMENT ON COLUMN transactions.goal_id IS 'Preenchido quando a despesa é um aporte em meta; excluir a despesa desfaz o aporte';

CREATE INDEX IF NOT EXISTS idx_transactions_goal ON transactions (goal_id)
    WHERE goal_id IS NOT NULL;


-- ============================================================
--  6.2 MOTIVO DA CATEGORIA: transactions.category_source / category_reason
--  Quem escolheu a categoria automaticamente (IA ou regras) e em que se baseou,
--  para a pessoa conferir na tela Categorização. NULL quando a pessoa escolheu.
--  Idempotente: pode rodar num banco que já existe (Neon) sem apagar dados.
-- ============================================================

ALTER TABLE transactions ADD COLUMN IF NOT EXISTS category_source VARCHAR(10) NULL;
ALTER TABLE transactions ADD COLUMN IF NOT EXISTS category_reason VARCHAR(200) NULL;

ALTER TABLE transactions DROP CONSTRAINT IF EXISTS ck_transactions_category_source;
ALTER TABLE transactions ADD CONSTRAINT ck_transactions_category_source
    CHECK (category_source IS NULL OR category_source IN ('ai', 'rules'));

COMMENT ON COLUMN transactions.category_source IS 'Quem escolheu a categoria: ai (Claude) ou rules (palavras-chave); NULL = a pessoa ou sem categoria';
COMMENT ON COLUMN transactions.category_reason IS 'Em que a IA ou a regra se baseou (ex.: "Contém ifood"); NULL quando a pessoa escolheu';


-- ============================================================
--  7. TABELA: achievements
--  Conquistas de gamificação desbloqueadas pelo usuário
-- ============================================================

CREATE TABLE achievements (
    id              UUID                PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID                NOT NULL,
    title           VARCHAR(100)        NOT NULL,
    description     TEXT                NOT NULL,
    icon            VARCHAR(30)         NOT NULL DEFAULT 'trophy',
    type            achievement_type    NOT NULL,
    unlocked_at     TIMESTAMP           NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Foreign Keys
    CONSTRAINT fk_achievements_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,

    -- Constraints
    CONSTRAINT uq_achievements_user_title UNIQUE (user_id, title)
);

COMMENT ON TABLE achievements IS 'Conquistas de gamificação para engajar o usuário';
COMMENT ON COLUMN achievements.type IS 'streak = sequência de dias, saving = economia, goal = meta atingida, milestone = marco';

-- Índices
CREATE INDEX idx_achievements_user ON achievements (user_id);
CREATE INDEX idx_achievements_type ON achievements (user_id, type);


-- ============================================================
--  8. TABELA: ai_suggestions
--  Sugestões e insights gerados pela IA semanalmente
-- ============================================================

CREATE TABLE ai_suggestions (
    id                  UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id             UUID            NOT NULL,
    weekly_budget_id    UUID            NOT NULL,
    content             TEXT            NOT NULL,
    type                suggestion_type NOT NULL DEFAULT 'tip',
    confidence          DECIMAL(3,2)    NOT NULL DEFAULT 0.00,
    is_read             BOOLEAN         NOT NULL DEFAULT FALSE,
    is_useful           BOOLEAN         NULL,
    created_at          TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at          TIMESTAMP       NULL,

    -- Foreign Keys
    CONSTRAINT fk_ai_suggestions_user
        FOREIGN KEY (user_id) REFERENCES users(id)
        ON DELETE CASCADE,
    CONSTRAINT fk_ai_suggestions_budget
        FOREIGN KEY (weekly_budget_id) REFERENCES weekly_budgets(id)
        ON DELETE CASCADE,

    -- Constraints
    CONSTRAINT ck_ai_suggestions_confidence CHECK (confidence >= 0 AND confidence <= 1)
);

COMMENT ON TABLE ai_suggestions IS 'Sugestões financeiras geradas pela IA com base nos gastos semanais';
COMMENT ON COLUMN ai_suggestions.confidence IS 'Nível de confiança da IA na sugestão (0.00 a 1.00)';
COMMENT ON COLUMN ai_suggestions.is_useful IS 'Feedback do usuário: a sugestão foi útil? NULL = sem feedback';
COMMENT ON COLUMN ai_suggestions.expires_at IS 'Data de validade da sugestão (sugestões semanais expiram)';

-- Índices
CREATE INDEX idx_ai_suggestions_user ON ai_suggestions (user_id);
CREATE INDEX idx_ai_suggestions_budget ON ai_suggestions (weekly_budget_id);
CREATE INDEX idx_ai_suggestions_unread ON ai_suggestions (user_id)
    WHERE is_read = FALSE;
CREATE INDEX idx_ai_suggestions_recent ON ai_suggestions (user_id, created_at DESC);


-- ============================================================
--  9. DADOS INICIAIS — Categorias Padrão do Sistema
-- ============================================================

INSERT INTO categories (name, icon, color, is_default) VALUES
    ('Alimentação',     'utensils',     '#EF4444', TRUE),
    ('Transporte',      'car',          '#F59E0B', TRUE),
    ('Moradia',         'home',         '#3B82F6', TRUE),
    ('Saúde',           'heart',        '#10B981', TRUE),
    ('Educação',        'book',         '#8B5CF6', TRUE),
    ('Lazer',           'gamepad',      '#EC4899', TRUE),
    ('Vestuário',       'shirt',        '#F97316', TRUE),
    ('Assinaturas',     'repeat',       '#6366F1', TRUE),
    ('Pets',            'paw-print',    '#A855F7', TRUE),
    ('Investimentos',   'trending-up',  '#059669', TRUE),
    ('Salário',         'wallet',       '#2E86AB', TRUE),
    ('Freelance',       'briefcase',    '#7C3AED', TRUE),
    ('Outros',          'tag',          '#6B7280', TRUE);


-- ============================================================
--  10. FUNÇÃO: Atualizar updated_at automaticamente
-- ============================================================

CREATE OR REPLACE FUNCTION fn_update_timestamp()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Triggers para auto-update do updated_at
CREATE TRIGGER trg_users_updated_at
    BEFORE UPDATE ON users
    FOR EACH ROW EXECUTE FUNCTION fn_update_timestamp();

CREATE TRIGGER trg_transactions_updated_at
    BEFORE UPDATE ON transactions
    FOR EACH ROW EXECUTE FUNCTION fn_update_timestamp();


-- ============================================================
--  11. FUNÇÃO: Atualizar total_spent do orçamento semanal
-- ============================================================

-- INSERT soma a despesa; DELETE subtrai; UPDATE desfaz o valor antigo e aplica o novo
-- (cobre edição de valor, troca de tipo despesa/receita e mudança de semana).
CREATE OR REPLACE FUNCTION fn_update_budget_spent()
RETURNS TRIGGER AS $$
BEGIN
    IF TG_OP = 'UPDATE'
       AND (OLD.amount, OLD.type, OLD.weekly_budget_id)
           IS NOT DISTINCT FROM (NEW.amount, NEW.type, NEW.weekly_budget_id) THEN
        RETURN NEW; -- nada que afete o gasto mudou (ex.: só a categoria)
    END IF;

    IF TG_OP IN ('UPDATE', 'DELETE') AND OLD.weekly_budget_id IS NOT NULL AND OLD.type = 'expense' THEN
        UPDATE weekly_budgets
        SET total_spent = total_spent - OLD.amount
        WHERE id = OLD.weekly_budget_id;
    END IF;

    IF TG_OP IN ('INSERT', 'UPDATE') AND NEW.weekly_budget_id IS NOT NULL AND NEW.type = 'expense' THEN
        UPDATE weekly_budgets
        SET total_spent = total_spent + NEW.amount
        WHERE id = NEW.weekly_budget_id;
    END IF;

    RETURN COALESCE(NEW, OLD);
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_transactions_budget_spent
    AFTER INSERT OR UPDATE OR DELETE ON transactions
    FOR EACH ROW EXECUTE FUNCTION fn_update_budget_spent();


-- ============================================================
--  FIM DA MODELAGEM
--  7 tabelas | 6 ENUMs | 13 categorias padrão
--  2 triggers | 2 funções | 20+ índices
-- ============================================================
