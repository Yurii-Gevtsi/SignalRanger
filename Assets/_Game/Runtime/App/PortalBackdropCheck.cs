#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class PortalBackdropCheck : MonoBehaviour
{
    const string Dir="Logs/sword-portal/";
    static string Request => "Temp/portal-backdrop.request";
    [UnityEditor.InitializeOnLoadMethod]
    static void Watch()
    {
        UnityEditor.EditorApplication.update += () => {
            if(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Request)) {
                File.Move(Request,"Temp/portal-backdrop.running");
                UnityEditor.EditorApplication.EnterPlaymode();
            }
        };
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartCapture()
    {
        if (!File.Exists("Temp/portal-backdrop.running") || FindAnyObjectByType<PortalBackdropCheck>()) return;
        var o=new GameObject("Species Capture"); DontDestroyOnLoad(o);o.AddComponent<PortalBackdropCheck>();
    }
    bool Click(string name)
    {
        var b=GameObject.Find(name)?.GetComponent<Button>();
        if (!b || !b.interactable) return false;
        b.onClick.Invoke(); return true;
    }
    IEnumerator Start()
    {
        for (int i = 0; i < 1800 && !GameObject.Find("Play Button"); i++) yield return null;
        yield return new WaitForSecondsRealtime(3);
        foreach (var button in new[] {"Play Button", "Campaign Mode Tab Portal", "Enter Portal", "Portal Page Tab Inventory"})
        {
            if (!Click(button)) { Debug.LogError("Backdrop capture: missing " + button); break; }
            yield return null;
        }
        if (GameObject.Find("Portal Raccoon Preview") && GameObject.Find("Portal Inventory Filters"))
        {
            foreach (var page in new[] {"Inventory", "Shop"})
            {
                if (!Click("Portal Page Tab " + page)) break;
                yield return null;
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes("Captures/portal-and-movement/" + page.ToLowerInvariant() + ".png", tex.EncodeToPNG());
                Destroy(tex);
            }
        }
        File.Delete("Temp/portal-backdrop.running");
        UnityEditor.EditorApplication.ExitPlaymode();
    }
}
#endif
