// Painel admin do SextouIA. Fala só com a própria API (/api/auth/login e /api/admin/*).
// Dados das contas entram na página só por textContent (nunca innerHTML).
'use strict';

const TOKEN_KEY = 'sextouia.admin.token';
const state = {
  token: sessionStorage.getItem(TOKEN_KEY),
  me: null,
  users: [],
  search: '',
  current: null, // conta aberta num diálogo
};

const $ = (id) => document.getElementById(id);
const money = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const dateFmt = new Intl.DateTimeFormat('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric' });

// ---------------- API ----------------

class ApiError extends Error {
  constructor(message, status) {
    super(message);
    this.status = status;
  }
}

async function api(path, { method = 'GET', body } = {}) {
  const headers = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (state.token) headers.Authorization = `Bearer ${state.token}`;

  let res;
  try {
    res = await fetch(`/api${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError('Não foi possível falar com a API. Ela está rodando?', 0);
  }

  if (!res.ok) {
    let message = `Erro ${res.status}.`;
    try {
      const problem = await res.json();
      message = problem.detail || firstValidationError(problem.errors) || problem.title || message;
    } catch {
      /* resposta sem corpo */
    }
    throw new ApiError(message, res.status);
  }
  return res.status === 204 ? null : res.json();
}

function firstValidationError(errors) {
  if (!errors) return null;
  const first = Object.values(errors)[0];
  return Array.isArray(first) ? first[0] : null;
}

/** Erro de acesso (token vencido, conta desativada, e-mail fora de Admin:Emails): volta para o login. */
function handleAuthError(error) {
  if (error instanceof ApiError && (error.status === 401 || error.status === 403)) {
    logout(error.status === 403
      ? 'Esta conta não tem acesso ao painel. Confira Admin:Emails na configuração da API.'
      : 'Sua sessão terminou. Entre de novo.');
    return true;
  }
  return false;
}

// ---------------- Entrar e sair ----------------

async function login(event) {
  event.preventDefault();
  const email = $('login-email').value.trim();
  const password = $('login-password').value;
  const error = $('login-error');
  error.hidden = true;
  if (!email || !password) return showError(error, 'Informe e-mail e senha.');

  const button = event.submitter;
  button.disabled = true;
  try {
    state.token = null;
    const auth = await api('/auth/login', { method: 'POST', body: { email, password } });
    state.token = auth.token;
    await start();
    sessionStorage.setItem(TOKEN_KEY, state.token);
    $('login-password').value = '';
  } catch (e) {
    state.token = null;
    showError(error, e.status === 403
      ? 'Esta conta não tem acesso ao painel. Confira Admin:Emails na configuração da API.'
      : e.message);
  } finally {
    button.disabled = false;
  }
}

function logout(message) {
  state.token = null;
  state.me = null;
  sessionStorage.removeItem(TOKEN_KEY);
  document.querySelectorAll('dialog[open]').forEach((d) => d.close());
  $('app-view').hidden = true;
  $('login-view').hidden = false;
  const error = $('login-error');
  if (message) showError(error, message);
  else error.hidden = true;
}

/** Confirma que o token é de admin e carrega as contas. */
async function start() {
  state.me = await api('/admin/me');
  $('admin-email').textContent = state.me.email;
  $('login-view').hidden = true;
  $('app-view').hidden = false;
  await loadUsers();
}

// ---------------- Lista ----------------

async function loadUsers() {
  try {
    state.users = await api('/admin/users');
    render();
  } catch (e) {
    if (!handleAuthError(e)) toast(e.message);
  }
}

function render() {
  const all = state.users;
  const weekAgo = Date.now() - 7 * 24 * 60 * 60 * 1000;
  $('stat-total').textContent = all.length;
  $('stat-active').textContent = all.filter((u) => u.isActive).length;
  $('stat-inactive').textContent = all.filter((u) => !u.isActive).length;
  $('stat-new').textContent = all.filter((u) => parseDate(u.createdAt) >= weekAgo).length;

  const term = normalize(state.search);
  const list = term ? all.filter((u) => normalize(u.name).includes(term) || normalize(u.email).includes(term)) : all;

  const body = $('users-body');
  body.replaceChildren(...list.map(row));
  const empty = $('empty');
  empty.hidden = list.length > 0;
  empty.textContent = all.length === 0 ? 'Nenhuma conta cadastrada ainda.' : 'Nenhuma conta encontrada para essa busca.';
}

function row(user) {
  const isMe = state.me && user.id === state.me.id;
  const tr = el('tr', user.isActive ? '' : 'inactive');

  const who = el('td');
  const name = el('div', 'who-name', user.name);
  if (isMe) name.append(el('span', 'you', 'você'));
  who.append(name, el('div', 'who-email', user.email));

  const status = el('td');
  status.append(el('span', `status ${user.isActive ? 'status-on' : 'status-off'}`, user.isActive ? 'Ativa' : 'Desativada'));

  const actions = el('td');
  const box = el('div', 'row-actions');
  box.append(button('Editar', () => openEdit(user)), button('Senha', () => openPassword(user)));
  if (!isMe) {
    box.append(user.isActive
      ? button('Desativar', () => openDeactivate(user))
      : button('Reativar', () => setActive(user, true)));
    box.append(button('Excluir', () => openDelete(user), 'btn-danger-text'));
  }
  actions.append(box);

  tr.append(
    who,
    el('td', 'num', money.format(user.weeklyIncome)),
    el('td', '', formatDate(user.createdAt)),
    el('td', 'num', String(user.transactionCount)),
    el('td', 'num', String(user.goalCount)),
    el('td', '', user.lastActivityAt ? formatDate(user.lastActivityAt) : '—'),
    status,
    actions,
  );
  return tr;
}

// ---------------- Ações ----------------

function openEdit(user) {
  state.current = user;
  $('edit-name').value = user.name;
  $('edit-email').value = user.email;
  $('edit-income').value = user.weeklyIncome.toFixed(2).replace('.', ',');
  openDialog('edit-dialog');
}

async function saveEdit(event) {
  event.preventDefault();
  const form = event.target;
  const income = parseMoney($('edit-income').value);
  if (!$('edit-name').value.trim()) return formError(form, 'Informe o nome.');
  if (!(income > 0)) return formError(form, 'A renda semanal deve ser maior que zero.');

  await submit(form, async () => {
    await api(`/admin/users/${state.current.id}`, {
      method: 'PUT',
      body: { name: $('edit-name').value.trim(), email: $('edit-email').value.trim(), weeklyIncome: income },
    });
    toast('Dados salvos');
  });
}

function openPassword(user) {
  state.current = user;
  $('password-new').value = '';
  $('password-confirm').value = '';
  $('password-show').checked = false;
  togglePasswordVisibility();
  setWho('password-dialog', user);
  openDialog('password-dialog');
}

function togglePasswordVisibility() {
  const type = $('password-show').checked ? 'text' : 'password';
  $('password-new').type = type;
  $('password-confirm').type = type;
}

async function savePassword(event) {
  event.preventDefault();
  const form = event.target;
  const password = $('password-new').value;
  if (password.length < 8) return formError(form, 'A senha deve ter pelo menos 8 caracteres.');
  if (password.length > 72) return formError(form, 'A senha pode ter no máximo 72 caracteres.');
  if (password !== $('password-confirm').value) return formError(form, 'As duas senhas não são iguais.');

  await submit(form, async () => {
    await api(`/admin/users/${state.current.id}/password`, { method: 'PUT', body: { password } });
    $('password-new').value = '';
    $('password-confirm').value = '';
    toast(`Senha de ${state.current.name} trocada`);
  });
}

function openDeactivate(user) {
  state.current = user;
  setWho('deactivate-dialog', user);
  openDialog('deactivate-dialog');
}

async function confirmDeactivate(event) {
  event.preventDefault();
  await submit(event.target, async () => {
    await api(`/admin/users/${state.current.id}/active`, { method: 'PATCH', body: { isActive: false } });
    toast('Conta desativada');
  });
}

async function setActive(user, isActive) {
  try {
    await api(`/admin/users/${user.id}/active`, { method: 'PATCH', body: { isActive } });
    toast(isActive ? 'Conta reativada' : 'Conta desativada');
    await loadUsers();
  } catch (e) {
    if (!handleAuthError(e)) toast(e.message);
  }
}

function openDelete(user) {
  state.current = user;
  $('delete-confirm').value = '';
  $('delete-submit').disabled = true;
  setWho('delete-dialog', user);
  openDialog('delete-dialog');
}

async function confirmDelete(event) {
  event.preventDefault();
  if (!emailMatches()) return;
  await submit(event.target, async () => {
    await api(`/admin/users/${state.current.id}`, { method: 'DELETE' });
    toast('Conta excluída');
  });
}

const emailMatches = () =>
  state.current && $('delete-confirm').value.trim().toLowerCase() === state.current.email.toLowerCase();

// ---------------- Apoio ----------------

/** Envia o formulário do diálogo: em caso de sucesso fecha e recarrega a lista; em erro mostra a mensagem. */
async function submit(form, action) {
  const buttons = form.querySelectorAll('button');
  buttons.forEach((b) => { b.disabled = true; });
  form.querySelector('.error').hidden = true;
  try {
    await action();
    form.closest('dialog').close();
    await loadUsers();
  } catch (e) {
    if (!handleAuthError(e)) formError(form, e.message);
  } finally {
    buttons.forEach((b) => { b.disabled = false; });
    if (form.id === 'delete-form') $('delete-submit').disabled = !emailMatches();
  }
}

function openDialog(id) {
  const dialog = $(id);
  dialog.querySelector('.error').hidden = true;
  dialog.showModal();
}

function setWho(dialogId, user) {
  $(dialogId).querySelector('[data-who]').textContent = `${user.name} · ${user.email}`;
}

function formError(form, message) {
  showError(form.querySelector('.error'), message);
}

function showError(node, message) {
  node.textContent = message;
  node.hidden = false;
}

let toastTimer;
function toast(message) {
  const node = $('toast');
  node.textContent = message;
  node.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { node.hidden = true; }, 2600);
}

function el(tag, className = '', text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function button(label, onClick, extraClass = '') {
  const b = el('button', `btn btn-ghost btn-sm ${extraClass}`.trim(), label);
  b.type = 'button';
  b.addEventListener('click', onClick);
  return b;
}

/** "1.234,56" ou "1234.56" → 1234.56 */
function parseMoney(text) {
  const clean = text.trim().replace(/[R$\s]/g, '');
  const normalized = clean.includes(',') ? clean.replace(/\./g, '').replace(',', '.') : clean;
  return Number(normalized);
}

const parseDate = (iso) => new Date(iso).getTime();
const formatDate = (iso) => dateFmt.format(new Date(iso));
const normalize = (text) => text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();

// ---------------- Início ----------------

$('login-form').addEventListener('submit', login);
$('logout').addEventListener('click', () => logout());
$('edit-form').addEventListener('submit', saveEdit);
$('password-form').addEventListener('submit', savePassword);
$('password-show').addEventListener('change', togglePasswordVisibility);
$('deactivate-form').addEventListener('submit', confirmDeactivate);
$('delete-form').addEventListener('submit', confirmDelete);
$('delete-confirm').addEventListener('input', () => { $('delete-submit').disabled = !emailMatches(); });
document.querySelectorAll('[data-close]').forEach((b) => b.addEventListener('click', () => b.closest('dialog').close()));

let searchTimer;
$('search').addEventListener('input', (e) => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    state.search = e.target.value;
    render();
  }, 150);
});

if (state.token) {
  start().catch((e) => {
    if (!handleAuthError(e)) logout(e.message);
  });
} else {
  logout();
}
