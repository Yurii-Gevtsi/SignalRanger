const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const capture = path.resolve(process.argv[2]);
const overflow = fs.readFileSync(capture, 'utf8').trim();
assert.equal(overflow, '', 'A visible comparison label overflows its bounds.');
const dir = path.dirname(capture);
const states = path.join(dir, 'comparison-states.json');
if (fs.existsSync(states)) {
    for (const item of JSON.parse(fs.readFileSync(states, 'utf8'))) {
        assert.equal(item.cards, item.sameItem ? 1 : 2, item.screen);
        assert.equal(item.overflow, 0, item.screen);
        assert.ok(item.labelCount >= (item.sameItem ? 5 : 10), item.screen);
        assert.ok(fs.statSync(path.join(dir, item.screen + '.png')).size > 1000, item.screen);
    }
}
