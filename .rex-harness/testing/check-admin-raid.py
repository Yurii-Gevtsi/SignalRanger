from pathlib import Path
from xml.etree.ElementTree import parse
report = Path(__file__).resolve().parents[2] / 'Logs/admin-raid.xml'
tests = parse(report).findall('.//test-case')
assert tests and any('AdminRaidTests.' in test.get('fullname', '') for test in tests)
for test in tests:
    print(test.get('name'), test.get('result'), test.findtext('failure/message') or '')
raise SystemExit(0 if all(test.get('result') == 'Passed' for test in tests) else 1)
