using Breach.Combat;
using UnityEngine;

namespace Breach.World
{
    /// <summary>Plays one of the procedural loop sounds while enabled (procedural clips can't be saved in the scene).</summary>
    [RequireComponent(typeof(AudioSource))]
    public class LoopingSfx : MonoBehaviour
    {
        public enum Sound { ElectricHum, GasHiss, GeneratorHum, FanLoop }

        [SerializeField] Sound m_Sound = Sound.GeneratorHum;
        [SerializeField] float m_Volume = 0.6f;

        void OnEnable()
        {
            var a = GetComponent<AudioSource>();
            switch (m_Sound)
            {
                case Sound.ElectricHum: a.clip = BreachSfx.electricHum; break;
                case Sound.GasHiss: a.clip = BreachSfx.gasHiss; break;
                case Sound.FanLoop: a.clip = BreachSfx.fanLoop; break;
                default: a.clip = BreachSfx.generatorHum; break;
            }
            a.loop = true;
            a.volume = m_Volume;
            a.Play();
        }
    }
}
