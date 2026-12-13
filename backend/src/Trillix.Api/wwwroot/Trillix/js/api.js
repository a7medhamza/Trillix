const TOKEN_KEY = 'trillix_admin_token';
const REFRESH_KEY = 'trillix_admin_refresh';

/** App routes resolve relative to <base href="/Trillix/administration/"> on admin pages. */
const LOGIN_PAGE = 'login.html';

const ENDPOINTS = {
  login: '/api/admin/auth/login',
  logout: '/api/admin/auth/logout',
  products: '/api/admin/products',
  product: (id) => `/api/admin/products/${id}`,
  productInventory: (id) => `/api/admin/products/${id}/inventory`,
  productImages: (id) => `/api/admin/products/${id}/images`,
};

function getToken() {
  return sessionStorage.getItem(TOKEN_KEY);
}

function setSessionTokens(accessToken, refreshToken) {
  sessionStorage.setItem(TOKEN_KEY, accessToken);
  if (refreshToken) sessionStorage.setItem(REFRESH_KEY, refreshToken);
}

function clearAuth() {
  sessionStorage.removeItem(TOKEN_KEY);
  sessionStorage.removeItem(REFRESH_KEY);
}

function redirectToLogin() {
  location.href = LOGIN_PAGE;
}

function requireAuth() {
  if (!getToken()) redirectToLogin();
}

async function api(path, options = {}) {
  const headers = new Headers(options.headers || {});
  if (
    options.body &&
    typeof options.body === 'string' &&
    !headers.has('Content-Type')
  ) {
    headers.set('Content-Type', 'application/json');
  }
  const token = getToken();
  if (token) headers.set('Authorization', 'Bearer ' + token);

  const res = await fetch(path, { ...options, headers });

  if (res.status === 401) {
    clearAuth();
    redirectToLogin();
    throw { status: 401, body: 'Unauthorized' };
  }

  const text = await res.text();
  let body = null;
  if (text) {
    try {
      body = JSON.parse(text);
    } catch {
      body = text;
    }
  }

  if (!res.ok) throw { status: res.status, body: problemText(body) };
  return body;
}

/** Errors arrive as ProblemDetails; pages show this text: the detail, else the validation messages. */
function problemText(body) {
  if (!body || typeof body !== 'object') return body;
  if (body.status === 403) return "You don't have permission to do this.";
  if (body.detail) return body.detail;
  if (body.errors) return Object.values(body.errors).flat().join(' ');
  return body.title;
}

async function apiForm(path, formData) {
  const headers = new Headers();
  const token = getToken();
  if (token) headers.set('Authorization', 'Bearer ' + token);

  const res = await fetch(path, { method: 'POST', headers, body: formData });

  if (res.status === 401) {
    clearAuth();
    redirectToLogin();
    throw { status: 401, body: 'Unauthorized' };
  }

  const text = await res.text();
  let body = null;
  if (text) {
    try {
      body = JSON.parse(text);
    } catch {
      body = text;
    }
  }

  if (!res.ok) throw { status: res.status, body: problemText(body) };
  return body;
}
