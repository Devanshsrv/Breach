using System.Collections.Generic;
using UnityEngine;

namespace Breach.Combat
{
    /// <summary>
    /// Keeps game audio alive on Quest.
    /// All game sounds are generated in code (BreachSfx). Whenever Unity re-initialises its audio
    /// system (output device change, headset put on/off, system audio routing) those clips lose their
    /// samples and every source playing them goes silent for good. This watchdog:
    ///  - listens for AudioSettings.OnAudioConfigurationChanged and repairs at once;
    ///  - every 2 s checks sources for dead clips (no samples) and swaps in rebuilt ones, restarting loops;
    ///  - un-pauses the listener when the app regains focus;
    ///  - never calls AudioSettings.Reset itself (that is exactly what wipes the clips).
    /// It also plays a quiet 2D facility ambience and logs the real output level as "BREACH_AUDIO".
    /// </summary>
    public class AudioWatchdog : MonoBehaviour
    {
        [SerializeField] float m_Interval = 2f;

        readonly float[] m_Samples = new float[512];
        float m_Next;
        int m_Logs, m_Repairs;
        AudioSource m_Ambience;

        public int repairs => m_Repairs;
        public float lastRms { get; private set; }

        static AudioWatchdog s_Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (s_Instance != null) return;
            var go = new GameObject("AudioWatchdog");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<AudioWatchdog>();
        }

        void Awake()
        {
            m_Ambience = gameObject.AddComponent<AudioSource>();
            m_Ambience.loop = true;
            m_Ambience.spatialBlend = 0f;
            m_Ambience.volume = 0.16f;
            m_Ambience.priority = 200;
            m_Ambience.clip = BreachSfx.ambience;
            m_Ambience.Play();
            AudioSettings.OnAudioConfigurationChanged += OnConfigurationChanged;
        }

        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= OnConfigurationChanged;

        void Start()
        {
            var c = AudioSettings.GetConfiguration();
            Debug.Log("BREACH_AUDIO start: rate=" + c.sampleRate + " speakers=" + c.speakerMode + " dsp=" + c.dspBufferSize);
        }

        void OnConfigurationChanged(bool deviceWasChanged)
        {
            Debug.Log("BREACH_AUDIO configuration changed (device changed: " + deviceWasChanged + ") - repairing clips");
            Repair(true);
        }

        void OnApplicationFocus(bool focus)
        {
            Debug.Log("BREACH_AUDIO focus " + focus);
            if (!focus) return;
            AudioListener.pause = false;
            Repair(false);
            m_Next = Time.unscaledTime + 1f;
        }

        void OnApplicationPause(bool paused) => Debug.Log("BREACH_AUDIO pause " + paused);

        /// <summary>Swaps rebuilt clips into every source whose clip lost its data; restarts loops.</summary>
        public int Repair(bool restartLoops)
        {
            var fixedCount = 0;
            foreach (var a in Resources.FindObjectsOfTypeAll<AudioSource>())
            {
                if (a == null || !a.gameObject.scene.IsValid() && a.gameObject != gameObject) continue;
                var clip = a.clip;
                if (clip == null) continue;
                var dead = clip.samples == 0;
                if (dead)
                {
                    var fresh = BreachSfx.ByName(clip.name);
                    if (fresh == null) continue;
                    a.clip = fresh;
                    fixedCount++;
                }
                if ((dead || restartLoops) && a.loop && a.isActiveAndEnabled && (dead || !a.isPlaying)) a.Play();
            }
            if (fixedCount > 0)
            {
                m_Repairs++;
                Debug.Log("BREACH_AUDIO repaired " + fixedCount + " sources");
            }
            return fixedCount;
        }

        void Update()
        {
            if (Time.unscaledTime < m_Next) return;
            m_Next = Time.unscaledTime + m_Interval;

            AudioListener.GetOutputData(m_Samples, 0);
            var sum = 0f;
            foreach (var s in m_Samples) sum += s * s;
            lastRms = Mathf.Sqrt(sum / m_Samples.Length);

            // Ambience should always be audible: if its clip died or it stopped, repair everything.
            if (m_Ambience != null && (m_Ambience.clip == null || m_Ambience.clip.samples == 0 || !m_Ambience.isPlaying))
                Repair(true);

            if (m_Logs < 900 && (m_Logs < 30 || m_Logs % 15 == 0))
                Debug.Log("BREACH_AUDIO rms=" + lastRms.ToString("F4") + " focus=" + Application.isFocused + " repairs=" + m_Repairs);
            m_Logs++;
        }
    }
}
