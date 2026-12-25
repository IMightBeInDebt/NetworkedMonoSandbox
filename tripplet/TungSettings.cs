using System;
using BepInEx.Configuration;
using UnityEngine;

namespace TungTung
{
    internal class TungSettings
    {
        public static readonly float[] RateSteps = { 1f, 2f, 3f, 4f, 5f, 6f, 8f, 10f, 12f, 15f, 20f };
        public const float SizeMin = 0.5f, SizeMax = 3f, SizeStep = 0.25f;

        public readonly ConfigEntry<bool> Enabled;
        public readonly ConfigEntry<bool> RapidFire;
        public readonly ConfigEntry<float> SpawnRate;
        public readonly ConfigEntry<float> TungSize;
        public readonly ConfigEntry<int> MaxTungs;

        public event Action Changed;

        public TungSettings(ConfigFile cfg)
        {
            Enabled = cfg.Bind("General", "Enabled", true,
                "Turn spawning on or off.");
            RapidFire = cfg.Bind("Spawning", "RapidFire", false,
                "Hold the trigger to keep spawning at SpawnRate.");
            SpawnRate = cfg.Bind("Spawning", "SpawnRate", 5f,
                new ConfigDescription("Tungs per second per hand with rapid fire.",
                    new AcceptableValueRange<float>(RateSteps[0], RateSteps[RateSteps.Length - 1])));
            TungSize = cfg.Bind("Spawning", "TungSize", 1f,
                new ConfigDescription("Size multiplier for new tungs.",
                    new AcceptableValueRange<float>(SizeMin, SizeMax)));
            MaxTungs = cfg.Bind("Performance", "MaxTungs", 30,
                new ConfigDescription("Max tungs alive at once. Oldest go first.",
                    new AcceptableValueRange<int>(5, 100)));

            Enabled.SettingChanged += (_, __) => Changed?.Invoke();
            RapidFire.SettingChanged += (_, __) => Changed?.Invoke();
            SpawnRate.SettingChanged += (_, __) => Changed?.Invoke();
            TungSize.SettingChanged += (_, __) => Changed?.Invoke();
            MaxTungs.SettingChanged += (_, __) => Changed?.Invoke();
        }

        public void StepRate(int dir)
        {
            int idx = 0;
            float best = float.MaxValue;
            for (int i = 0; i < RateSteps.Length; i++)
            {
                float d = Mathf.Abs(RateSteps[i] - SpawnRate.Value);
                if (d < best) { best = d; idx = i; }
            }
            SpawnRate.Value = RateSteps[Mathf.Clamp(idx + dir, 0, RateSteps.Length - 1)];
        }

        public void StepSize(int dir)
        {
            float v = Mathf.Round(TungSize.Value / SizeStep) * SizeStep + dir * SizeStep;
            TungSize.Value = Mathf.Clamp(v, SizeMin, SizeMax);
        }
    }
}
