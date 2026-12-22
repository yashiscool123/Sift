(() => {
  const RECENT_LIMIT = 5;

  function byId(id) {
    return document.getElementById(id);
  }

  function setText(id, text) {
    const el = byId(id);
    if (el) el.textContent = text;
  }

  function setLink(id, href) {
    const el = byId(id);
    if (!el || !href) return;
    if (/^https:\/\//i.test(href) || href.startsWith('/')) el.href = href;
  }

  function setNote(text) {
    const el = byId('download-note');
    if (el) el.textContent = text;
  }

  async function getJson(url) {
    const response = await fetch(url, { headers: { Accept: 'application/json' } });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    return response.json();
  }

  function safeGithubUrl(url) {
    return typeof url === 'string' && /^https:\/\/github\.com\/yashiscool123\/Sift\//i.test(url)
      ? url
      : 'https://github.com/yashiscool123/Sift/releases';
  }

  function pickStableRelease(releases) {
    if (!Array.isArray(releases)) return null;
    return releases.find((release) =>
      release && !release.draft && !release.prerelease && /^v\d+\.\d+/.test(release.tag_name || '') &&
      (release.assets || []).some((asset) => /\.apk$/i.test(asset.name || '')))
      || releases.find((release) =>
        release && !release.draft && (release.assets || []).some((asset) => /\.apk$/i.test(asset.name || '')))
      || null;
  }

  function pickApk(assets, prefix) {
    if (!Array.isArray(assets)) return null;
    const matches = assets.filter((asset) => {
      const name = String(asset && asset.name || '');
      const lower = name.toLowerCase();
      return lower.startsWith(prefix.toLowerCase()) && lower.endsWith('.apk') &&
        !lower.includes('-debug') && !lower.includes('-unsigned') && !lower.includes('-fdroid-');
    });
    return matches.find((asset) => /universal/i.test(asset.name))
      || matches.find((asset) => /arm64-v8a/i.test(asset.name))
      || matches[0] || null;
  }

  function formatDate(value) {
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return '';
    return date.toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' });
  }

  function renderReleases(releases) {
    const list = byId('recent-releases');
    if (!list) return;
    const candidates = (Array.isArray(releases) ? releases : []).filter((release) => {
      const tag = String(release && release.tag_name || '');
      return release && !release.draft && /^[vV]|^beta-|^pre-|^nightly/i.test(tag) &&
        (release.assets || []).some((asset) => /\.(apk|aab)$/i.test(asset.name || ''));
    }).slice(0, RECENT_LIMIT);
    list.textContent = '';
    if (candidates.length === 0) {
      const item = document.createElement('li');
      item.className = 'muted';
      item.textContent = 'No releases loaded. Open GitHub to see all releases.';
      list.appendChild(item);
      return;
    }
    for (const release of candidates) {
      const item = document.createElement('li');
      const link = document.createElement('a');
      link.href = safeGithubUrl(release.html_url);
      link.target = '_blank';
      link.rel = 'noopener noreferrer';
      const title = document.createElement('strong');
      title.textContent = `${release.name || release.tag_name} (${release.tag_name})`;
      const meta = document.createElement('span');
      meta.textContent = formatDate(release.published_at) || 'Release';
      link.append(title, meta);
      item.appendChild(link);
      list.appendChild(item);
    }
  }

  async function loadAndroid() {
    const releases = await getJson('/api/updates/android');
    const stable = pickStableRelease(releases);
    if (!stable) throw new Error('No release with an APK was found.');
    const version = stable.tag_name.replace(/^v/i, '');
    setText('android-version', stable.tag_name);
    setText('tv-version', stable.tag_name);
    setLink('android-release', safeGithubUrl(stable.html_url));
    setLink('tv-release', safeGithubUrl(stable.html_url));

    const phone = pickApk(stable.assets, 'Sift_');
    if (phone) setLink('android-download', phone.browser_download_url);
    const tv = pickApk(stable.assets, 'SiftTV_');
    if (tv) setLink('tv-download', tv.browser_download_url);
    else setText('tv-version', `${version} (see releases)`);
    renderReleases(releases);
    return version;
  }

  async function loadWindows() {
    const feed = await getJson('/api/updates/windows');
    const stable = feed && feed.channels && feed.channels.stable;
    if (!stable) throw new Error('No stable Windows release was found.');
    setText('windows-version', stable.tag || stable.version);
    setLink('windows-download', stable.installerUrl);
    setLink('windows-release', safeGithubUrl(stable.pageUrl));
  }

  async function init() {
    const results = await Promise.allSettled([loadAndroid(), loadWindows()]);
    const notes = [];
    results.forEach((result, index) => {
      if (result.status === 'rejected') {
        notes.push(index === 0 ? 'Android versions could not load. Use the GitHub releases link.' : 'Windows version could not load. Use the GitHub releases link.');
      }
    });
    if (notes.length > 0) {
      setNote(notes.join(' '));
      if (results[0].status === 'rejected') {
        setText('android-version', 'see releases');
        setText('tv-version', 'see releases');
        const list = byId('recent-releases');
        if (list) {
          list.textContent = '';
          const item = document.createElement('li');
          item.className = 'muted';
          item.textContent = 'Could not load recent releases. Open GitHub to see all releases.';
          list.appendChild(item);
        }
      }
      if (results[1].status === 'rejected') setText('windows-version', 'see releases');
    } else {
      setNote('Versions on this page come from the live update feeds.');
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
