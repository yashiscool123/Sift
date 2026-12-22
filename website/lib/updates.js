const REPO = (process.env.GITHUB_REPO || 'yashiscool123/Sift').replace(/^\/+|\/+$/g, '');
const DEFAULT_SITE_URL = (process.env.SITE_URL || 'https://sift-updates.vercel.app').replace(/\/+$/, '');
const GITHUB_API = 'https://api.github.com';
const CACHE_MS = 2 * 60 * 1000;
const WINDOWS_CHANNELS = ['stable', 'beta', 'nightly'];
const SAFE_TAG = /^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$/;
const SAFE_ASSET = /^[A-Za-z0-9][A-Za-z0-9._+-]{0,179}$/;

const cache = globalThis.__siftUpdatesCache || (globalThis.__siftUpdatesCache = { releases: {}, raw: {} });

function githubHeaders() {
  const headers = {
    'User-Agent': 'Sift-Website',
    Accept: 'application/vnd.github+json',
  };
  if (process.env.GITHUB_TOKEN) headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
  return headers;
}

async function fetchJson(url, headers = {}) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 9000);
  try {
    const response = await fetch(url, { headers, signal: controller.signal });
    if (!response.ok) {
      const body = await response.text().catch(() => '');
      throw new Error(`HTTP ${response.status}${body ? ': ' + body.replace(/\s+/g, ' ').slice(0, 120) : ''}`);
    }
    return await response.json();
  } finally {
    clearTimeout(timer);
  }
}

async function getCachedJson(key, url, headers, useStaleOnError = true) {
  const hit = cache.raw[key];
  if (hit && Date.now() - hit.at < CACHE_MS) return hit.data;
  try {
    const data = await fetchJson(url, headers);
    cache.raw[key] = { at: Date.now(), data };
    return data;
  } catch (error) {
    if (useStaleOnError && hit) return hit.data;
    throw error;
  }
}

async function getReleases(perPage = 50) {
  const key = `releases:${perPage}`;
  const hit = cache.releases[key];
  if (hit && Date.now() - hit.at < CACHE_MS) return hit.data;
  try {
    const data = await fetchJson(`${GITHUB_API}/repos/${REPO}/releases?per_page=${perPage}`, githubHeaders());
    if (!Array.isArray(data)) throw new Error('Unexpected GitHub releases response.');
    cache.releases[key] = { at: Date.now(), data };
    return data;
  } catch (error) {
    if (hit) return hit.data;
    throw error;
  }
}

function getRawWindowsFeed() {
  return getCachedJson('windows-feed', `https://raw.githubusercontent.com/${REPO}/main/windows-update.json`, { 'User-Agent': 'Sift-Website' });
}

function getStoreConfig() {
  return getCachedJson('store-config', `https://raw.githubusercontent.com/${REPO}/main/update-config.json`, { 'User-Agent': 'Sift-Website' }, false);
}

function firstHeader(value) {
  if (Array.isArray(value)) return String(value[0] || '').split(',')[0].trim();
  return String(value || '').split(',')[0].trim();
}

function siteOrigin(req) {
  const host = firstHeader(req.headers['x-forwarded-host']) || firstHeader(req.headers.host);
  const protoHeader = firstHeader(req.headers['x-forwarded-proto']);
  if (host && /^[a-z0-9.\-:[\]]+$/i.test(host)) {
    const local = /^(localhost|127\.0\.0\.1)(:\d+)?$/i.test(host);
    const proto = protoHeader === 'http' || protoHeader === 'https' ? protoHeader : (local ? 'http' : 'https');
    return `${proto}://${host}`;
  }
  return DEFAULT_SITE_URL;
}

function downloadUrl(origin, platform, tag, asset) {
  return `${origin}/api/download/${platform}?tag=${encodeURIComponent(tag)}&asset=${encodeURIComponent(asset)}`;
}

function releaseDownloadLocation(tag, asset) {
  return `https://github.com/${REPO}/releases/download/${encodeURIComponent(tag)}/${encodeURIComponent(asset)}`;
}

function normalizeSha(value) {
  const text = String(value || '').trim().replace(/^sha256:/i, '').toLowerCase();
  return /^[a-f0-9]{64}$/.test(text) ? text : '';
}

function parseVersion(text) {
  const match = String(text || '').match(/\d+(?:\.\d+)*/);
  return match ? match[0].split('.').map((part) => Number(part)) : null;
}

function compareVersions(a, b) {
  if (!a && !b) return 0;
  if (!a) return -1;
  if (!b) return 1;
  const length = Math.max(a.length, b.length);
  for (let i = 0; i < length; i += 1) {
    const left = a[i] || 0;
    const right = b[i] || 0;
    if (left !== right) return left > right ? 1 : -1;
  }
  return 0;
}

function installerNameFromUrl(rawUrl) {
  if (!rawUrl) return '';
  try {
    const name = new URL(rawUrl).pathname.split('/').pop() || '';
    return decodeURIComponent(name);
  } catch {
    return '';
  }
}

function normalizeFeedEntry(entry, origin) {
  if (!entry || typeof entry !== 'object') return null;
  const version = String(entry.version || '');
  const tag = String(entry.tag || '');
  const rawInstallerUrl = String(entry.installerUrl || '');
  const installerName = String(entry.installerName || '') || installerNameFromUrl(rawInstallerUrl);
  const installerUrl = tag && installerName
    ? downloadUrl(origin, 'windows', tag, installerName)
    : rawInstallerUrl;
  return {
    version,
    tag,
    name: String(entry.name || (version ? `Sift ${version}` : 'Sift')),
    pageUrl: String(entry.pageUrl || entry.htmlUrl || ''),
    installerName,
    installerUrl,
    sha256: normalizeSha(entry.sha256),
  };
}

function windowsChannel(tag, prerelease) {
  const lower = String(tag || '').toLowerCase();
  if (lower.startsWith('nightly')) return 'nightly';
  if (prerelease || /(^|[-._])(alpha|beta|pre|rc)([-._]|$)/.test(lower)) return 'beta';
  return 'stable';
}

function windowsEntryFromRelease(release, origin) {
  if (!release || release.draft) return null;
  const tag = String(release.tag_name || '');
  const match = tag.match(/^win-(\d+(?:\.\d+)*)/i);
  if (!match) return null;
  const version = match[1];
  const assets = Array.isArray(release.assets) ? release.assets : [];
  const installers = assets.filter((asset) => /\.(exe|msi)$/i.test(String(asset && asset.name || '')));
  const preferred = installers.find((asset) => String(asset.name).toLowerCase() === `siftsetup-${version}.exe`);
  const asset = preferred || installers[0];
  if (!asset) return null;
  return {
    channel: windowsChannel(tag, !!release.prerelease),
    entry: {
      version,
      tag,
      name: String(release.name || `Sift ${version}`),
      pageUrl: String(release.html_url || ''),
      installerName: String(asset.name),
      installerUrl: downloadUrl(origin, 'windows', tag, String(asset.name)),
      sha256: normalizeSha(asset.digest),
    },
  };
}

async function getWindowsFeed(origin) {
  let feedChannels = {};
  let releaseChannels = {};
  const errors = [];

  try {
    const raw = await getRawWindowsFeed();
    const rawChannels = raw && typeof raw.channels === 'object' && raw.channels ? raw.channels : {};
    for (const [name, entry] of Object.entries(rawChannels)) {
      const channel = String(name).toLowerCase();
      if (!WINDOWS_CHANNELS.includes(channel)) continue;
      const normalized = normalizeFeedEntry(entry, origin);
      if (normalized) feedChannels[channel] = normalized;
    }
  } catch (error) {
    errors.push(`windows-update.json: ${error.message}`);
  }

  try {
    const releases = await getReleases(50);
    for (const release of releases) {
      const built = windowsEntryFromRelease(release, origin);
      if (!built) continue;
      const existing = releaseChannels[built.channel];
      if (!existing || compareVersions(parseVersion(built.entry.version), parseVersion(existing.version)) > 0) {
        releaseChannels[built.channel] = built.entry;
      }
    }
  } catch (error) {
    errors.push(`GitHub releases: ${error.message}`);
  }

  const channels = {};
  for (const channel of WINDOWS_CHANNELS) {
    const feedEntry = feedChannels[channel];
    const releaseEntry = releaseChannels[channel];
    let chosen = null;
    if (feedEntry && releaseEntry) {
      const cmp = compareVersions(parseVersion(feedEntry.version), parseVersion(releaseEntry.version));
      chosen = cmp >= 0 ? feedEntry : releaseEntry;
      if (chosen === releaseEntry && !chosen.sha256 && feedEntry.tag === releaseEntry.tag) {
        chosen = { ...chosen, sha256: feedEntry.sha256 };
      }
    } else {
      chosen = feedEntry || releaseEntry;
    }
    if (chosen) channels[channel] = chosen;
  }

  if (Object.keys(channels).length === 0) {
    throw new Error(`No Windows update data is available. ${errors.join(' | ')}`.trim());
  }
  return { schema: 1, updatedUtc: new Date().toISOString(), channels };
}

async function getAndroidReleases(origin) {
  const releases = await getReleases(50);
  return releases.filter((release) => release && !release.draft).map((release) => ({
    tag_name: String(release.tag_name || ''),
    name: String(release.name || release.tag_name || ''),
    body: String(release.body || ''),
    draft: false,
    prerelease: !!release.prerelease,
    published_at: String(release.published_at || ''),
    html_url: String(release.html_url || ''),
    assets: (Array.isArray(release.assets) ? release.assets : []).map((asset) => {
      const name = String(asset && asset.name || '');
      const apk = /\.apk$/i.test(name);
      return {
        name,
        size: Number(asset && asset.size) || 0,
        content_type: String(asset && asset.content_type || ''),
        browser_download_url: apk
          ? downloadUrl(origin, 'android', String(release.tag_name || ''), name)
          : String(asset && asset.browser_download_url || ''),
        digest: asset && asset.digest ? String(asset.digest) : null,
      };
    }),
  }));
}

function sendJson(res, status, body, cacheControl = 'public, s-maxage=300, stale-while-revalidate=600') {
  res.statusCode = status;
  res.setHeader('Content-Type', 'application/json; charset=utf-8');
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Cache-Control', cacheControl);
  res.end(JSON.stringify(body, null, 2));
}

function requireGet(req, res) {
  if (req.method === 'GET' || req.method === 'HEAD') return true;
  res.setHeader('Allow', 'GET, HEAD');
  sendJson(res, 405, { error: 'Method not allowed. Use GET.' }, 'no-store');
  return false;
}

module.exports = {
  REPO,
  SAFE_TAG,
  SAFE_ASSET,
  compareVersions,
  downloadUrl,
  getAndroidReleases,
  getReleases,
  getStoreConfig,
  getWindowsFeed,
  normalizeSha,
  parseVersion,
  releaseDownloadLocation,
  requireGet,
  sendJson,
  siteOrigin,
};
