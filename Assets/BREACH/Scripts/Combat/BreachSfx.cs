using UnityEngine;

namespace Breach.Combat
{
    /// <summary>
    /// Lightweight procedurally generated placeholder sound effects (the project has no SFX assets yet).
    /// Each clip is generated once on first use (mono, 22.05 kHz) and cached; no per-shot allocations.
    /// Replace with authored audio later by assigning clips on the components that use these.
    /// </summary>
    public static class BreachSfx
    {
        const int k_Rate = 22050;

        // Script-created clips lose their sample data whenever Unity re-initialises audio (an output
        // device change on Quest, AudioSettings.Reset). A cached clip with no samples is rebuilt on
        // the next access, so sounds can never stay dead.
        static bool Valid(AudioClip c) => c != null && c.samples > 0;

        static System.Collections.Generic.Dictionary<string, System.Reflection.PropertyInfo> s_ByName;

        /// <summary>Fresh clip for a clip name ("SFX_Gunshot"), rebuilding it if needed; null if unknown.</summary>
        public static AudioClip ByName(string clipName)
        {
            if (s_ByName == null)
            {
                s_ByName = new System.Collections.Generic.Dictionary<string, System.Reflection.PropertyInfo>();
                foreach (var p in typeof(BreachSfx).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                {
                    if (p.PropertyType != typeof(AudioClip)) continue;
                    var c = (AudioClip)p.GetValue(null);
                    if (c != null) s_ByName[c.name] = p;
                }
            }
            return s_ByName.TryGetValue(clipName, out var prop) ? (AudioClip)prop.GetValue(null) : null;
        }

        static AudioClip s_Gunshot, s_DryFire, s_MagOut, s_MagIn, s_PlayerHurt, s_EnemyHit, s_EnemyAlert, s_EnemyAttack, s_EnemyDeath, s_Confirm, s_PowerUp, s_Switch, s_Shotgun, s_PumpBack, s_PumpForward, s_ShellIn, s_BruteRoar, s_CrawlerShriek,
            s_ElectricHum, s_SparkCrackle, s_SteamWarn, s_SteamBurst, s_GasHiss, s_ValveSqueak, s_CordPull, s_GeneratorStart, s_GeneratorHum, s_FanLoop, s_Clang,
            s_BlasterCharge, s_BlasterReady, s_BlasterFire, s_BlasterImpact, s_BossRoar, s_BossSlam, s_BossOrbCharge, s_BossOrbFire, s_GlassShatter, s_Ambience, s_Dash;

        // Short air whoosh: evasive dash.
        public static AudioClip dash => Valid(s_Dash) ? s_Dash : s_Dash = Make("SFX_Dash", 0.35f, 50, (t, n, lp) =>
            (n - lp * 0.5f) * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) * 0.7f);

        // Facility ambience: a low ventilation rumble with a faint mains hum (2 s loop, whole cycles).
        public static AudioClip ambience => Valid(s_Ambience) ? s_Ambience : s_Ambience = Make("SFX_Ambience", 2.0f, 49, (t, n, lp) =>
            lp * 1.4f * (0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 0.5f)) + Mathf.Sin(t * 2f * Mathf.PI * 50f) * 0.12f + Mathf.Sin(t * 2f * Mathf.PI * 100f) * 0.05f);

        public static AudioClip gunshot => Valid(s_Gunshot) ? s_Gunshot : s_Gunshot = Make("SFX_Gunshot", 0.32f, 11, (t, n, lp) =>
            (n * 0.85f + lp * 1.4f) * Mathf.Exp(-t * 16f) + Mathf.Sin(t * 2f * Mathf.PI * 62f) * Mathf.Exp(-t * 22f) * 0.9f);

        public static AudioClip dryFire => Valid(s_DryFire) ? s_DryFire : s_DryFire = Make("SFX_DryFire", 0.06f, 12, (t, n, lp) =>
            n * Mathf.Exp(-t * 380f) * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 2600f) * Mathf.Exp(-t * 160f) * 0.35f);

        public static AudioClip magOut => Valid(s_MagOut) ? s_MagOut : s_MagOut = Make("SFX_MagOut", 0.16f, 13, (t, n, lp) =>
            Click(t, 0f, n, 300f) * 0.7f + Click(t, 0.07f, n, 220f) * 0.5f);

        public static AudioClip magIn => Valid(s_MagIn) ? s_MagIn : s_MagIn = Make("SFX_MagIn", 0.18f, 14, (t, n, lp) =>
            lp * 1.8f * Mathf.Exp(-t * 40f) + Mathf.Sin(t * 2f * Mathf.PI * 140f) * Mathf.Exp(-t * 35f) * 0.6f + Click(t, 0.035f, n, 260f) * 0.6f);

        public static AudioClip playerHurt => Valid(s_PlayerHurt) ? s_PlayerHurt : s_PlayerHurt = Make("SFX_PlayerHurt", 0.3f, 15, (t, n, lp) =>
            (Mathf.Sin(t * 2f * Mathf.PI * 85f) * 0.9f + lp * 0.8f) * Mathf.Exp(-t * 12f));

        public static AudioClip enemyHit => Valid(s_EnemyHit) ? s_EnemyHit : s_EnemyHit = Make("SFX_EnemyHit", 0.22f, 16, (t, n, lp) =>
            lp * 1.6f * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 38f)) * Mathf.Exp(-t * 14f));

        public static AudioClip enemyAlert => Valid(s_EnemyAlert) ? s_EnemyAlert : s_EnemyAlert = Make("SFX_EnemyRoar", 1.0f, 17, (t, n, lp) =>
            Growl(t, 1.0f, 95f, 70f, n, lp));

        public static AudioClip enemyAttack => Valid(s_EnemyAttack) ? s_EnemyAttack : s_EnemyAttack = Make("SFX_EnemySwipe", 0.35f, 18, (t, n, lp) =>
            n * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) * 0.55f + Growl(t, 0.35f, 120f, 90f, n, lp) * 0.5f);

        public static AudioClip enemyDeath => Valid(s_EnemyDeath) ? s_EnemyDeath : s_EnemyDeath = Make("SFX_EnemyDeath", 1.3f, 19, (t, n, lp) =>
            Growl(t, 1.3f, 110f, 45f, n, lp));

        // Two rising tones: objective updates, door unlocks, item accepted.
        public static AudioClip confirm => Valid(s_Confirm) ? s_Confirm : s_Confirm = Make("SFX_Confirm", 0.45f, 20, (t, n, lp) =>
            Mathf.Sin(t * 2f * Mathf.PI * (t < 0.15f ? 660f : 990f)) * Mathf.Exp(-(t < 0.15f ? t : t - 0.15f) * 7f) * 0.8f);

        // Rising hum: power restored.
        public static AudioClip powerUp => Valid(s_PowerUp) ? s_PowerUp : s_PowerUp = Make("SFX_PowerUp", 1.2f, 21, (t, n, lp) =>
        {
            var f = Mathf.Lerp(55f, 220f, Mathf.Clamp01(t / 1.0f));
            var saw = 2f * ((t * f) % 1f) - 1f;
            return (saw * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * f * 2f) * 0.4f) * Mathf.Min(1f, t / 0.1f) * Mathf.Clamp01((1.2f - t) / 0.3f);
        });

        // Short mechanical clunk: switches and crate lids.
        public static AudioClip switchClunk => Valid(s_Switch) ? s_Switch : s_Switch = Make("SFX_Switch", 0.2f, 22, (t, n, lp) =>
            lp * 1.5f * Mathf.Exp(-t * 45f) + Mathf.Sin(t * 2f * Mathf.PI * 180f) * Mathf.Exp(-t * 30f) * 0.6f);

        // Shotgun: heavier, longer, lower blast than the rifle.
        public static AudioClip shotgunBlast => Valid(s_Shotgun) ? s_Shotgun : s_Shotgun = Make("SFX_Shotgun", 0.55f, 23, (t, n, lp) =>
            (n * 0.7f + lp * 1.8f) * Mathf.Exp(-t * 9f) + Mathf.Sin(t * 2f * Mathf.PI * 48f) * Mathf.Exp(-t * 12f) * 1.1f);

        public static AudioClip pumpBack => Valid(s_PumpBack) ? s_PumpBack : s_PumpBack = Make("SFX_PumpBack", 0.14f, 24, (t, n, lp) =>
            Click(t, 0f, n, 260f) * 0.8f + lp * 1.2f * Mathf.Exp(-t * 30f) * Mathf.Clamp01(t / 0.03f));

        public static AudioClip pumpForward => Valid(s_PumpForward) ? s_PumpForward : s_PumpForward = Make("SFX_PumpForward", 0.16f, 25, (t, n, lp) =>
            lp * 1.0f * Mathf.Exp(-t * 35f) + Click(t, 0.06f, n, 200f) * 1.0f + Mathf.Sin(t * 2f * Mathf.PI * 160f) * Mathf.Exp(-t * 40f) * 0.4f);

        public static AudioClip shellInsert => Valid(s_ShellIn) ? s_ShellIn : s_ShellIn = Make("SFX_ShellIn", 0.1f, 26, (t, n, lp) =>
            Click(t, 0f, n, 320f) * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 900f) * Mathf.Exp(-t * 90f) * 0.3f);

        public static AudioClip bruteRoar => Valid(s_BruteRoar) ? s_BruteRoar : s_BruteRoar = Make("SFX_BruteRoar", 1.1f, 27, (t, n, lp) =>
            Growl(t, 1.1f, 62f, 48f, n, lp) * 1.2f);

        public static AudioClip crawlerShriek => Valid(s_CrawlerShriek) ? s_CrawlerShriek : s_CrawlerShriek = Make("SFX_CrawlerShriek", 0.5f, 28, (t, n, lp) =>
            (n * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(900f, 600f, t / 0.5f)) * 0.5f) * Mathf.Min(1f, t / 0.02f) * Mathf.Pow(1f - Mathf.Clamp01(t / 0.5f), 1.5f));

        // ---- Phase 3: hazards and machinery. "Loop" clips are 1 s long and use whole-cycle tones so they loop cleanly.
        public static AudioClip electricHum => Valid(s_ElectricHum) ? s_ElectricHum : s_ElectricHum = Make("SFX_ElectricHum", 1.0f, 29, (t, n, lp) =>
            Mathf.Sin(t * 2f * Mathf.PI * 100f) * 0.45f + Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 50f)) * 0.18f + n * 0.12f * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 7f)));

        public static AudioClip sparkCrackle => Valid(s_SparkCrackle) ? s_SparkCrackle : s_SparkCrackle = Make("SFX_SparkCrackle", 0.4f, 30, (t, n, lp) =>
            n * (Click(t, 0f, 1f, 60f) + Click(t, 0.07f, 1f, 90f) * 0.7f + Click(t, 0.16f, 1f, 70f) * 0.8f + Click(t, 0.27f, 1f, 120f) * 0.5f));

        public static AudioClip steamWarn => Valid(s_SteamWarn) ? s_SteamWarn : s_SteamWarn = Make("SFX_SteamWarn", 1.2f, 31, (t, n, lp) =>
            (n - lp) * Mathf.Pow(t / 1.2f, 2f) * 0.7f + (t % 0.3f < 0.08f ? Mathf.Sin(t * 2f * Mathf.PI * 1250f) * 0.35f : 0f));

        public static AudioClip steamBurst => Valid(s_SteamBurst) ? s_SteamBurst : s_SteamBurst = Make("SFX_SteamBurst", 1.6f, 32, (t, n, lp) =>
            (n - lp * 0.6f) * Mathf.Min(1f, t / 0.04f) * Mathf.Clamp01((1.6f - t) / 0.5f));

        public static AudioClip gasHiss => Valid(s_GasHiss) ? s_GasHiss : s_GasHiss = Make("SFX_GasHiss", 1.0f, 33, (t, n, lp) =>
            (n - lp) * 0.5f * (0.8f + 0.2f * Mathf.Sin(t * 2f * Mathf.PI * 3f)) + lp * 0.3f);

        public static AudioClip valveSqueak => Valid(s_ValveSqueak) ? s_ValveSqueak : s_ValveSqueak = Make("SFX_ValveSqueak", 0.25f, 34, (t, n, lp) =>
            Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(700f, 900f, t / 0.25f)) * Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI) * 0.6f + lp * 0.5f * Mathf.Exp(-t * 20f));

        public static AudioClip cordPull => Valid(s_CordPull) ? s_CordPull : s_CordPull = Make("SFX_CordPull", 0.6f, 35, (t, n, lp) =>
            (n * 0.3f + lp) * Mathf.Exp(-t * 4f) * (0.6f + 0.4f * Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 18f))));

        public static AudioClip generatorStart => Valid(s_GeneratorStart) ? s_GeneratorStart : s_GeneratorStart = Make("SFX_GeneratorStart", 1.4f, 36, (t, n, lp) =>
        {
            var f = Mathf.Lerp(12f, 30f, Mathf.Clamp01(t / 0.8f));
            return (lp * 1.4f + n * 0.2f) * (0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * f))) * Mathf.Clamp01((1.4f - t) / 0.4f);
        });

        public static AudioClip generatorHum => Valid(s_GeneratorHum) ? s_GeneratorHum : s_GeneratorHum = Make("SFX_GeneratorHum", 1.0f, 37, (t, n, lp) =>
            (lp * 1.2f + Mathf.Sin(t * 2f * Mathf.PI * 60f) * 0.4f) * (0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * 30f)));

        public static AudioClip fanLoop => Valid(s_FanLoop) ? s_FanLoop : s_FanLoop = Make("SFX_FanLoop", 1.0f, 38, (t, n, lp) =>
            lp * (0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 12f)) + Mathf.Sin(t * 2f * Mathf.PI * 48f) * 0.1f);

        public static AudioClip clang => Valid(s_Clang) ? s_Clang : s_Clang = Make("SFX_Clang", 0.8f, 39, (t, n, lp) =>
            (Mathf.Sin(t * 2f * Mathf.PI * 410f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 1130f) * 0.3f + Mathf.Sin(t * 2f * Mathf.PI * 2390f) * 0.15f) * Mathf.Exp(-t * 6f) + n * Mathf.Exp(-t * 40f) * 0.6f);

        // ---- Phase 4: Breach Blaster and the containment boss.
        // Rising shimmer while the Blaster gathers energy between the hands.
        public static AudioClip blasterCharge => Valid(s_BlasterCharge) ? s_BlasterCharge : s_BlasterCharge = Make("SFX_BlasterCharge", 1.1f, 40, (t, n, lp) =>
        {
            var f = Mathf.Lerp(180f, 720f, Mathf.Pow(t / 1.1f, 1.4f));
            return (Mathf.Sin(t * 2f * Mathf.PI * f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * f * 1.51f) * 0.25f + (n - lp) * 0.15f) * Mathf.Min(1f, t / 0.15f);
        });

        // Bright chime: fully charged / Blaster comes online.
        public static AudioClip blasterReady => Valid(s_BlasterReady) ? s_BlasterReady : s_BlasterReady = Make("SFX_BlasterReady", 0.7f, 41, (t, n, lp) =>
            (Mathf.Sin(t * 2f * Mathf.PI * 880f) + Mathf.Sin(t * 2f * Mathf.PI * 1320f) * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 1760f) * 0.3f) * Mathf.Exp(-t * 4f) * Mathf.Min(1f, t / 0.01f));

        // The blast itself: deep thump + roaring whoosh.
        public static AudioClip blasterFire => Valid(s_BlasterFire) ? s_BlasterFire : s_BlasterFire = Make("SFX_BlasterFire", 1.2f, 42, (t, n, lp) =>
            Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(120f, 40f, t / 1.2f)) * Mathf.Exp(-t * 3.5f) * 1.2f
            + (n * 0.4f + lp * 0.9f) * Mathf.Min(1f, t / 0.02f) * Mathf.Pow(1f - t / 1.2f, 2f));

        public static AudioClip blasterImpact => Valid(s_BlasterImpact) ? s_BlasterImpact : s_BlasterImpact = Make("SFX_BlasterImpact", 1.5f, 43, (t, n, lp) =>
            (lp * 1.6f + n * 0.3f) * Mathf.Exp(-t * 2.6f) + Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(70f, 28f, t / 1.5f)) * Mathf.Exp(-t * 2f));

        public static AudioClip bossRoar => Valid(s_BossRoar) ? s_BossRoar : s_BossRoar = Make("SFX_BossRoar", 2.2f, 44, (t, n, lp) =>
            Growl(t, 2.2f, 70f, 40f, n, lp) + Growl(t, 2.2f, 105f, 62f, n, lp) * 0.5f);

        public static AudioClip bossSlam => Valid(s_BossSlam) ? s_BossSlam : s_BossSlam = Make("SFX_BossSlam", 1.0f, 45, (t, n, lp) =>
            (lp * 2f + n * 0.25f) * Mathf.Exp(-t * 5f) + Mathf.Sin(t * 2f * Mathf.PI * 45f) * Mathf.Exp(-t * 3f) * 0.9f);

        public static AudioClip bossOrbCharge => Valid(s_BossOrbCharge) ? s_BossOrbCharge : s_BossOrbCharge = Make("SFX_BossOrbCharge", 1.1f, 46, (t, n, lp) =>
            Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(90f, 260f, t / 1.1f)) * 0.5f * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 14f)) + lp * 0.4f);

        public static AudioClip bossOrbFire => Valid(s_BossOrbFire) ? s_BossOrbFire : s_BossOrbFire = Make("SFX_BossOrbFire", 0.5f, 47, (t, n, lp) =>
            (Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(420f, 120f, t / 0.5f)) * 0.6f + lp) * Mathf.Exp(-t * 6f));

        public static AudioClip glassShatter => Valid(s_GlassShatter) ? s_GlassShatter : s_GlassShatter = Make("SFX_GlassShatter", 1.3f, 48, (t, n, lp) =>
            (n - lp) * (Click(t, 0f, 1f, 8f) + Click(t, 0.05f, 1f, 14f) * 0.6f + Click(t, 0.13f, 1f, 18f) * 0.5f)
            + Mathf.Sin(t * 2f * Mathf.PI * 2900f) * Mathf.Exp(-t * 7f) * 0.25f + lp * Mathf.Exp(-t * 6f));

        static float Click(float t, float at, float n, float decay)
        {
            var dt = t - at;
            return dt < 0f ? 0f : n * Mathf.Exp(-dt * decay);
        }

        static float Growl(float t, float length, float f0, float f1, float n, float lp)
        {
            var u = Mathf.Clamp01(t / length);
            var f = Mathf.Lerp(f0, f1, u);
            var saw = 2f * ((t * f) % 1f) - 1f;
            var env = Mathf.Min(1f, t / 0.06f) * Mathf.Pow(1f - u, 1.4f);
            return (saw * 0.55f + lp * 0.9f) * (0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 9f)) * env;
        }

        delegate float Synth(float t, float noise, float lowpassedNoise);

        static AudioClip Make(string name, float seconds, int seed, Synth synth)
        {
            var count = Mathf.CeilToInt(seconds * k_Rate);
            var data = new float[count];
            var rng = new System.Random(seed);
            float lp = 0f, peak = 1e-4f;
            for (var i = 0; i < count; ++i)
            {
                var n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.12f; // one-pole low-pass for "body"
                data[i] = synth(i / (float)k_Rate, n, lp);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            var gain = 0.9f / peak;
            for (var i = 0; i < count; ++i)
                data[i] *= gain;
            var clip = AudioClip.Create(name, count, 1, k_Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
