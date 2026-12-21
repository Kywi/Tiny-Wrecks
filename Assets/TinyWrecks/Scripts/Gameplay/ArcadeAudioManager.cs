using TinyWrecks.Config;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
    /// <summary>
    /// Procedural DSP audio engine at 44.1 kHz with 8 per-vehicle engine loops, dual filtered RPM channels,
    /// menu rev previews, multi-voice round-robin SFX pool (zero pitch crosstalk), and SVF-filtered physical effects.
    /// </summary>
    public class ArcadeAudioManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int StyleCount = 9;
        private const int SfxPoolSize = 5;
        private const string MutePrefKey = "TW_AudioMuted";

        public static ArcadeAudioManager Instance { get; private set; }

        private struct SvfFilter
        {
            public float Low;
            public float Band;
            public float High;

            public void Reset()
            {
                Low = 0f;
                Band = 0f;
                High = 0f;
            }

            public void Step(float input, float cutoffHz, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Clamp(cutoffHz, 25f, 11000f) / SampleRate);
                float damp = Mathf.Clamp(1f / Mathf.Max(0.5f, q), 0.08f, 2f);
                Low += f * Band;
                High = input - Low - damp * Band;
                Band += f * High;
            }
        }

        private struct EngineProfile
        {
            public float CrankHz;
            public float[] CylinderGains;
            public float PulseDecay;
            public float ExhaustCutoffHz;
            public float ExhaustQ;
            public float SubWeight;
            public float WhineGain;
            public int WhineMultiplier;
            public float NoiseGain;
            public bool IsElectricServo;
            public float IdlePitch;
            public float MaxPitch;
            public float IdleLpfHz;
            public float ThrottleLpfHz;
            public float BaseVolume;
        }

        private sealed class EngineChannel
        {
            public AudioSource Source;
            public AudioLowPassFilter Lpf;
            public VehicleVisualStyle CurrentStyle;
            public float SmoothedRpm;
            public float SmoothedVolume;
            public float SmoothedCutoff = 900f;
            public float TargetVolume;
            public float TargetPitch = 0.8f;
            public float TargetCutoff = 900f;
            public float TargetPan;
            public bool Active;
        }

        private AudioSource _stingerSource;
        private AudioSource _previewSource;
        private AudioLowPassFilter _previewLpf;
        private AudioSource[] _sfxPool;
        private int _nextSfxVoice;

        private EngineChannel _engineP1;
        private EngineChannel _engineP2;

        private EngineProfile[] _profiles;
        private AudioClip[] _engineClips;
        private AudioClip[] _impactClips;
        private AudioClip _sawClip;
        private AudioClip _severClip;
        private AudioClip _koClip;
        private AudioClip _chimeClip;
        private AudioClip _sirenClip;
        private AudioClip _victoryClip;
        private AudioClip _defeatClip;
        private AudioClip _clickClip;
        private AudioClip _bridgeCrackClip;
        private AudioClip _crusherSlamClip;

        private float _lastImpactTime;
        private float _lastSawTime;
        private float _lastSeverTime;
        private float _lastBridgeCrackTime;
        private float _previewTimer = -1f;
        private VehicleVisualStyle _previewStyle;

        public bool IsMuted { get; private set; }
        public int DistinctEngineClipCount => _engineClips != null ? _engineClips.Length : 0;
        public VehicleVisualStyle ActiveP1Style => _engineP1 != null ? _engineP1.CurrentStyle : VehicleVisualStyle.Buggy;
        public VehicleVisualStyle ActiveP2Style => _engineP2 != null ? _engineP2.CurrentStyle : VehicleVisualStyle.Buggy;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            IsMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;

            BuildProfiles();
            BuildProceduralClips();
            CreateAudioVoices();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float slowScale = Mathf.Clamp(Time.timeScale, 0.22f, 1f);
            float slowPitchFactor = Mathf.Lerp(0.45f, 1f, (slowScale - 0.22f) / 0.78f);

            UpdateLiveEngineChannel(_engineP1, dt, slowPitchFactor);
            UpdateLiveEngineChannel(_engineP2, dt, slowPitchFactor);
            UpdatePreviewChannel(dt);
        }

        public AudioClip GetEngineClip(VehicleVisualStyle style)
        {
            if (_engineClips == null || _engineClips.Length == 0)
            {
                return null;
            }

            int idx = Mathf.Clamp((int)style, 0, _engineClips.Length - 1);
            return _engineClips[idx];
        }

        public bool ToggleMute()
        {
            IsMuted = !IsMuted;
            PlayerPrefs.SetInt(MutePrefKey, IsMuted ? 1 : 0);
            PlayerPrefs.Save();
            if (!IsMuted)
            {
                PlayUiClick();
            }
            else if (_previewSource != null)
            {
                _previewSource.volume = 0f;
            }

            return IsMuted;
        }

        public void UpdateVehicleEngines(VehicleController p1, VehicleController p2, bool inGameplay)
        {
            UpdateChannelTarget(_engineP1, p1, inGameplay, 1.0f);
            UpdateChannelTarget(_engineP2, p2, inGameplay, 0.68f);
        }

        public void PlayEnginePreview(VehicleVisualStyle style)
        {
            if (IsMuted || _previewSource == null)
            {
                return;
            }

            AudioClip clip = GetEngineClip(style);
            if (clip == null)
            {
                return;
            }

            _previewStyle = style;
            _previewTimer = 0f;
            if (_previewSource.clip != clip)
            {
                _previewSource.clip = clip;
            }

            if (!_previewSource.isPlaying)
            {
                _previewSource.Play();
            }
        }

        public void PlayImpact(float intensity)
        {
            if (IsMuted || _impactClips == null || _impactClips.Length == 0)
            {
                return;
            }

            if (Time.unscaledTime - _lastImpactTime < 0.075f)
            {
                return;
            }

            _lastImpactTime = Time.unscaledTime;
            float clamped = Mathf.Clamp01(intensity);
            AudioClip clip = _impactClips[Random.Range(0, _impactClips.Length)];
            float pitch = Mathf.Lerp(0.88f, 1.18f, clamped) * Random.Range(0.95f, 1.05f);
            PlayOnSfxPool(clip, Mathf.Lerp(0.24f, 0.62f, clamped), pitch);
        }

        public void PlaySawHit()
        {
            if (IsMuted || _sawClip == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastSawTime < 0.11f)
            {
                return;
            }

            _lastSawTime = Time.unscaledTime;
            PlayOnSfxPool(_sawClip, 0.56f, Random.Range(0.94f, 1.07f));
        }

        public void PlayPartSever()
        {
            if (IsMuted || _severClip == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastSeverTime < 0.08f)
            {
                return;
            }

            _lastSeverTime = Time.unscaledTime;
            PlayOnSfxPool(_severClip, 0.68f, Random.Range(0.96f, 1.05f));
        }

        public void PlayKoExplosion()
        {
            if (IsMuted || _koClip == null)
            {
                return;
            }

            PlayOnSfxPool(_koClip, 0.84f, Random.Range(0.97f, 1.03f));
        }

        public void PlayRoundStart()
        {
            if (IsMuted || _stingerSource == null || _chimeClip == null)
            {
                return;
            }

            _stingerSource.PlayOneShot(_chimeClip, 0.46f);
        }

        public void PlaySuddenDeathAlert()
        {
            if (IsMuted || _stingerSource == null || _sirenClip == null)
            {
                return;
            }

            _stingerSource.PlayOneShot(_sirenClip, 0.54f);
        }

        public void PlayWinnerFanfare(bool playerWon)
        {
            if (IsMuted || _stingerSource == null)
            {
                return;
            }

            AudioClip clip = playerWon ? _victoryClip : _defeatClip;
            if (clip != null)
            {
                _stingerSource.PlayOneShot(clip, 0.60f);
            }
        }

        public void PlayUiClick()
        {
            if (IsMuted || _stingerSource == null || _clickClip == null)
            {
                return;
            }

            _stingerSource.PlayOneShot(_clickClip, 0.40f);
        }

        public void PlayBridgeCrack()
        {
            if (IsMuted || _bridgeCrackClip == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastBridgeCrackTime < 0.08f)
            {
                return;
            }

            _lastBridgeCrackTime = Time.unscaledTime;
            PlayOnSfxPool(_bridgeCrackClip, 0.70f, Random.Range(0.92f, 1.08f));
        }

        public void PlayCrusherSlam()
        {
            if (IsMuted || _crusherSlamClip == null)
            {
                return;
            }

            PlayOnSfxPool(_crusherSlamClip, 0.86f, Random.Range(0.95f, 1.04f));
        }

        private void CreateAudioVoices()
        {
            _stingerSource = gameObject.AddComponent<AudioSource>();
            _stingerSource.playOnAwake = false;
            _stingerSource.spatialBlend = 0f;
            _stingerSource.pitch = 1f;

            GameObject previewGo = new GameObject("EnginePreview");
            previewGo.transform.SetParent(transform, false);
            _previewSource = previewGo.AddComponent<AudioSource>();
            _previewSource.playOnAwake = false;
            _previewSource.loop = true;
            _previewSource.spatialBlend = 0f;
            _previewSource.volume = 0f;
            _previewLpf = previewGo.AddComponent<AudioLowPassFilter>();
            _previewLpf.cutoffFrequency = 1800f;

            GameObject poolGo = new GameObject("SfxVoices");
            poolGo.transform.SetParent(transform, false);
            _sfxPool = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                AudioSource src = poolGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sfxPool[i] = src;
            }

            _engineP1 = CreateEngineChannel("EngineChannel_P1");
            _engineP2 = CreateEngineChannel("EngineChannel_P2");
        }

        private EngineChannel CreateEngineChannel(string childName)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.clip = _engineClips[0];
            src.Play();

            AudioLowPassFilter lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = 900f;

            return new EngineChannel
            {
                Source = src,
                Lpf = lpf,
                CurrentStyle = VehicleVisualStyle.Buggy,
                SmoothedCutoff = 900f
            };
        }

        private void PlayOnSfxPool(AudioClip clip, float volume, float pitch)
        {
            if (_sfxPool == null || _sfxPool.Length == 0 || clip == null)
            {
                return;
            }

            AudioSource voice = _sfxPool[_nextSfxVoice];
            _nextSfxVoice = (_nextSfxVoice + 1) % _sfxPool.Length;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }

        private void UpdateChannelTarget(EngineChannel channel, VehicleController vehicle, bool inGameplay, float mixGain)
        {
            if (channel == null)
            {
                return;
            }

            if (!inGameplay || vehicle == null || vehicle.IsDead || vehicle.Config == null)
            {
                channel.Active = false;
                channel.TargetVolume = 0f;
                return;
            }

            VehicleVisualStyle style = vehicle.Config.visualStyle;
            int styleIdx = Mathf.Clamp((int)style, 0, StyleCount - 1);
            EngineProfile profile = _profiles[styleIdx];

            if (channel.CurrentStyle != style || channel.Source.clip != _engineClips[styleIdx])
            {
                channel.CurrentStyle = style;
                channel.Source.clip = _engineClips[styleIdx];
                if (!channel.Source.isPlaying)
                {
                    channel.Source.Play();
                }
            }

            float targetRpm = vehicle.NormalizedEngineLoad;
            bool throttle = vehicle.HasThrottle;
            float riseRate = throttle ? 4.2f : 2.6f;
            channel.SmoothedRpm = Mathf.MoveTowards(channel.SmoothedRpm, targetRpm, Time.unscaledDeltaTime * riseRate);

            float boost = throttle ? 0.14f : 0f;
            channel.TargetPitch = Mathf.Lerp(profile.IdlePitch, profile.MaxPitch, Mathf.Clamp01(channel.SmoothedRpm + boost));
            channel.TargetCutoff = Mathf.Lerp(profile.IdleLpfHz, profile.ThrottleLpfHz, Mathf.Clamp01(channel.SmoothedRpm * 0.7f + (throttle ? 0.45f : 0f)));
            channel.TargetVolume = profile.BaseVolume * mixGain * (throttle ? 1.0f : 0.46f);
            channel.TargetPan = Mathf.Clamp(vehicle.ChassisPosition.x / 13f, -0.35f, 0.35f);
            channel.Active = true;
        }

        private void UpdateLiveEngineChannel(EngineChannel channel, float dt, float slowPitchFactor)
        {
            if (channel == null || channel.Source == null)
            {
                return;
            }

            float targetVol = (IsMuted || !channel.Active) ? 0f : channel.TargetVolume;
            channel.SmoothedVolume = Mathf.MoveTowards(channel.SmoothedVolume, targetVol, dt * 1.45f);
            channel.Source.volume = channel.SmoothedVolume;
            channel.Source.panStereo = Mathf.Lerp(channel.Source.panStereo, channel.TargetPan, Mathf.Clamp01(dt * 8f));

            float desiredPitch = channel.TargetPitch * slowPitchFactor;
            channel.Source.pitch = Mathf.Lerp(channel.Source.pitch, desiredPitch, Mathf.Clamp01(dt * 12f));

            if (channel.Lpf != null)
            {
                channel.SmoothedCutoff = Mathf.Lerp(channel.SmoothedCutoff, channel.TargetCutoff, Mathf.Clamp01(dt * 10f));
                channel.Lpf.cutoffFrequency = Mathf.Clamp(channel.SmoothedCutoff, 220f, 12000f);
            }
        }

        private void UpdatePreviewChannel(float dt)
        {
            if (_previewSource == null)
            {
                return;
            }

            if (_previewTimer < 0f || IsMuted)
            {
                _previewSource.volume = Mathf.MoveTowards(_previewSource.volume, 0f, dt * 4.5f);
                if (_previewSource.volume <= 0.001f && _previewSource.isPlaying)
                {
                    _previewSource.Stop();
                }

                return;
            }

            const float previewDur = 0.38f;
            _previewTimer += dt;
            float u = Mathf.Clamp01(_previewTimer / previewDur);

            int idx = Mathf.Clamp((int)_previewStyle, 0, StyleCount - 1);
            EngineProfile profile = _profiles[idx];

            // Snappy rev blip peaking at u = 0.32
            float rev = u < 0.32f ? (u / 0.32f) : (1f - (u - 0.32f) / 0.68f);
            rev = Mathf.Sin(rev * Mathf.PI * 0.5f);

            float env = u < 0.08f ? (u / 0.08f) : Mathf.Pow(1f - (u - 0.08f) / 0.92f, 1.35f);
            _previewSource.pitch = Mathf.Lerp(profile.IdlePitch * 1.05f, profile.MaxPitch * 0.88f, rev);
            _previewSource.volume = profile.BaseVolume * 0.95f * env;

            if (_previewLpf != null)
            {
                _previewLpf.cutoffFrequency = Mathf.Lerp(profile.IdleLpfHz, profile.ThrottleLpfHz, rev);
            }

            if (_previewTimer >= previewDur)
            {
                _previewTimer = -1f;
            }
        }

        private void BuildProfiles()
        {
            _profiles = new EngineProfile[StyleCount];

            // 0: Buggy — Punchy Boxer-4 Rally
            _profiles[(int)VehicleVisualStyle.Buggy] = new EngineProfile
            {
                CrankHz = 26f,
                CylinderGains = new[] { 1.00f, 0.80f, 0.92f, 0.78f },
                PulseDecay = 6.5f,
                ExhaustCutoffHz = 340f,
                ExhaustQ = 2.4f,
                SubWeight = 0.36f,
                WhineGain = 0.06f,
                WhineMultiplier = 6,
                NoiseGain = 0.06f,
                IdlePitch = 0.78f,
                MaxPitch = 1.62f,
                IdleLpfHz = 850f,
                ThrottleLpfHz = 4200f,
                BaseVolume = 0.17f
            };

            // 1: Monster Truck — Big-Block Cross-Plane V8 + Blower
            _profiles[(int)VehicleVisualStyle.MonsterTruck] = new EngineProfile
            {
                CrankHz = 18f,
                CylinderGains = new[] { 1.00f, 0.66f, 0.88f, 0.60f, 0.95f, 0.70f, 0.84f, 0.58f },
                PulseDecay = 5.2f,
                ExhaustCutoffHz = 165f,
                ExhaustQ = 2.8f,
                SubWeight = 0.48f,
                WhineGain = 0.08f,
                WhineMultiplier = 11,
                NoiseGain = 0.07f,
                IdlePitch = 0.74f,
                MaxPitch = 1.48f,
                IdleLpfHz = 680f,
                ThrottleLpfHz = 3400f,
                BaseVolume = 0.19f
            };

            // 2: Formula Racer — Screaming V10 + Straight-Cut Gear Whine
            _profiles[(int)VehicleVisualStyle.Formula] = new EngineProfile
            {
                CrankHz = 34f,
                CylinderGains = new[] { 1.00f, 0.84f, 0.94f, 0.80f, 0.96f, 0.82f, 0.92f, 0.85f, 0.90f, 0.86f },
                PulseDecay = 7.5f,
                ExhaustCutoffHz = 620f,
                ExhaustQ = 3.1f,
                SubWeight = 0.24f,
                WhineGain = 0.22f,
                WhineMultiplier = 8,
                NoiseGain = 0.05f,
                IdlePitch = 0.86f,
                MaxPitch = 2.05f,
                IdleLpfHz = 1200f,
                ThrottleLpfHz = 6200f,
                BaseVolume = 0.155f
            };

            // 3: Heavy Rig — 6-Cyl Turbo Diesel + Turbo Whistle
            _profiles[(int)VehicleVisualStyle.HeavyTruck] = new EngineProfile
            {
                CrankHz = 16f,
                CylinderGains = new[] { 1.00f, 0.86f, 0.94f, 0.82f, 0.92f, 0.85f },
                PulseDecay = 8.5f,
                ExhaustCutoffHz = 145f,
                ExhaustQ = 2.2f,
                SubWeight = 0.46f,
                WhineGain = 0.12f,
                WhineMultiplier = 18,
                NoiseGain = 0.09f,
                IdlePitch = 0.72f,
                MaxPitch = 1.32f,
                IdleLpfHz = 640f,
                ThrottleLpfHz = 3000f,
                BaseVolume = 0.185f
            };

            // 4: Stunt ATV — Motocross Brappy Thumper
            _profiles[(int)VehicleVisualStyle.StuntBike] = new EngineProfile
            {
                CrankHz = 28f,
                CylinderGains = new[] { 1.00f, 0.34f },
                PulseDecay = 9.0f,
                ExhaustCutoffHz = 410f,
                ExhaustQ = 3.0f,
                SubWeight = 0.28f,
                WhineGain = 0.05f,
                WhineMultiplier = 5,
                NoiseGain = 0.06f,
                IdlePitch = 0.82f,
                MaxPitch = 1.84f,
                IdleLpfHz = 950f,
                ThrottleLpfHz = 4800f,
                BaseVolume = 0.165f
            };

            // 5: Forklift — Electric-Hydraulic Servo Drive
            _profiles[(int)VehicleVisualStyle.Forklift] = new EngineProfile
            {
                CrankHz = 22f,
                CylinderGains = new[] { 1.00f, 0.95f, 1.00f, 0.95f },
                PulseDecay = 4.0f,
                ExhaustCutoffHz = 520f,
                ExhaustQ = 2.0f,
                SubWeight = 0.30f,
                WhineGain = 0.28f,
                WhineMultiplier = 6,
                NoiseGain = 0.04f,
                IsElectricServo = true,
                IdlePitch = 0.76f,
                MaxPitch = 1.60f,
                IdleLpfHz = 900f,
                ThrottleLpfHz = 4400f,
                BaseVolume = 0.15f
            };

            // 6: Battle Bus — Heavy Muffled School Bus V8
            _profiles[(int)VehicleVisualStyle.SchoolBus] = new EngineProfile
            {
                CrankHz = 15.5f,
                CylinderGains = new[] { 1.00f, 0.76f, 0.90f, 0.72f, 0.94f, 0.78f, 0.88f, 0.70f },
                PulseDecay = 4.8f,
                ExhaustCutoffHz = 150f,
                ExhaustQ = 2.0f,
                SubWeight = 0.52f,
                WhineGain = 0.03f,
                WhineMultiplier = 7,
                NoiseGain = 0.06f,
                IdlePitch = 0.70f,
                MaxPitch = 1.28f,
                IdleLpfHz = 600f,
                ThrottleLpfHz = 2650f,
                BaseVolume = 0.185f
            };

            // 7: Armored APC — Twin-Turbo Military Armored Diesel
            _profiles[(int)VehicleVisualStyle.ArmoredApc] = new EngineProfile
            {
                CrankHz = 17f,
                CylinderGains = new[] { 1.00f, 0.85f, 0.93f, 0.80f, 0.96f, 0.84f },
                PulseDecay = 7.0f,
                ExhaustCutoffHz = 185f,
                ExhaustQ = 2.6f,
                SubWeight = 0.50f,
                WhineGain = 0.15f,
                WhineMultiplier = 14,
                NoiseGain = 0.07f,
                IdlePitch = 0.72f,
                MaxPitch = 1.40f,
                IdleLpfHz = 660f,
                ThrottleLpfHz = 3200f,
                BaseVolume = 0.185f
            };

            // 8: Wrecker Dozer — Heavy Low-RPM Bulldozer Diesel + Hydraulic Whine
            _profiles[(int)VehicleVisualStyle.Dozer] = new EngineProfile
            {
                CrankHz = 11.5f,
                CylinderGains = new[] { 1.00f, 0.92f, 0.88f, 0.98f, 0.86f, 0.94f },
                PulseDecay = 5.4f,
                ExhaustCutoffHz = 135f,
                ExhaustQ = 3.0f,
                SubWeight = 0.62f,
                WhineGain = 0.18f,
                WhineMultiplier = 16,
                NoiseGain = 0.09f,
                IdlePitch = 0.68f,
                MaxPitch = 1.32f,
                IdleLpfHz = 540f,
                ThrottleLpfHz = 2700f,
                BaseVolume = 0.195f
            };
        }

        private void BuildProceduralClips()
        {
            _engineClips = new AudioClip[StyleCount];
            for (int i = 0; i < StyleCount; i++)
            {
                _engineClips[i] = CreateEngineClip((VehicleVisualStyle)i, _profiles[i]);
            }

            _impactClips = new[]
            {
                CreateImpactClip("SFX_Impact_0", 0x9E3779B9u, 1.00f),
                CreateImpactClip("SFX_Impact_1", 0x7F4A7C15u, 1.12f),
                CreateImpactClip("SFX_Impact_2", 0x517CC1B7u, 0.90f)
            };

            _sawClip = CreateSawClip();
            _severClip = CreatePartSeverClip();
            _koClip = CreateKoClip();
            _chimeClip = CreateRoundStartClip();
            _sirenClip = CreateSirenClip();
            _victoryClip = CreateFanfareClip("SFX_Victory", new[] { 261.63f, 329.63f, 392.00f, 523.25f }, 0.085f, 0.42f);
            _defeatClip = CreateFanfareClip("SFX_Defeat", new[] { 293.66f, 261.63f, 220.00f, 174.61f }, 0.10f, 0.44f);
            _clickClip = CreateClickClip();
            _bridgeCrackClip = CreateBridgeCrackClip();
            _crusherSlamClip = CreateCrusherSlamClip();
        }

        private static AudioClip CreateEngineClip(VehicleVisualStyle style, EngineProfile p)
        {
            int samplesPerCycle = Mathf.Max(256, Mathf.RoundToInt(SampleRate / p.CrankHz));
            int cycles = Mathf.CeilToInt(SampleRate * 1.25f / samplesPerCycle);
            // Force even cycle count so 0.5x sub-harmonics complete whole periods cleanly
            if ((cycles & 1) != 0)
            {
                cycles++;
            }

            int totalSamples = samplesPerCycle * cycles;
            const int warmSamples = 4096;
            const int overlap = 1024;
            int simLength = totalSamples + overlap;
            float[] sim = new float[simLength];
            float[] raw = new float[totalSamples];

            SvfFilter bodyFilter = new SvfFilter();
            SvfFilter noiseFilter = new SvfFilter();
            uint rng = 0xA511E9B3u ^ ((uint)style * 0x9E3779B9u);

            int cylCount = p.CylinderGains != null && p.CylinderGains.Length > 0 ? p.CylinderGains.Length : 4;
            int totalPasses = warmSamples + simLength;

            for (int step = 0; step < totalPasses; step++)
            {
                int i = step - warmSamples;
                int wrapped = ((i % totalSamples) + totalSamples) % totalSamples;
                float cyclePos = (float)(wrapped % samplesPerCycle) / samplesPerCycle;
                float loopPhase = (float)wrapped / totalSamples;
                float flutter = 1f + 0.035f * Mathf.Sin(loopPhase * Mathf.PI * 2f * 2f) +
                                0.015f * Mathf.Cos(loopPhase * Mathf.PI * 2f * 5f);

                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float white = ((rng & 0xFFFF) / 32768f) - 1f;
                noiseFilter.Step(white, 1300f, 1.4f);

                float sig;
                if (p.IsElectricServo)
                {
                    float carrier1 = Mathf.Sin(cyclePos * p.WhineMultiplier * Mathf.PI * 2f);
                    float carrier2 = Mathf.Sin(cyclePos * p.WhineMultiplier * 2f * Mathf.PI * 2f);
                    float carrier3 = Mathf.Sin(cyclePos * p.WhineMultiplier * 4f * Mathf.PI * 2f);
                    float hydPulse = Mathf.Sin(cyclePos * 2f * Mathf.PI * 2f);
                    float servo = carrier1 * 0.56f + carrier2 * 0.28f + carrier3 * 0.14f + hydPulse * 0.22f;
                    bodyFilter.Step(servo + noiseFilter.Band * p.NoiseGain, 950f, 1.5f);
                    sig = SoftClip((bodyFilter.Low * 0.85f + bodyFilter.Band * 0.35f) * flutter);
                }
                else
                {
                    float scaledPos = cyclePos * cylCount;
                    int cylIdx = Mathf.Min(cylCount - 1, Mathf.FloorToInt(scaledPos));
                    float cylPhase = scaledPos - cylIdx;
                    float cylGain = p.CylinderGains[cylIdx];

                    // Smooth 0-onset cylinder pressure rise & exponential power-stroke decay (zero step aliasing)
                    float ignitionRise = Mathf.Clamp01(cylPhase / 0.09f);
                    float comb = ignitionRise * Mathf.Exp(-cylPhase * p.PulseDecay) * 1.45f * cylGain;

                    // Band-limited continuous exhaust harmonics (zero discontinuity at cylPhase = 0 / 1)
                    float h1 = Mathf.Sin(cylPhase * Mathf.PI * 2f);
                    float h2 = Mathf.Sin(cylPhase * Mathf.PI * 4f) * 0.50f;
                    float h3 = Mathf.Sin(cylPhase * Mathf.PI * 6f) * 0.25f;
                    float harmonics = (h1 + h2 + h3) * 0.24f * cylGain;

                    float sub = Mathf.Sin(cyclePos * Mathf.PI * 2f) * p.SubWeight +
                                Mathf.Sin(cyclePos * 0.5f * Mathf.PI * 2f) * (p.SubWeight * 0.45f);
                    float whine = Mathf.Sin(cyclePos * p.WhineMultiplier * Mathf.PI * 2f) * p.WhineGain;

                    float exc = comb + harmonics + sub + noiseFilter.Band * p.NoiseGain;
                    bodyFilter.Step(exc, p.ExhaustCutoffHz, p.ExhaustQ);
                    sig = SoftClip((bodyFilter.Low * 0.95f + bodyFilter.Band * 0.80f + whine * 0.65f) * flutter);
                }

                if (i >= 0 && i < simLength)
                {
                    sim[i] = sig;
                }
            }

            float mean = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float s = i < overlap
                    ? Mathf.Lerp(sim[totalSamples + i], sim[i], (i + 0.5f) / overlap)
                    : sim[i];
                raw[i] = s;
                mean += s;
            }

            mean /= totalSamples;
            float maxAbs = 0.001f;
            for (int i = 0; i < totalSamples; i++)
            {
                raw[i] -= mean;
                float a = Mathf.Abs(raw[i]);
                if (a > maxAbs)
                {
                    maxAbs = a;
                }
            }

            float norm = 0.84f / maxAbs;
            for (int i = 0; i < totalSamples; i++)
            {
                raw[i] *= norm;
            }

            AudioClip clip = AudioClip.Create($"SFX_Engine_{style}", totalSamples, 1, SampleRate, false);
            clip.SetData(raw, 0);
            return clip;
        }

        private static AudioClip CreateImpactClip(string name, uint seed, float toneMul)
        {
            int len = Mathf.RoundToInt(SampleRate * 0.24f);
            float[] data = new float[len];
            uint rng = seed;
            SvfFilter crumpleFilter = new SvfFilter();
            float thumpPhase = 0f;

            float[] plateFreqs = { 340f * toneMul, 585f * toneMul, 920f * toneMul, 1410f * toneMul };
            float[] platePhases = new float[plateFreqs.Length];

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float attack = Mathf.Clamp01(t / 0.002f);

                // Phase-integrated low thump (smooth sweep 165 -> 44 Hz)
                float thumpFreq = Mathf.Lerp(165f * toneMul, 44f, Mathf.Pow(u, 0.45f));
                thumpPhase += thumpFreq / SampleRate;
                float thump = Mathf.Sin(thumpPhase * Mathf.PI * 2f) * Mathf.Exp(-t * 18f);

                // Crumpling sheet metal bandpass burst
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                float crumpleEnv = Mathf.Exp(-t * 24f) + 0.45f * Mathf.Exp(-Mathf.Abs(t - 0.032f) * 55f);
                crumpleFilter.Step(noise * crumpleEnv, Mathf.Lerp(1750f, 650f, u), 2.1f);

                // Damped inharmonic chassis ring modes
                float ring = 0f;
                for (int m = 0; m < plateFreqs.Length; m++)
                {
                    platePhases[m] += plateFreqs[m] / SampleRate;
                    ring += Mathf.Sin(platePhases[m] * Mathf.PI * 2f) * Mathf.Exp(-t * (16f + m * 6f)) * 0.22f;
                }

                float sample = SoftClip((thump * 0.85f + crumpleFilter.Band * 0.95f + ring) * 1.15f) * attack;
                data[i] = Mathf.Clamp(sample * (1f - u * u), -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSawClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.28f);
            float[] data = new float[len];
            uint rng = 0x13579BDFu;
            SvfFilter sparkFilter = new SvfFilter();

            float[] discModes = { 1140f, 1780f, 2630f, 3410f };
            float[] phases = new float[discModes.Length];

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float attack = Mathf.Clamp01(t / 0.002f);

                float toothMod = 0.65f + 0.35f * Mathf.Sin(t * 135f * Mathf.PI * 2f);
                float bladeRing = 0f;
                for (int m = 0; m < discModes.Length; m++)
                {
                    phases[m] += discModes[m] / SampleRate;
                    bladeRing += Mathf.Sin(phases[m] * Mathf.PI * 2f) * Mathf.Exp(-t * (10f + m * 4f)) * 0.24f;
                }

                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                sparkFilter.Step(noise, 3400f, 2.2f);

                float sig = (bladeRing * toothMod + sparkFilter.Band * 0.45f * toothMod) * Mathf.Pow(1f - u, 1.25f) * attack;
                data[i] = SoftClip(sig * 1.1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Saw", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePartSeverClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.26f);
            float[] data = new float[len];
            uint rng = 0xD15EA5EDu;
            SvfFilter snapFilter = new SvfFilter();
            float shearPhase = 0f;
            float twangPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float attack = Mathf.Clamp01(t / 0.0015f);

                float shearFreq = Mathf.Lerp(2100f, 320f, Mathf.Pow(u, 0.35f));
                shearPhase += shearFreq / SampleRate;
                float boltSnap = Mathf.Sin(shearPhase * Mathf.PI * 2f) * Mathf.Exp(-t * 32f);

                float twangFreq = Mathf.Lerp(620f, 490f, u);
                twangPhase += twangFreq / SampleRate;
                float springTwang = Mathf.Sin(twangPhase * Mathf.PI * 2f) * Mathf.Exp(-t * 14f) * 0.48f;

                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                snapFilter.Step(noise * Mathf.Exp(-t * 28f), 1900f, 1.9f);

                float sig = SoftClip((boltSnap * 0.85f + springTwang + snapFilter.Band * 0.85f) * 1.1f) * attack;
                data[i] = Mathf.Clamp(sig * (1f - u * u), -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_PartSever", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateKoClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.68f);
            float[] data = new float[len];
            uint rng = 0xCAFEBABEu;
            SvfFilter roarFilter = new SvfFilter();
            float subPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float attack = Mathf.Clamp01(t / 0.002f);

                // Phase-integrated punchy sub drop (135 -> 26 Hz)
                float subFreq = Mathf.Lerp(135f, 26f, Mathf.Pow(u, 0.32f));
                subPhase += subFreq / SampleRate;
                float sub = Mathf.Sin(subPhase * Mathf.PI * 2f) * Mathf.Exp(-t * 5.2f);

                // Explosive fireball noise shaped with downward-sweeping SVF low-pass
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                float crack = Mathf.Exp(-t * 55f) * 0.95f;
                float roarCutoff = Mathf.Lerp(2100f, 130f, Mathf.Pow(u, 0.48f));
                roarFilter.Step(noise * (0.75f + crack), roarCutoff, 1.35f);

                float tailEnv = Mathf.Pow(1f - u, 1.35f);
                float sample = SoftClip((sub * 0.85f + roarFilter.Low * 0.95f + crack * noise * 0.35f) * 1.15f) * attack * tailEnv;
                data[i] = Mathf.Clamp(sample, -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_KO", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateRoundStartClip()
        {
            float[] notes = { 523.25f, 783.99f }; // Clean warm fifth C5 -> G5
            float step = 0.085f;
            float tail = 0.24f;
            int len = Mathf.RoundToInt(SampleRate * (notes.Length * step + tail));
            float[] data = new float[len];
            SvfFilter filter = new SvfFilter();

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                int noteIdx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / step));
                float localT = t - noteIdx * step;
                float freq = notes[noteIdx];

                float envAttack = Mathf.Clamp01(localT / 0.006f);
                float envDecay = noteIdx < notes.Length - 1
                    ? Mathf.Exp(-localT * 10f)
                    : Mathf.Exp(-localT * 6.5f) * Mathf.Clamp01(1f - localT / tail);

                float p1 = (t * freq) % 1f;
                float p2 = (t * (freq * 1.004f)) % 1f;
                float warmSaw = ((p1 + p2) - 1f) * 0.55f;
                float subTri = (Mathf.PingPong(t * freq, 1f) * 2f - 1f) * 0.45f;

                filter.Step(warmSaw + subTri, Mathf.Lerp(2600f, 950f, localT * 3f), 1.4f);
                data[i] = Mathf.Clamp(filter.Low * 0.65f * envAttack * envDecay, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_RoundChime", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSirenClip()
        {
            const float dur = 0.54f;
            int len = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[len];
            SvfFilter hornFilter = new SvfFilter();
            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float blastT = (t % 0.27f) / 0.27f;
                float attack = Mathf.Clamp01(blastT / 0.08f);
                float release = Mathf.Clamp01((1f - blastT) / 0.14f);
                float env = attack * release;

                float f1 = Mathf.Lerp(310f, 440f, Mathf.Sin(blastT * Mathf.PI));
                float f2 = f1 * 1.245f; // Gritty dual-tone industrial horn interval
                p1 += f1 / SampleRate;
                p2 += f2 / SampleRate;

                float saw1 = ((p1 % 1f) * 2f - 1f);
                float saw2 = ((p2 % 1f) * 2f - 1f);
                hornFilter.Step((saw1 + saw2) * 0.45f, 1650f, 1.8f);
                data[i] = SoftClip(hornFilter.Low * 0.85f * env);
            }

            AudioClip clip = AudioClip.Create("SFX_SuddenDeath", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFanfareClip(string name, float[] notesHz, float stepSeconds, float sustainTail)
        {
            float totalSec = notesHz.Length * stepSeconds + sustainTail;
            int len = Mathf.RoundToInt(SampleRate * totalSec);
            float[] data = new float[len];
            SvfFilter synthFilter = new SvfFilter();

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                int noteIdx = Mathf.Min(notesHz.Length - 1, Mathf.FloorToInt(t / stepSeconds));
                float noteLocalT = t - noteIdx * stepSeconds;
                float freq = notesHz[noteIdx];

                float attack = Mathf.Clamp01(noteLocalT / 0.008f);
                float release = noteIdx < notesHz.Length - 1
                    ? Mathf.Exp(-noteLocalT * 6.5f)
                    : Mathf.Clamp01(1f - noteLocalT / sustainTail) * Mathf.Exp(-noteLocalT * 2.4f);

                float s1 = ((t * freq) % 1f) * 2f - 1f;
                float s2 = ((t * freq * 1.005f) % 1f) * 2f - 1f;
                float sOct = ((t * freq * 2f) % 1f) * 2f - 1f;
                float pad = s1 * 0.42f + s2 * 0.42f + sOct * 0.16f;

                synthFilter.Step(pad, Mathf.Lerp(2300f, 1100f, t / totalSec), 1.6f);
                data[i] = SoftClip(synthFilter.Low * 0.65f * attack * release);
            }

            AudioClip clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateClickClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.022f);
            float[] data = new float[len];
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                float attack = Mathf.Clamp01(t / 0.0015f);
                float env = Mathf.Pow(1f - u, 2.2f);
                float freq = Mathf.Lerp(760f, 340f, u);
                phase += freq / SampleRate;
                float sig = (Mathf.Sin(phase * Mathf.PI * 2f) * 0.72f + Mathf.Sin(phase * 2.7f * Mathf.PI * 2f) * 0.28f) * attack * env;
                data[i] = sig * 0.55f;
            }

            AudioClip clip = AudioClip.Create("SFX_UiClick", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBridgeCrackClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.24f);
            float[] data = new float[len];
            uint seed = 0xA341316Cu;
            SvfFilter snapFilter = new SvfFilter();

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 8388608f) - 1f;

                float hit1 = Mathf.Exp(-t * 36f);
                float hit2 = t > 0.045f ? Mathf.Exp(-(t - 0.045f) * 28f) * 0.78f : 0f;
                float snap = noise * (hit1 + hit2);
                snapFilter.Step(snap, Mathf.Lerp(2100f, 550f, t / 0.24f), 2.2f);
                float clank = Mathf.Sin(2f * Mathf.PI * 195f * t) * Mathf.Exp(-t * 22f) * 0.45f;
                data[i] = SoftClip((snapFilter.Band * 0.72f + clank) * 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_BridgeCrack", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCrusherSlamClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.42f);
            float[] data = new float[len];
            uint seed = 0x27D4EB2Du;
            SvfFilter thudFilter = new SvfFilter();
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 8388608f) - 1f;

                float freq = Mathf.Lerp(155f, 38f, Mathf.Pow(u, 0.45f));
                phase += freq / SampleRate;
                float sub = Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-t * 8.5f);
                float metalClang = Mathf.Sin(2f * Mathf.PI * 312f * t) * Mathf.Exp(-t * 19f) * 0.38f;
                thudFilter.Step(noise * Mathf.Exp(-t * 14f), Mathf.Lerp(1400f, 180f, u), 1.8f);
                data[i] = SoftClip((sub * 0.85f + thudFilter.Low * 0.65f + metalClang) * 0.92f);
            }

            AudioClip clip = AudioClip.Create("SFX_CrusherSlam", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float SoftClip(float x)
        {
            return x / (1f + 0.55f * Mathf.Abs(x));
        }
    }
}
