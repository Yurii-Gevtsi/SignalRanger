import { spawnSync } from 'node:child_process';

const code = `
if (!EditorApplication.isPlaying || Game.App.AppServices.SaveService?.Current == null)
    throw new System.InvalidOperationException("An initialized Unity play session is required.");
if (UnityEngine.Object.FindAnyObjectByType<Game.App.ShopScreenController>() != null)
    throw new System.InvalidOperationException("Close the already-open shop before the probe.");
Game.App.ShopScreenController.Open(null);
var shop = UnityEngine.Object.FindAnyObjectByType<Game.App.ShopScreenController>();
try {
    return string.Join(",", System.Linq.Enumerable.Select(shop.GetComponentsInChildren<UnityEngine.UI.Button>(), b => b.name));
} finally { UnityEngine.Object.Destroy(shop.gameObject); }
`;
const result = spawnSync(process.execPath, ['Captures/weapon12/mcp.mjs', 'execute_code',
    JSON.stringify({ action: 'execute', code })], { encoding: 'utf8' });
const output = result.stdout ?? '';
process.stdout.write(output);
process.stderr.write(result.stderr ?? '');
if (result.error || result.status !== 0 || !output.includes('compiler')) process.exit(2);
if (!output.includes('Shop Tab Arena')) {
    process.stderr.write('The normal shop opener currently exposes the legacy carousel and no Arena tab.\n');
    process.exit(1);
}
