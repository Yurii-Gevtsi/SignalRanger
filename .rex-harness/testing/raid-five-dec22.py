import sys
import xml.etree.ElementTree as ET
sys.stdout.reconfigure(encoding="utf-8")
result = ET.parse(sys.argv[1])
tests = list(result.iter("test-case"))
expected = ["RaidPlanDrawsAllMissionsWithoutRepeatingPreviousOrChangingPreview", "RaidMarkedGroundCanDisappear", "RaidCoreIsOnlyExposedThroughTheTunnel", "RaidHuntMovesAfterResponseAndChainsOnce", "RaidCargoNeedsDifferentCratesAndALivingFighterAtRest", "RaidTransferDoesNotSpendAResponse"] if sys.argv[2]=="EditMode" else ["RaidHunt", "RaidCargo", "RaidTopOpening", "RaidIntercept", "AtlasRaidWaitsForClearBriefingBeforeStartingClock"]
for test in tests:
    print(test.get("name"), test.get("result"), test.findtext("failure/message","")[:320])
print(result.getroot().get("start-time"), len(tests))
if not set(expected).issubset(t.get("name") for t in tests) or any(t.get("result") != "Passed" for t in tests):
    sys.exit(1)
