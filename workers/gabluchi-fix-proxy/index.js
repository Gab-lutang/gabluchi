// GabLuchi fix proxy — serves lua.tools fix zips to licensed GabLuchi clients.
// The lua.tools session NEVER leaves this worker.
// Secrets (wrangler secret put): LT_REFRESH_TOKEN, LT_ANON_KEY, DISCORD_WEBHOOK (optional)
// Binding: KV (namespace)
// Vars:    DAILY_LIMIT (optional, default 50)

const LUA_API = 'https://lua.tools';
const GOTRUE = 'https://db.lua.tools/auth/v1/token';
// The license store lives on OnRender, not Cloudflare. We hit it directly instead of
// chaining through the keychecker worker (which only proxies here anyway) — one less
// hop that can cold-start-time-out and misreport a valid license as bad.
const ACCOUNT_API = 'https://gabluchi-backend.onrender.com';
const LICENSE_CACHE_TTL = 300; // seconds to trust a validated license before re-checking OnRender

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (req.method === 'OPTIONS') {
      return new Response(null, {
        status: 204,
        headers: {
          'Access-Control-Allow-Origin': '*',
          'Access-Control-Allow-Headers': 'X-GabLuchi-License',
          'Access-Control-Allow-Methods': 'GET, OPTIONS',
        },
      });
    }
    if (url.pathname !== '/fix') return json({ error: 'not-found' }, 404);

    // 1) license gate — OnRender is the source of truth. Result is cached in KV for a few
    // minutes so a cold OnRender can't stall every download; a cold miss just re-checks once.
    const lic = req.headers.get('X-GabLuchi-License');
    if (!lic) return json({ error: 'no-license' }, 401);
    if (!(await licenseValid(env, lic))) return json({ error: 'bad-license' }, 401);

    // 2) per-license daily meter
    const day = new Date().toISOString().slice(0, 10).replace(/-/g, '');
    const meterKey = `DL:${lic}:${day}`;
    const used = parseInt((await env.KV.get(meterKey)) || '0', 10);
    const limit = parseInt(env.DAILY_LIMIT || '50', 10);
    if (used >= limit) return json({ error: 'daily-limit', used, limit }, 429);
    await env.KV.put(meterKey, String(used + 1), { expirationTtl: 172800 });

    // 3) session in KV, auto-refresh with rotation persisted
    let session = null;
    try { session = JSON.parse((await env.KV.get('LT_SESSION')) || 'null'); } catch {}
    if (!session) {
      await ping(env, 'no-session-in-kv', '');
      return json({ error: 'upstream-auth' }, 502);
    }
    if (Date.now() > new Date(session.expires_at).getTime() - 300000) {
      const refreshed = await refresh(env, session.refresh_token);
      if (!refreshed) {
        await ping(env, 'refresh-failed', 'GoTrue rejected the refresh token');
        return json({ error: 'upstream-auth' }, 502);
      }
      session = refreshed;
    }

    // 4) mint the R2 link
    const id = url.searchParams.get('id') || url.searchParams.get('fix') || '';
    const slot = url.searchParams.get('slot') || 'fix';
    if (!/^[\w:.-]{10,120}$/.test(id) || !/^(fix|manifest)$/.test(slot)) {
      return json({ error: 'bad-params' }, 400);
    }

    let dl = await mint(env, session, id, slot);
    if (dl && dl.status === 401) {
      const refreshed = await refresh(env, session.refresh_token);
      if (refreshed) {
        session = refreshed;
        dl = await mint(env, session, id, slot);
      }
    }
    if (!dl || !dl.ok) {
      await ping(env, 'upstream-failed', dl ? `HTTP ${dl.status}` : 'fetch threw');
      return json({ error: 'upstream' }, 502);
    }
    const body = await dl.json().catch(() => ({}));
    if (!body.url) return json({ error: 'no-url' }, 502);

    // presigned link expires in 120s — the client follows it immediately
    return Response.redirect(body.url, 302);
  },
};

async function licenseValid(env, lic) {
  const cacheKey = `LIC:${lic}`;
  try {
    if ((await env.KV.get(cacheKey)) === '1') return true;
  } catch {}
  let res = null;
  try {
    res = await fetch(`${ACCOUNT_API}/account?token=${encodeURIComponent(lic)}`);
  } catch (e) {
    console.error('[fix-proxy] license check fetch threw:', e && e.message);
    return false;
  }
  console.error(`[fix-proxy] OnRender /account -> HTTP ${res.status}`);
  if (res.status !== 200) return false;
  try { await env.KV.put(cacheKey, '1', { expirationTtl: LICENSE_CACHE_TTL }); } catch {}
  return true;
}

async function mint(env, session, id, slot) {
  return fetch(`${LUA_API}/api/denuvo/download?fix=${encodeURIComponent(id)}&slot=${encodeURIComponent(slot)}`, {
    headers: {
      Authorization: `Bearer ${session.access_token}`,
      apikey: env.LT_ANON_KEY,
      'User-Agent': 'Mozilla/5.0',
    },
  });
}

async function refresh(env, refreshToken) {
  try {
    const res = await fetch(`${GOTRUE}?grant_type=refresh_token`, {
      method: 'POST',
      headers: { apikey: env.LT_ANON_KEY, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refresh_token: refreshToken }),
    });
    if (!res.ok) return null;
    const tokens = await res.json();
    const pair = {
      access_token: tokens.access_token,
      refresh_token: tokens.refresh_token,
      expires_at: new Date(Date.now() + (tokens.expires_in || 3600) * 1000).toISOString(),
    };
    await env.KV.put('LT_SESSION', JSON.stringify(pair));
    return pair;
  } catch {
    return null;
  }
}

async function ping(env, what, detail) {
  if (!env.DISCORD_WEBHOOK) return;
  try {
    await fetch(env.DISCORD_WEBHOOK, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ content: `gabluchi-fix-proxy \`${what}\` ${detail}` }),
    });
  } catch {}
}

function json(body, status) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json', 'Access-Control-Allow-Origin': '*' },
  });
}
