using UnityEngine;
using UnityEngine.UI;

namespace Breach.World
{
    /// <summary>
    /// Small floating "+1 MAGAZINE" style text that appears where an item was taken, drifts up, turns to
    /// face the player and fades out. Used instead of a big panel at head height, so feedback shows up
    /// where you are actually looking (e.g. crouched over a pickup on the floor).
    /// </summary>
    public class PickupToast : MonoBehaviour
    {
        const float k_Life = 1.7f;
        Text m_Text;
        Color m_Color;
        Vector3 m_Start;
        float m_Born;
        Transform m_Head;

        static Material s_Overlay;

        /// <summary>UI material that ignores depth (always on top), shared by runtime-made UI.</summary>
        public static Material OverlayMaterial()
        {
            if (s_Overlay == null)
            {
                s_Overlay = new Material(Shader.Find("UI/Default"));
                s_Overlay.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                s_Overlay.renderQueue = 4000;
            }
            return s_Overlay;
        }

        public static PickupToast Show(Vector3 worldPos, string text, Color color)
        {
            var go = new GameObject("PickupToast", typeof(RectTransform), typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(360f, 70f);
            go.transform.localScale = Vector3.one * 0.0022f;
            var tg = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var trt = (RectTransform)tg.transform;
            trt.SetParent(go.transform, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var t = tg.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 46; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
            t.text = text; t.color = color;
            t.material = OverlayMaterial(); // drawn over the crate / floor it rises from
            var toast = go.AddComponent<PickupToast>();
            toast.m_Text = t; toast.m_Color = color; toast.m_Start = worldPos; toast.m_Born = Time.time;
            toast.m_Head = Camera.main != null ? Camera.main.transform : null;
            toast.Place(0f);
            return toast;
        }

        void Update()
        {
            var u = (Time.time - m_Born) / k_Life;
            if (u >= 1f) { Destroy(gameObject); return; }
            Place(u);
            var c = m_Color; c.a = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
            m_Text.color = c;
        }

        void Place(float u)
        {
            transform.position = m_Start + Vector3.up * (0.25f + 0.25f * u);
            if (m_Head != null)
            {
                var d = transform.position - m_Head.position;
                if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
            }
        }
    }
}
