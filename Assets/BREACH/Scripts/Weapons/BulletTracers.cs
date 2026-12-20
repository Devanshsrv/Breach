using UnityEngine;

namespace Breach.Weapons
{
    /// <summary>
    /// Pooled bullet tracers: a bright streak from the muzzle to where the shot landed, fading over a
    /// few hundredths of a second, plus a short "head" segment that races along it so the eye can follow
    /// the shot. One pool per weapon, built at start (no per-shot allocations).
    /// </summary>
    public class BulletTracers : MonoBehaviour
    {
        [SerializeField] Material m_Material;
        [SerializeField] Color m_Color = new Color(1f, 0.82f, 0.4f, 1f);
        [SerializeField] float m_Width = 0.014f;
        [SerializeField] float m_Life = 0.08f;
        [SerializeField] int m_PoolSize = 12;
        [SerializeField] float m_MaxVisualLength = 120f;

        struct Tracer { public LineRenderer line; public Vector3 a, b; public float born; }
        Tracer[] m_Pool;
        int m_Next;

        void Awake()
        {
            m_Pool = new Tracer[m_PoolSize];
            for (var i = 0; i < m_PoolSize; i++)
            {
                var g = new GameObject("Tracer");
                g.transform.SetParent(transform, false);
                var lr = g.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.sharedMaterial = m_Material;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 1f)); // thin at the muzzle, fat at the far end
                lr.enabled = false;
                m_Pool[i] = new Tracer { line = lr, born = -1f };
            }
        }

        public void Emit(Vector3 from, Vector3 to)
        {
            if (m_Pool == null) return;
            var d = to - from;
            if (d.magnitude > m_MaxVisualLength) to = from + d.normalized * m_MaxVisualLength;
            var i = m_Next;
            m_Next = (m_Next + 1) % m_Pool.Length;
            m_Pool[i].a = from;
            m_Pool[i].b = to;
            m_Pool[i].born = Time.time;
            m_Pool[i].line.enabled = true;
            Draw(ref m_Pool[i], 0f);
        }

        void LateUpdate()
        {
            for (var i = 0; i < m_Pool.Length; i++)
            {
                if (m_Pool[i].born < 0f) continue;
                var u = (Time.time - m_Pool[i].born) / m_Life;
                if (u >= 1f) { m_Pool[i].born = -1f; m_Pool[i].line.enabled = false; continue; }
                Draw(ref m_Pool[i], u);
            }
        }

        void Draw(ref Tracer t, float u)
        {
            // The streak's near end chases the far end, so the line visibly "flies" out and fades.
            var start = Vector3.Lerp(t.a, t.b, Mathf.Clamp01(u * 1.2f) * 0.85f);
            t.line.SetPosition(0, start);
            t.line.SetPosition(1, t.b);
            var c = m_Color;
            c.a *= 1f - u;
            t.line.startColor = c;
            t.line.endColor = c;
            t.line.widthMultiplier = m_Width * (1f + 0.5f * (1f - u));
        }
    }
}
