import sys
from xml.etree.ElementTree import parse

run = parse(sys.argv[1]).getroot()
cases = run.findall(".//test-case")
assert len(cases) >= 5
for case in cases:
    print(case.get("name"), case.get("result"), (case.findtext("failure/message") or "").strip()[:240])
raise SystemExit(0 if all(case.get("result") == "Passed" for case in cases) else 1)
