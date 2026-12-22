from pathlib import Path
from xml.etree.ElementTree import parse
root=Path(__file__).resolve().parents[2]
results=parse(root/'Logs/crew-combat.xml')
cases=results.findall('.//test-case')
expected={f'{mode}{gear}("{fighter}")' for mode in ('Campaign','Dungeon') for gear in ('','WithHeadwear') for fighter in ('raccoon','alien','golem','robot','dragon')}
assert {case.get('name') for case in cases}==expected, [case.get('name') for case in cases]
for case in cases:
    print(case.get('name'),case.get('result'),(case.findtext('failure/message') or '').strip()[:220])
raise SystemExit(0 if all(c.get('result')=='Passed' for c in cases) else 1)
