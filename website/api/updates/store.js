const { getStoreConfig, requireGet, sendJson } = require('../../lib/updates');

module.exports = async function handler(req, res) {
  if (!requireGet(req, res)) return;
  try {
    const config = await getStoreConfig();
    sendJson(res, 200, config);
  } catch (error) {
    sendJson(res, 502, { error: 'Could not load the store update configuration.', message: error.message }, 'no-store');
  }
};
