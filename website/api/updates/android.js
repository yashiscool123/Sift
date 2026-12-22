const { getAndroidReleases, requireGet, sendJson, siteOrigin } = require('../../lib/updates');

module.exports = async function handler(req, res) {
  if (!requireGet(req, res)) return;
  try {
    const releases = await getAndroidReleases(siteOrigin(req));
    sendJson(res, 200, releases);
  } catch (error) {
    sendJson(res, 502, { error: 'Could not load Android releases.', message: error.message }, 'no-store');
  }
};
