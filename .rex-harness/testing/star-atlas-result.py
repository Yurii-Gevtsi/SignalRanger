import sys
import xml.etree.ElementTree as ET
case = next(x for x in ET.parse(sys.argv[1]).iter("test-case") if x.get("fullname") == "Game.Tests.PlayMode.StarAtlasTests.PlayOpensLocalizedAtlasAndEachDestinationReturnsToIt")
print(case.get("result"), case.findtext("failure/message") or case.get("fullname"))
sys.exit(0 if case.get("result") == "Passed" else 1)
