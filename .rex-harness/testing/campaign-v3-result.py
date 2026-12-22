import sys
sys.stdout.reconfigure(encoding="utf-8")
from xml.etree import ElementTree as ET
tests = list(ET.parse(sys.argv[1]).iter("test-case"))
assert any("StarAtlasTests.SectorMapShowsConstellationsAndUsesLiveProgress" in case.get("fullname") for case in tests)
failed = [case for case in tests if case.get("result") != "Passed"]
print(len(tests), "PlayMode tests,", len(failed), "failed")
for case in failed:
    print(case.get("name"),case.findtext("failure/message"),case.findtext("failure/stack-trace","")[:300])
sys.exit(int(bool(failed)))
