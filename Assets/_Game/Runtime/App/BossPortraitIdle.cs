using UnityEngine;

namespace Game.App
{
    internal sealed class BossPortraitIdle : MonoBehaviour
    {
        private void LateUpdate()
        {
            var rise = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 1.8f);
            transform.localScale = new Vector3(1f - .008f * rise, 1f + .022f * rise, 1f);
        }
    }
}
