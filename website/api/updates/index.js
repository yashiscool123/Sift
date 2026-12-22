const { getAndroidReleases, getWindowsFeed, requireGet, sendJson, siteOrigin } = require('../../lib/updates');

function latestAndroid(releases) {
  const stable = releases.find((release) =>
    !release.prerelease && /^v\d+\.\d+/.test(release.tag_name) && release.assets.some((asset) => /\.apk$/i.test(asset.name)));
  const pick = stable || releases.find((release) => release.assets.some((asset) => /\.apk$/i.test(asset.name)));
  if (!pick) return null;
  return {
    tag: pick.tag_name,
    name: pick.name,
    publishedAt: pick.published_at,
    pageUrl: pick.html_url,
    assets: pick.assets.filter((asset) => /\.apk$/i.test(asset.name)).map((asset) => ({ name: asset.name, size: asset.size })),
  };
}

module.exports = async function handler(req, res) {
  if (!requireGet(req, res)) return;
  const origin = siteOrigin(req);
  const [windowsResult, androidResult] = await Promise.allSettled([
    getWindowsFeed(origin),
    getAndroidReleases(origin),
  ]);
  sendJson(res, 200, {
    name: 'Sift updates',
    updatedUtc: new Date().toISOString(),
    endpoints: {
      android: `${origin}/api/updates/android`,
      windows: `${origin}/api/updates/windows`,
      store: `${origin}/api/updates/store`,
    },
    windows: windowsResult.status === 'fulfilled'
      ? { channels: windowsResult.value.channels }
      : { error: windowsResult.reason.message },
    android: androidResult.status === 'fulfilled'
      ? { latest: latestAndroid(androidResult.value) }
      : { error: androidResult.reason.message },
  });
};
