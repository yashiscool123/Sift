/* BlockAds Windows UI simulation — local only, no network calls */
'use strict';

const ICONS = {
  home: '<path d="M3 10.7 12 3.4l9 7.3V21h-6.2v-6H9.2v6H3z"/>',
  shield: '<path d="M12 3 4.7 5.8v5.7c0 4.3 3 7.7 7.3 9.4 4.3-1.7 7.3-5.1 7.3-9.4V5.8z"/>',
  flame: '<path d="M12.2 2.8c1.3 3.2 5.2 5.4 5.2 9.9a5.4 5.4 0 0 1-10.8 0c0-1.7.7-3 1.7-4.3.2 1.2.8 2 1.8 2.5-.2-2.9.6-5.8 2.1-8.1z"/>',
  crown: '<path d="M3 8.2 7.7 12 12 5l4.3 7L21 8.2 19 18H5z"/>',
  gear: '<circle cx="12" cy="12" r="3.2"/><path d="M19.4 15a1.7 1.7 0 0 0 .34 1.87l.06.06-2.83 2.83-.06-.06a1.7 1.7 0 0 0-1.87-.34 1.7 1.7 0 0 0-1.04 1.56V21h-4v-.08A1.7 1.7 0 0 0 8.96 19.4a1.7 1.7 0 0 0-1.87.34l-.06.06-2.83-2.83.06-.06A1.7 1.7 0 0 0 4.6 15 1.7 1.7 0 0 0 3.08 14H3v-4h.08A1.7 1.7 0 0 0 4.6 9a1.7 1.7 0 0 0-.34-1.87l-.06-.06 2.83-2.83.06.06A1.7 1.7 0 0 0 9 4.6h.02A1.7 1.7 0 0 0 10 3.08V3h4v.08A1.7 1.7 0 0 0 15.04 4.6a1.7 1.7 0 0 0 1.87-.34l.06-.06 2.83 2.83-.06.06A1.7 1.7 0 0 0 19.4 9v.02A1.7 1.7 0 0 0 20.92 10H21v4h-.08A1.7 1.7 0 0 0 19.4 15z"/>',
  adblock: '<rect x="4" y="3" width="16" height="18" rx="3"/><path d="M8 16 16 8"/><path d="M8.2 8.2h.01M15.8 15.8h.01"/>',
  telegram: '<path d="M21 3.5 3.4 10.3c-1.1.4-1.1 1.1-.2 1.4l4.5 1.4 1.7 5.2c.2.6.4.8.8.8.4 0 .6-.2.9-.5l2.2-2.1 4.5 3.3c.8.4 1.4.2 1.6-.8l3-14c.3-1.2-.5-1.9-1.4-1.5Z"/>',
  globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.6 2.5 4 5.5 4 9s-1.4 6.5-4 9c-2.6-2.5-4-5.5-4-9s1.4-6.5 4-9Z"/>',
  stats: '<path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/>',
  logs: '<path d="M5 4h14v16H5zM8.5 8.5h7M8.5 12h7M8.5 15.5h4.5"/>',
  edit: '<path d="M4 20h4l11-11-4-4L4 16zM14 5l4 4"/>',
  back: '<path d="M20 12H4M11 5l-7 7 7 7"/>',
  close: '<path d="M6 6l12 12M18 6 6 18"/>',
  check: '<path d="M4.5 12.5 9.5 17.5 20 6.5"/>',
  star: '<path d="m12 3 2.8 5.8 6.2.9-4.5 4.4 1.1 6.2L12 17.4 6.4 20.3l1.1-6.2L3 9.7l6.2-.9z"/>',
  search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-4-4"/>',
  more: '<circle cx="12" cy="5" r="1.4" fill="currentColor" stroke="none"/><circle cx="12" cy="12" r="1.4" fill="currentColor" stroke="none"/><circle cx="12" cy="19" r="1.4" fill="currentColor" stroke="none"/>',
  refresh: '<path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/>',
  wifi: '<path d="M2.5 8.5a14 14 0 0 1 19 0M6 12.2a8.6 8.6 0 0 1 12 0M9.4 15.8a3.8 3.8 0 0 1 5.2 0"/><circle cx="12" cy="19.4" r="1" fill="currentColor" stroke="none"/>',
  cell: '<path d="M4 20V14M9 20V9M14 20V5M19 20V2"/>',
  clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.2 2"/>',
  external: '<path d="M14 4h6v6M20 4l-9 9M18 13v6H5V6h6"/>',
  open: '<path d="M4 20h16V4h-6M14 10l6-6M20 4h-5"/>',
  bell: '<path d="M6 17h12l-1.4-2V10a4.6 4.6 0 0 0-9.2 0v5zM10 20a2 2 0 0 0 4 0"/>',
  chip: '<rect x="6" y="6" width="12" height="12" rx="2"/><path d="M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/><rect x="9.5" y="9.5" width="5" height="5" rx="1"/>',
  speed: '<path d="M4 18a9 9 0 1 1 16 0"/><path d="m12 14 4.5-4.5M12 14h.01"/>',
  pause: '<path d="M8 5v14M16 5v14"/>',
  play: '<path d="M7 4v16l13-8z"/>',
  palette: '<path d="M12 3a9 9 0 1 0 0 18c1.4 0 2-.8 2-1.8 0-1.2-.8-1.7-.8-2.7 0-1 .8-1.5 2-1.5H17a4 4 0 0 0 4-4c0-4.4-4-8-9-8Z"/><circle cx="7.5" cy="11.5" r="1" fill="currentColor" stroke="none"/><circle cx="10" cy="7.5" r="1" fill="currentColor" stroke="none"/><circle cx="15" cy="8" r="1" fill="currentColor" stroke="none"/>',
  translate: '<path d="M4 5h9M8.5 3v2M6 5c.6 3.3 2.7 5.8 5.8 7M11 5c-.7 3.5-2.8 6.3-6.5 8.5M13 20l4-10 4 10M14.5 16.5h5"/>',
  notifications: '<path d="M6 17h12l-1.4-2V10a4.6 4.6 0 0 0-9.2 0v5zM10 20a2 2 0 0 0 4 0"/>',
  lock: '<rect x="5" y="10" width="14" height="10" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/>',
  export: '<path d="M12 16V4M7 9l5-5 5 5M4 20h16"/>',
  import: '<path d="M12 4v12M7 11l5 5 5-5M4 20h16"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5h.01"/>',
  update: '<path d="M20 12a8 8 0 0 1-14.5 4.6M4 12a8 8 0 0 1 14.5-4.6M20 5v5h-5M4 19v-5h5"/>',
  group: '<circle cx="9" cy="8" r="3"/><path d="M3 20a6 6 0 0 1 12 0M16 5a3 3 0 0 1 0 6M17 20a6 6 0 0 0-2-4.5"/>',
  phone: '<rect x="7" y="2.5" width="10" height="19" rx="2"/><path d="M11 18.5h2"/>',
  router: '<rect x="3" y="12" width="18" height="7" rx="2"/><path d="M7 15.5h.01M11 15.5h.01M7 12V8M17 12V8M9 6l3-3 3 3"/>',
  lan: '<circle cx="12" cy="12" r="2.5"/><path d="M4 5h5v4H4zM15 5h5v4h-5zM4 15h5v4H4zM15 15h5v4h-5zM9 7h1.5M13.5 7H15M9 17h1.5M13.5 17H15M6.5 9v1.5M17.5 9v1.5M6.5 15v-1.5M17.5 15v-1.5"/>',
  bug: '<path d="M8 9a4 4 0 0 1 8 0v6a4 4 0 0 1-8 0zM4 12h4M16 12h4M5 7l3 2M19 7l-3 2M5 17l3-2M19 17l-3-2"/>',
  file: '<path d="M6 3h8l4 4v14H6zM14 3v4h4"/>',
  database: '<ellipse cx="12" cy="5.5" rx="7" ry="2.8"/><path d="M5 5.5v6c0 1.5 3.1 2.8 7 2.8s7-1.3 7-2.8v-6M5 11.5v6c0 1.5 3.1 2.8 7 2.8s7-1.3 7-2.8v-6"/>',
  bolt: '<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>',
  key: '<circle cx="8" cy="15" r="4"/><path d="m11 12 9-9M16 7l3 3M14 9l2 2"/>',
  book: '<path d="M4 5a2 2 0 0 1 2-2h13v17H6a2 2 0 0 0-2 2zM4 19V5M8 7h7M8 11h5"/>',
  shieldcheck: '<path d="M12 3 4.7 5.8v5.7c0 4.3 3 7.7 7.3 9.4 4.3-1.7 7.3-5.1 7.3-9.4V5.8z"/><path d="m8.5 12 2.4 2.4 4.6-4.8"/>',
  power: '<path d="M12 3v9M6.3 6.8a8 8 0 1 0 11.4 0"/>',
  filter: '<path d="M3 5h18l-7 8v6l-4 2v-8z"/>',
  download: '<path d="M12 3v12M7 11l5 5 5-5M4 20h16"/>',
  upload: '<path d="M12 16V4M7 9l5-5 5 5M4 20h16"/>',
  block: '<circle cx="12" cy="12" r="9"/><path d="m6 6 12 12"/>',
  percent: '<path d="M19 5 5 19"/><circle cx="7.5" cy="7.5" r="2"/><circle cx="16.5" cy="16.5" r="2"/>',
  eye: '<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z"/><circle cx="12" cy="12" r="3"/>',
  pulse: '<path d="M3 12h4l2.5-7 4 14 2.5-7h5"/>',
  searchgear: '<circle cx="11" cy="11" r="6.5"/><path d="m20 20-4-4M11 8v6M8 11h6"/>',
  playcircle: '<circle cx="12" cy="12" r="9"/><path d="m10 8 6 4-6 4z" fill="currentColor" stroke="none"/>',
  volume: '<path d="M4 9v6h4l5 4V5L8 9zM16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12"/>',
  menu: '<path d="M4 7h16M4 12h16M4 17h16"/>',
  homefill: '<path d="M3 10.7 12 3.4l9 7.3V21h-6.2v-6H9.2v6H3z" fill="currentColor" stroke="none"/>',
  add: '<path d="M12 5v14M5 12h14"/>',
  chevronRight: '<path d="m9 5 7 7-7 7"/>',
  chevronDown: '<path d="m5 9 7 7 7-7"/>',
  monitor: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>'
};
function icon(name, extra = '') {
  const p = ICONS[name] || ICONS.info;
  return `<svg class="${extra}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${p}</svg>`;
}
const $ = (s, r = document) => r.querySelector(s);
const esc = (s) => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
let toastTimer = null;
function toast(msg) {
  const t = $('#toast'); if (!t) return;
  t.textContent = msg; t.classList.add('show');
  clearTimeout(toastTimer); toastTimer = setTimeout(() => t.classList.remove('show'), 2400);
}

const DEFAULT_FILTERS = [
  { id: 'easyprivacy', name: 'EasyPrivacy', desc: 'Blocks tracking scripts and privacy-invasive trackers', rules: '43.7K rules', total: '51.7K', updated: '19/12 11:56', url: 'https://filter.pwhs.app/easyprivacy.zip?v=1797542804', enabled: true, starred: false, size: '1.7 MB', breakdown: [['DNS Domains','Block domain lookups at the DNS layer','43.7K'],['IP & CIDR','Block direct connections to IPs and subnets','8'],['Cosmetic Hiding','Hide ad banners, popups, and page elements','2'],['CSS Injection','Apply custom style rules to web pages','4'],['Scriptlets','Defeat anti-adblock and ad scripts','45'],['URL Path Blocks','Block ad resources by HTTPS request path','7.9K']] },
  { id: 'stevenblack', name: 'StevenBlack Unified', desc: 'Unified hosts from multiple curated sources — ads & malware', rules: '92.0K rules', total: '92.1K', updated: '19/12 11:56', url: 'https://filter.pwhs.app/StevenBlack.zip?v=1797629037', enabled: true, starred: false, size: '3.1 MB', breakdown: [['DNS Domains','Block domain lookups at the DNS layer','92.0K'],['IP & CIDR','Block direct connections to IPs and subnets','12'],['Cosmetic Hiding','Hide ad banners, popups, and page elements','0'],['CSS Injection','Apply custom style rules to web pages','0'],['Scriptlets','Defeat anti-adblock and ad scripts','0'],['URL Path Blocks','Block ad resources by HTTPS request path','24']] },
  { id: '1hosts', name: '1Hosts (Lite)', desc: 'Balanced ad, tracker, and crypto-mining blocklist with minimal breakage.', rules: '102.3K rules', total: '102.3K', updated: '19/12 11:56', url: 'https://raw.githubusercontent.com/badmojr/1Hosts/master/Lite/adblock.txt', enabled: true, starred: false, size: '2.8 MB', breakdown: [['DNS Domains','Block domain lookups at the DNS layer','102.3K'],['IP & CIDR','Block direct connections to IPs and subnets','0'],['Cosmetic Hiding','Hide ad banners, popups, and page elements','0'],['CSS Injection','Apply custom style rules to web pages','0'],['Scriptlets','Defeat anti-adblock and ad scripts','0'],['URL Path Blocks','Block ad resources by HTTPS request path','0']] },
  { id: 'abpvn', name: 'ABPVN', desc: 'Vietnamese ad filter list', rules: '19.3K rules', total: '19.9K', updated: '19/12 11:56', url: 'https://filter.pwhs.app/abpvn.zip?v=1797231964', enabled: true, starred: false, size: '0.9 MB', breakdown: [['DNS Domains','Block domain lookups at the DNS layer','19.3K'],['IP & CIDR','Block direct connections to IPs and subnets','0'],['Cosmetic Hiding','Hide ad banners, popups, and page elements','410'],['CSS Injection','Apply custom style rules to web pages','12'],['Scriptlets','Defeat anti-adblock and ad scripts','32'],['URL Path Blocks','Block ad resources by HTTPS request path','156']] },
  { id: 'abpvn-list', name: 'ABPVN List', desc: 'Extended Vietnamese ad and tracker filter list', rules: '41.5K rules', total: '42.0K', updated: '19/12 11:56', url: 'https://filter.pwhs.app/abpvnlist.zip', enabled: true, starred: false, size: '1.4 MB', breakdown: [['DNS Domains','Block domain lookups at the DNS layer','41.5K'],['IP & CIDR','Block direct connections to IPs and subnets','0'],['Cosmetic Hiding','Hide ad banners, popups, and page elements','320'],['CSS Injection','Apply custom style rules to web pages','9'],['Scriptlets','Defeat anti-adblock and ad scripts','28'],['URL Path Blocks','Block ad resources by HTTPS request path','88']] }
];

const DEFAULT_LOGS = [
  { ip: '34.8.226.60', app: 'Unknown', avatar: '?', time: '12:03:10', proto: 'UDP', detail: '', status: 'allowed' },
  { ip: '34.8.226.60', app: 'Unknown', avatar: '?', time: '12:03:10', proto: 'HTTPS', detail: 'http3', status: 'blocked' },
  { ip: '34.8.226.60', app: 'WebView Shell', avatar: 'W', time: '12:03:08', proto: 'HTTPS', detail: 'http3', status: 'blocked' },
  { ip: '34.8.226.60', app: 'WebView Shell', avatar: 'W', time: '12:03:06', proto: 'HTTPS', detail: 'http3', status: 'blocked' },
  { ip: '2a02:6b8:a::a:443', app: 'WebView Shell', avatar: 'W', time: '12:03:06', proto: 'TCP', detail: '', status: 'allowed' },
  { ip: '34.8.226.60', app: 'WebView Shell', avatar: 'W', time: '12:03:06', proto: 'A', detail: '33ms', status: 'allowed' }
];

const OBSERVED_DYNAMIC = [
  ['notes-analytics-events.apple.com', 'Telemetry - score 50'],
  ['api-adservices.apple.com', 'Advertising - score 55'],
  ['weather-analytics-events.apple.com', 'Telemetry - score 50'],
  ['metrics.mzstatic.com', 'Telemetry - score 45'],
  ['metrics.icloud.com', 'Telemetry - score 45'],
  ['analytics-api.samsunghealthcn.com', 'Telemetry - score 50'],
  ['metrics2.data.hicloud.com', 'Telemetry - score 45'],
  ['data.ads.oppomobile.com', 'Advertising - score 45'],
  ['metrics.data.hicloud.com', 'Telemetry - score 45'],
  ['ck.ads.oppomobile.com', 'Advertising - score 45'],
  ['adx.ads.oppomobile.com', 'Advertising - score 45']
];

const OBSERVED_APPS = {
  user: [
    { pkg: 'com.companyname.SleProbeHidden', name: 'SleProbe', kind: 'sle' },
    { pkg: 'com.companyname.SleProbe', name: 'SleProbe', kind: 'sle' },
    { pkg: 'com.sle.streaminglinks', name: 'Streaming Link Extractor', kind: 'stream' }
  ],
  system: [
    { pkg: 'android.ext.services', name: 'Android Services Library' },
    { pkg: 'com.android.adservices.api', name: 'Android System' },
    { pkg: 'com.android.webview', name: 'Android System WebView' },
    { pkg: 'com.android.bluetooth', name: 'Bluetooth' },
    { pkg: 'com.android.calendar', name: 'Calendar' },
    { pkg: 'com.android.providers.calendar', name: 'Calendar Storage' }
  ]
};

const DNS_OPTIONS = [
  { id: 'System Default', name: 'System Default', proto: 'Plain', desc: '', badge: '⚙' },
  { id: 'AdGuard DNS', name: 'AdGuard DNS', proto: 'DoH', desc: 'Blocks ads and trackers at DNS level', badge: '🛡' },
  { id: 'AdGuard DNS (DoQ)', name: 'AdGuard DNS (DoQ)', proto: 'DoQ', desc: 'AdGuard DNS over QUIC blocking ads, trackers & phishing', badge: 'A' },
  { id: 'AdGuard (DNS Stamp)', name: 'AdGuard (DNS Stamp)', proto: 'DoH', desc: 'AdGuard DNS server via DNS stamp', badge: 'A' },
  { id: 'Cloudflare DNS', name: 'Cloudflare DNS', proto: 'DoH', desc: 'Privacy-focused, fastest DNS resolver', badge: '☁' },
  { id: 'Google DNS', name: 'Google DNS', proto: 'DoH', desc: 'Fast and reliable DNS service by Google', badge: 'G' },
  { id: 'Quad9', name: 'Quad9', proto: 'DoH', desc: 'Security-focused DNS with malware blocking', badge: '9' }
];

const RULE_TYPES = [
  { type: 'HOST-SUFFIX', hint: 'Matches the domain and all of its subdomains.', category: 'Domain' },
  { type: 'HOST', hint: 'Matches only the exact domain name specified.', category: 'Domain' },
  { type: 'HOST-KEYWORD', hint: 'Matches any domain containing the keyword.', category: 'Domain' },
  { type: 'DOMAIN', hint: 'Alias of HOST; matches the exact domain.', category: 'Domain' },
  { type: 'DOMAIN-SUFFIX', hint: 'Alias of HOST-SUFFIX; matches domain and subdomains.', category: 'Domain' },
  { type: 'DOMAIN-KEYWORD', hint: 'Alias of HOST-KEYWORD; matches keyword in the domain.', category: 'Domain' },
  { type: 'IP-CIDR', hint: 'Matches IPv4 addresses in the given CIDR range.', category: 'IP & Network' },
  { type: 'IP-CIDR6', hint: 'Matches IPv6 addresses in the given CIDR range.', category: 'IP & Network' },
  { type: 'DST-PORT', hint: 'Matches the destination port of a connection.', category: 'IP & Network' },
  { type: 'PROCESS-NAME', hint: 'Matches traffic from a specific process or app package.', category: 'App & Process' }
];

const GUIDE_TYPES = [
  { type: 'HOST-SUFFIX', cat: 'Domain', desc: 'Matches the specified domain and all its subdomains (alias: DOMAIN-SUFFIX). Most commonly used rule type.', example: 'HOST-SUFFIX, doubleclick.net, REJECT', matches: ['doubleclick.net','ad.doubleclick.net','stats.doubleclick.net'], not: 'notdoubleclick.net', best: 'Best for: Blocking an entire ad/tracker service or whitelisting a whole website domain.' },
  { type: 'HOST', cat: 'Domain', desc: 'Matches only the exact domain name specified (alias: DOMAIN). Does not match subdomains or parent domains.', example: 'HOST, ads.example.com, REJECT', matches: ['ads.example.com'], best: 'Best for: Blocking one exact host without affecting subdomains.' },
  { type: 'HOST-KEYWORD', cat: 'Domain', desc: 'Matches any domain that contains the keyword (alias: DOMAIN-KEYWORD).', example: 'HOST-KEYWORD, telemetry, REJECT', matches: ['telemetry.example.com','app-telemetry.net'], best: 'Best for: Broad blocking of tracker naming patterns.' },
  { type: 'IP-CIDR', cat: 'IP & Network', desc: 'Matches IPv4 traffic to the specified CIDR range.', example: 'IP-CIDR, 127.0.0.0/8, REJECT, no-resolve', matches: ['127.0.0.1','127.10.2.3'], best: 'Best for: Blocking direct IP connections and loopback access.' },
  { type: 'IP-CIDR6', cat: 'IP & Network', desc: 'Matches IPv6 traffic to the specified CIDR range.', example: 'IP-CIDR6, ::1/128, REJECT, no-resolve', matches: ['::1'], best: 'Best for: Blocking IPv6 loopback or specific IPv6 ranges.' },
  { type: 'DST-PORT', cat: 'IP & Network', desc: 'Matches the destination port of a connection.', example: 'DST-PORT, 853, REJECT', matches: ['Any TCP/UDP traffic to port 853'], best: 'Best for: Blocking DoT or other protocol ports.' },
  { type: 'PROCESS-NAME', cat: 'App & Process', desc: 'Matches traffic from a specific app package or process name.', example: 'PROCESS-NAME, com.example.app, REJECT', matches: ['Connections from com.example.app'], best: 'Best for: Per-app blocking at the rule layer.' }
];

const PRESET_PACKS = [
  { id: 'quic', title: 'Block QUIC (UDP 443)', rules: ['AND, ((NETWORK,UDP),(DST-PORT,443)), REJECT-DROP'], count: 2 },
  { id: 'stun', title: 'Block STUN / WebRTC', rules: ['AND, ((NETWORK,UDP),(DST-PORT,3478/19302-19309)), REJECT-DROP'], count: 1 },
  { id: 'dot', title: 'Block DoT (Port 853)', rules: ['DST-PORT, 853, REJECT'], count: 1 },
  { id: 'loopback', title: 'Block Loopback Access', rules: ['IP-CIDR, 127.0.0.0/8, REJECT, no-resolve','IP-CIDR, 0.0.0.0/32, REJECT, no-resolve','IP-CIDR6, ::1/128, REJECT, no-resolve','IP-CIDR6, ::/128, REJECT, no-resolve'], count: 4 },
  { id: 'doh', title: 'Block DoH / DNS Bypass', rules: ['HOST, dns.google, REJECT','HOST, cloudflare-dns.com, REJECT','HOST, mozilla.cloudflare-dns.com, REJECT','HOST, dns.quad9.net, REJECT','HOST, dns.nextdns.io, REJECT'], count: 5 },
  { id: 'telemetry', title: 'Block Telemetry & Analytics', rules: ['HOST-KEYWORD, telemetry, REJECT','HOST-KEYWORD, adservice, REJECT','HOST-SUFFIX, doubleclick.net, REJECT','HOST-SUFFIX, googlesyndication.com, REJECT'], count: 4 },
  { id: 'social', title: 'Block Social Trackers', rules: ['HOST-SUFFIX, pixel.facebook.com, REJECT'], count: 1 }
];

const LANGUAGES = [
  ['🇺🇸','English'], ['🇸🇦','العربية'], ['🇨🇿','Čeština'], ['🇩🇪','Deutsch'], ['🇪🇸','Español'],
  ['🇫🇷','Français'], ['🇭🇺','Magyar'], ['🇮🇩','Bahasa Indonesia'], ['🇮🇹','Italiano'], ['🇮🇱','עברית']
];

function defaultState() {
  return {
    screen: 'onboarding', overlay: null, _scroll: 0,
    onboarding: { page: 0, dns: 'System Default', notifGranted: false, batteryDone: false, crash: null },
    protected: false, firewallEnabled: false,
    homeEdit: false, homeWidgets: { stats: true, rate: true, traffic: true, tip: true },
    tipIndex: 0,
    filters: JSON.parse(JSON.stringify(DEFAULT_FILTERS)),
    filterChip: 'all', filterDetail: null,
    logs: JSON.parse(JSON.stringify(DEFAULT_LOGS)),
    logFilter: 'all', logDetail: null, logAppFilter: 'All Apps',
    fw: { tab: 'user', filter: 'all', searchOpen: false, search: '', prompt: false, rules: {} },
    domain: { tab: 'whitelist', search: '', rules: { whitelist: [], blocklist: [], sni: [] } },
    addDomain: { type: 'HOST-SUFFIX', param: '', policy: 'DIRECT', target: 'All apps (Global)', targetSheet: false, error: false },
    presets: {}, importTarget: 'blocklist', importText: '', importError: '',
    guideSearch: '', guideCat: 'All', reorderNote: false,
    settings: {
      dns: 'System Default', dnsResponse: 'Custom IP (0.0.0.0)', lightweight: false,
      autoReconnect: true, safeSearch: false, youtubeRestricted: false,
      httpsBeta: false, excludeLan: false, automation: false, autoUpdate: true,
      updateFreq: 'Every 24 hours', wifiOnly: true, updateNotif: 'Silent', buildMode: 'Built via server',
      theme: 'System', accent: 'green', dynamicColor: false,
      navLabels: true, capsuleNav: true, reduceMotion: false, secondaryTab: 'Auto (Default)', navPosition: 'Left',
      language: 'System', dailySummary: true, milestones: true, homeTips: true,
      hideRecent: false, crashReporting: true, localDebugLogs: false, autoDeleteLogs: 'After 7 days', updateChannel: 'Stable'
    },
    ml: {
      enabled: true, pausedUntil: null, pauseChoice: null,
      exceptions: [], exceptionInput: '', exceptionError: '',
      dynamic: OBSERVED_DYNAMIC.map(([domain, meta]) => ({ domain, meta }))
    },
    browser: { shield: 2, url: 'm.youtube.com' },
    statsRange: '24 Hours',
    settingsScrollTarget: null
  };
}
let state = defaultState();

function applyDeviceTheme() {
  const phone = $('#phone');
  const s = state.settings;
  const theme = s.theme === 'Dark' ? 'dark' : s.theme === 'OLED' ? 'oled' : s.theme === 'Light' ? 'light' : 'light';
  phone.dataset.theme = theme;
  phone.dataset.accent = s.accent;
  phone.classList.toggle('capsule-nav', s.capsuleNav);
  phone.classList.toggle('hide-labels', !s.navLabels);
  phone.classList.toggle('no-motion', s.reduceMotion);
}

function setScreen(screen) {
  state.screen = screen; state.overlay = null; state._scroll = 0; render();
}
function nav(tab) {
  state._scroll = 0; state.overlay = null; state.filterDetail = null; state.logDetail = null;
  state.screen = tab; render();
}

function bottomNav(active) {
  const items = [
    ['home', 'Home', 'home'], ['filter', 'Filter', 'shield'], ['firewall', 'Firewall', 'flame'],
    ['domainRules', 'Domain Rules', 'crown'], ['settings', 'Settings', 'gear']
  ];
  return `<nav class="bottomnav">${items.map(([id, label, ic]) =>
    `<button class="nav-item ${active === id ? 'active' : ''}" data-action="nav" data-tab="${id}">${icon(ic)}<span>${label}</span></button>`
  ).join('')}</nav>`;
}

function renderOnboarding() {
  const o = state.onboarding, p = o.page;
  const dots = `<div class="ob-dots">${Array.from({ length: 7 }, (_, i) => `<span class="ob-dot ${i === p ? 'active' : ''}"></span>`).join('')}</div>`;
  let body = '', next = 'Next';
  if (p === 0) {
    body = `
      <div class="ob-icon">${icon('adblock')}</div>
      <h2 class="ob-title">Block Ads Smartly</h2>
      <p class="ob-text">BlockAds runs a local VPN on your device to filter DNS queries and stop ads, trackers and telemetry before they load.</p>
      <div class="ob-list">
        <div class="ob-option selected"><div class="opt-icon">${icon('block')}</div><div><div class="opt-title">System-wide ad blocking</div><div class="opt-desc">Works in apps and browsers without root</div></div></div>
        <div class="ob-option"><div class="opt-icon">${icon('lock')}</div><div><div class="opt-title">Private by design</div><div class="opt-desc">Filtering happens on your device</div></div></div>
      </div>`;
  } else if (p === 1) {
    const dns = [
      ['System Default', '⚙', 'Recommended', "Use your network's default DNS servers"],
      ['AdGuard DNS', '🛡', '', 'Blocks ads and trackers at DNS level'],
      ['Cloudflare DNS', '☁', '', 'Privacy-focused, fastest DNS resolver'],
      ['Google DNS', 'G', '', 'Fast and reliable DNS service by Google']
    ];
    body = `
      <h2 class="ob-title" style="margin-top:18px">Choose DNS Server</h2>
      <p class="ob-text">Select a DNS server for resolving domain names. You can change this later in Settings.</p>
      <div class="ob-list">
        ${dns.map(([n, ic, rec, desc]) => `<button class="ob-option ${o.dns === n ? 'selected' : ''}" data-action="obDns" data-value="${n}">
          <div class="opt-icon" style="background:${n === 'System Default' ? '#35c56b' : n === 'AdGuard DNS' ? '#5cb85c' : '#fff'};color:${n === 'System Default' || n === 'AdGuard DNS' ? '#fff' : n === 'Google DNS' ? '#4285F4' : '#F38020'};font-weight:800;font-size:${n === 'Cloudflare DNS' ? '22px' : '17px'}">${ic}</div>
          <div><div class="opt-title">${n} ${rec ? `<span class="rec">★ Recommended</span>` : ''}</div><div class="opt-desc">${desc}</div></div>
          ${o.dns === n ? '<span class="check">✓</span>' : ''}
        </button>`).join('')}
      </div>`;
  } else if (p === 2) {
    body = `
      <div class="ob-icon">${icon('key')}</div>
      <h2 class="ob-title">VPN Permission Required</h2>
      <p class="ob-text">BlockAds uses a local VPN to filter DNS queries and block ads. No data leaves your device — this VPN only works locally to intercept and filter DNS requests.</p>
      <div class="ob-granted">✓ Permission granted</div>
      <div class="tiny muted" style="margin-top:2px">Simulated: Android VPN consent is not requested here.</div>`;
  } else if (p === 3) {
    body = `
      <div class="ob-icon blue">${icon('bell')}</div>
      <h2 class="ob-title">Stay Informed</h2>
      <p class="ob-text">Allow notifications to see real-time blocking statistics and know when your protection is active. Required for the persistent VPN notification on Android 13+.</p>
      <button class="ob-action blue" data-action="obNotif">${o.notifGranted ? '✓ Notifications allowed' : 'Allow Notifications'}</button>
      <div class="tiny muted" style="margin-top:6px">Simulated: Android notification permission dialog is not shown.</div>`;
  } else if (p === 4) {
    body = `
      <div class="ob-icon">${icon('bolt')}</div>
      <h2 class="ob-title">Keep Protection Running</h2>
      <p class="ob-text">Exclude BlockAds from battery optimization so the VPN service stays active in the background and doesn't get killed by the system.</p>
      <button class="ob-action green" data-action="obBattery">${o.batteryDone ? '✓ Battery optimization disabled' : 'Disable Battery Optimization'}</button>
      <div class="tiny muted" style="margin-top:6px">Simulated: Android battery optimization settings are not changed.</div>`;
  } else if (p === 5) {
    body = `
      <h2 class="ob-title" style="margin-top:56px">Help Improve BlockAds</h2>
      <p class="ob-text">BlockAds is completely privacy-first. We would like your permission to collect anonymous crash reports to help us fix bugs promptly.</p>
      <p class="ob-text">This is strictly OPT-IN, contains NO personal identifiable information (PII), and can be disabled anytime in Settings.</p>
      <button class="ob-action green" data-action="obCrash" data-value="yes">${o.crash === 'yes' ? '✓ Yes, help improve BlockAds' : 'Yes, help improve BlockAds'}</button>
      <button class="ob-action outline" data-action="obCrash" data-value="no">${o.crash === 'no' ? '✓ No, thanks' : 'No, thanks'}</button>`;
  } else {
    body = `
      <div class="ob-icon green-solid" style="margin-top:50px"><div class="inner-circle">${icon('check')}</div></div>
      <h2 class="ob-title green">You're Now Protected!</h2>
      <p class="ob-text">Congratulations! BlockAds is configured and ready to protect your device from ads and trackers.</p>
      <p class="ob-text" style="font-size:13px">Tap "Get Started" to enable protection</p>`;
    next = 'Get Started';
  }
  return `<div class="screen onboarding">
    ${p < 6 ? '<button class="ob-skip" data-action="obSkip">Skip</button>' : ''}
    <div class="ob-content">${body}</div>
    ${dots}
    <button class="ob-next" data-action="obNext">${next}</button>
  </div>`;
}

function renderHome() {
  const s = state.settings;
  const badge = state.firewallEnabled;
  const edit = state.homeEdit;
  const rm = (key) => edit ? `<button class="edit-badge" data-action="removeWidget" data-widget="${key}">Remove</button>` : '';
  const tip = s.homeTips ? ['Background Activity', 'Disable battery optimization'] : null;
  let tipHtml = '';
  if (state.homeWidgets.tip && s.homeTips && state.tipIndex === 0) {
    tipHtml = `<div class="edit-frame">${rm('tip')}<div class="tip-card">
      <div class="tip-ico">${icon('bolt')}</div>
      <div class="grow"><div class="tip-title">Tip 1/2</div><div class="tip-text">Background Activity</div>
      <div class="tiny muted">Disable battery optimization</div>
      <div class="tip-actions"><button class="muted-btn" data-action="tipDismiss">Dismiss</button><button data-action="tipAllow">Allow</button></div></div>
    </div></div>`;
  }
  return `<div class="screen">
    <div class="home-topbar">
      <button class="icon-btn dark" title="Test Ad Blocking (external link)" data-action="external" data-name="testAd">${icon('adblock')}</button>
      <button class="icon-btn" title="Telegram channel (external link)" data-action="external" data-name="telegram">${icon('telegram')}</button>
      <div class="spacer"></div>
      <button class="icon-btn" title="Browser" data-action="openBrowser">${icon('globe')}</button>
      <button class="icon-btn" title="Statistics" data-action="goStats">${icon('stats')}</button>
      <button class="icon-btn" title="Logs" data-action="goLogs">${icon('logs')}</button>
      <button class="icon-btn ${edit ? 'primary' : ''}" title="Edit home" data-action="toggleHomeEdit">${icon(edit ? 'check' : 'edit')}</button>
    </div>
    ${edit ? '<div class="row between" style="padding:0 18px 2px"><span class="pill-label gray">Edit dashboard</span><button class="btn tonal" style="padding:6px 12px" data-action="toggleHomeEdit">OK</button></div>' : ''}
    <div class="screen-body with-nav" style="padding-top:0">
      <div class="hero">
        <div class="hero-status ${state.protected ? 'on' : ''}">${state.protected ? 'Protected' : 'Unprotected'}</div>
        <div class="hero-sub">${state.protected ? 'Your device is protected from ads' : 'Protection is off — tap the shield to enable'}</div>
        <div class="hero-orb-wrap">
          <button class="hero-orb ${state.protected ? '' : 'off'}" data-action="toggleVpn" title="Toggle VPN protection" aria-label="Toggle VPN protection">
            <span class="orb-ring"></span>${icon(state.protected ? 'shieldcheck' : 'power')}
          </button>
        </div>
        <div class="hero-pills">
          <span class="hero-pill ${state.protected ? '' : 'off'}">${icon('power')}${state.protected ? 'Local VPN' : 'VPN off'}</span>
          <span class="hero-pill ${state.protected ? '' : 'off'}">${icon('globe')}DNS</span>
          ${badge ? `<span class="hero-pill">${icon('flame')}Firewall</span>` : ''}
        </div>
      </div>
      <div class="stat-grid">
        ${state.homeWidgets.stats ? `<div class="edit-frame">${rm('stats')}
          <div class="stat-card"><div class="stat-icon">${icon('search')}</div><div class="stat-num">285</div><div class="stat-label">Total Queries</div></div>
          <div class="stat-card" style="margin-top:10px"><div class="stat-icon red">${icon('block')}</div><div class="stat-num">229</div><div class="stat-label">Blocked</div></div>
        </div>` : '<div></div>'}
        ${state.homeWidgets.rate ? `<div class="edit-frame">${rm('rate')}
          <div class="stat-card"><div class="stat-icon blue">${icon('percent')}</div><div class="stat-num">80.4%</div><div class="stat-label">Block Rate</div></div>
          <div class="stat-card" style="margin-top:10px"><div class="stat-icon amber">${icon('filter')}</div><div class="stat-num" style="font-size:21px">135.6K</div><div class="stat-label">Filter Rules</div></div>
        </div>` : '<div></div>'}
      </div>
      ${state.homeWidgets.traffic ? `<div class="edit-frame">${rm('traffic')}
        <div class="wide-stat"><div class="stat-icon" style="margin:0">${icon('pulse')}</div><div class="grow"><div class="stat-num" style="font-size:15px">80.4% blocked today</div><div class="progress"><span style="width:80.4%"></span></div></div></div>
        <div class="wide-stat"><div class="stat-icon" style="margin:0">${icon('download')}</div><div><div class="stat-num" style="font-size:15px">0 B</div><div class="stat-label">Downloaded</div></div><div style="width:14px"></div><div class="stat-icon" style="margin:0">${icon('upload')}</div><div><div class="stat-num" style="font-size:15px">0 B</div><div class="stat-label">Uploaded</div></div></div>
      </div>` : ''}
      ${tipHtml}
    </div>
    ${bottomNav('home')}
  </div>`;
}

function chartSvg(range) {
  const sets = {
    '24 Hours': [4,2,3,8,6,3,2,5,9,14,8,4,3,6,10,7],
    '7 Days': [18,24,14,28,20,12,16],
    '4 Weeks': [60,88,74,96],
    '12 Months': [35,42,38,55,61,49,66,70,58,63,72,80]
  };
  const vals = sets[range] || sets['24 Hours'];
  const W = 320, H = 110, pad = 10, max = Math.max(...vals);
  const pts = vals.map((v, i) => [pad + i * ((W - pad * 2) / (vals.length - 1)), H - 14 - (v / max) * 80]);
  const line = pts.map((p, i) => `${i ? 'L' : 'M'}${p[0].toFixed(1)},${p[1].toFixed(1)}`).join(' ');
  const area = `${line} L${pts[pts.length - 1][0].toFixed(1)},${H - 8} L${pts[0][0].toFixed(1)},${H - 8} Z`;
  const bars = pts.map(p => `<rect x="${(p[0] - 4).toFixed(1)}" y="${p[1].toFixed(1)}" width="8" height="${(H - 14 - p[1]).toFixed(1)}" rx="3" fill="var(--primary)" opacity=".16"/>`).join('');
  return `<svg viewBox="0 0 ${W} ${H}" preserveAspectRatio="none"><line x1="8" y1="${H - 8}" x2="${W - 8}" y2="${H - 8}" stroke="var(--outline)" stroke-width="1"/>${bars}<path d="${area}" fill="var(--primary)" opacity=".12"/><path d="${line}" fill="none" stroke="var(--primary)" stroke-width="2.4" stroke-linejoin="round" stroke-linecap="round"/></svg>`;
}

function renderStats() {
  const r = state.statsRange;
  const reasons = [['Ads & trackers', '153', 63], ['Telemetry', '54', 22], ['Other filters', '36', 15]];
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backHome">${icon('back')}</button><h2>Statistics</h2><div class="spacer"></div></div>
    <div class="screen-body" style="padding-top:0">
      <div class="overview-grid">
        <div class="overview-card"><div class="num">285</div><div class="lbl">All Time Queries</div></div>
        <div class="overview-card"><div class="num">229</div><div class="lbl">All Time Blocked</div></div>
        <div class="overview-card"><div class="num">285</div><div class="lbl">Today Queries</div></div>
        <div class="overview-card"><div class="num">229</div><div class="lbl">Today Blocked</div></div>
      </div>
      <div class="card" style="margin-top:10px"><div class="row between"><span class="muted small">Block Rate</span><span class="pill-label">Today</span></div><div class="stat-num" style="font-size:25px;margin-top:5px">80.4%</div><div class="progress"><span style="width:80.4%"></span></div></div>
      <div class="section-label">Activity Charts</div>
      <div class="chart-tabs">${['24 Hours','7 Days','4 Weeks','12 Months'].map(x => `<button class="${r === x ? 'active' : ''}" data-action="statsRange" data-value="${x}">${x}</button>`).join('')}</div>
      <div class="chart-box">${chartSvg(r)}<div class="chart-legend"><span><i style="background:var(--primary)"></i>DNS queries</span><span class="tiny">Sample data</span></div></div>
      <div class="card" style="margin-top:12px"><div class="row between"><div><div style="font-size:13.5px;font-weight:750">Traffic Destinations</div><div class="tiny muted" style="margin-top:2px">Estimated destination countries based on your DNS queries</div></div><span class="pill-label gray">12 queries</span></div></div>
      <div class="card" style="margin-top:10px">
        <div class="dest-row"><span class="dest-flag">🇷🇺</span><div class="grow"><span style="font-size:13px;font-weight:650">Russia</span> <span class="tiny muted">RU</span></div><span class="small muted">10 (83.3%)</span></div>
        <div class="dest-row"><span class="dest-flag">🇨🇳</span><div class="grow"><span style="font-size:13px;font-weight:650">China</span> <span class="tiny muted">CN</span></div><span class="small muted">2 (16.7%)</span></div>
        <div class="zoom-row"><button data-action="zoomOut">Zoom Out</button><button data-action="zoomIn">Zoom In</button></div>
      </div>
      <div class="card" style="margin-top:12px"><div class="row between"><div><div style="font-size:13.5px;font-weight:750">Reasons for Blocking</div><div class="tiny muted" style="margin-top:2px">The Security, Privacy and/or Parental Control settings that blocked the most queries.</div></div><span class="pill-label gray">243 blocked</span></div>
        <div class="divider"></div>
        ${reasons.map(([lbl, val, pct]) => `<div class="reason-row"><span class="lbl">${lbl}</span><div class="bar"><span style="width:${pct}%"></span></div><span class="tiny muted" style="width:30px;text-align:right">${val}</span></div>`).join('')}
        <div class="tiny muted" style="margin-top:6px">Sample category breakdown for the observed session; total matches the emulator.</div>
      </div>
    </div>
  </div>`;
}

function renderLogs() {
  const f = state.logFilter;
  const appFilter = state.logAppFilter || 'All Apps';
  const list = state.logs.filter(l => (f === 'all' || l.status === f) && (appFilter === 'All Apps' || l.app === appFilter));
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backHome">${icon('back')}</button><h2>Logs</h2><div class="spacer"></div><span class="pill-label gray">Sample session</span></div>
    <div class="screen-body" style="padding-top:0">
      <div class="segmented" style="margin:2px 0 10px">${[['all','All'],['blocked','Blocked'],['allowed','Allowed']].map(([id, label]) => `<button class="${f === id ? 'active' : ''}" data-action="logFilter" data-value="${id}">${label}</button>`).join('')}</div>
      <div class="row" style="gap:8px;margin-bottom:10px"><button class="chip soft" data-action="logTime">All Time</button><button class="chip soft" data-action="logApp">${esc(state.logAppFilter)}</button></div>
      ${list.length ? list.map((l, idx) => {
        const realIdx = state.logs.indexOf(l);
        return `<div class="log-card" data-action="openLog" data-idx="${realIdx}">
          <div class="log-av">${esc(l.avatar)}</div>
          <div class="log-main"><div class="log-ip">${esc(l.ip)}</div><div class="log-meta"><span>${esc(l.app)}</span><span>·</span><span>${l.time}</span><span>·</span><span class="log-proto">${l.proto}</span>${l.detail ? `<span class="log-proto">${esc(l.detail)}</span>` : ''}</div></div>
          <div class="log-side"><span class="log-status ${l.status}">${l.status === 'allowed' ? 'Allowed' : 'Blocked'}</span><button class="log-act" data-action="quickLogToggle" data-idx="${realIdx}">${icon('block')}${l.status === 'allowed' ? 'Block' : 'Unblock'}</button></div>
        </div>`;
      }).join('') : `<div class="empty"><div class="empty-ic">${icon('logs')}</div><div class="empty-title">No log entries</div><div class="empty-sub">No ${f} requests in the sample session.</div></div>`}
      <div class="disclaimer">Sample request rows from the emulator session. Actions only change local simulation state.</div>
    </div>
  </div>`;
}

function renderFilter() {
  const chip = state.filterChip;
  let items = state.filters;
  if (chip === 'starred') items = items.filter(f => f.starred);
  if (chip === 'adblocking') items = items.filter(f => f.enabled);
  return `<div class="screen">
    <div class="page-head"><h2>Filter Setup</h2><div class="spacer"></div><button class="icon-btn" data-action="filterSearch">${icon('search')}</button></div>
    <div class="screen-body with-nav" style="padding-top:0">
      <div class="chip-row">
        <button class="chip ${chip === 'all' ? 'active' : ''}" data-action="filterChip" data-value="all">All <small>(${state.filters.filter(f => f.enabled).length})</small></button>
        <button class="chip ${chip === 'starred' ? 'active' : ''}" data-action="filterChip" data-value="starred">Starred</button>
        <button class="chip ${chip === 'adblocking' ? 'active' : ''}" data-action="filterChip" data-value="adblocking">Ad Blocking <small>(${state.filters.filter(f => f.enabled).length})</small></button>
      </div>
      ${items.length ? items.map(f => `<div class="filter-card ${f.enabled ? '' : 'disabled'}" data-action="openFilter" data-id="${f.id}">
        <div class="filter-main">
          <div class="filter-name">${esc(f.name)} ${f.enabled ? '<span class="filter-badge">Enabled</span>' : '<span class="filter-badge" style="background:var(--surface-2);color:var(--muted)">Off</span>'}</div>
          <div class="filter-desc">${esc(f.desc)}</div>
          <div class="filter-meta"><span>${esc(f.rules)}</span><span>·</span><span>${esc(f.updated)}</span></div>
          <div class="filter-url">${esc(f.url)}</div>
        </div>
        <button class="star-btn ${f.starred ? 'starred' : ''}" title="Star filter" data-action="starFilter" data-id="${f.id}">${icon('star')}</button>
      </div>`).join('') : `<div class="empty"><div class="empty-ic">${icon('star')}</div><div class="empty-title">No filters here</div><div class="empty-sub">Star a filter or switch chip to All.</div></div>`}
      <div class="disclaimer">Filter lists come from the emulator's built-in lists. Update and download actions are simulated locally.</div>
    </div>
    ${bottomNav('filter')}
  </div>`;
}

function renderFilterDetail() {
  const f = state.filters.find(x => x.id === state.filterDetail) || state.filters[0];
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backFilter">${icon('back')}</button><h2>${esc(f.name)}</h2><div class="spacer"></div></div>
    <div class="screen-body" style="padding-top:0">
      <div class="card"><div class="row between"><div><span class="pill-label ${f.enabled ? '' : 'gray'}">${f.enabled ? 'Enabled' : 'Disabled'}</span><div class="small" style="margin-top:8px;line-height:1.45">${esc(f.desc)}</div></div><button class="switch ${f.enabled ? 'on' : ''}" data-action="toggleFilterEnabled" title="Enable filter"></button></div>
        <div class="row" style="margin-top:12px;gap:8px;flex-wrap:wrap"><span class="pill-label gray">Built-in</span>${f.starred ? '<span class="pill-label">★ Starred</span>' : ''}</div>
      </div>
      <div class="card" style="margin-top:10px"><div class="row between"><div><div class="stat-num" style="font-size:21px">${esc(f.total)}</div><div class="tiny muted">Rules</div></div><div><div class="small" style="font-weight:700">${esc(f.updated)}</div><div class="tiny muted">Last updated</div></div></div>
        <div class="mono" style="margin:12px 0 10px;color:var(--muted)">${esc(f.url)}</div>
        <button class="btn tonal" style="width:100%" data-action="updateFilter">${icon('refresh', '')} Update</button>
        <div class="tiny muted" style="margin-top:8px">Update is mocked; no network request is made.</div>
      </div>
      <div class="card" style="margin-top:10px"><div class="row between"><div style="font-size:13.5px;font-weight:750">Rule Breakdown</div><span class="pill-label gray">${esc(f.size)}</span></div>
        ${f.breakdown.map(([name, sub, val]) => `<div class="breakdown-row"><div class="ic">${icon(name.includes('DNS') ? 'globe' : name.includes('IP') ? 'lan' : name.includes('Cosmetic') ? 'eye' : name.includes('CSS') ? 'palette' : name.includes('Script') ? 'bolt' : 'file')}</div><div class="grow"><div class="name">${esc(name)}</div><div class="sub">${esc(sub)}</div></div><div class="val">${esc(val)}</div></div>`).join('')}
      </div>
      <div class="disclaimer">Filter detail layout and counts follow the observed EasyPrivacy screen; other filter counts are sample values.</div>
    </div>
  </div>`;
}

function appAvatar(a) {
  if (a.kind === 'sle') return `<div class="app-avatar sle"><svg viewBox="0 0 24 24"><path fill="#fff" d="M7 9h10a2 2 0 0 1 2 2v4a4 4 0 0 1-4 4h-6a4 4 0 0 1-4-4v-4a2 2 0 0 1 2-2Z"/><circle cx="9.5" cy="13" r="1" fill="#0a5673"/><circle cx="14.5" cy="13" r="1" fill="#0a5673"/><path stroke="#fff" stroke-width="1.4" stroke-linecap="round" d="m8 7 1-2M16 7l-1-2"/></svg></div>`;
  if (a.kind === 'stream') return `<div class="app-avatar stream"><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9" fill="none" stroke="#fff" stroke-width="1.8"/><path d="m10 8 6 4-6 4z" fill="#fff"/></svg></div>`;
  return `<div class="app-avatar" style="background:var(--surface-2);color:var(--muted)">${icon('chip')}</div>`;
}
function isAppBlocked(pkg) { return !!(state.fw.rules[pkg] && (state.fw.rules[pkg].wifi || state.fw.rules[pkg].mobile)); }
function fwCounts() {
  const tabApps = state.fw.tab === 'user' ? OBSERVED_APPS.user : OBSERVED_APPS.system;
  const q = state.fw.search.trim().toLowerCase();
  const searched = tabApps.filter(a => !q || a.name.toLowerCase().includes(q) || a.pkg.toLowerCase().includes(q));
  const blocked = searched.filter(a => isAppBlocked(a.pkg)).length;
  return { tabApps, searched, blocked, allowed: searched.length - blocked };
}
function firewallListHtml() {
  const { searched, blocked, allowed } = fwCounts();
  const flt = state.fw.filter;
  const apps = flt === 'all' ? searched : searched.filter(a => flt === 'blocked' ? isAppBlocked(a.pkg) : !isAppBlocked(a.pkg));
  if (!apps.length) return `<div class="empty"><div class="empty-ic">${icon('shield')}</div><div class="empty-title">${state.fw.search ? 'No matching apps' : 'No apps in this filter'}</div><div class="empty-sub">Try another search or filter.</div></div>`;
  return apps.map(a => {
    const rule = state.fw.rules[a.pkg];
    const blockedApp = isAppBlocked(a.pkg);
    return `<div class="app-row ${blockedApp ? 'blocked' : ''}" data-action="openFwApp" data-pkg="${esc(a.pkg)}">
      ${appAvatar(a)}
      <div class="grow"><div class="app-name">${esc(a.name)}</div><div class="app-pkg">${esc(a.pkg)}</div>${blockedApp ? `<div class="tiny" style="color:var(--danger);margin-top:2px;font-weight:650">${rule.wifi && rule.mobile ? 'Blocked: Wi-Fi + Mobile' : rule.wifi ? 'Blocked: Wi-Fi' : 'Blocked: Mobile data'}</div>` : ''}</div>
      <button class="switch sm ${blockedApp ? 'red on' : ''}" data-action="toggleFwApp" data-pkg="${esc(a.pkg)}" title="Toggle app rule"></button>
    </div>`;
  }).join('');
}
function renderFirewall() {
  const fw = state.fw;
  const { tabApps, blocked, allowed } = fwCounts();
  const blockedTotal = Object.values(fw.rules).filter(r => r.wifi || r.mobile).length;
  return `<div class="screen">
    <div class="topbar">
      <div class="title-wrap"><h1 class="title">Firewall</h1><div class="subtitle ${state.firewallEnabled ? 'on' : ''}">${state.firewallEnabled ? `${blockedTotal} app${blockedTotal === 1 ? '' : 's'} blocked` : 'Disabled'}</div></div>
      <button class="switch ${state.firewallEnabled ? 'on' : ''}" data-action="toggleFirewall" title="Toggle firewall" style="margin-right:4px"></button>
      <button class="icon-btn" data-action="toggleFwSearch" title="Search">${icon(fw.searchOpen ? 'close' : 'search')}</button>
      <button class="icon-btn" data-action="openFwMenu" title="More">${icon('more')}</button>
    </div>
    <div class="screen-body with-nav" style="padding-top:0;display:flex;flex-direction:column">
      ${fw.searchOpen ? `<div class="search-row" style="margin-top:4px">${icon('search')}<input id="fw-search" data-input="fwSearch" placeholder="Search apps…" value="${esc(fw.search)}" autocomplete="off"></div>` : ''}
      <div class="prompt-card"><div class="bell">${icon('bell')}</div><div class="grow"><div class="prompt-title">Ask when app connects</div><div class="prompt-desc">Ask before allowing network access for apps without a rule</div></div><button class="switch sm ${fw.prompt ? 'on' : ''}" data-action="toggleFwPrompt" title="Ask when app connects"></button></div>
      <div class="tabs fw-tabs">
        <button class="tab ${fw.tab === 'user' ? 'active' : ''}" data-action="fwTab" data-value="user">User Apps (${OBSERVED_APPS.user.length})</button>
        <button class="tab ${fw.tab === 'system' ? 'active' : ''}" data-action="fwTab" data-value="system">System Apps (${OBSERVED_APPS.system.length})</button>
      </div>
      <div class="chip-row" style="padding-top:9px">
        <button class="chip ${fw.filter === 'all' ? 'active' : ''}" data-action="fwFilter" data-value="all">All</button>
        <button class="chip ${fw.filter === 'blocked' ? 'active' : ''}" data-action="fwFilter" data-value="blocked">Blocked (${blocked})</button>
        <button class="chip ${fw.filter === 'allowed' ? 'active' : ''}" data-action="fwFilter" data-value="allowed">Allowed (${allowed})</button>
      </div>
      <div id="fw-list" style="flex:1">${firewallListHtml()}</div>
      <div class="disclaimer">Toggles, app config and counts update local simulation state only. System Apps list is a sample of the observed 34 apps.</div>
    </div>
    ${bottomNav('firewall')}
  </div>`;
}

function domainShownRules() {
  const d = state.domain;
  if (d.tab === 'sni') return d.rules.sni;
  const list = d.rules[d.tab] || [];
  const q = d.search.trim().toLowerCase();
  return list.filter(r => !q || r.param.toLowerCase().includes(q) || r.type.toLowerCase().includes(q) || r.policy.toLowerCase().includes(q));
}
function domainListHtml() {
  const d = state.domain;
  const rules = domainShownRules();
  if (!rules.length) {
    if (d.tab === 'sni') {
      return `<div class="sni-header"><h3>SNI Proxy Routing</h3><p>Route selected domains through an SNI proxy. Add domains manually or start with the YouTube preset. SNI rules are stored locally in this simulation.</p></div>
        <button class="btn tonal block" data-action="addYouTubePreset">Add YouTube Preset</button>
        <div class="disclaimer">No SNI proxy exists in the simulation; only rule list state is mocked.</div>`;
    }
    return `<div class="empty"><div class="empty-ic">${icon(d.tab === 'whitelist' ? 'shieldcheck' : 'block')}</div><div class="empty-title">${d.search ? 'No matching rules' : d.tab === 'whitelist' ? 'No whitelisted domains' : 'No blocklisted domains'}</div><div class="empty-sub">${d.search ? 'Clear the search to see all rules.' : 'Tap Add Domain to create a test rule.'}</div></div>`;
  }
  return rules.map(r => {
    const realIdx = (d.tab === 'sni' ? d.rules.sni : d.rules[d.tab]).indexOf(r);
    return `<div class="rule-row"><div class="rule-main">${esc(r.param)}</div><div class="rule-sub">${esc(r.type)}, ${esc(r.param)}, ${esc(r.policy)} · ${esc(r.target || 'All apps (Global)')}</div>
      <div class="rule-actions"><button data-action="deleteRule" data-idx="${realIdx}" class="danger">Delete</button></div></div>`;
  }).join('');
}
function renderDomainRules() {
  const d = state.domain;
  const total = d.rules.whitelist.length + d.rules.blocklist.length + d.rules.sni.length;
  return `<div class="screen">
    <div class="topbar">
      <div class="title-wrap"><h1 class="title">Domain Rules</h1><div class="subtitle">${total} rule${total === 1 ? '' : 's'}</div></div>
      <div class="dr-toolbar">
        <button class="icon-btn" title="Quick Rule Presets" data-action="openSheet" data-sheet="domainPresets">${icon('bolt')}</button>
        <button class="icon-btn" title="Reorder priority" data-action="openSheet" data-sheet="domainReorder">${icon('pulse')}</button>
        <button class="icon-btn" title="Rule Guide" data-action="openSheet" data-sheet="domainGuide">${icon('book')}</button>
        <button class="icon-btn" title="Import" data-action="openSheet" data-sheet="domainImport">${icon('import')}</button>
      </div>
    </div>
    <div class="screen-body with-nav" style="padding-top:0">
      <div class="tabs" style="margin-top:2px">
        <button class="tab ${d.tab === 'whitelist' ? 'active' : ''}" data-action="domainTab" data-value="whitelist">Whitelist</button>
        <button class="tab ${d.tab === 'blocklist' ? 'active' : ''}" data-action="domainTab" data-value="blocklist">Blocklist</button>
        <button class="tab ${d.tab === 'sni' ? 'active' : ''}" data-action="domainTab" data-value="sni">SNI Proxy</button>
      </div>
      <div class="search-row">${icon('search')}<input id="domain-search" data-input="domainSearch" placeholder="e.g. example.com" value="${esc(d.search)}" autocomplete="off"></div>
      <div id="domain-list">${domainListHtml()}</div>
    </div>
    <button class="fab" title="Add Domain" data-action="openAddDomain">${icon('add')}</button>
    ${bottomNav('domainRules')}
  </div>`;
}

const POLICY_DESC = {
  'REJECT': 'Block the connection and return an error.',
  'REJECT-DROP': 'Silently drop matching traffic without a reply.',
  'DIRECT': 'Bypass ad-blocking and allow connection directly (Whitelist).',
  'PASS': 'Pass the request to the next rule or default routing.',
  'PASS-RULE': 'Pass through rule matching and continue evaluation.',
  'PROXY': 'Send matching traffic through the configured proxy.'
};
function renderAddDomain() {
  const a = state.addDomain;
  const typeInfo = RULE_TYPES.find(t => t.type === a.type) || RULE_TYPES[0];
  const preview = `${a.type},${a.param || '<param>'},${a.policy}`;
  return `<div class="screen">
    <div class="page-head">
      <button class="icon-btn" data-action="cancelAddDomain" title="Cancel">${icon('close')}</button>
      <h2 style="font-size:17px;flex:1">Add Domain</h2>
      <button class="btn primary" style="padding:9px 16px" data-action="saveDomain">Save</button>
    </div>
    <div class="ad-form">
      <div style="font-size:19px;font-weight:800;margin-top:4px">Filter Rule</div>
      <div class="ad-desc" style="margin-top:4px">The detail of the filter.</div>
      <div class="ad-label">Type <span class="req">*</span></div>
      <button class="select-field" data-action="openSheet" data-sheet="domainType"><span>${esc(a.type)}</span>${icon('chevronDown')}</button>
      <div class="ad-desc" style="margin-top:6px">${esc(typeInfo.hint)}</div>
      <div class="ad-label">Param <span class="req">*</span></div>
      <input id="domain-param" class="text-input ${a.error ? 'error' : ''}" data-input="addDomainParam" placeholder="e.g. example.com (matches *.example.com)" value="${esc(a.param)}" autocomplete="off">
      ${a.error ? '<div class="field-error">Enter a value for Param.</div>' : ''}
      <div class="ad-label">Policy <span class="req">*</span></div>
      <div class="policy-grid">
        ${['REJECT','REJECT-DROP','DIRECT','PASS','PASS-RULE','PROXY'].map(p => `<button class="policy-chip ${a.policy === p ? 'active' : ''}" data-action="setPolicy" data-value="${p}">${p}</button>`).join('')}
      </div>
      <div class="policy-desc">${esc(POLICY_DESC[a.policy] || '')}</div>
      <div class="ad-label">Target App</div>
      <button class="select-field" data-action="openSheet" data-sheet="domainTarget"><span>${esc(a.target)}</span>${icon('chevronDown')}</button>
      <div class="preview-box"><div class="p-lbl">RULE PREVIEW</div><div class="p-val" id="rule-preview">${esc(preview)}</div></div>
      <div class="disclaimer">Rules are added to the current simulation tab (${state.domain.tab}). No VPN or proxy rule is applied.</div>
    </div>
  </div>`;
}

function swRow(ic, title, desc, key, cls = '') {
  return `<div class="set-row" data-action="toggleSetting" data-key="${key}"><div class="set-ic ${cls}">${icon(ic)}</div><div class="grow"><div class="set-title ${state.settings[key] ? 'on' : ''}">${title}</div>${desc ? `<div class="set-desc">${desc}</div>` : ''}</div><button class="switch sm ${state.settings[key] ? 'on' : ''}" data-action="toggleSetting" data-key="${key}" aria-label="${esc(title)}"></button></div>`;
}
function linkRow(ic, title, desc, action, value = '', attrs = '', cls = '') {
  return `<div class="set-row" data-action="${action}" ${attrs}><div class="set-ic ${cls}">${icon(ic)}</div><div class="grow"><div class="set-title">${title}</div>${desc ? `<div class="set-desc">${desc}</div>` : ''}</div>${value ? `<span class="set-val">${value}</span>` : `<span class="set-chevron">${icon('chevronRight')}</span>`}</div>`;
}
function renderSettings() {
  const s = state.settings;
  const dns = DNS_OPTIONS.find(d => d.id === s.dns) || DNS_OPTIONS[0];
  const mlState = !state.ml.enabled ? 'Disabled' : state.ml.pausedUntil ? 'Paused' : 'Enabled';
  return `<div class="screen">
    <div class="page-head"><h2>Settings</h2><div class="spacer"></div></div>
    <div class="screen-body settings-body with-nav">
      <div class="set-section"><div class="set-head"><h3>Protection</h3><p>DNS server, protocol, auto-reconnect</p></div><div class="set-card">
        ${linkRow('globe','DNS Server','', 'openDns', esc(s.dns))}
        ${linkRow('shield','DNS response type','','openOptions', esc(s.dnsResponse), 'data-key="dnsResponse"')}
        ${swRow('bolt','Lightweight Mode','Skip filter lists and rely on secure DNS only — lowest RAM usage','lightweight','amber')}
        ${linkRow('chip','ML Domain Classifier','Detect ads, telemetry, trackers, phishing, and DGA domains on device','openMl', mlState, '', 'blue')}
        ${swRow('refresh','Auto-reconnect','Restart ad blocker on device boot','autoReconnect')}
        ${swRow('search','SafeSearch','Force safe search on supported search engines (Google, Bing)','safeSearch')}
        ${swRow('playcircle','YouTube Restricted Mode','Filter out mature videos on YouTube, block embedded mature videos on other sites, and hide all comments','youtubeRestricted')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Advanced &amp; Proxy</h3><p>HTTPS filtering, Proxy &amp; VPN, Root mode</p></div><div class="set-card">
        ${linkRow('lock','HTTPS Filtering (BETA)','Hide ads visually in browsers','placeholder', '', 'data-title="HTTPS Filtering (BETA)" data-text="The HTTPS Filtering screen was not captured in the emulator walkthrough. This simulation shows a labelled placeholder."')}
        ${linkRow('router','Proxy & VPN','Manage Proxy &amp; VPN servers','placeholder', '', 'data-title="Proxy &amp; VPN" data-text="Proxy and VPN server management was not opened in the walkthrough. Placeholder only; no tunnel is created in this simulation."')}
        ${linkRow('lan','Tailscale','Connect to your Tailnet alongside BlockAds','placeholder', '', 'data-title="Tailscale" data-text="Tailscale requires an account and external service. Not available in the simulation."')}
        ${linkRow('key','Root Proxy Mode','Redirect DNS via iptables instead of VPN (requires Root)','placeholder', '', 'data-title="Root Proxy Mode" data-text="Root mode requires a rooted device and is unavailable in this simulation."')}
        ${linkRow('pulse','Automation Intent Control','Allow Tasker or external scripts with bearer token','placeholder','Disabled','data-title="Automation Intent Control" data-text="Automation Intent Control needs a bearer token and external app intents; placeholder only."')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Applications</h3><p>App whitelist, per-app settings</p></div><div class="set-card">
        ${linkRow('phone','App Management','Manage per-app VPN routing and view stats','placeholder', '', 'data-title="App Management" data-text="The App Management screen was not captured in the walkthrough. Use the Firewall tab to test per-app rule configuration in this simulation."')}
        ${linkRow('wifi','Trusted networks','Auto-pause BlockAds on chosen Wi-Fi networks','placeholder', '', 'data-title="Trusted networks" data-text="Trusted Wi-Fi networks require Android Wi-Fi access; placeholder only."')}
        ${swRow('lan','Exclude LAN Traffic','Bypass local network subnets (printers, NAS, local servers) from the VPN and outbound proxy. Automatically routes matching Tailscale Subnet Router CIDRs when Tailscale is active.','excludeLan')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Filters</h3><p>Filter management, auto-update, custom rules</p></div><div class="set-card">
        ${swRow('refresh','Enable auto-update','Automatically update filter lists in background','autoUpdate')}
        ${linkRow('clock','Update frequency','','openOptions', esc(s.updateFreq), 'data-key="updateFreq"')}
        ${swRow('wifi','Wi-Fi only','Only update when connected to Wi-Fi','wifiOnly')}
        ${linkRow('notifications','Update notifications','','openOptions', esc(s.updateNotif), 'data-key="updateNotif"')}
        ${linkRow('update','Build Mode','','openOptions', esc(s.buildMode), 'data-key="buildMode"')}
        ${linkRow('globe','GeoIP Database','IP location lookup for destination analytics & routing rules','placeholder', '', 'data-title="GeoIP Database" data-text="GeoIP database download/update was not captured. Destination analytics use sample data in this simulation."')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Interface</h3><p>Theme, language</p></div><div class="set-card">
        ${linkRow('palette','Theme &amp; Colors','Dark mode, OLED, and accent color','openTheme','', '', 'amber')}
        ${linkRow('pulse','Navigation','Labels, tabs, and navigation bar layout','openNav','', '', 'blue')}
        ${linkRow('translate','Language','Choose app display language','openLang', esc(s.language))}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Notifications</h3><p>Daily summary, milestones</p></div><div class="set-card">
        ${swRow('notifications','Daily summary','Show end-of-day blocking summary','dailySummary')}
        ${swRow('bell','Milestone notifications','Notify when you reach blocking milestones','milestones')}
        ${swRow('info','Home screen tips','Show helpful tips and feature suggestions on the Home screen','homeTips')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Privacy &amp; Diagnostics</h3><p>Manage crash reporting and local logs</p></div><div class="set-card">
        ${swRow('eye','Hide from Recent Apps','Hide BlockAds from the recent apps screen','hideRecent')}
        ${swRow('bug','Anonymous Crash Reporting','Automatically send error logs to help us fix issues. No personal data is included.','crashReporting')}
        ${swRow('file','Local Debug Logging','Record offline debug logs on device for troubleshooting. Turn off to stop writing log files.','localDebugLogs')}
        ${linkRow('export','Export Local Logs','Share offline debug logs directly via Email, Telegram, etc.','placeholder', '', 'data-title="Export Local Logs" data-text="Log export uses the Android share sheet. No real log files are exported in this simulation."')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Data</h3><p>Export/Import, clear logs</p></div><div class="set-card">
        ${linkRow('export','Export','','placeholder', '', 'data-title="Export backup" data-text="Backup export is mocked. On Android this opens a file saver for a settings backup."')}
        ${linkRow('import','Import','','placeholder', '', 'data-title="Import backup" data-text="Backup import is mocked. On Android this opens a file picker for a settings backup."')}
        ${linkRow('clock','Auto-delete old logs','','openOptions', esc(s.autoDeleteLogs), 'data-key="autoDeleteLogs"')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>About</h3><p>About, privacy policy, source code</p></div><div class="set-card">
        ${linkRow('update','Check for updates','Check if a newer version is available','placeholder', '', 'data-title="Check for updates" data-text="Update check is mocked. Simulated result: BlockAds v8.4.0 is up to date (Stable channel)."')}
        ${linkRow('refresh','Update channel','','openOptions', esc(s.updateChannel), 'data-key="updateChannel"')}
        ${linkRow('info','About','Version, privacy policy, source code','placeholder', '', 'data-title="BlockAds v8.4.0" data-text="Local UI simulation of the observed BlockAds 8.4.0 Android app. Privacy policy and source links are external and unavailable here."')}
        ${linkRow('shield','Sponsor Us','Support BlockAds development on GitHub','externalLink', '', 'data-name="sponsor"')}
      </div></div>

      <div class="set-section"><div class="set-head"><h3>Community</h3><p>About, privacy policy, source code</p></div><div class="set-card">
        ${linkRow('group','Reddit','Join our community on Reddit','externalLink', '', 'data-name="reddit"')}
        ${linkRow('telegram','Telegram Channel','Follow updates and announcements on Telegram','externalLink', '', 'data-name="tgchannel"')}
        ${linkRow('telegram','Telegram','Join our chat on Telegram','externalLink', '', 'data-name="tgchat"')}
      </div></div>
      <div class="settings-footer">BlockAds v8.4.0</div>
      <div class="disclaimer">Settings marked as placeholders were visible on the emulator but their sub-screens were not captured. Changes are kept in memory only.</div>
    </div>
    ${bottomNav('settings')}
  </div>`;
}

const DNS_IPS = { 'System Default':'0.0.0.0', 'AdGuard DNS':'94.140.14.14', 'AdGuard DNS (DoQ)':'94.140.14.14', 'AdGuard (DNS Stamp)':'94.140.14.14', 'Cloudflare DNS':'1.1.1.1', 'Google DNS':'8.8.8.8', 'Quad9':'9.9.9.9' };
const DNS_PROTOS = { 'System Default':'Plain UDP', 'AdGuard DNS':'DoH', 'AdGuard DNS (DoQ)':'DoQ', 'AdGuard (DNS Stamp)':'DoH', 'Cloudflare DNS':'DoH', 'Google DNS':'DoH', 'Quad9':'DoH' };
function renderDns() {
  const s = state.settings;
  const d = DNS_OPTIONS.find(x => x.id === s.dns) || DNS_OPTIONS[0];
  const tab = state.dnsTab || 'builtin';
  const filter = state.dnsFilter || 'All';
  const cats = { 'Standard': ['System Default','Google DNS','Quad9'], 'Privacy-focused': ['AdGuard DNS','AdGuard DNS (DoQ)','AdGuard (DNS Stamp)','Cloudflare DNS'] };
  const shown = DNS_OPTIONS.filter(x => filter === 'All' || (cats[filter] || []).includes(x.id));
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backSettings">${icon('back')}</button><h2 style="flex:1">DNS Server</h2><button class="btn text" style="font-size:12px" data-action="dnsLeak">DNS Leak Test</button></div>
    <div class="screen-body" style="padding-top:0">
      <div class="dns-hero"><div class="row between"><span class="pill-label">Active DNS Server</span><span class="pill-label gray">${DNS_PROTOS[s.dns] || 'Plain'}</span></div><div class="active-name">${esc(d.name)}</div><div class="ip">${DNS_IPS[s.dns] || '0.0.0.0'} · Fallback DNS 9.9.9.9</div></div>
      <div class="dns-actions"><button data-action="dnsLeak">Check DNS Leak</button><button data-action="dnsPing">Ping All DNS</button><button data-action="dnsFastest">Fastest DNS</button></div>
      <div class="segmented" style="margin-bottom:10px"><button class="${tab === 'builtin' ? 'active' : ''}" data-action="dnsTab" data-value="builtin">Built-in</button><button class="${tab === 'custom' ? 'active' : ''}" data-action="dnsTab" data-value="custom">Custom</button></div>
      ${tab === 'custom' ? `<div class="card"><div style="font-size:13px;font-weight:700">Custom DNS</div><div class="small muted" style="margin:5px 0 9px">Enter a custom DoH/DoT/plain DNS endpoint (simulated; not used for real requests).</div><input class="text-input" placeholder="https://dns.example/dns-query" value="${esc(state.customDnsInput || '')}" data-input="customDns"><div class="disclaimer">Custom DNS entry is local only.</div></div>` : `
      <div class="row between" style="padding:2px 2px 8px"><span class="tiny muted" style="font-weight:650">Sort: Fastest</span><div class="row" style="gap:5px">${['All','Standard','Privacy-focused'].map(c => `<button class="chip ${filter === c ? 'active' : ''}" style="padding:5px 9px;font-size:10.5px" data-action="dnsFilterChip" data-value="${c}">${c === 'Privacy-focused' ? 'Privacy' : c}</button>`).join('')}</div></div>
      ${shown.map(x => `<div class="dns-item ${s.dns === x.id ? 'selected' : ''}" data-action="pickDns" data-value="${esc(x.id)}"><div class="dns-badge">${x.badge}</div><div class="grow"><div style="font-size:13.5px;font-weight:750">${esc(x.name)}</div>${x.desc ? `<div class="tiny muted" style="margin-top:2px">${esc(x.desc)}</div>` : ''}</div><div style="text-align:right"><div class="pill-label gray">${x.proto}</div>${s.dns === x.id ? '<div class="tiny" style="color:var(--primary);font-weight:750;margin-top:4px">✓ Selected</div>' : ''}</div></div>`).join('')}`}
      <div class="disclaimer">DNS selection is simulated. No DNS queries are sent and no VPN is configured.</div>
    </div>
  </div>`;
}

function renderTheme() {
  const s = state.settings;
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backSettings">${icon('back')}</button><h2>Theme &amp; Colors</h2></div>
    <div class="screen-body" style="padding-top:0">
      <div class="section-label" style="margin-top:2px">Theme</div>
      ${['System','Light','Dark','OLED'].map(t => `<div class="theme-opt ${s.theme === t ? 'selected' : ''}" data-action="setTheme" data-value="${t}"><div class="radio"></div><div class="grow"><div style="font-size:14px;font-weight:700">${t}</div><div class="tiny muted">${t === 'System' ? 'Follow device setting (light shown in simulation)' : t === 'Light' ? 'Light background with dark text' : t === 'Dark' ? 'Dark Material surfaces' : 'True black background for OLED screens'}</div></div></div>`).join('')}
      <div class="section-label">Accent Color</div>
      <div class="tiny muted" style="margin:0 4px">Customize the app's primary color</div>
      <div class="swatches">${['green','blue','purple','orange','red','teal'].map(a => `<button class="swatch ${a} ${s.accent === a ? 'active' : ''}" title="${a} accent" data-action="setAccent" data-value="${a}"></button>`).join('')}</div>
      <div class="dynamic-card"><div class="set-ic blue">${icon('palette')}</div><div class="grow"><div class="set-title">Dynamic (Material You)</div><div class="set-desc">Uses your wallpaper colors</div><div class="tiny muted" style="margin-top:3px">Simulated: wallpaper colors are unavailable in a browser, so the selected accent is kept.</div></div><button class="switch sm ${s.dynamicColor ? 'on' : ''}" data-action="toggleSetting" data-key="dynamicColor"></button></div>
      <div class="disclaimer">Theme and accent options apply to the simulation live; Android system theme is not read.</div>
    </div>
  </div>`;
}

function renderNavigation() {
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backSettings">${icon('back')}</button><h2>Navigation</h2></div>
    <div class="screen-body" style="padding-top:0">
      <div class="set-card">${swRow('home','Show Bottom Navigation Labels','Display text under icons in the bottom navigation','navLabels')}
        ${swRow('home','Capsule Navigation Style','Use a floating pill-shaped navigation bar','capsuleNav')}
        ${swRow('speed','Reduce Motion','Turn off navigation and transition animations to save battery on low-end devices','reduceMotion')}
        ${linkRow('pulse','Secondary Navigation Tab','','openOptions', esc(state.settings.secondaryTab), 'data-key="secondaryTab"')}
        ${linkRow('router','Navigation Position','','openOptions', esc(state.settings.navPosition), 'data-key="navPosition"')}
      </div>
      <div class="disclaimer">Label visibility, capsule style and reduced motion work in the simulation. Secondary tab and position are stored as sample settings.</div>
    </div>
  </div>`;
}

function renderLanguage() {
  const s = state.settings;
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backSettings">${icon('back')}</button><h2>Language</h2></div>
    <div class="screen-body" style="padding-top:0">
      ${[['System','🌐','Follow device language']].concat(LANGUAGES.map(([f, n]) => [n, f, ''])).map(([name, flag, desc]) => `<div class="dns-item ${s.language === name ? 'selected' : ''}" data-action="pickLanguage" data-value="${esc(name)}"><div class="dns-badge" style="font-size:20px">${flag}</div><div class="grow"><div style="font-size:14px;font-weight:700">${esc(name)}</div>${desc ? `<div class="tiny muted">${esc(desc)}</div>` : ''}</div>${s.language === name ? '<span class="pill-label">Selected</span>' : ''}</div>`).join('')}
      <div class="disclaimer">Language selection is simulated. UI text stays in English; 10 languages plus System were observed in the Android list.</div>
    </div>
  </div>`;
}

function mlPauseLabel(ts) {
  if (!ts) return '';
  const d = new Date(ts);
  const h = d.getHours(), m = String(d.getMinutes()).padStart(2, '0');
  const ampm = h >= 12 ? 'PM' : 'AM'; const hh = h % 12 || 12;
  return `${String(d.getMonth() + 1).padStart(2, '0')}/${String(d.getDate()).padStart(2, '0')}/${String(d.getFullYear()).slice(-2)} ${hh}:${m} ${ampm}`;
}
function renderMl() {
  const m = state.ml;
  const paused = !!m.pausedUntil && m.pausedUntil > Date.now();
  if (m.pausedUntil && !paused) m.pausedUntil = null;
  const status = !m.enabled ? 'Disabled' : paused ? 'Paused' : 'Enabled';
  return `<div class="screen">
    <div class="page-head"><button class="icon-btn" data-action="backSettings" title="Close">${icon('back')}</button><h2 style="flex:1;font-size:20px">ML Domain Classifier</h2></div>
    <div class="screen-body" style="padding-top:0">
      <div class="ml-hero">
        <div class="row"><div class="ml-badge">${icon('chip')}</div><div class="grow"><div style="font-size:13.5px;font-weight:750">On-device domain classifier</div><div class="ml-status ${paused || !m.enabled ? 'paused' : ''}">${status}</div><div class="tiny muted" style="margin-top:5px;line-height:1.4">Runs in the DNS filter path with no cloud lookup. Target latency is under 0.02 ms.</div></div></div>
        <div class="ml-stats"><div class="ml-stat"><div class="v">292</div><div class="l">Evaluated</div></div><div class="ml-stat"><div class="v">132</div><div class="l">Blocked</div></div><div class="ml-stat"><div class="v">1214.3 us</div><div class="l">Avg latency</div></div></div>
      </div>
      <div class="disclaimer" style="margin-top:8px">Sample metrics observed on the debug x86_64 emulator. Latency is shown as observed and is not measured in this simulation.</div>
      <div class="section-label">ML Domain Classifier</div>
      <div class="tiny muted" style="margin:-4px 4px 8px">Detect ads, telemetry, trackers, phishing, and DGA domains on device</div>
      <div class="set-card"><div class="set-row" data-action="toggleSetting" data-key="mlEnabled"><div class="set-ic blue">${icon('chip')}</div><div class="grow"><div class="set-title ${m.enabled ? 'on' : ''}">Enable ML classifier</div><div class="set-desc">Score each domain locally and create dynamic block rules in real time</div></div><button class="switch sm ${m.enabled ? 'on' : ''}" data-action="toggleMlEnabled" aria-label="Enable ML classifier"></button></div></div>
      <div class="section-label">Temporarily ignore ML rules</div>
      <div class="card" style="padding:13px"><div class="small muted" style="line-height:1.45">Pause classifier scoring and dynamic rules. Your custom rules still apply.</div>
        ${paused ? `<div class="paused-note">Paused until ${mlPauseLabel(m.pausedUntil)}</div>` : ''}
        <div class="pause-chips">
          ${paused ? `<button class="resume" data-action="resumeMl">Resume</button>` : ''}
          <button class="${m.pauseChoice === 15 && paused ? 'active' : ''}" data-action="pauseMl" data-min="15">15 min</button>
          <button class="${m.pauseChoice === 60 && paused ? 'active' : ''}" data-action="pauseMl" data-min="60">1 hour</button>
          <button class="${m.pauseChoice === 1440 && paused ? 'active' : ''}" data-action="pauseMl" data-min="1440">24 hours</button>
        </div>
        ${paused ? '' : '<div class="tiny muted" style="margin-top:8px">Not paused. Choose a duration to ignore ML rules temporarily.</div>'}
      </div>
      <div class="section-label">Exceptions</div>
      <div class="tiny muted" style="margin:-4px 4px 8px">These domains and their subdomains bypass ML classifier rules.</div>
      ${m.exceptions.length ? m.exceptions.map((d, i) => `<div class="exception-row"><span class="grow" style="word-break:break-all">${esc(d)}</span><button data-action="removeMlException" data-idx="${i}">Remove</button></div>`).join('') : '<div class="small muted" style="padding:8px 4px">No exceptions yet.</div>'}
      <button class="btn tonal block" style="margin-top:10px" data-action="openMlException">${icon('add')} Add exception</button>
      <div class="section-label">Dynamic rules</div>
      <div class="tiny muted" style="margin:-4px 4px 6px">Created in real time when the classifier blocks a domain.</div>
      ${m.undoDynamic ? `<div class="undo-clear"><span class="tiny muted grow">Dynamic rules cleared in simulation.</span><button data-action="restoreDynamic">Undo</button></div>` : ''}
      ${!m.dynamic.length ? '<div class="small muted" style="padding:8px 4px">No dynamic rules.</div>' : `<div class="undo-clear"><button data-action="clearDynamic">Clear all</button></div>`}
      ${m.dynamic.map((r, i) => `<div class="dyn-row"><div class="d-name">${esc(r.domain)}</div><div class="d-cat">${esc(r.meta)}</div><div class="d-actions"><button data-action="allowDynamic" data-idx="${i}">Allow</button><button class="danger" data-action="removeDynamic" data-idx="${i}">Remove</button></div></div>`).join('')}
      <div class="disclaimer">Dynamic rules are sample domains observed in the emulator session. Allow/Remove/Clear only edit this local list and exceptions.</div>
    </div>
  </div>`;
}

function renderBrowser() {
  const b = state.browser;
  return `<div class="screen browser-screen">
    <div class="browser-top"><button class="icon-btn" style="width:34px;height:34px;color:#17211a" data-action="backHome" title="Back">${icon('back')}</button><div class="browser-url"><span>🔒</span><span class="grow" style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(b.url)}</span><button style="border:none;background:transparent;color:#4e5f55;padding:0" data-action="browserReload" title="Reload">${icon('refresh')}</button></div></div>
    <div class="browser-page">
      <div class="browser-note">Mocked page: ${esc(b.url)} is not loaded in the simulation. This static placeholder shows the observed in-app browser bars only.</div>
      <div class="yt-head"><span style="font-size:18px">☰</span><div class="yt-logo">▶</div><div style="font-size:16px;font-weight:800;letter-spacing:-.5px">YouTube</div><span style="flex:1"></span><span style="font-size:17px">🔍</span><span style="font-size:17px">👤</span></div>
      <div class="yt-chip-row"><span class="yt-chip active">All</span><span class="yt-chip">Music</span><span class="yt-chip">Gaming</span><span class="yt-chip">Live</span><span class="yt-chip">News</span></div>
      ${['a','b','c'].map((k, i) => `<div class="yt-card"><div class="yt-thumb ${k}"></div><div class="yt-info"><div class="yt-av"></div><div class="grow"><div class="yt-line"></div><div class="yt-line short"></div><div class="tiny" style="color:#68766e">Simulated video ${i + 1} · no network</div></div></div></div>`).join('')}
      <div class="tiny" style="color:#627168;text-align:center;padding:3px 0 8px">No external page content is loaded or reproduced.</div>
    </div>
    <div class="browser-toolbar">
      <button style="width:56px" data-action="browserHome">${icon('home')}<span>Home</span></button>
      <button class="site-info" data-action="browserSiteInfo">${icon('info')}<span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(b.url)}</span></button>
      <button style="width:58px" class="shield-wrap" data-action="openSheet" data-sheet="browserShield"><span class="shield-count">${b.shield}</span>${icon('shield')}<span>Shield</span></button>
      <button style="width:72px" data-action="browserFloat">${icon('playcircle')}<span>Floating video</span></button>
      <button style="width:56px" data-action="openSheet" data-sheet="browserMenu">${icon('menu')}<span>Menu</span></button>
    </div>
  </div>`;
}

const OPTION_SETS = {
  dnsResponse: { title: 'DNS response type', sub: 'Choose how blocked DNS queries are answered.', options: [['NXDOMAIN', 'Domain does not exist (standard)'], ['REFUSED', 'Query refused (better compatibility)'], ['Custom IP (0.0.0.0)', 'Return a null route address (default)']] },
  updateFreq: { title: 'Update frequency', sub: 'How often filter lists check for updates (simulated).', options: [['Every 6 hours', ''], ['Every 12 hours', ''], ['Every 24 hours', ''], ['Every 48 hours', ''], ['Weekly', '']] },
  updateNotif: { title: 'Update notifications', sub: 'How update results are reported (simulated).', options: [['Silent', 'No notification'], ['On failure', 'Notify only when an update fails'], ['Always', 'Notify after each update']] },
  buildMode: { title: 'Build Mode', sub: 'Observed value. This option is informational in the simulation.', options: [['Built via server', ''], ['Built locally', '']] },
  autoDeleteLogs: { title: 'Auto-delete old logs', sub: 'Remove local debug logs after a period (simulated).', options: [['After 1 day', ''], ['After 7 days', ''], ['After 30 days', ''], ['Never', '']] },
  updateChannel: { title: 'Update channel', sub: 'Channel used for update checks (simulated).', options: [['Stable', ''], ['Beta', ''], ['Nightly', '']] },
  secondaryTab: { title: 'Secondary Navigation Tab', sub: 'Choose the secondary tab used by the navigation layout (sample setting).', options: [['Auto (Default)', ''], ['Filter', ''], ['Statistics', ''], ['Logs', '']] },
  navPosition: { title: 'Navigation Position', sub: 'Position used by tablet/expanded layouts (sample setting).', options: [['Left', ''], ['Right', '']] }
};
const EXT_LABELS = {
  testAd: ['Test Ad Blocking', 'On Android this opens https://adblock.turtlecute.org/ in an external browser (WebView Browser Tester on the emulator). External pages are not loaded in this simulation.'],
  telegram: ['Telegram channel', 'Opens the BlockAds Telegram channel in the Telegram app or a browser. External links are unavailable in this simulation.'],
  sponsor: ['Sponsor Us', 'Opens the project sponsorship page on GitHub. External links are unavailable in this simulation.'],
  reddit: ['Reddit', 'Opens the BlockAds community on Reddit. External links are unavailable in this simulation.'],
  tgchannel: ['Telegram Channel', 'Opens the Telegram announcements channel. External links are unavailable in this simulation.'],
  tgchat: ['Telegram', 'Opens the Telegram community chat. External links are unavailable in this simulation.']
};
function renderGuideList() {
  const q = (state.guideSearch || '').trim().toLowerCase();
  const cat = state.guideCat || 'All';
  let items = GUIDE_TYPES.filter(g => (cat === 'All' || g.cat === cat) && (!q || g.type.toLowerCase().includes(q) || g.desc.toLowerCase().includes(q)));
  if (!items.length) return '<div class="empty"><div class="empty-ic">' + icon('book') + '</div><div class="empty-title">No matching rule types</div></div>';
  return items.map(g => `<div class="guide-row"><div class="g-head"><span class="g-type">${esc(g.type)}</span><span class="g-cat">${esc(g.cat)}</span></div><p>${esc(g.desc)}</p><code>${esc(g.example)}</code>${g.matches ? `<div class="tiny muted" style="margin-top:6px;font-weight:650">Matches:</div><ul class="guide-matches">${g.matches.map(m => `<li>${esc(m)}</li>`).join('')}</ul>` : ''}${g.best ? `<div class="tiny" style="margin-top:6px;color:var(--primary-strong);font-weight:650">${esc(g.best)}</div>` : ''}</div>`).join('');
}
function renderOverlay() {
  const o = state.overlay; if (!o) return '';
  const name = o.name;
  if (name === 'notifPermission') {
    return `<div class="overlay dialog-wrap"><div class="dialog"><h3>Allow BlockAds to send you notifications?</h3><p>BlockAds shows the persistent VPN notification and blocking statistics. The notification permission prompt is simulated.</p><div class="dialog-actions"><button class="btn text" data-action="notifDeny">Don't allow</button><button class="btn primary" data-action="notifAllow">Allow</button></div></div></div>`;
  }
  if (name === 'mlException') {
    const err = state.ml.exceptionError;
    return `<div class="overlay dialog-wrap"><div class="dialog"><h3>Add ML exception</h3><input id="ml-exception-input" class="text-input ${err ? 'error' : ''}" data-input="mlExceptionInput" placeholder="example.com" value="${esc(state.ml.exceptionInput || '')}" autocomplete="off">${err ? `<div class="field-error">${esc(err)}</div>` : ''}<div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Cancel</button><button class="btn primary" data-action="addMlException">Add</button></div></div></div>`;
  }
  if (name === 'info') {
    return `<div class="overlay dialog-wrap" data-action="closeOverlay"><div class="dialog"><h3>${esc(o.title || 'Information')}</h3><p>${esc(o.text || '')}</p><div class="dialog-actions"><button class="btn primary" data-action="closeOverlay">Close</button></div></div></div>`;
  }
  if (name === 'externalLink') {
    const [title, text] = EXT_LABELS[o.target] || ['External link', 'This link is unavailable in the simulation.'];
    return `<div class="overlay dialog-wrap" data-action="closeOverlay"><div class="dialog"><h3>${esc(title)}</h3><p>${esc(text)}</p><div class="dialog-actions"><button class="btn primary" data-action="closeOverlay">Close</button></div></div></div>`;
  }
  if (name === 'options') {
    const set = OPTION_SETS[o.key]; if (!set) return '';
    const cur = state.settings[o.key];
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">${esc(set.title)}</div><div class="sheet-sub">${esc(set.sub || '')}</div>${set.options.map(([val, desc]) => `<button class="sheet-btn" style="justify-content:space-between" data-action="pickOption" data-key="${esc(o.key)}" data-value="${esc(val)}"><span><b>${esc(val)}</b>${desc ? `<span class="tiny muted" style="display:block;font-weight:500;margin-top:2px">${esc(desc)}</span>` : ''}</span>${cur === val ? '<span class="pill-label">Selected</span>' : ''}</button>`).join('')}<div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Cancel</button></div></div></div>`;
  }
  if (name === 'logDetail') {
    const l = state.logs[o.idx]; if (!l) return '';
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div style="display:flex;align-items:start;gap:8px"><div class="grow"><div style="font-size:17px;font-weight:800;word-break:break-all">${esc(l.ip)}</div><div class="pill-label ${l.status === 'allowed' ? '' : 'gray'}" style="margin-top:6px;${l.status === 'blocked' ? 'background:var(--danger-soft);color:var(--danger)' : ''}">${l.status === 'allowed' ? 'Allowed' : 'Blocked'}</div></div><button class="icon-btn" data-action="closeOverlay" title="Close">${icon('close')}</button></div>
      <div style="margin-top:8px"><div class="log-detail-row"><span class="k">Query Type</span><span class="v">${esc(l.proto)}</span></div><div class="log-detail-row"><span class="k">Response Time</span><span class="v">${l.detail && l.detail.includes('ms') ? esc(l.detail) : 'N/A'}</span></div><div class="log-detail-row"><span class="k">Time</span><span class="v">${esc(l.time)}</span></div><div class="log-detail-row"><span class="k">App</span><span class="v">${esc(l.app)}</span></div><div class="log-detail-row"><span class="k">Resolved IP</span><span class="v">${esc(l.ip)}</span></div><div class="log-detail-row"><span class="k">Blocked By</span><span class="v">connection</span></div></div>
      <button class="btn block tonal" style="margin-top:12px" data-action="logDetailToggle" data-idx="${o.idx}">${l.status === 'allowed' ? 'Block this domain' : 'Allow this domain'}</button>
      <div class="tiny muted" style="margin-top:8px;text-align:center">Local simulation only. No firewall or DNS rule is applied.</div>
    </div></div>`;
  }
  if (name === 'firewallAppConfig') {
    const pkg = o.pkg;
    const all = OBSERVED_APPS.user.concat(OBSERVED_APPS.system);
    const app = all.find(a => a.pkg === pkg) || { name: pkg, pkg };
    const r = state.fw.rules[pkg] || { wifi: false, mobile: false, schedule: false };
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div>
      <div class="fw-config-app">${appAvatar(app)}<div class="grow"><div class="app-name">${esc(app.name)}</div><div class="app-pkg">${esc(app.pkg)}</div></div><button class="icon-btn" data-action="fwExternal" title="App info">${icon('open')}</button></div>
      <div class="config-title">Configure Rule</div>
      <div class="config-row"><div class="ic red">${icon('wifi')}</div><div class="grow"><div class="config-name">Block Wi-Fi</div></div><button class="switch red ${r.wifi ? 'on' : ''}" data-action="toggleFwRule" data-pkg="${esc(pkg)}" data-field="wifi" aria-label="Block Wi-Fi"></button></div>
      <div class="config-row"><div class="ic red">${icon('cell')}</div><div class="grow"><div class="config-name">Block Mobile Data</div></div><button class="switch red ${r.mobile ? 'on' : ''}" data-action="toggleFwRule" data-pkg="${esc(pkg)}" data-field="mobile" aria-label="Block Mobile Data"></button></div>
      <div class="config-row"><div class="ic">${icon('clock')}</div><div class="grow"><div class="config-name">Schedule</div><div class="config-sub">Block only during specific hours</div></div><button class="switch ${r.schedule ? 'on' : ''}" data-action="toggleFwRule" data-pkg="${esc(pkg)}" data-field="schedule" aria-label="Schedule"></button></div>
      <div class="row" style="gap:8px;margin-top:12px"><button class="btn primary grow" data-action="closeOverlay">Done</button>${isAppBlocked(pkg) ? `<button class="btn danger" data-action="deleteFwRule" data-pkg="${esc(pkg)}">Delete rule</button>` : ''}</div>
      <div class="tiny muted" style="margin-top:8px;text-align:center">Rule changes update the simulation only. Schedule hours are not editable here.</div>
    </div></div>`;
  }
  if (name === 'firewallMenu') {
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Firewall options</div><button class="sheet-btn" data-action="fwMenuAction" data-value="port">${icon('router')} Port Rules</button><button class="sheet-btn" data-action="fwMenuAction" data-value="refresh">${icon('refresh')} Refresh apps</button><button class="sheet-btn" data-action="fwMenuAction" data-value="user">${icon('group')} ${Object.values(state.fw.rules).length && OBSERVED_APPS.user.every(a => isAppBlocked(a.pkg)) ? 'Disable all user apps' : 'Enable all user apps'}</button><button class="sheet-btn" data-action="fwMenuAction" data-value="system">${icon('chip')} ${OBSERVED_APPS.system.every(a => isAppBlocked(a.pkg)) ? 'Disable all system apps' : 'Enable all system apps'}</button><div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Cancel</button></div></div></div>`;
  }
  if (name === 'domainPresets') {
    const selected = PRESET_PACKS.filter(p => state.presets[p.id]);
    const total = selected.reduce((n, p) => n + p.count, 0);
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Quick Rule Presets</div><div class="sheet-sub">Select one or more preset packs to add at once</div>
      ${PRESET_PACKS.map(p => `<div class="preset-pack ${state.presets[p.id] ? 'selected' : ''}" data-action="togglePreset" data-id="${p.id}"><div class="preset-check">${state.presets[p.id] ? '✓' : ''}</div><div class="grow"><div class="preset-title">${esc(p.title)}</div><ul class="preset-rules">${p.rules.map(r => `<li>${esc(r)}</li>`).join('')}</ul></div></div>`).join('')}
      <button class="btn primary block" style="margin-top:6px" data-action="applyPresets">Add ${total} rules</button>
      <div class="tiny muted" style="margin-top:7px;text-align:center">Presets are added to the local Blocklist rule list. No VPN rules are applied.</div>
    </div></div>`;
  }
  if (name === 'domainGuide') {
    const cat = state.guideCat || 'All';
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" style="height:86%;max-height:86%" data-sheet-content><div class="drag-handle"></div><div class="row" style="align-items:start"><div class="grow"><div class="sheet-title" style="font-size:19px">Rule Types &amp; Syntax Guide</div><div class="sheet-sub">Understand how each rule type and policy evaluates traffic.</div></div><button class="btn text" style="padding:4px 8px" data-action="closeOverlay">Cancel</button></div>
      <div class="search-row">${icon('search')}<input id="guide-search" data-input="guideSearch" placeholder="Search filters…" value="${esc(state.guideSearch || '')}" autocomplete="off"></div>
      <div class="chip-row" style="padding-top:0">${[['All','All (43)'],['Domain','Domain'],['IP & Network','IP & Network'],['App & Process','App & Process']].map(([id, label]) => `<button class="chip ${cat === id ? 'active' : ''}" style="padding:6px 10px;font-size:11px" data-action="guideCat" data-value="${id}">${label}</button>`).join('')}</div>
      <div id="guide-list" style="padding-bottom:10px">${renderGuideList()}</div>
      <div class="disclaimer">Android lists 43 rule types. This simulation includes ${GUIDE_TYPES.length} representative types and the observed HOST-SUFFIX content.</div>
    </div></div>`;
  }
  if (name === 'domainReorder') {
    const total = state.domain.rules.whitelist.length + state.domain.rules.blocklist.length;
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Reorder priority</div><div class="sheet-sub">Rules are matched from top to bottom. Drag handles let you change priority on Android.</div>${total ? '<div class="card">Priority editing is not interactive in this simulation. Current rule order is kept.</div>' : '<div class="empty" style="padding:24px 10px"><div class="empty-title">No rules to reorder yet</div><div class="empty-sub">Add a domain rule first.</div></div>'}<div class="dialog-actions"><button class="btn primary" data-action="closeOverlay">Close</button></div></div></div>`;
  }
  if (name === 'domainImport') {
    const t = state.importTarget;
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Import</div><div class="sheet-sub">Import allowed or blocked domains from hosts file, Adblock syntax, or plain text</div>
      <div class="segmented" style="margin-bottom:9px"><button class="${t === 'whitelist' ? 'active' : ''}" data-action="importTarget" data-value="whitelist">Whitelist</button><button class="${t === 'blocklist' ? 'active' : ''}" data-action="importTarget" data-value="blocklist">Blocklist</button></div>
      <div class="row" style="gap:8px"><button class="btn outline grow" data-action="importFile">Import from File</button><button class="btn outline grow" data-action="pasteClipboard">Paste from clipboard</button></div>
      <textarea id="import-text" class="text-input ${state.importError ? 'error' : ''}" style="margin-top:10px" data-input="importText" placeholder="Domain (e.g. example.com)">${esc(state.importText || '')}</textarea>
      ${state.importError ? `<div class="field-error">${esc(state.importError)}</div>` : ''}
      <button class="btn primary block" style="margin-top:10px" data-action="applyImport">Import</button>
      <div class="tiny muted" style="margin-top:7px;text-align:center">Local simulation: one domain per line. File picker and clipboard are not available in a browser.</div>
    </div></div>`;
  }
  if (name === 'domainType') {
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Rule Type</div><div class="sheet-sub">Choose how the rule matches traffic.</div>${RULE_TYPES.map(t => `<button class="sheet-btn" style="justify-content:space-between" data-action="pickRuleType" data-value="${t.type}"><span><b>${t.type}</b><span class="tiny muted" style="display:block;font-weight:500;margin-top:2px">${esc(t.hint)}</span></span>${state.addDomain.type === t.type ? '<span class="pill-label">Selected</span>' : ''}</button>`).join('')}<div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Cancel</button></div></div></div>`;
  }
  if (name === 'domainTarget') {
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Target App</div><div class="sheet-sub">Apply this rule globally or to one observed test app.</div>${['All apps (Global)','SleProbe','Streaming Link Extractor'].map(v => `<button class="sheet-btn" style="justify-content:space-between" data-action="pickDomainTarget" data-value="${esc(v)}"><b>${esc(v)}</b>${state.addDomain.target === v ? '<span class="pill-label">Selected</span>' : ''}</button>`).join('')}<div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Cancel</button></div></div></div>`;
  }
  if (name === 'browserShield') {
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Shield</div><div class="sheet-sub">2 requests blocked on this mocked page. Request counts are sample data; the page is not loaded.</div><button class="btn primary block" data-action="goLogsFromSheet">View Logs</button><div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Close</button></div></div></div>`;
  }
  if (name === 'browserMenu') {
    return `<div class="overlay sheet-wrap" data-action="closeOverlay"><div class="bottom-sheet" data-sheet-content><div class="drag-handle"></div><div class="sheet-title">Browser menu</div><button class="sheet-btn" data-action="browserReload">${icon('refresh')} Reload mocked page</button><button class="sheet-btn" data-action="browserSiteInfo">${icon('info')} Site info</button><button class="sheet-btn" data-action="browserExternal">${icon('open')} Open in external browser (unavailable)</button><button class="sheet-btn" data-action="backHome">${icon('home')} Back to Home</button><div class="dialog-actions"><button class="btn text" data-action="closeOverlay">Close</button></div></div></div>`;
  }
  return '';
}

const SCREENS = {
  onboarding: renderOnboarding, home: renderHome, stats: renderStats, logs: renderLogs,
  filter: renderFilter, filterDetail: renderFilterDetail, firewall: renderFirewall,
  domainRules: renderDomainRules, addDomain: renderAddDomain, settings: renderSettings,
  dns: renderDns, theme: renderTheme, navigation: renderNavigation, language: renderLanguage,
  ml: renderMl, browser: renderBrowser
};
function render() {
  const app = $('#app'); if (!app) return;
  applyDeviceTheme();
  const html = (SCREENS[state.screen] || renderHome)() + renderOverlay();
  app.innerHTML = html;
  const body = app.querySelector('.screen-body');
  if (body) body.scrollTop = state._scroll || 0;
}
function go(screen) { state.screen = screen; state.overlay = null; state._scroll = 0; render(); }

function handleAction(action, ds, actionEl) {
  const s = state.settings;
  switch (action) {
    // Onboarding
    case 'obDns': state.onboarding.dns = ds.value; render(); return true;
    case 'obNotif': state.onboarding.notifGranted = true; render(); toast('Notification permission simulated as allowed'); return true;
    case 'obBattery': state.onboarding.batteryDone = true; render(); toast('Battery optimization step simulated'); return true;
    case 'obCrash': state.onboarding.crash = ds.value; render(); return true;
    case 'obSkip': state.screen = 'home'; state._scroll = 0; render(); return true;
    case 'obNext':
      if (state.onboarding.page >= 6) { state.screen = 'home'; state.protected = false; state._scroll = 0; render(); }
      else { state.onboarding.page += 1; render(); }
      return true;
    // Home
    case 'nav': nav(ds.tab); return true;
    case 'external': state.overlay = { name: 'externalLink', target: ds.name }; render(); return true;
    case 'openBrowser': state.browser = { shield: 2, url: 'm.youtube.com' }; go('browser'); return true;
    case 'goStats': state.statsRange = state.statsRange || '24 Hours'; go('stats'); return true;
    case 'goLogs': go('logs'); return true;
    case 'backHome': go('home'); return true;
    case 'toggleHomeEdit': state.homeEdit = !state.homeEdit; render(); return true;
    case 'removeWidget': state.homeWidgets[ds.widget] = false; render(); toast('Widget removed from Home (simulation)'); return true;
    case 'toggleVpn':
      if (state.protected) { state.protected = false; render(); toast('Protection stopped (simulated)'); }
      else { state.overlay = { name: 'notifPermission' }; render(); }
      return true;
    case 'notifAllow': state.overlay = null; state.protected = true; state.onboarding.notifGranted = true; render(); toast('Protection enabled (simulated local VPN)'); return true;
    case 'notifDeny': state.overlay = null; render(); toast('Notification permission denied; protection stays off'); return true;
    case 'tipDismiss': state.tipIndex = 0; state.homeWidgets.tip = false; render(); toast('Tip dismissed'); return true;
    case 'tipAllow': state.tipIndex = 0; state.homeWidgets.tip = false; render(); toast('Battery optimization prompt is simulated'); return true;
    // Statistics
    case 'statsRange': state.statsRange = ds.value; render(); return true;
    case 'zoomOut': toast('Chart zoom out (display only)'); return true;
    case 'zoomIn': toast('Chart zoom in (display only)'); return true;
    // Logs
    case 'logFilter': state.logFilter = ds.value; render(); return true;
    case 'logTime': toast('Time-range filter is sample data only'); return true;
    case 'logApp': {
      const order = ['All Apps', 'WebView Shell', 'Unknown'];
      const next = order[(order.indexOf(state.logAppFilter) + 1) % order.length];
      state.logAppFilter = next; render(); return true;
    }
    case 'openLog': state.overlay = { name: 'logDetail', idx: +ds.idx }; render(); return true;
    case 'quickLogToggle': {
      const l = state.logs[+ds.idx]; if (l) { l.status = l.status === 'allowed' ? 'blocked' : 'allowed'; render(); toast(`Marked ${l.status} in local sample log`); }
      return true;
    }
    case 'logDetailToggle': {
      const l = state.logs[+ds.idx]; if (l) { l.status = l.status === 'allowed' ? 'blocked' : 'allowed'; render(); toast(`Marked ${l.status} in local sample log`); }
      return true;
    }
    // Filter
    case 'filterChip': state.filterChip = ds.value; render(); return true;
    case 'filterSearch': state.overlay = { name: 'info', title: 'Filter search', text: 'Filter search was visible in the Filter Setup toolbar but its overlay was not captured in the walkthrough. Use the filter cards and chips below.' }; render(); return true;
    case 'openFilter': state.filterDetail = ds.id; state.screen = 'filterDetail'; state.overlay = null; state._scroll = 0; render(); return true;
    case 'starFilter': { const f = state.filters.find(x => x.id === ds.id); if (f) { f.starred = !f.starred; render(); toast(f.starred ? 'Filter starred' : 'Star removed'); } return true; }
    case 'backFilter': state.screen = 'filter'; state._scroll = 0; render(); return true;
    case 'toggleFilterEnabled': { const f = state.filters.find(x => x.id === state.filterDetail); if (f) { f.enabled = !f.enabled; render(); toast(f.enabled ? `${f.name} enabled (simulated)` : `${f.name} disabled (simulated)`); } return true; }
    case 'updateFilter': { const f = state.filters.find(x => x.id === state.filterDetail); if (f) { f.updated = 'Just now'; render(); toast('Filter update simulated; no download occurred'); } return true; }
    // Firewall
    case 'toggleFirewall': state.firewallEnabled = !state.firewallEnabled; render(); toast(state.firewallEnabled ? 'Firewall enabled (simulated)' : 'Firewall disabled'); return true;
    case 'toggleFwSearch': state.fw.searchOpen = !state.fw.searchOpen; if (!state.fw.searchOpen) state.fw.search = ''; render(); return true;
    case 'openFwMenu': state.overlay = { name: 'firewallMenu' }; render(); return true;
    case 'toggleFwPrompt': state.fw.prompt = !state.fw.prompt; render(); return true;
    case 'fwTab': state.fw.tab = ds.value; state.fw.filter = 'all'; render(); return true;
    case 'fwFilter': state.fw.filter = ds.value; render(); return true;
    case 'openFwApp': state.overlay = { name: 'firewallAppConfig', pkg: ds.pkg }; render(); return true;
    case 'toggleFwApp': {
      const pkg = ds.pkg;
      if (isAppBlocked(pkg)) delete state.fw.rules[pkg];
      else { state.fw.rules[pkg] = { wifi: true, mobile: true, schedule: false }; state.firewallEnabled = true; toast('Firewall enabled for app rule (simulated)'); }
      render(); return true;
    }
    // Domain Rules
    case 'openSheet': {
      if (ds.sheet === 'domainGuide') { state.guideCat = 'All'; state.guideSearch = ''; }
      state.overlay = { name: ds.sheet }; render(); return true;
    }
    case 'domainTab': state.domain.tab = ds.value; state.domain.search = ''; render(); return true;
    case 'openAddDomain':
      state.addDomain = { type: 'HOST-SUFFIX', param: '', policy: 'DIRECT', target: 'All apps (Global)', error: false };
      state.screen = 'addDomain'; state.overlay = null; state._scroll = 0; render(); return true;
    case 'addYouTubePreset':
      [['youtube.com','PROXY'],['googlevideo.com','PROXY'],['ytimg.com','PROXY']].forEach(([p, pol]) => state.domain.rules.sni.push({ type: 'HOST-SUFFIX', param: p, policy: pol, target: 'SNI Proxy' }));
      render(); toast('YouTube SNI preset added (simulated)'); return true;
    case 'deleteRule': {
      const d = state.domain; const arr = d.tab === 'sni' ? d.rules.sni : d.rules[d.tab];
      arr.splice(+ds.idx, 1); render(); toast('Rule deleted (local simulation)'); return true;
    }
    case 'cancelAddDomain': state.screen = 'domainRules'; state.overlay = null; state._scroll = 0; render(); return true;
    case 'setPolicy': state.addDomain.policy = ds.value; render(); return true;
    case 'saveDomain': {
      const a = state.addDomain; const param = a.param.trim();
      if (!param) { a.error = true; render(); toast('Enter a value for Param'); return true; }
      if (!/^[a-zA-Z0-9_.*:-]+$/.test(param)) { a.error = true; render(); toast('Param contains unsupported characters (simulation)'); return true; }
      const tab = state.domain.tab === 'sni' ? 'sni' : state.domain.tab;
      state.domain.rules[tab].push({ type: a.type, param, policy: a.policy, target: a.target });
      state.domain.tab = tab; state.screen = 'domainRules'; state.overlay = null; state._scroll = 0; render();
      toast(`Rule added to ${tab === 'sni' ? 'SNI Proxy' : tab === 'whitelist' ? 'Whitelist' : 'Blocklist'} (local simulation)`); return true;
    }
    default: return false;
  }
}

function handleAction2(action, ds, actionEl) {
  const s = state.settings;
  switch (action) {
    // Settings
    case 'toggleSetting': {
      const key = ds.key;
      if (key === 'mlEnabled') {
        state.ml.enabled = !state.ml.enabled;
        if (!state.ml.enabled) state.ml.pausedUntil = null;
        render(); toast(state.ml.enabled ? 'ML classifier enabled (simulated)' : 'ML classifier disabled (simulated)'); return true;
      }
      if (!(key in s)) return false;
      s[key] = !s[key];
      if (key === 'dynamicColor' && s[key]) toast('Dynamic color simulated; selected accent is kept');
      render(); return true;
    }
    case 'openOptions': state.overlay = { name: 'options', key: ds.key }; render(); return true;
    case 'placeholder': state.overlay = { name: 'info', title: ds.title || 'Placeholder', text: ds.text || 'This screen is not simulated.' }; render(); return true;
    case 'openDns': state.dnsTab = 'builtin'; state.dnsFilter = 'All'; go('dns'); return true;
    case 'openMl': go('ml'); return true;
    case 'openTheme': go('theme'); return true;
    case 'openNav': go('navigation'); return true;
    case 'openLang': go('language'); return true;
    case 'backSettings': go('settings'); return true;
    case 'externalLink': state.overlay = { name: 'externalLink', target: ds.name }; render(); return true;
    // DNS
    case 'pickDns': s.dns = ds.value; render(); toast(`DNS server set to ${s.dns} (simulated)`); return true;
    case 'dnsTab': state.dnsTab = ds.value; render(); return true;
    case 'dnsFilterChip': state.dnsFilter = ds.value; render(); return true;
    case 'dnsLeak': state.overlay = { name: 'info', title: 'DNS Leak Test', text: 'DNS leak testing requires real DNS queries and is unavailable in this offline simulation. Simulated sample result: no leak detected.' }; render(); return true;
    case 'dnsPing': toast('Ping simulation complete; built-in list order kept'); return true;
    case 'dnsFastest': s.dns = 'System Default'; s.dnsResponse = s.dnsResponse; render(); toast('Fastest DNS selected: System Default (simulated)'); return true;
    // Theme & navigation
    case 'setTheme': s.theme = ds.value; render(); toast(`Theme: ${s.theme} (simulation)`); return true;
    case 'setAccent': s.accent = ds.value; render(); return true;
    case 'pickLanguage': s.language = ds.value; render(); if (!['English','System'].includes(s.language)) toast('Language selection is simulated; UI text stays English'); return true;
    // ML classifier
    case 'toggleMlEnabled': state.ml.enabled = !state.ml.enabled; if (!state.ml.enabled) state.ml.pausedUntil = null; render(); return true;
    case 'pauseMl': { const mins = +ds.min; state.ml.pausedUntil = Date.now() + mins * 60000; state.ml.pauseChoice = mins; render(); toast(`ML rules paused for ${mins === 15 ? '15 min' : mins === 60 ? '1 hour' : '24 hours'} (simulated)`); return true; }
    case 'resumeMl': state.ml.pausedUntil = null; state.ml.pauseChoice = null; render(); toast('ML classifier resumed'); return true;
    case 'openMlException': state.ml.exceptionInput = ''; state.ml.exceptionError = ''; state.overlay = { name: 'mlException' }; render(); return true;
    case 'addMlException': {
      const val = (state.ml.exceptionInput || '').trim().toLowerCase();
      if (!val) { state.ml.exceptionError = 'Enter a domain.'; render(); return true; }
      if (!/^[a-z0-9.-]+\.[a-z]{2,}$/.test(val)) { state.ml.exceptionError = 'Enter a valid domain, for example example.com.'; render(); return true; }
      if (state.ml.exceptions.includes(val)) { state.ml.exceptionError = 'This domain is already in the exceptions list.'; render(); return true; }
      state.ml.exceptions.push(val); state.overlay = null; render(); toast(`Exception added: ${val} (local simulation)`); return true;
    }
    case 'removeMlException': state.ml.exceptions.splice(+ds.idx, 1); render(); return true;
    case 'allowDynamic': { const r = state.ml.dynamic[+ds.idx]; if (r) { if (!state.ml.exceptions.includes(r.domain)) state.ml.exceptions.push(r.domain); state.ml.dynamic.splice(+ds.idx, 1); render(); toast('Allowed and added to exceptions (local simulation)'); } return true; }
    case 'removeDynamic': state.ml.dynamic.splice(+ds.idx, 1); render(); return true;
    case 'clearDynamic': state.ml.undoDynamic = state.ml.dynamic.slice(); state.ml.dynamic = []; render(); toast('Dynamic rules cleared (simulation)'); return true;
    case 'restoreDynamic': if (state.ml.undoDynamic) { state.ml.dynamic = state.ml.undoDynamic; state.ml.undoDynamic = null; render(); } return true;
    // Browser
    case 'browserReload': state.overlay = null; render(); toast('Mocked page reloaded (no network)'); return true;
    case 'browserHome': toast('Mocked browser is already on its home placeholder'); return true;
    case 'browserSiteInfo': state.overlay = { name: 'info', title: 'Site Info', text: 'm.youtube.com (mocked). This page is static placeholder content; no TLS certificate, cookies or network data exist in the simulation.' }; render(); return true;
    case 'browserFloat': toast('Floating video is an Android picture-in-picture feature; unavailable in simulation'); return true;
    case 'browserExternal': state.overlay = { name: 'info', title: 'External browser', text: 'Opening external browsers is disabled in this simulation.' }; render(); return true;
    case 'goLogsFromSheet': state.overlay = null; go('logs'); return true;
    // Overlays / generic
    case 'closeOverlay': state.overlay = null; render(); return true;
    case 'pickOption': {
      const key = ds.key; s[key] = ds.value; state.overlay = null; render();
      toast(key === 'dnsResponse' ? `DNS response type: ${s[key]} (simulated)` : `${key}: ${s[key]} (simulated)`); return true;
    }
    case 'logDetailToggle': {
      const l = state.logs[+ds.idx]; if (l) { l.status = l.status === 'allowed' ? 'blocked' : 'allowed'; render(); toast(`Marked ${l.status} in local sample log`); } return true;
    }
    case 'firewallAppModal': return true;
    case 'fwExternal': toast('Opening Android app info is unavailable in simulation'); return true;
    case 'toggleFwRule': {
      const pkg = ds.pkg, field = ds.field;
      const r = state.fw.rules[pkg] ? { ...state.fw.rules[pkg] } : { wifi: false, mobile: false, schedule: false };
      r[field] = !r[field];
      if (ds.field === 'schedule' && r.schedule) toast('Schedule hours are simulated; toggle only');
      if (r.wifi || r.mobile || r.schedule) state.fw.rules[pkg] = r; else delete state.fw.rules[pkg];
      if ((r.wifi || r.mobile) && !state.firewallEnabled) state.firewallEnabled = true;
      render(); return true;
    }
    case 'deleteFwRule': delete state.fw.rules[ds.pkg]; render(); toast('Rule deleted (simulation)'); return true;
    case 'fwMenuAction': {
      state.overlay = null;
      if (ds.value === 'port') { state.overlay = { name: 'info', title: 'Port Rules', text: 'Port Rules screen was not captured in the walkthrough. Placeholder only.' }; render(); }
      else if (ds.value === 'refresh') { render(); toast('App list refreshed (simulation)'); }
      else if (ds.value === 'user' || ds.value === 'system') {
        const apps = OBSERVED_APPS[ds.value];
        const allBlocked = apps.every(a => isAppBlocked(a.pkg));
        apps.forEach(a => { if (allBlocked) delete state.fw.rules[a.pkg]; else { state.fw.rules[a.pkg] = { wifi: true, mobile: true, schedule: false }; state.firewallEnabled = true; } });
        render(); toast(allBlocked ? `All ${ds.value} app rules cleared` : `All ${ds.value} apps blocked (simulation)`);
      }
      return true;
    }
    case 'togglePreset': state.presets[ds.id] = !state.presets[ds.id]; render(); return true;
    case 'applyPresets': {
      const selected = PRESET_PACKS.filter(p => state.presets[p.id]);
      if (!selected.length) { toast('Select at least one preset pack'); return true; }
      selected.forEach(p => p.rules.forEach(raw => {
        const first = raw.indexOf(','), last = raw.lastIndexOf(',');
        const type = first > -1 ? raw.slice(0, first).trim() : 'AND';
        const policy = last > first ? raw.slice(last + 1).trim() : 'REJECT';
        const param = first > -1 && last > first ? raw.slice(first + 1, last).trim() : raw;
        state.domain.rules.blocklist.push({ type, param, policy, target: 'All apps (Global)' });
      }));
      state.presets = {}; state.overlay = null; state.domain.tab = 'blocklist'; go('domainRules');
      toast(`Added ${selected.reduce((n, p) => n + p.count, 0)} preset rules to Blocklist (simulation)`); return true;
    }
    case 'guideCat': state.guideCat = ds.value; render(); return true;
    case 'importTarget': state.importTarget = ds.value; state.importError = ''; render(); return true;
    case 'importFile': toast('File picker is unavailable in browser simulation; type domains into the box'); return true;
    case 'pasteClipboard': { const ta = $('#import-text'); if (ta) ta.focus(); toast('Clipboard access is unavailable; type or paste manually with Ctrl+V'); return true; }
    case 'applyImport': {
      const raw = (state.importText || '').split(/\r?\n/).map(x => x.trim()).filter(Boolean);
      const target = state.importTarget === 'whitelist' ? 'whitelist' : 'blocklist';
      let added = 0, skipped = 0;
      raw.forEach(line => {
        if (line.startsWith('#') || line.startsWith('!')) return;
        let d = line;
        if (/^0\.0\.0\.0\s+/.test(d)) d = d.split(/\s+/)[1] || '';
        d = d.replace(/^\|\|/, '').replace(/\^$/, '').replace(/^@@\|\|/, '').trim().toLowerCase();
        if (!/^[a-z0-9.-]+\.[a-z]{2,}$/.test(d)) { skipped += 1; return; }
        if (state.domain.rules[target].some(r => r.param === d)) { skipped += 1; return; }
        state.domain.rules[target].push({ type: 'HOST-SUFFIX', param: d, policy: target === 'whitelist' ? 'DIRECT' : 'REJECT', target: 'All apps (Global)' });
        added += 1;
      });
      if (!added) { state.importError = raw.length ? 'No valid new domains found.' : 'Paste or type at least one domain.'; render(); return true; }
      state.importText = ''; state.importError = ''; state.overlay = null; state.domain.tab = target; go('domainRules');
      toast(`Imported ${added} domain${added === 1 ? '' : 's'}${skipped ? `, skipped ${skipped}` : ''} (local simulation)`); return true;
    }
    case 'pickRuleType': state.addDomain.type = ds.value; state.overlay = null; render(); return true;
    case 'pickDomainTarget': state.addDomain.target = ds.value; state.overlay = null; render(); return true;
    default: return false;
  }
}

const appEl = document.getElementById('app');
appEl.addEventListener('click', (e) => {
  const actionEl = e.target.closest('[data-action]');
  if (!actionEl) return;
  if (actionEl.classList.contains('overlay') && e.target.closest('.bottom-sheet, .dialog')) return;
  const ds = actionEl.dataset;
  const ok = handleAction(ds.action, ds, actionEl) || handleAction2(ds.action, ds, actionEl);
  if (!ok) console.warn('Unhandled action:', ds.action);
});
appEl.addEventListener('input', (e) => {
  const t = e.target; const kind = t.dataset && t.dataset.input; if (!kind) return;
  if (kind === 'fwSearch') {
    state.fw.search = t.value; const box = document.getElementById('fw-list'); if (box) box.innerHTML = firewallListHtml();
  } else if (kind === 'domainSearch') {
    state.domain.search = t.value; const box = document.getElementById('domain-list'); if (box) box.innerHTML = domainListHtml();
  } else if (kind === 'addDomainParam') {
    state.addDomain.param = t.value; state.addDomain.error = false; t.classList.remove('error');
    const err = t.parentElement.querySelector('.field-error'); if (err) err.remove();
    const prev = document.getElementById('rule-preview');
    if (prev) prev.textContent = `${state.addDomain.type},${t.value || '<param>'},${state.addDomain.policy}`;
  } else if (kind === 'customDns') {
    state.customDnsInput = t.value;
  } else if (kind === 'mlExceptionInput') {
    state.ml.exceptionInput = t.value; state.ml.exceptionError = ''; t.classList.remove('error');
    const err = t.parentElement.querySelector('.field-error'); if (err) err.remove();
  } else if (kind === 'guideSearch') {
    state.guideSearch = t.value; const box = document.getElementById('guide-list'); if (box) box.innerHTML = renderGuideList();
  } else if (kind === 'importText') {
    state.importText = t.value; state.importError = ''; t.classList.remove('error');
    const err = t.parentElement.querySelector('.field-error'); if (err) err.remove();
  }
});
appEl.addEventListener('scroll', (e) => {
  if (e.target && e.target.classList && e.target.classList.contains('screen-body')) state._scroll = e.target.scrollTop;
}, true);
appEl.addEventListener('keydown', (e) => {
  if (e.key === 'Escape' && state.overlay) { state.overlay = null; render(); }
  if (e.key === 'Enter' && e.target.id === 'ml-exception-input') { const ok = handleAction2('addMlException', {}, null); }
  if (e.key === 'Enter' && e.target.id === 'domain-param') { handleAction('saveDomain', {}, null); }
});

document.getElementById('btn-onboarding').addEventListener('click', () => { state = defaultState(); render(); });
document.getElementById('btn-protected').addEventListener('click', () => {
  state = defaultState(); state.screen = 'home'; state.protected = true; state.firewallEnabled = true;
  state.homeWidgets.tip = false; state.onboarding = { page: 6, dns: 'System Default', notifGranted: true, batteryDone: true, crash: 'no' };
  state._scroll = 0; render();
});
document.getElementById('btn-reset').addEventListener('click', () => { state = defaultState(); render(); toast('Simulation reset'); });

render();
