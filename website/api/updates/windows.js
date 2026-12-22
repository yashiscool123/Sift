const { getWindowsFeed, requireGet, sendJson, siteOrigin } = require('../../lib/updates');

module.exports = async function handler(req, res) {
  if (!requireGet(req, res)) return;
  try {
    const feed = await getWindowsFeed(siteOrigin(req));
    sendJson(res, 200, feed);
  } catch (error) {
    sendJson(res, 502, { error: 'Could not load the Windows update feed.', message: error.message }, 'no-store');
  }
};
