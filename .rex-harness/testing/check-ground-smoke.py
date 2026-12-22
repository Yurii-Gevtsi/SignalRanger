from pathlib import Path
from xml.etree import ElementTree as ET
import re
suite = ET.parse(Path('.utmp/pve-bot-rope-review/ground-smoke-test.xml')).getroot()
cases = list(suite.iter('test-case'))
assert len(cases) == 4
for case in cases:
    match = re.search(r'Smoke above hot ground at frame \d+: (\d+) pixels', case.findtext('output') or '')
    print(case.get('name'), match.group(1) if match else 'missing render')
    assert match and int(match.group(1)) >= 8 and case.get('result') == 'Passed'
