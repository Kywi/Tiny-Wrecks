using TinyWrecks.Config;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
    public enum BgmTrack
    {
        None = 0,
        Menu = 1,
        Battle = 2,
        Boss = 3
    }

    /// <summary>
    /// Audio engine supporting external CC0 chiptune BGM (Menu, rotating Battle playlist, Boss) and
    /// 9 external CC0 vehicle engine loops, with procedural 44.1 kHz DSP synthesis fallback for any
    /// unassigned slot plus SVF-filtered SFX and multi-voice SFX pool.
    /// </summary>
    public class ArcadeAudioManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int StyleCount = 9;
        private const int SfxPoolSize = 5;
        private const string MutePrefKey = "TW_AudioMuted";
        private const string BgmMutePrefKey = "TW_BgmMuted";

        public static ArcadeAudioManager Instance { get; private set; }

        [Header("External Music (CC0 — Procedural Fallback)")]
        [SerializeField] private AudioClip menuBgmClip;
        [SerializeField] private AudioClip[] battleBgmClips;
        [SerializeField] private AudioClip bossBgmClip;

        [Header("External Engine Loops (9 Vehicle Styles — Procedural Fallback)")]
        [SerializeField] private AudioClip[] externalEngineClips;

        [Header("External Liquid & Hazard SFX (CC-BY 3.0 — Procedural Fallback)")]
        [SerializeField] private AudioClip lavaEruptionClip;
        [SerializeField] private AudioClip lavaAmbientLoopClip;
        [SerializeField] private AudioClip lavaSplashClip;
        [SerializeField] private AudioClip liquidSizzleClip;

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
            public float ExternalIdlePitch;
            public float ExternalMaxPitch;
            public float ExternalIdleLpfHz;
            public float ExternalThrottleLpfHz;
            public float ExternalBaseVolume;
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
        private AudioSource _bgmSource;
        private AudioLowPassFilter _bgmLpf;
        private AudioSource _lavaAmbientSource;
        private bool _lavaAmbientActive;
        private bool _lavaAmbientIsAcid;
        private float _lavaAmbientSmoothedVolume;
        private AudioClip _lavaSplashClip;
        private AudioClip _liquidSizzleClip;
        private float _lastSplashTime;
        private float _lastSizzleTime;
        private AudioClip[] _bgmClips;
        private AudioClip[] _resolvedBattlePlaylist;
        private int _activeBattleIndex;
        private bool _hasPlayedBattleOnce;
        private bool _bgmUsesExternal;
        private bool[] _engineUsesExternal;
        private float[] _engineNormGains;
        private float _bgmSmoothedVolume;
        private float _bgmSmoothedCutoff = 4800f;
        private float _bgmActiveNormGain = 1f;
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
        private AudioClip _headKnockoutClip;
        private AudioClip _chimeClip;
        private AudioClip _sirenClip;
        private AudioClip _victoryClip;
        private AudioClip _defeatClip;
        private AudioClip _clickClip;
        private AudioClip _bridgeCrackClip;
        private AudioClip _crusherSlamClip;
        private AudioClip[] _countdownClips;

        private float _lastImpactTime;
        private float _lastSawTime;
        private float _lastSeverTime;
        private float _lastBridgeCrackTime;
        private float _previewTimer = -1f;
        private VehicleVisualStyle _previewStyle;

        public bool IsMuted { get; private set; }
        public bool IsBgmMuted { get; private set; }
        public BgmTrack ActiveBgmTrack { get; private set; } = BgmTrack.None;
        public int DistinctBgmTrackCount => _bgmClips != null ? _bgmClips.Length : 0;
        public int DistinctEngineClipCount => _engineClips != null ? _engineClips.Length : 0;
        public int BattlePlaylistCount => _resolvedBattlePlaylist != null ? _resolvedBattlePlaylist.Length : 0;
        public int ExternalEngineClipCount
        {
            get
            {
                if (_engineUsesExternal == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _engineUsesExternal.Length; i++)
                {
                    if (_engineUsesExternal[i])
                    {
                        count++;
                    }
                }

                return count;
            }
        }
        public int ExternalBgmClipCount
        {
            get
            {
                int count = 0;
                if (menuBgmClip != null) count++;
                if (bossBgmClip != null) count++;
                if (battleBgmClips != null)
                {
                    for (int i = 0; i < battleBgmClips.Length; i++)
                    {
                        if (battleBgmClips[i] != null)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }
        public string ActiveBgmClipName => _bgmSource != null && _bgmSource.clip != null ? _bgmSource.clip.name : string.Empty;
        public int ExternalSfxClipCount =>
            (lavaEruptionClip != null ? 1 : 0) +
            (lavaAmbientLoopClip != null ? 1 : 0) +
            (lavaSplashClip != null ? 1 : 0) +
            (liquidSizzleClip != null ? 1 : 0);
        public bool IsLavaAmbientActive => _lavaAmbientActive;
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
            IsBgmMuted = PlayerPrefs.GetInt(BgmMutePrefKey, 0) == 1;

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
            UpdateBgmChannel(dt);
            UpdateLavaAmbientChannel(dt, slowPitchFactor);
        }

        public AudioClip GetBgmClip(BgmTrack track)
        {
            if (_bgmClips == null || track == BgmTrack.None)
            {
                return null;
            }

            int idx = (int)track - 1;
            if (idx < 0 || idx >= _bgmClips.Length)
            {
                return null;
            }

            return _bgmClips[idx];
        }

        public void SetBgmTrack(BgmTrack track, bool cycleBattleTrack = false)
        {
            BgmTrack prevTrack = ActiveBgmTrack;
            ActiveBgmTrack = track;
            if (_bgmSource == null)
            {
                return;
            }

            if (track == BgmTrack.Battle && _resolvedBattlePlaylist != null && _resolvedBattlePlaylist.Length > 1)
            {
                bool enteringBattleAgain = _hasPlayedBattleOnce && prevTrack != BgmTrack.Battle;
                if (cycleBattleTrack || enteringBattleAgain)
                {
                    AdvanceBattleTrack();
                }

                _hasPlayedBattleOnce = true;
            }
            else if (track == BgmTrack.Battle)
            {
                _hasPlayedBattleOnce = true;
            }

            AudioClip clip = GetBgmClip(track);
            if (clip == null)
            {
                return;
            }

            if (_bgmSource.clip != clip)
            {
                _bgmSource.clip = clip;
                _bgmActiveNormGain = _bgmUsesExternal
                    ? ComputeClipNormGain(clip, targetRms: 0.20f, minGain: 0.85f, maxGain: 1.75f)
                    : 1f;
                _bgmSource.time = 0f;
                _bgmSource.Play();
            }
            else if (!_bgmSource.isPlaying)
            {
                _bgmSource.Play();
            }
        }

        public void AdvanceBattleTrack()
        {
            if (_resolvedBattlePlaylist == null || _resolvedBattlePlaylist.Length == 0 || _bgmClips == null)
            {
                return;
            }

            _activeBattleIndex = (_activeBattleIndex + 1) % _resolvedBattlePlaylist.Length;
            _bgmClips[(int)BgmTrack.Battle - 1] = _resolvedBattlePlaylist[_activeBattleIndex];
        }

        public bool ToggleBgmMute()
        {
            IsBgmMuted = !IsBgmMuted;
            PlayerPrefs.SetInt(BgmMutePrefKey, IsBgmMuted ? 1 : 0);
            PlayerPrefs.Save();
            if (!IsMuted)
            {
                PlayUiClick();
            }

            return IsBgmMuted;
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
            UpdateChannelTarget(_engineP2, p2, inGameplay, 0.78f);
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

        public void PlayHeadKnockout()
        {
            if (IsMuted || _headKnockoutClip == null)
            {
                return;
            }

            PlayOnSfxPool(_headKnockoutClip, 0.82f, Random.Range(0.95f, 1.06f));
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

            float vol = lavaEruptionClip != null ? 0.78f : 0.54f;
            _stingerSource.PlayOneShot(_sirenClip, vol);
        }

        public void SetLavaAmbientActive(bool active, bool isAcid = false)
        {
            _lavaAmbientActive = active;
            _lavaAmbientIsAcid = isAcid;
            if (_lavaAmbientSource == null)
            {
                return;
            }

            if (active && lavaAmbientLoopClip != null && !_lavaAmbientSource.isPlaying)
            {
                _lavaAmbientSource.clip = lavaAmbientLoopClip;
                _lavaAmbientSource.Play();
            }
        }

        public void PlayLiquidSplash(float intensity, bool isAcid)
        {
            if (IsMuted || _lavaSplashClip == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastSplashTime < 0.13f)
            {
                return;
            }

            _lastSplashTime = Time.unscaledTime;
            float clamped = Mathf.Clamp01(intensity);
            float pitch = Mathf.Lerp(0.86f, 1.14f, clamped) * (isAcid ? 1.12f : 1.0f);
            PlayOnSfxPool(_lavaSplashClip, Mathf.Lerp(0.36f, 0.72f, clamped), pitch);
        }

        public void PlayLiquidSizzle(bool isAcid)
        {
            if (IsMuted || _liquidSizzleClip == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastSizzleTime < 0.36f)
            {
                return;
            }

            _lastSizzleTime = Time.unscaledTime;
            float pitch = Random.Range(0.92f, 1.12f) * (isAcid ? 1.10f : 0.92f);
            PlayOnSfxPool(_liquidSizzleClip, 0.34f, pitch);
        }

        public void PlayCountdownBeep(int secondsLeft)
        {
            if (IsMuted || _stingerSource == null || _countdownClips == null || _countdownClips.Length == 0)
            {
                return;
            }

            int idx = Mathf.Clamp(3 - secondsLeft, 0, _countdownClips.Length - 1);
            AudioClip clip = _countdownClips[idx];
            if (clip != null)
            {
                _stingerSource.PlayOneShot(clip, 0.50f);
            }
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

            GameObject bgmGo = new GameObject("BgmChannel");
            bgmGo.transform.SetParent(transform, false);
            _bgmSource = bgmGo.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = 0f;
            _bgmSource.pitch = 1f;
            _bgmLpf = bgmGo.AddComponent<AudioLowPassFilter>();
            _bgmLpf.cutoffFrequency = 4800f;

            GameObject lavaGo = new GameObject("LavaAmbientChannel");
            lavaGo.transform.SetParent(transform, false);
            _lavaAmbientSource = lavaGo.AddComponent<AudioSource>();
            _lavaAmbientSource.playOnAwake = false;
            _lavaAmbientSource.loop = true;
            _lavaAmbientSource.spatialBlend = 0f;
            _lavaAmbientSource.volume = 0f;
            _lavaAmbientSource.clip = lavaAmbientLoopClip;
        }

        private void UpdateLavaAmbientChannel(float dt, float slowPitchFactor)
        {
            if (_lavaAmbientSource == null)
            {
                return;
            }

            bool shouldPlay = _lavaAmbientActive && lavaAmbientLoopClip != null && !IsMuted && Time.timeScale > 0.01f;
            float targetVol = shouldPlay ? 0.24f : 0f;
            float targetPitch = (_lavaAmbientIsAcid ? 1.12f : 0.92f) * slowPitchFactor;

            float blend = 1f - Mathf.Exp(-6f * dt);
            _lavaAmbientSmoothedVolume = Mathf.Lerp(_lavaAmbientSmoothedVolume, targetVol, blend);
            _lavaAmbientSource.volume = _lavaAmbientSmoothedVolume;
            _lavaAmbientSource.pitch = Mathf.Lerp(_lavaAmbientSource.pitch, targetPitch, blend);

            if (_lavaAmbientSmoothedVolume <= 0.002f && !shouldPlay && _lavaAmbientSource.isPlaying)
            {
                _lavaAmbientSource.Stop();
            }
            else if (shouldPlay && !_lavaAmbientSource.isPlaying)
            {
                _lavaAmbientSource.clip = lavaAmbientLoopClip;
                _lavaAmbientSource.Play();
            }
        }

        private void UpdateBgmChannel(float dt)
        {
            if (_bgmSource == null)
            {
                return;
            }

            float targetVol;
            float targetCutoff;
            float targetPitch;

            float normalCutoff = _bgmUsesExternal ? 20000f : 4800f;
            if (IsBgmMuted || ActiveBgmTrack == BgmTrack.None)
            {
                targetVol = 0f;
                targetCutoff = 1200f;
                targetPitch = 1f;
            }
            else if (Time.timeScale <= 0.01f)
            {
                targetVol = _bgmUsesExternal ? 0.13f : 0.09f;
                targetCutoff = 900f;
                targetPitch = 1f;
            }
            else if (Time.timeScale < 0.7f)
            {
                targetVol = _bgmUsesExternal ? 0.18f : 0.13f;
                targetCutoff = 1100f;
                targetPitch = 0.78f;
            }
            else
            {
                targetVol = _bgmUsesExternal
                    ? (ActiveBgmTrack == BgmTrack.Menu ? 0.24f : 0.30f)
                    : (ActiveBgmTrack == BgmTrack.Menu ? 0.16f : 0.19f);
                targetCutoff = normalCutoff;
                targetPitch = 1f;
            }

            if (_bgmUsesExternal)
            {
                targetVol = Mathf.Clamp(targetVol * _bgmActiveNormGain, 0f, 0.65f);
            }

            float blend = 1f - Mathf.Exp(-8f * dt);
            _bgmSmoothedVolume = Mathf.Lerp(_bgmSmoothedVolume, targetVol, blend);
            _bgmSmoothedCutoff = Mathf.Lerp(_bgmSmoothedCutoff, targetCutoff, blend);
            _bgmSource.volume = _bgmSmoothedVolume;
            _bgmSource.pitch = Mathf.Lerp(_bgmSource.pitch, targetPitch, blend);
            if (_bgmLpf != null)
            {
                _bgmLpf.cutoffFrequency = _bgmSmoothedCutoff;
            }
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

            bool useExt = _engineUsesExternal != null && styleIdx < _engineUsesExternal.Length && _engineUsesExternal[styleIdx];
            float idlePitch = useExt ? profile.ExternalIdlePitch : profile.IdlePitch;
            float maxPitch = useExt ? profile.ExternalMaxPitch : profile.MaxPitch;
            float idleLpf = useExt ? profile.ExternalIdleLpfHz : profile.IdleLpfHz;
            float throttleLpf = useExt ? profile.ExternalThrottleLpfHz : profile.ThrottleLpfHz;
            float baseVol = useExt ? profile.ExternalBaseVolume : profile.BaseVolume;

            float normGain = _engineNormGains != null && styleIdx < _engineNormGains.Length ? _engineNormGains[styleIdx] : 1f;
            float boost = throttle ? 0.14f : 0f;
            channel.TargetPitch = Mathf.Lerp(idlePitch, maxPitch, Mathf.Clamp01(channel.SmoothedRpm + boost));
            channel.TargetCutoff = Mathf.Lerp(idleLpf, throttleLpf, Mathf.Clamp01(channel.SmoothedRpm * 0.7f + (throttle ? 0.45f : 0f)));
            channel.TargetVolume = Mathf.Clamp(baseVol * normGain * mixGain * (throttle ? 1.0f : 0.62f), 0f, 0.95f);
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
                channel.Lpf.cutoffFrequency = Mathf.Clamp(channel.SmoothedCutoff, 220f, 18000f);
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

            const float previewDur = 0.55f;
            _previewTimer += dt;
            float u = Mathf.Clamp01(_previewTimer / previewDur);

            int idx = Mathf.Clamp((int)_previewStyle, 0, StyleCount - 1);
            EngineProfile profile = _profiles[idx];

            bool useExt = _engineUsesExternal != null && idx < _engineUsesExternal.Length && _engineUsesExternal[idx];
            float idlePitch = useExt ? profile.ExternalIdlePitch : profile.IdlePitch;
            float maxPitch = useExt ? profile.ExternalMaxPitch : profile.MaxPitch;
            float idleLpf = useExt ? profile.ExternalIdleLpfHz : profile.IdleLpfHz;
            float throttleLpf = useExt ? profile.ExternalThrottleLpfHz : profile.ThrottleLpfHz;
            float baseVol = useExt ? profile.ExternalBaseVolume : profile.BaseVolume;
            float normGain = _engineNormGains != null && idx < _engineNormGains.Length ? _engineNormGains[idx] : 1f;

            // Snappy rev blip peaking at u = 0.32
            float rev = u < 0.32f ? (u / 0.32f) : (1f - (u - 0.32f) / 0.68f);
            rev = Mathf.Sin(rev * Mathf.PI * 0.5f);

            float env = u < 0.08f ? (u / 0.08f) : Mathf.Pow(1f - (u - 0.08f) / 0.92f, 1.35f);
            _previewSource.pitch = Mathf.Lerp(idlePitch * 1.05f, maxPitch * 0.88f, rev);
            _previewSource.volume = Mathf.Clamp01(baseVol * normGain * 1.15f * env);

            if (_previewLpf != null)
            {
                _previewLpf.cutoffFrequency = Mathf.Lerp(idleLpf, throttleLpf, rev);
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
                BaseVolume = 0.17f,
                ExternalIdlePitch = 0.85f,
                ExternalMaxPitch = 1.55f,
                ExternalIdleLpfHz = 2400f,
                ExternalThrottleLpfHz = 12000f,
                ExternalBaseVolume = 0.42f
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
                BaseVolume = 0.19f,
                ExternalIdlePitch = 0.78f,
                ExternalMaxPitch = 1.38f,
                ExternalIdleLpfHz = 2200f,
                ExternalThrottleLpfHz = 11000f,
                ExternalBaseVolume = 0.46f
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
                BaseVolume = 0.155f,
                ExternalIdlePitch = 1.15f,
                ExternalMaxPitch = 2.20f,
                ExternalIdleLpfHz = 3200f,
                ExternalThrottleLpfHz = 15000f,
                ExternalBaseVolume = 0.40f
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
                BaseVolume = 0.185f,
                ExternalIdlePitch = 0.70f,
                ExternalMaxPitch = 1.25f,
                ExternalIdleLpfHz = 2000f,
                ExternalThrottleLpfHz = 9500f,
                ExternalBaseVolume = 0.46f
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
                BaseVolume = 0.165f,
                ExternalIdlePitch = 1.05f,
                ExternalMaxPitch = 1.92f,
                ExternalIdleLpfHz = 2800f,
                ExternalThrottleLpfHz = 13500f,
                ExternalBaseVolume = 0.42f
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
                BaseVolume = 0.15f,
                ExternalIdlePitch = 0.82f,
                ExternalMaxPitch = 1.55f,
                ExternalIdleLpfHz = 2600f,
                ExternalThrottleLpfHz = 12500f,
                ExternalBaseVolume = 0.44f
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
                BaseVolume = 0.185f,
                ExternalIdlePitch = 0.76f,
                ExternalMaxPitch = 1.32f,
                ExternalIdleLpfHz = 2000f,
                ExternalThrottleLpfHz = 9500f,
                ExternalBaseVolume = 0.46f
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
                BaseVolume = 0.185f,
                ExternalIdlePitch = 0.74f,
                ExternalMaxPitch = 1.32f,
                ExternalIdleLpfHz = 2200f,
                ExternalThrottleLpfHz = 10500f,
                ExternalBaseVolume = 0.46f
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
                BaseVolume = 0.195f,
                ExternalIdlePitch = 0.72f,
                ExternalMaxPitch = 1.28f,
                ExternalIdleLpfHz = 2000f,
                ExternalThrottleLpfHz = 10000f,
                ExternalBaseVolume = 0.48f
            };
        }

        private void BuildProceduralClips()
        {
            _engineClips = new AudioClip[StyleCount];
            _engineUsesExternal = new bool[StyleCount];
            _engineNormGains = new float[StyleCount];
            for (int i = 0; i < StyleCount; i++)
            {
                AudioClip ext = externalEngineClips != null && i < externalEngineClips.Length
                    ? externalEngineClips[i]
                    : null;
                if (ext != null)
                {
                    _engineClips[i] = ext;
                    _engineUsesExternal[i] = true;
                    _engineNormGains[i] = ComputeClipNormGain(ext, targetRms: 0.28f);
                }
                else
                {
                    _engineClips[i] = CreateEngineClip((VehicleVisualStyle)i, _profiles[i]);
                    _engineUsesExternal[i] = false;
                    _engineNormGains[i] = 1f;
                }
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
            _headKnockoutClip = CreateHeadKnockoutClip();
            _chimeClip = CreateRoundStartClip();
            _sirenClip = lavaEruptionClip != null ? lavaEruptionClip : CreateSirenClip();
            _lavaSplashClip = lavaSplashClip != null ? lavaSplashClip : _koClip;
            _liquidSizzleClip = liquidSizzleClip != null ? liquidSizzleClip : _clickClip;
            _victoryClip = CreateFanfareClip("SFX_Victory", new[] { 261.63f, 329.63f, 392.00f, 523.25f }, 0.085f, 0.42f);
            _defeatClip = CreateFanfareClip("SFX_Defeat", new[] { 293.66f, 261.63f, 220.00f, 174.61f }, 0.10f, 0.44f);
            _clickClip = CreateClickClip();
            _bridgeCrackClip = CreateBridgeCrackClip();
            _crusherSlamClip = CreateCrusherSlamClip();
            _countdownClips = new[]
            {
                CreateCountdownTickClip("SFX_Countdown_3", 523.25f), // C5
                CreateCountdownTickClip("SFX_Countdown_2", 659.25f), // E5
                CreateCountdownTickClip("SFX_Countdown_1", 783.99f)  // G5
            };

            // Resolve external CC0 BGM playlist with per-slot procedural fallback
            int extBattleCount = 0;
            if (battleBgmClips != null)
            {
                for (int i = 0; i < battleBgmClips.Length; i++)
                {
                    if (battleBgmClips[i] != null)
                    {
                        extBattleCount++;
                    }
                }
            }

            if (extBattleCount > 0)
            {
                _resolvedBattlePlaylist = new AudioClip[extBattleCount];
                int write = 0;
                for (int i = 0; i < battleBgmClips.Length; i++)
                {
                    if (battleBgmClips[i] != null)
                    {
                        _resolvedBattlePlaylist[write++] = battleBgmClips[i];
                    }
                }
            }
            else
            {
                _resolvedBattlePlaylist = new[]
                {
                    // Battle fallback: 142 BPM D minor arcade brawler
                    CreateBgmClip(
                        "BGM_Battle",
                        142f,
                        new[] { 38, 38, 50, 38, 38, 50, 41, 43, 38, 38, 50, 38, 45, 43, 41, 40, 34, 34, 46, 34, 36, 36, 48, 36, 38, 38, 50, 38, 45, 43, 41, 43 },
                        new[] { 74, -1, 74, 77, 79, -1, 77, 74, 81, -1, 79, 77, 76, -1, 74, -1, 70, 74, 77, -1, 72, 76, 79, -1, 81, -1, 77, 74, 76, -1, 74, -1 },
                        leadDuty: 0.35f,
                        cutoffHz: 3400f,
                        doubleKick: false)
                };
            }

            _activeBattleIndex = 0;
            _bgmUsesExternal = menuBgmClip != null || bossBgmClip != null || extBattleCount > 0;

            AudioClip resolvedMenu = menuBgmClip != null
                ? menuBgmClip
                // Menu fallback: 112 BPM C Dorian groove
                : CreateBgmClip(
                    "BGM_Menu",
                    112f,
                    new[] { 48, 48, -1, 51, 53, -1, 55, -1, 46, 46, -1, 50, 53, -1, 55, 58, 44, 44, -1, 48, 51, -1, 55, -1, 46, 46, -1, 50, 55, -1, 53, -1 },
                    new[] { 72, -1, 75, -1, 79, 77, 75, -1, 74, -1, 77, -1, 79, -1, 75, 74, 72, -1, 75, -1, 79, 82, 79, -1, 77, -1, 75, 74, 72, -1, -1, -1 },
                    leadDuty: 0.25f,
                    cutoffHz: 2600f,
                    doubleKick: false);

            AudioClip resolvedBoss = bossBgmClip != null
                ? bossBgmClip
                // Boss fallback: 156 BPM E Phrygian heavy industrial Mega-Dozer riff
                : CreateBgmClip(
                    "BGM_Boss",
                    156f,
                    new[] { 40, 40, 40, 41, 40, 40, 47, 41, 40, 40, 40, 43, 41, 40, 39, 41, 36, 36, 36, 40, 38, 38, 41, 38, 40, 40, 47, 43, 41, 40, 39, 36 },
                    new[] { 64, -1, 65, 64, 71, -1, 65, 64, 72, -1, 71, 67, 65, 64, 63, -1, 64, 65, 67, -1, 69, -1, 67, 65, 76, -1, 71, -1, 65, 64, 63, -1 },
                    leadDuty: 0.50f,
                    cutoffHz: 2900f,
                    doubleKick: true);

            _bgmClips = new[]
            {
                resolvedMenu,
                _resolvedBattlePlaylist[0],
                resolvedBoss
            };
        }

        private static float ComputeClipNormGain(AudioClip clip, float targetRms, float minGain = 0.70f, float maxGain = 2.20f)
        {
            if (clip == null || clip.samples <= 0)
            {
                return 1f;
            }

            try
            {
                int channels = Mathf.Max(1, clip.channels);
                int window = Mathf.Min(clip.samples, SampleRate * 2);
                float[] data = new float[window * channels];
                if (!clip.GetData(data, 0))
                {
                    return 1f;
                }

                double sumSq = 0.0;
                for (int i = 0; i < data.Length; i++)
                {
                    sumSq += data[i] * data[i];
                }

                float rms = Mathf.Sqrt((float)(sumSq / Mathf.Max(1, data.Length)));
                return Mathf.Clamp(targetRms / Mathf.Max(0.05f, rms), minGain, maxGain);
            }
            catch
            {
                return 1f;
            }
        }

        private static AudioClip CreateCountdownTickClip(string name, float freqHz)
        {
            const float duration = 0.14f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            float subPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 22f) * Mathf.Clamp01(t / 0.004f);
                phase += (freqHz / SampleRate);
                subPhase += ((freqHz * 0.5f) / SampleRate);
                float sq = (phase % 1f) < 0.35f ? 1f : -1f;
                float sub = Mathf.Sin(subPhase * Mathf.PI * 2f);
                data[i] = Mathf.Clamp((sq * 0.42f + sub * 0.45f) * env * 0.65f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeadKnockoutClip()
        {
            // Crisp hollow helmet BONK (480 -> 195 Hz) + metallic chassis snap + comic spring-pop
            const float dur = 0.34f;
            int len = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[len];
            SvfFilter snapFilter = new SvfFilter();
            uint rng = 0xB04C1234u;
            float bonkPhase = 0f;
            float popPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float attack = Mathf.Clamp01(t / 0.002f);

                // Hollow helmet bonk
                float bonkFreq = Mathf.Lerp(480f, 195f, Mathf.Pow(u, 0.38f));
                bonkPhase += bonkFreq / SampleRate;
                float bonk = Mathf.Sin(bonkPhase * Mathf.PI * 2f) * Mathf.Exp(-t * 16f) * 0.90f;

                // Short metallic chassis snap
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                snapFilter.Step(noise * Mathf.Exp(-t * 38f), 1950f, 2.3f);

                // Comic pop-off blip as the helmet detaches
                float popT = Mathf.Max(0f, t - 0.025f);
                float popFreq = Mathf.Lerp(320f, 640f, Mathf.Clamp01(popT / 0.09f));
                popPhase += popFreq / SampleRate;
                float popEnv = t >= 0.025f ? Mathf.Exp(-popT * 24f) : 0f;
                float pop = Mathf.Sin(popPhase * Mathf.PI * 2f) * popEnv * 0.32f;

                float sig = SoftClip((bonk + snapFilter.Band * 0.72f + pop) * 1.15f) * attack;
                data[i] = Mathf.Clamp(sig * (1f - u * u), -0.96f, 0.96f);
            }

            AudioClip clip = AudioClip.Create("SFX_HeadKnockout", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBgmClip(
            string name,
            float bpm,
            int[] bassNotes,
            int[] leadNotes,
            float leadDuty,
            float cutoffHz,
            bool doubleKick)
        {
            const int totalSteps = 64; // 4 full bars at 16th-note resolution (repeats smoothly)
            int samplesPerStep = Mathf.Max(512, Mathf.RoundToInt(SampleRate * (60f / bpm) * 0.25f));
            int totalSamples = totalSteps * samplesPerStep;
            float[] data = new float[totalSamples];

            SvfFilter bassFilter = new SvfFilter();
            SvfFilter leadFilter = new SvfFilter();
            uint seed = (uint)(name.GetHashCode() ^ 0x5A3C9E17);

            float bassPhase = 0f;
            float leadPhase = 0f;
            float kickPhase = 0f;

            for (int step = 0; step < totalSteps; step++)
            {
                int bNote = bassNotes[step % bassNotes.Length];
                int lNote = leadNotes[step % leadNotes.Length];
                bool varyOctave = step >= 32 && (step % 4 == 2) && lNote >= 0;
                float bassHz = bNote >= 0 ? MidiToHz(bNote) : 0f;
                float leadHz = lNote >= 0 ? MidiToHz(varyOctave ? lNote + 12 : lNote) : 0f;

                int stepMod4 = step % 4;
                int stepMod8 = step % 8;
                bool kick = doubleKick ? (stepMod4 == 0 || stepMod8 == 6) : (stepMod4 == 0);
                bool snare = stepMod8 == 4;
                bool hat = (step & 1) == 1;

                int baseSample = step * samplesPerStep;
                for (int s = 0; s < samplesPerStep; s++)
                {
                    float u = (float)s / samplesPerStep;
                    float t = (float)s / SampleRate;

                    float sig = 0f;

                    if (bassHz > 0f)
                    {
                        bassPhase = (bassPhase + bassHz / SampleRate) % 1f;
                        float saw = bassPhase * 2f - 1f;
                        float sub = Mathf.Sin(bassPhase * 2f * Mathf.PI);
                        float bEnv = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-u * 2.4f);
                        bassFilter.Step((saw * 0.65f + sub * 0.35f) * bEnv, 460f, 1.8f);
                        sig += bassFilter.Low * 0.44f;
                    }

                    if (leadHz > 0f)
                    {
                        leadPhase = (leadPhase + leadHz / SampleRate) % 1f;
                        float pulse = leadPhase < leadDuty ? 1f : -1f;
                        float tri = 1f - 4f * Mathf.Abs(leadPhase - 0.5f);
                        float lEnv = Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-u * 1.9f) * (1f - Mathf.Pow(u, 6f));
                        leadFilter.Step((pulse * 0.72f + tri * 0.28f) * lEnv, cutoffHz, 1.4f);
                        sig += leadFilter.Low * 0.26f;
                    }

                    if (kick)
                    {
                        float kFreq = Mathf.Lerp(150f, 44f, Mathf.Pow(u, 0.35f));
                        kickPhase += kFreq / SampleRate;
                        sig += Mathf.Sin(kickPhase * 2f * Mathf.PI) * Mathf.Exp(-t * 24f) * 0.42f;
                    }

                    seed = seed * 1664525u + 1013904223u;
                    float noise = ((seed >> 8) / 8388608f) - 1f;
                    if (snare)
                    {
                        sig += noise * Mathf.Exp(-t * 28f) * 0.22f;
                    }
                    else if (hat)
                    {
                        sig += noise * Mathf.Exp(-t * 75f) * 0.08f;
                    }

                    data[baseSample + s] = SoftClip(sig * 0.72f);
                }
            }

            // Short boundary fade to guarantee click-free looping
            const int fadeLen = 192;
            for (int i = 0; i < fadeLen; i++)
            {
                float f = i / (float)fadeLen;
                data[i] *= f;
                data[totalSamples - 1 - i] *= f;
            }

            AudioClip clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float MidiToHz(int midiNote)
        {
            return 440f * Mathf.Pow(2f, (midiNote - 69) / 12f);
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
            // Deep volcanic rumble fallback when no external eruption clip is assigned
            const float dur = 1.05f;
            int len = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[len];
            SvfFilter rumbleFilter = new SvfFilter();
            uint rng = 0x51A7F00Du;
            float subPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Pow(1f - u, 1.35f);

                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                rumbleFilter.Step(noise, Mathf.Lerp(260f, 85f, u), 1.6f);

                float subFreq = Mathf.Lerp(68f, 32f, u);
                subPhase += subFreq / SampleRate;
                float sub = Mathf.Sin(subPhase * Mathf.PI * 2f) * 0.55f;

                data[i] = SoftClip((rumbleFilter.Low * 1.15f + sub) * env);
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
