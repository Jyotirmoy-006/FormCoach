using FormCoach.PoseEngine;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Offline spoken coaching tips via Android TextToSpeech, plus a synthesized "good" chime
    /// when an active tip clears. Speaks only on tip change with a cooldown.
    /// </summary>
    public sealed class VoiceCoach : MonoBehaviour
    {
        const float SpeakCooldownSeconds = 3.0f;
        const float ChimeCooldownSeconds = 1.5f;

        AudioSource _audio;
        AudioClip _goodClip;

        string _lastSpokenTipKey;
        bool _hadTip;
        float _lastSpeakTime = -10f;
        float _lastChimeTime = -10f;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _tts;
        AndroidJavaObject _emptyBundle;
        InitListener _initListener;
        System.IntPtr _speakMethodId;
        volatile bool _initReceived;
        volatile int _initStatus = -1;
        bool _ttsReady;
        string _pendingSpeech;

        sealed class InitListener : AndroidJavaProxy
        {
            readonly System.Action<int> _callback;

            public InitListener(System.Action<int> callback)
                : base("android.speech.tts.TextToSpeech$OnInitListener")
            {
                _callback = callback;
            }

            [UnityEngine.Scripting.Preserve]
            public void onInit(int status) => _callback?.Invoke(status);
        }
#endif

        void Awake()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.volume = 0.35f;
            _goodClip = CreateGoodChime();
            InitTts();
        }

        void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_initReceived)
            {
                _initReceived = false;
                CompleteTtsInit(_initStatus);
            }
#endif
        }

        public void OnPoseChanged()
        {
            _hadTip = false;
            _lastSpokenTipKey = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            _pendingSpeech = null;
#endif
        }

        public void Process(PoseEvaluation eval)
        {
            if (eval == null) return;
            // Standing resets the squat frame; don't treat returning to upright as fixing a mistake.
            if (eval.Pose == "squat" && eval.SquatPhase == SquatPhase.Standing) return;

            var tip = eval.ActiveTip;
            if (tip == null || string.IsNullOrEmpty(tip.Tip))
            {
                if (_hadTip)
                {
                    _hadTip = false;
                    _lastSpokenTipKey = null;
#if UNITY_ANDROID && !UNITY_EDITOR
                    _pendingSpeech = null;
#endif
                    if (Time.unscaledTime - _lastChimeTime >= ChimeCooldownSeconds)
                    {
                        _lastChimeTime = Time.unscaledTime;
                        if (_audio != null && _goodClip != null) _audio.PlayOneShot(_goodClip);
                        Debug.Log("[FormCoach] voice=good");
                    }
                }
                return;
            }

            _hadTip = true;
            string key = tip.Tip;
            if (key != _lastSpokenTipKey && Time.unscaledTime - _lastSpeakTime >= SpeakCooldownSeconds)
            {
                _lastSpokenTipKey = key;
                _lastSpeakTime = Time.unscaledTime;
                Speak(tip.Tip);
            }
        }

        void Speak(string text)
        {
            Debug.Log($"[FormCoach] voice=tip text=\"{text}\"");
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_ttsReady)
            {
                _pendingSpeech = text;
                return;
            }
            SpeakNative(text);
#endif
        }

        void InitTts()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null)
                    {
                        Debug.LogWarning("[FormCoach] TTS skipped: no currentActivity");
                        return;
                    }
                    _initListener = new InitListener(status =>
                    {
                        _initStatus = status;
                        _initReceived = true;
                    });
                    _tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, _initListener);
                    _emptyBundle = new AndroidJavaObject("android.os.Bundle");
                    System.IntPtr ttsCls = AndroidJNI.FindClass("android/speech/tts/TextToSpeech");
                    if (ttsCls != System.IntPtr.Zero)
                    {
                        _speakMethodId = AndroidJNI.GetMethodID(
                            ttsCls,
                            "speak",
                            "(Ljava/lang/CharSequence;ILandroid/os/Bundle;Ljava/lang/String;)I");
                        AndroidJNI.DeleteLocalRef(ttsCls);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FormCoach] TTS init exception: {e.GetType().Name}: {e.Message}");
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void CompleteTtsInit(int status)
        {
            if (_tts == null || status != 0)
            {
                string eng = "none";
                try { if (_tts != null) eng = _tts.Call<string>("getDefaultEngine") ?? "none"; } catch (System.Exception) { }
                Debug.LogWarning($"[FormCoach] TTS init failed status={status} defaultEngine={eng}");
                _pendingSpeech = null;
                return;
            }

            try
            {
                int langResult = -2;
                using (var localeCls = new AndroidJavaClass("java.util.Locale"))
                using (var us = localeCls.GetStatic<AndroidJavaObject>("US"))
                {
                    langResult = _tts.Call<int>("setLanguage", us);
                    if (langResult < 0)
                    {
                        using (var en = localeCls.GetStatic<AndroidJavaObject>("ENGLISH"))
                            langResult = _tts.Call<int>("setLanguage", en);
                    }
                }
                _ttsReady = true;
                Debug.Log($"[FormCoach] TTS ready langResult={langResult}");

                if (!string.IsNullOrEmpty(_pendingSpeech))
                {
                    string pending = _pendingSpeech;
                    _pendingSpeech = null;
                    SpeakNative(pending);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FormCoach] TTS setup exception: {e.GetType().Name}: {e.Message}");
            }
        }

        void SpeakNative(string text)
        {
            if (_tts == null || _speakMethodId == System.IntPtr.Zero || _emptyBundle == null) return;
            System.IntPtr textRef = System.IntPtr.Zero;
            System.IntPtr uttRef = System.IntPtr.Zero;
            try
            {
                textRef = AndroidJNI.NewStringUTF(text);
                uttRef = AndroidJNI.NewStringUTF("fc_tip");
                var args = new jvalue[4];
                args[0].l = textRef;
                args[1].i = 0; // TextToSpeech.QUEUE_FLUSH
                args[2].l = _emptyBundle.GetRawObject();
                args[3].l = uttRef;
                int rc = AndroidJNI.CallIntMethod(_tts.GetRawObject(), _speakMethodId, args);
                if (rc != 0) Debug.LogWarning($"[FormCoach] TTS speak returned {rc}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FormCoach] TTS speak exception: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                if (textRef != System.IntPtr.Zero) AndroidJNI.DeleteLocalRef(textRef);
                if (uttRef != System.IntPtr.Zero) AndroidJNI.DeleteLocalRef(uttRef);
            }
        }
#endif

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_tts != null)
            {
                try
                {
                    _tts.Call<int>("stop");
                    _tts.Call("shutdown");
                }
                catch (System.Exception) { }
                _tts.Dispose();
                _tts = null;
            }
            if (_emptyBundle != null)
            {
                _emptyBundle.Dispose();
                _emptyBundle = null;
            }
            _initListener = null;
#endif
        }

        static AudioClip CreateGoodChime()
        {
            const int sampleRate = 44100;
            const float duration = 0.24f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];
            int split = Mathf.RoundToInt(sampleRate * 0.09f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = i < split ? 523.25f : 659.25f; // C5 -> E5
                float noteT = i < split ? t : (float)(i - split) / sampleRate;
                float noteLen = i < split ? 0.09f : (duration - 0.09f);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(noteT / noteLen));
                data[i] = 0.4f * env * Mathf.Sin(2f * Mathf.PI * freq * t);
            }

            var clip = AudioClip.Create("GoodChime", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
