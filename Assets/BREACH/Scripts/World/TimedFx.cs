using UnityEngine;

namespace Breach.World
{
    /// <summary>
    /// One-shot expanding effect (impact shockwaves, bursts): scales from Start Scale to End Scale,
    /// fades its renderers' base colour alpha and its light, then destroys itself. Mesh-based, so it
    /// is far cheaper on Quest than a big particle explosion.
    /// </summary>
    public class TimedFx : MonoBehaviour
    {
        [SerializeField] float m_Life = 0.5f;
        [SerializeField] float m_StartScale = 0.3f;
        [SerializeField] float m_EndScale = 4f;
        [SerializeField] Renderer[] m_Renderers;
        [SerializeField] Light m_Light;
        [SerializeField] Color m_Color = new Color(0.5f, 0.9f, 1f, 0.8f);
        [SerializeField] bool m_DestroyAtEnd = true;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock m_Block;
        float m_Start, m_LightStart;

        void OnEnable()
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Start = Time.time;
            if (m_Light != null) m_LightStart = m_Light.intensity;
            Apply(0f);
        }

        void Update()
        {
            var u = Mathf.Clamp01((Time.time - m_Start) / m_Life);
            Apply(u);
            if (u >= 1f)
            {
                if (m_DestroyAtEnd) Destroy(gameObject);
                else gameObject.SetActive(false);
            }
        }

        void Apply(float u)
        {
            var e = 1f - (1f - u) * (1f - u);
            transform.localScale = Vector3.one * Mathf.Lerp(m_StartScale, m_EndScale, e);
            var c = m_Color;
            c.a *= 1f - u;
            if (m_Renderers != null)
                foreach (var r in m_Renderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(m_Block);
                    m_Block.SetColor(k_BaseColor, c);
                    r.SetPropertyBlock(m_Block);
                }
            if (m_Light != null) m_Light.intensity = m_LightStart * (1f - u);
        }
    }
}
