const HEADERS = [
  'receivedAt', 'sessionId', 'eventName', 'zone', 'remainingCoffee',
  'elapsedSeconds', 'buildId', 'outcome',
  // Metric 1: net accuracy vs. shake
  'netNumber', 'netsLeft', 'hit', 'shakeIntensity', 'shakeLevel',
  // extra fields the game already sends
  'eventId', 'sequence', 'level', 'coffeeNumber', 'clientUtc',
  // round summary, sent on session_end rows
  'huntSeconds', 'timeLeft', 'secondsLost', 'scanSeconds', 'roundThrows', 'roundHits',
  'scans', 'roomsVisited', 'totalRooms', 'spotted', 'pushes',
  // NEW - Metric 3: real timer value at round end (also on losses), -1 = no timer
  'secondsLeft',
  // NEW - Metric 4: guard_spotted / guard_push rows
  'penaltySeconds', 'secondsSinceScan', 'watcher'
];

// Older rows were sent before the game recorded the real level name.
const LEVEL_FROM_BUILD = {
  'level-0': 'Level00',
  'progress-check-2026-10-13': 'Level01',
  'level-2': 'Level02',
  'level-3-district': 'Level03',
  'level-4-two-thieves': 'Level04'
};

// LEADERBOARD: its own tab. Analytics keeps using the first tab exactly as before.
const LEADERBOARD_TAB = 'Leaderboard';
const LEADERBOARD_HEADERS = ['receivedAt', 'id', 'name', 'totalSeconds',
  'level1', 'level2', 'level3', 'level4', 'clientUtc', 'buildId'];

function doPost(e) {
  const data = JSON.parse(e.postData.contents);
  // LEADERBOARD: finished runs go to the Leaderboard tab and never touch the analytics tab.
  if (data.eventName === 'leaderboard_entry') return saveLeaderboard_(data);

  const sheet = SpreadsheetApp.getActiveSpreadsheet().getSheets()[0];
  sheet.getRange(1, 1, 1, HEADERS.length).setValues([HEADERS]);
  const row = HEADERS.map(h => h === 'receivedAt' ? new Date()
    : (data[h] === undefined ? '' : data[h]));
  sheet.appendRow(row);
  return ContentService.createTextOutput('ok');
}

// Read by the Home screen's Playtest Stats page (and by the leaderboard with ?mode=leaderboard).
function doGet(e) {
  // LEADERBOARD: only when the game asks for it. The analytics page calls without it.
  if (e && e.parameter && e.parameter.mode === 'leaderboard') return getLeaderboard_();

  const sheet = SpreadsheetApp.getActiveSpreadsheet().getSheets()[0];
  const values = sheet.getDataRange().getValues();
  const head = values.shift() || [];
  const col = {};
  head.forEach((h, i) => col[h] = i);
  const get = (r, h) => col[h] === undefined ? '' : r[col[h]];
  const num = (r, h) => Number(get(r, h)) || 0;
  // Like num, but returns a fallback when the cell is empty (older rows).
  const numOr = (r, h, fallback) => {
    const v = get(r, h);
    return v === '' || isNaN(Number(v)) ? fallback : Number(v);
  };
  const levelOf = r => {
    const level = String(get(r, 'level'));
    return /^Level\d+$/.test(level) ? level : (LEVEL_FROM_BUILD[get(r, 'buildId')] || 'Other');
  };

  const out = { throws: [], coffees: [], rounds: [], guards: [] };
  values.forEach(r => {
    const name = get(r, 'eventName');
    if (name === 'net_throw' && get(r, 'shakeLevel') !== '') {
      out.throws.push({ level: levelOf(r), shakeLevel: String(get(r, 'shakeLevel')), hit: Math.round(num(r, 'hit')) });
    } else if (name === 'coffee_drunk') {
      out.coffees.push({ level: levelOf(r), zone: String(get(r, 'zone')) });
    } else if (name === 'session_end' && get(r, 'huntSeconds') !== '') {
      const timeLeft = num(r, 'timeLeft');
      out.rounds.push({
        level: levelOf(r), outcome: String(get(r, 'outcome')),
        huntSeconds: num(r, 'huntSeconds'), timeLeft: timeLeft,
        // NEW (Metric 3). Older rows don't have it, so use timeLeft instead.
        secondsLeft: numOr(r, 'secondsLeft', timeLeft),
        secondsLost: num(r, 'secondsLost'), scanSeconds: num(r, 'scanSeconds'),
        roundThrows: Math.round(num(r, 'roundThrows')), roundHits: Math.round(num(r, 'roundHits')),
        scans: Math.round(num(r, 'scans')), roomsVisited: Math.round(num(r, 'roomsVisited')),
        totalRooms: Math.round(num(r, 'totalRooms')), spotted: Math.round(num(r, 'spotted')),
        pushes: Math.round(num(r, 'pushes'))
      });
    } else if (name === 'guard_spotted' || name === 'guard_push') {
      // NEW (Metric 4)
      out.guards.push({
        level: levelOf(r), zone: String(get(r, 'zone')), eventName: name,
        penaltySeconds: num(r, 'penaltySeconds'),
        secondsSinceScan: numOr(r, 'secondsSinceScan', -1)
      });
    }
  });
  return ContentService.createTextOutput(JSON.stringify(out))
    .setMimeType(ContentService.MimeType.JSON);
}

// ---------------- LEADERBOARD ----------------

function leaderboardSheet_() {
  const ss = SpreadsheetApp.getActiveSpreadsheet();
  let sh = ss.getSheetByName(LEADERBOARD_TAB);
  if (!sh) {
    // Put it LAST, so getSheets()[0] is still the analytics tab.
    sh = ss.insertSheet(LEADERBOARD_TAB, ss.getSheets().length);
    sh.appendRow(LEADERBOARD_HEADERS);
  }
  return sh;
}

function saveLeaderboard_(d) {
  const lock = LockService.getScriptLock();
  lock.waitLock(20000);
  try {
    const total = Number(d.totalSeconds);
    if (!(total > 0) || total > 36000) return ContentService.createTextOutput('rejected');
    let name = String(d.name || 'Detective').slice(0, 16);
    if (/^[=+\-@]/.test(name)) name = "'" + name; // never let a name run as a formula
    const n = v => Math.round((Number(v) || 0) * 10) / 10;
    leaderboardSheet_().appendRow([
      new Date(), String(d.id || ''), name, n(total),
      n(d.level1), n(d.level2), n(d.level3), n(d.level4),
      String(d.clientUtc || ''), String(d.buildId || '')
    ]);
    return ContentService.createTextOutput('ok');
  } finally {
    lock.releaseLock();
  }
}

function getLeaderboard_() {
  const values = leaderboardSheet_().getDataRange().getValues();
  values.shift(); // headers
  const entries = values
    .filter(r => Number(r[3]) > 0)
    .map(r => ({
      id: String(r[1]), name: String(r[2]), totalSeconds: Number(r[3]),
      level1: Number(r[4]) || 0, level2: Number(r[5]) || 0,
      level3: Number(r[6]) || 0, level4: Number(r[7]) || 0,
      clientUtc: String(r[8])
    }))
    .sort((a, b) => a.totalSeconds - b.totalSeconds)
    .slice(0, 100);
  return ContentService.createTextOutput(JSON.stringify({ entries: entries }))
    .setMimeType(ContentService.MimeType.JSON);
}
