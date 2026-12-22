const { SAFE_ASSET, SAFE_TAG, releaseDownloadLocation, requireGet, sendJson } = require('../../lib/updates');

module.exports = async function handler(req, res) {
  if (!requireGet(req, res)) return;
  const url = new URL(req.url, 'http://localhost');
  const tag = url.searchParams.get('tag') || '';
  const asset = url.searchParams.get('asset') || '';
  if (!SAFE_TAG.test(tag) || !SAFE_ASSET.test(asset) || !/\.(exe|msi)$/i.test(asset)) {
    sendJson(res, 400, { error: 'Enter a valid release tag and Windows installer file name.' }, 'no-store');
    return;
  }
  res.statusCode = 302;
  res.setHeader('Location', releaseDownloadLocation(tag, asset));
  res.setHeader('Cache-Control', 'public, max-age=300');
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.end();
};
