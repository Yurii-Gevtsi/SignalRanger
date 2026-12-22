import sys
import xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")
cases=[c for c in ET.parse(sys.argv[1]).iter('test-case') if 'ArenaLobbyTests.' in c.get('fullname')]
assert any(c.get('name')=='ArenaTab_ShowsSeasonAndCanJumpToOwnPlace' for c in cases)
for c in cases:
    print(c.get('name'), c.get('result'), c.findtext('failure/message','')[:300])
sys.exit(int(any(c.get('result')!='Passed' for c in cases)))
