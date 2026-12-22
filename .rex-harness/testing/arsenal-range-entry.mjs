import {spawnSync} from "node:child_process";
// The isolated Play Mode regression invokes the same public menu and also checks the range state.
if (process.env.WEAPON_RANGE_ISOLATED_REGRESSION === '1') {
    const run = spawnSync('powershell.exe', ['-NoProfile','-File','.utmp/weapon-audit-capture/test.ps1','-Mode','PlayMode'], {stdio:'inherit'});
    process.exit(run.status ?? 1);
}
const result = spawnSync(process.execPath, ["Captures/weapon12/mcp.mjs","execute_menu_item",JSON.stringify({menu_path:"Tools/Game/Weapon Audit Range"})], {stdio:"inherit"});
process.exit(result.status ?? 1);
