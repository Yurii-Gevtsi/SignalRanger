const fs = require('node:fs');
const assert = require('node:assert/strict');
const [portrait, name, description] = fs.readFileSync(__dirname + '/boss-observed.txt','utf8').trim().split('|');
assert.ok(name && description);
assert.equal(portrait, 'False', 'Selected boss has a duplicate detail portrait');
