const fs = require('node:fs');
const assert = require('node:assert/strict');
const [width,height] = fs.readFileSync(__dirname+'/tab-size.txt','utf8').trim().split('|').map(Number);
assert.ok(height > 0 && Math.abs(width-height)<1, 'Equipment filter must be square: '+width+' x '+height);
