import sys
import xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")
tests=[t for t in ET.parse(sys.argv[1]).iter('test-case') if 'Game.Tests.PlayMode.RaidLobbyTests.' in t.get('fullname','')]
assert tests, 'No run for RaidLobbyTests'
for t in tests:
    print(t.get('name'),t.get('result'),t.findtext('failure/message','')[:400])
sys.exit(int(any(t.get('result')!='Passed' for t in tests)))
