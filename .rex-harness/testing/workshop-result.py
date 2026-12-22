import sys, xml.etree.ElementTree as ET
tests = list(ET.parse(sys.argv[1]).iter("test-case"))
assert len([case for case in tests if "WorkshopProjectionTests" in case.get("fullname")]) >= 8
failed = [case for case in tests if case.get("result") != "Passed"]
print(len(tests), "PlayMode tests,", len(failed), "failed")
for case in failed:
    print(case.get("name"), case.findtext("failure/message"))
sys.exit(int(bool(failed)))
