using System;
using System.Collections.Generic;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameMarketSim.Core
{
    /// <summary>
    /// Centralized audio controller handling smooth ambient crossfades between the daytime Office,
    /// Main Menu, and evening Apartment, soft tactile UI sound effects (-65% procedural UI gain),
    /// Jessica's Day 1 voice note playback, and global Mute synchronization for Menu &amp; Pause.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const float AmbientCrossfadeSpeed = 1.8f;
        private const float ProceduralUiSfxGain = 0.35f; // -65% procedural UI SFX volume reduction
        private const float SliderTickCooldownSeconds = 0.065f;
        private const string MutePrefKey = "GameMarketSim.AudioMuted";

        [Header("Audio Sources")]
        [SerializeField] private AudioSource ambientSourceA;
        [SerializeField] private AudioSource ambientSourceB;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource voiceSource;

        [Header("Ambient Loops & Volumes")]
        [SerializeField] private AudioClip officeAmbientClip;
        [SerializeField] private AudioClip apartmentNightAmbientClip;
        [SerializeField, Range(0f, 1f)] private float mainMenuAmbientVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float officeAmbientVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float dayReportAmbientVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float apartmentAmbientVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float endScreenAmbientVolume = 0.16f;

        [Header("UI & Gameplay SFX")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip emailNotifyClip;
        [SerializeField] private AudioClip phoneMessageClip;
        [SerializeField] private AudioClip paymentClip;
        [SerializeField] private AudioClip serverAlarmClip;
        [SerializeField] private AudioClip transitionStampClip;

        [Header("Jessica Voice Messages (.mp3 / .wav)")]
        [SerializeField] private AudioClip defaultJessicaVoiceClip;
        [SerializeField] private AudioClip[] jessicaVoiceClips = new AudioClip[5];

        private readonly List<RegisteredUiRoot> _registeredUiRoots = new List<RegisteredUiRoot>();

        private EventBus _eventBus;
        private EveningService _eveningService;
        private AudioClip _runtimeSoftTickClip;
        private bool _usingSourceA = true;
        private float _targetActiveAmbientVolume = 0.55f;
        private float _scheduledPhoneChimeTimer = -1f;
        private float _lastSliderTickRealtime = -10f;
        private int _lastClickFrame = -1;
        private bool _isMuted;
        private bool _muteLoaded;
        private bool _isSubscribed;

        public event Action<bool> MuteChanged;

        public bool IsMuted
        {
            get
            {
                EnsureMuteLoaded();
                return _isMuted;
            }
        }

        public bool IsJessicaVoicePlaying => voiceSource != null && voiceSource.isPlaying;

        public float JessicaVoicePlaybackTime =>
            voiceSource != null && voiceSource.isPlaying ? voiceSource.time : 0f;

        public float JessicaVoiceDuration =>
            voiceSource != null && voiceSource.clip != null ? voiceSource.clip.length : 0f;

        public float JessicaVoiceNormalizedProgress =>
            voiceSource != null && voiceSource.isPlaying && voiceSource.clip != null && voiceSource.clip.length > 0.01f
                ? Mathf.Clamp01(voiceSource.time / voiceSource.clip.length)
                : 0f;

        public void SetMuted(bool muted)
        {
            EnsureMuteLoaded();
            EnsureAudioSources();

            bool changed = _isMuted != muted;
            _isMuted = muted;
            ApplyMuteToAudioOutput();

            PlayerPrefs.SetInt(MutePrefKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();

            if (changed)
            {
                MuteChanged?.Invoke(_isMuted);
            }
        }

        public bool ToggleMute()
        {
            SetMuted(!IsMuted);
            if (!_isMuted)
            {
                PlayClick();
            }

            return _isMuted;
        }

        public AudioClip ResolveJessicaVoiceClip(AudioClip customClip = null, int milestoneIndex = -1)
        {
            AudioClip resolved = customClip;
            if (resolved == null &&
                jessicaVoiceClips != null &&
                milestoneIndex >= 0 &&
                milestoneIndex < jessicaVoiceClips.Length)
            {
                resolved = jessicaVoiceClips[milestoneIndex];
            }

            if (resolved == null)
            {
                resolved = defaultJessicaVoiceClip != null ? defaultJessicaVoiceClip : phoneMessageClip;
            }

            return resolved;
        }

        public void Initialize(EventBus eventBus, EveningService eveningService = null, GamePhase initialPhase = GamePhase.MainMenu)
        {
            Unsubscribe();
            EnsureMuteLoaded();
            EnsureAudioSources();
            EnsureRuntimeSoftTickClip();
            ApplyMuteToAudioOutput();

            _eventBus = eventBus;
            _eveningService = eveningService;

            Subscribe();
            ApplyPhaseAmbient(initialPhase, instant: true);
        }

        public void RegisterUiDocumentForClickSfx(UIDocument document)
        {
            if (document == null)
            {
                return;
            }

            VisualElement root = document.rootVisualElement;
            if (root == null)
            {
                return;
            }

            for (int i = 0; i < _registeredUiRoots.Count; i++)
            {
                if (_registeredUiRoots[i].Root == root)
                {
                    return;
                }
            }

            EventCallback<PointerDownEvent> pointerCallback = HandleUiPointerDown;
            EventCallback<ChangeEvent<float>> sliderCallback = HandleUiSliderValueChanged;
            root.RegisterCallback(pointerCallback, TrickleDown.TrickleDown);
            root.RegisterCallback(sliderCallback, TrickleDown.TrickleDown);
            _registeredUiRoots.Add(new RegisteredUiRoot(root, pointerCallback, sliderCallback));
        }

        private void OnEnable()
        {
            EnsureMuteLoaded();
            ApplyMuteToAudioOutput();
            if (_eventBus != null)
            {
                Subscribe();
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdateAmbientCrossfade(dt);

            if (_scheduledPhoneChimeTimer > 0f)
            {
                _scheduledPhoneChimeTimer -= dt;
                if (_scheduledPhoneChimeTimer <= 0f)
                {
                    _scheduledPhoneChimeTimer = -1f;
                    PlayPhoneMessage();
                }
            }
        }

        private void OnDisable()
        {
            UnregisterAllUiRoots();
            Unsubscribe();
        }

        // ------------------------------------------------------------------ Public SFX API (Softened by -65%)

        public void PlayClick()
        {
            if (_lastClickFrame == Time.frameCount)
            {
                return;
            }

            _lastClickFrame = Time.frameCount;
            EnsureRuntimeSoftTickClip();
            AudioClip clip = _runtimeSoftTickClip != null ? _runtimeSoftTickClip : uiClickClip;
            PlayOneShotSafe(clip, 0.50f * ProceduralUiSfxGain);
        }

        public void PlaySliderTick()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastSliderTickRealtime < SliderTickCooldownSeconds)
            {
                return;
            }

            _lastSliderTickRealtime = now;
            EnsureRuntimeSoftTickClip();
            AudioClip clip = _runtimeSoftTickClip != null ? _runtimeSoftTickClip : uiClickClip;
            PlayOneShotSafe(clip, 0.24f * ProceduralUiSfxGain);
        }

        public void PlayEmailNotify() => PlayOneShotSafe(emailNotifyClip, 0.65f * ProceduralUiSfxGain);

        public void PlayPhoneMessage() => PlayOneShotSafe(phoneMessageClip, 0.68f * ProceduralUiSfxGain);

        public void PlayPayment() => PlayOneShotSafe(paymentClip, 0.68f * ProceduralUiSfxGain);

        public void PlayServerAlarm() => PlayOneShotSafe(serverAlarmClip, 0.72f * ProceduralUiSfxGain);

        public void PlayStamp() => PlayOneShotSafe(
            transitionStampClip != null ? transitionStampClip : uiClickClip,
            0.52f * ProceduralUiSfxGain);

        /// <summary>
        /// Plays or stops Jessica's voice message clip in the evening smartphone chat.
        /// Returns true if voice playback is now active, or false if stopped.
        /// </summary>
        public bool ToggleJessicaVoiceMessage(AudioClip customClip = null, int milestoneIndex = -1)
        {
            EnsureAudioSources();
            if (voiceSource != null && voiceSource.isPlaying)
            {
                voiceSource.Stop();
                return false;
            }

            return PlayJessicaVoiceMessage(customClip, milestoneIndex);
        }

        public bool PlayJessicaVoiceMessage(AudioClip customClip = null, int milestoneIndex = -1)
        {
            if (IsMuted)
            {
                return false;
            }

            EnsureAudioSources();

            AudioClip resolved = ResolveJessicaVoiceClip(customClip, milestoneIndex);
            if (resolved == null || voiceSource == null)
            {
                return false;
            }

            voiceSource.Stop();
            voiceSource.clip = resolved;
            voiceSource.loop = false;
            voiceSource.volume = 0.85f;
            voiceSource.mute = _isMuted;
            voiceSource.Play();
            return true;
        }

        public void StopJessicaVoiceMessage()
        {
            if (voiceSource != null && voiceSource.isPlaying)
            {
                voiceSource.Stop();
            }
        }

        // ------------------------------------------------------------------ Event Handlers

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            if (phaseChanged.Current != GamePhase.Evening)
            {
                StopJessicaVoiceMessage();
                _scheduledPhoneChimeTimer = -1f;
            }

            ApplyPhaseAmbient(phaseChanged.Current, instant: false);

            if (phaseChanged.Current == GamePhase.Evening &&
                _eveningService != null &&
                _eveningService.HasUnreadDialogueForCurrentMilestone())
            {
                _scheduledPhoneChimeTimer = 0.65f;
            }
        }

        private void HandleInboxMessageAdded(InboxMessageAddedEvent evt)
        {
            if (evt.PlayNotificationSound)
            {
                PlayEmailNotify();
            }
        }

        private void HandleGameLicensePurchased(GameLicensePurchasedEvent evt)
        {
            PlayPayment();
        }

        private void HandleGameActionExecuted(GameActionExecutedEvent evt)
        {
            PlayPayment();
        }

        private void HandleRentPaid(RentPaidEvent evt)
        {
            PlayPayment();
        }

        private void HandleDecorationPurchased(DecorationPurchasedEvent evt)
        {
            PlayPayment();
        }

        private void HandleDialogueAnswered(JessicaDialogueAnsweredEvent evt)
        {
            PlayPhoneMessage();
        }

        private void HandleEveningActivityExecuted(EveningActivityExecutedEvent evt)
        {
            if (evt.PersonalCashDelta < 0)
            {
                PlayPayment();
            }
            else
            {
                PlayPhoneMessage();
            }
        }

        private void HandleDailyReport(DailyReportGeneratedEvent evt)
        {
            DailySimulationReport report = evt.Report;
            if (report == null)
            {
                return;
            }

            bool anyCrashed = false;
            var entries = report.GameEntries;
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].ServerStatus == ServerHealthStatus.Crashed)
                    {
                        anyCrashed = true;
                        break;
                    }
                }
            }

            if (anyCrashed)
            {
                PlayServerAlarm();
            }
            else
            {
                PlayPayment();
            }
        }

        // ------------------------------------------------------------------ Ambient Engine

        private void ApplyPhaseAmbient(GamePhase phase, bool instant)
        {
            EnsureAudioSources();

            AudioClip desiredClip;
            switch (phase)
            {
                case GamePhase.MainMenu:
                    desiredClip = officeAmbientClip;
                    _targetActiveAmbientVolume = Mathf.Clamp01(mainMenuAmbientVolume);
                    break;
                case GamePhase.Office:
                    desiredClip = officeAmbientClip;
                    _targetActiveAmbientVolume = Mathf.Clamp01(officeAmbientVolume);
                    break;
                case GamePhase.DayReport:
                    desiredClip = officeAmbientClip;
                    _targetActiveAmbientVolume = Mathf.Clamp01(dayReportAmbientVolume);
                    break;
                case GamePhase.Evening:
                    desiredClip = apartmentNightAmbientClip;
                    _targetActiveAmbientVolume = Mathf.Clamp01(apartmentAmbientVolume);
                    break;
                default:
                    AudioSource current = _usingSourceA ? ambientSourceA : ambientSourceB;
                    desiredClip = current != null && current.clip != null ? current.clip : apartmentNightAmbientClip;
                    _targetActiveAmbientVolume = Mathf.Clamp01(endScreenAmbientVolume);
                    break;
            }

            if (desiredClip == null)
            {
                return;
            }

            AudioSource active = _usingSourceA ? ambientSourceA : ambientSourceB;
            AudioSource inactive = _usingSourceA ? ambientSourceB : ambientSourceA;

            if (active.clip == desiredClip)
            {
                if (!active.isPlaying)
                {
                    active.Play();
                }

                if (instant)
                {
                    active.volume = _targetActiveAmbientVolume;
                    inactive.volume = 0f;
                    inactive.Stop();
                }

                return;
            }

            _usingSourceA = !_usingSourceA;
            AudioSource newActive = _usingSourceA ? ambientSourceA : ambientSourceB;
            AudioSource oldActive = _usingSourceA ? ambientSourceB : ambientSourceA;

            newActive.clip = desiredClip;
            newActive.loop = true;
            newActive.mute = _isMuted;
            newActive.volume = instant ? _targetActiveAmbientVolume : 0f;
            newActive.Play();

            if (instant)
            {
                oldActive.volume = 0f;
                oldActive.Stop();
            }
        }

        private void UpdateAmbientCrossfade(float dt)
        {
            if (ambientSourceA == null || ambientSourceB == null)
            {
                return;
            }

            AudioSource active = _usingSourceA ? ambientSourceA : ambientSourceB;
            AudioSource inactive = _usingSourceA ? ambientSourceB : ambientSourceA;

            float step = AmbientCrossfadeSpeed * dt;
            active.volume = Mathf.MoveTowards(active.volume, _targetActiveAmbientVolume, step);
            inactive.volume = Mathf.MoveTowards(inactive.volume, 0f, step);

            if (inactive.isPlaying && inactive.volume <= 0.001f)
            {
                inactive.Stop();
            }
        }

        private void HandleUiPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0)
            {
                return;
            }

            VisualElement element = evt.target as VisualElement;
            while (element != null)
            {
                if (element is Button btn && btn.enabledInHierarchy)
                {
                    PlayClick();
                    return;
                }

                if (element is Slider slider && slider.enabledInHierarchy)
                {
                    PlaySliderTick();
                    return;
                }

                element = element.parent;
            }
        }

        private void HandleUiSliderValueChanged(ChangeEvent<float> evt)
        {
            if (evt.target is Slider slider && slider.enabledInHierarchy)
            {
                PlaySliderTick();
            }
        }

        private void PlayOneShotSafe(AudioClip clip, float volumeScale)
        {
            if (clip == null || IsMuted)
            {
                return;
            }

            EnsureAudioSources();
            if (sfxSource != null)
            {
                sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            }
        }

        private void EnsureMuteLoaded()
        {
            if (_muteLoaded)
            {
                return;
            }

            _isMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            _muteLoaded = true;
        }

        private void ApplyMuteToAudioOutput()
        {
            AudioListener.volume = _isMuted ? 0f : 1f;
            if (ambientSourceA != null) ambientSourceA.mute = _isMuted;
            if (ambientSourceB != null) ambientSourceB.mute = _isMuted;
            if (sfxSource != null) sfxSource.mute = _isMuted;
            if (voiceSource != null)
            {
                voiceSource.mute = _isMuted;
                if (_isMuted && voiceSource.isPlaying)
                {
                    voiceSource.Stop();
                }
            }
        }

        /// <summary>
        /// Synthesizes a 16ms warm, low-pass mechanical tactile click in memory so button &amp; slider
        /// feedback is guaranteed soft and zero-beep even before WAV assets are reimported.
        /// </summary>
        private void EnsureRuntimeSoftTickClip()
        {
            if (_runtimeSoftTickClip != null)
            {
                return;
            }

            const int sampleRate = 44100;
            int sampleCount = Mathf.RoundToInt(0.018f * sampleRate);
            var samples = new float[sampleCount];
            var rng = new System.Random(9021);

            float phase = 0f;
            float lpNoise = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float attack = Mathf.Clamp01(t / 0.0014f);
                float bodyEnv = attack * Mathf.Exp(-t * 210f);
                float transientEnv = attack * Mathf.Exp(-t * 520f);

                float freq = Mathf.Lerp(230f, 92f, Mathf.Clamp01(t / 0.014f));
                phase += 2f * Mathf.PI * freq / sampleRate;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise += 0.16f * (white - lpNoise);

                samples[i] = (Mathf.Sin(phase) * 0.22f * bodyEnv) + (lpNoise * 0.16f * transientEnv);
            }

            _runtimeSoftTickClip = AudioClip.Create("SoftTactileClick_Runtime", sampleCount, 1, sampleRate, false);
            _runtimeSoftTickClip.SetData(samples, 0);
        }

        private void EnsureAudioSources()
        {
            if (ambientSourceA == null)
            {
                ambientSourceA = gameObject.AddComponent<AudioSource>();
            }

            if (ambientSourceB == null)
            {
                ambientSourceB = gameObject.AddComponent<AudioSource>();
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }

            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
            }

            ConfigureSource(ambientSourceA, loop: true);
            ConfigureSource(ambientSourceB, loop: true);
            ConfigureSource(sfxSource, loop: false);
            ConfigureSource(voiceSource, loop: false);
        }

        private void ConfigureSource(AudioSource source, bool loop)
        {
            if (source == null)
            {
                return;
            }

            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.mute = _isMuted;
        }

        private void Subscribe()
        {
            if (_isSubscribed || _eventBus == null)
            {
                return;
            }

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<InboxMessageAddedEvent>(HandleInboxMessageAdded);
            _eventBus.Subscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
            _eventBus.Subscribe<GameActionExecutedEvent>(HandleGameActionExecuted);
            _eventBus.Subscribe<RentPaidEvent>(HandleRentPaid);
            _eventBus.Subscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);
            _eventBus.Subscribe<JessicaDialogueAnsweredEvent>(HandleDialogueAnswered);
            _eventBus.Subscribe<EveningActivityExecutedEvent>(HandleEveningActivityExecuted);
            _eventBus.Subscribe<DailyReportGeneratedEvent>(HandleDailyReport);
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed || _eventBus == null)
            {
                _isSubscribed = false;
                return;
            }

            _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Unsubscribe<InboxMessageAddedEvent>(HandleInboxMessageAdded);
            _eventBus.Unsubscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
            _eventBus.Unsubscribe<GameActionExecutedEvent>(HandleGameActionExecuted);
            _eventBus.Unsubscribe<RentPaidEvent>(HandleRentPaid);
            _eventBus.Unsubscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);
            _eventBus.Unsubscribe<JessicaDialogueAnsweredEvent>(HandleDialogueAnswered);
            _eventBus.Unsubscribe<EveningActivityExecutedEvent>(HandleEveningActivityExecuted);
            _eventBus.Unsubscribe<DailyReportGeneratedEvent>(HandleDailyReport);
            _isSubscribed = false;
        }

        private void UnregisterAllUiRoots()
        {
            for (int i = 0; i < _registeredUiRoots.Count; i++)
            {
                RegisteredUiRoot entry = _registeredUiRoots[i];
                if (entry.Root != null)
                {
                    if (entry.PointerCallback != null)
                    {
                        entry.Root.UnregisterCallback(entry.PointerCallback, TrickleDown.TrickleDown);
                    }

                    if (entry.SliderCallback != null)
                    {
                        entry.Root.UnregisterCallback(entry.SliderCallback, TrickleDown.TrickleDown);
                    }
                }
            }

            _registeredUiRoots.Clear();
        }

        private readonly struct RegisteredUiRoot
        {
            public readonly VisualElement Root;
            public readonly EventCallback<PointerDownEvent> PointerCallback;
            public readonly EventCallback<ChangeEvent<float>> SliderCallback;

            public RegisteredUiRoot(
                VisualElement root,
                EventCallback<PointerDownEvent> pointerCallback,
                EventCallback<ChangeEvent<float>> sliderCallback)
            {
                Root = root;
                PointerCallback = pointerCallback;
                SliderCallback = sliderCallback;
            }
        }
    }
}
