import sys
import xml.etree.ElementTree as ET
report=ET.parse(sys.argv[1])
tests=list(report.iter('test-case'))
for t in tests:
 print(t.get('name'),t.get('result'))
names=[t.get("name") for t in tests]
if sys.argv[2]=="PlayMode":
 assert sum(name.startswith("AdminRaidMap") for name in names)==11
 assert set(["RaidHunt","RaidCargo","RaidIntercept","RaidTopOpening","TestDifficultyUsesRaidMenuAndKeepsThePlayerInBattle"]).issubset(names)
else:
 assert set(["RaidReactorNeedsGroundAcrossItsBase","RaidCoreIsOnlyExposedThroughTheTunnel","RaidHuntMovesAfterResponseAndChainsOnce"]).issubset(names)
assert all(t.get("result")=="Passed" for t in tests)
print(len(tests),report.getroot().get("start-time"))
